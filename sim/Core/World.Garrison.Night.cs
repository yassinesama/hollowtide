#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-323 (his idea of 26 Nov: by day they stay inside, in the evening they come out and roam close, at night a monster inside a
    /// ring round the barracks sends them at the monster closest to their own barracks; simple). A garrison's soldiers by what the game calls
    /// (GarrisonCall, set with its phase): GarrisonIn, they are inside, a count per entry and not units at all (nothing can hit them, they come
    /// out at full life), and a soldier still out walks back to its door and goes in. GarrisonStroll and GarrisonFight, the ones inside come out
    /// at the door; strolling, they walk about within StrollTiles of it. Fighting, a monster within AlertTiles of the door sends them: each takes, through the focus order (World.Units.cs StepOrdered), the
    /// monster nearest its own door with fewer than WarriorsPerMonster soldiers on it (a boss takes any number); one past LeashTiles from the door
    /// drops it and walks back to its stroll before it takes another. Only a walker on the door's own floor is in the ring, and one that leaves
    /// that floor is dropped; a stroll spot is on that floor too (rules 124's Reaches, ReachWay.Floor). A barracks wrecked or gone loses the ones inside; its soldiers out fight on
    /// and are gone at dawn; rebuilt, it starts empty. They take no orders (Sim.Orders.cs) and never block the road (World.Structures.cs).
    /// </summary>
    public sealed partial class World
    {
        /// <summary>What the game calls its garrisons to do now: GarrisonIn, GarrisonStroll or GarrisonFight (it sets it with its phase).</summary>
        [SaveAdded(42)] public byte GarrisonCall;
        public const byte GarrisonIn = 0, GarrisonStroll = 1, GarrisonFight = 2;

        /// <summary>A garrison barracks' id to its soldiers inside, a count per garrison entry.</summary>
        [SaveAdded(42)] internal Dictionary<int, int[]>? garrisonInside;

        /// <summary>A garrison barracks' id to its door's cell and its kind, kept so its soldiers still know home once it is gone.</summary>
        [SaveAdded(42)] internal Dictionary<int, int[]>? garrisonDoor;

        /// <summary>Soldiers walking back after dropping a monster past their leash: they take no other until they are back in their stroll.</summary>
        [SaveAdded(42)] internal HashSet<int>? soldiersBack;

        [NotSaved] Dictionary<int, int>? soldiersOnScratch;

        /// <summary>A soldier within this of its door, or inside its barracks' footprint, goes in by day.</summary>
        const float DoorMetres = 1.5f;
        /// <summary>A soldier standing at its stroll spot picks the next one every this many ticks.</summary>
        const int StrollEveryTicks = 60;

        /// <summary>This barracks' soldiers of this entry inside now.</summary>
        public int GarrisonInside(int barracksId, int entry) =>
            garrisonInside != null && garrisonInside.TryGetValue(barracksId, out var n) && entry < n.Length ? n[entry] : 0;

        /// <summary>The garrison entry of this unit kind in this barracks kind, or -1.</summary>
        static int EntryOf(BuildingKind k, int unitKind)
        {
            for (int r = 0; r < k.Recipes.Length; r++) if (k.Recipes[r].UnitKind == unitKind) return r;
            return k.ArmsUnit >= 0 && unitKind == k.ArmsUnit ? k.ArmsEntry : -1;   // FTT-330: the better unit is one of the entry it arms
        }

        /// <summary>The barracks' slot when it stands and is not wrecked, else -1.</summary>
        int StandingBarracks(int barracksId) => barracksId > 0 && Buildings.TryResolve(barracksId, out int bs) && !Buildings.items[bs].Wrecked ? bs : -1;

        /// <summary>Once a tick, before the units step: in, out, stroll and fight as called. Nothing runs on a map without a garrison.</summary>
        void StepGarrison()
        {
            if (soldierOf == null && garrisonInside == null) return;
            ForgetLostBarracks();
            if (soldierOf != null) StepSoldiers();
            if (GarrisonCall != GarrisonIn) ComeOut();
        }

        /// <summary>A barracks wrecked or gone: the ones inside are lost; the ones out are its orphans (their home id made negative).</summary>
        void ForgetLostBarracks()
        {
            if (garrisonInside != null && garrisonInside.Count > 0)
            {
                List<int>? lost = null;
                foreach (var kv in garrisonInside) if (StandingBarracks(kv.Key) < 0) (lost ??= new List<int>()).Add(kv.Key);
                if (lost != null) foreach (int id in lost) { garrisonInside.Remove(id); armedInside?.Remove(id); }
            }
            if (soldierOf == null || soldierOf.Count == 0) return;
            List<int>? orphans = null;
            foreach (var kv in soldierOf) if (kv.Value > 0 && StandingBarracks(kv.Value) < 0) (orphans ??= new List<int>()).Add(kv.Key);
            if (orphans != null) foreach (int id in orphans) soldierOf[id] = -soldierOf[id];
        }

        /// <summary>The door and kind of a soldier's home (its home id, negative for an orphan): the barracks' rally point, or the one kept.</summary>
        Vec2 DoorOf(int home, out BuildingKind kind)
        {
            int id = Math.Abs(home), bs = StandingBarracks(id);
            garrisonDoor ??= new Dictionary<int, int[]>();
            if (bs >= 0)
            {
                ref readonly Building b = ref Buildings.items[bs];
                garrisonDoor[id] = new[] { Grid.CellOf(b.Rally), b.Kind };
                kind = Tables.Buildings[b.Kind];
                return b.Rally;
            }
            var kept = garrisonDoor[id];   // kept when it was marked (MarkSoldier runs DoorOf)
            kind = Tables.Buildings[kept[1]];
            return Grid.CellCentre(kept[0]);
        }

        void StepSoldiers()
        {
            var u = Units;
            var on = soldiersOnScratch ??= new Dictionary<int, int>();
            on.Clear();
            var over = GarrisonCall == GarrisonIn ? null : OverFed();   // FTT-324: out past their barracks' fed count, they walk back in
            if (GarrisonCall == GarrisonFight)
                for (int s = 0; s < u.High; s++)
                    if (u.IsAlive(s) && u.focus[s] != 0 && IsSoldier(u.IdOf(s))) { on.TryGetValue(u.focus[s], out int n); on[u.focus[s]] = n + 1; }
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] <= 0 || soldierOf == null || !soldierOf.TryGetValue(u.IdOf(s), out int home)) continue;
                int id = u.IdOf(s);
                if (GarrisonCall == GarrisonIn || (over != null && over.Contains(id))) { StepSoldierHome(s, id, home); continue; }
                var door = DoorOf(home, out var k);
                if (GarrisonCall == GarrisonFight && StepSoldierFight(s, id, k, door, on)) continue;
                Stroll(s, id, door, k.StrollTiles * Grid.CellSize);
            }
        }

        /// <summary>Called in: an orphan is gone; any other walks to its door and goes in there.</summary>
        void StepSoldierHome(int s, int id, int home)
        {
            var u = Units;
            int bs = StandingBarracks(home);
            if (bs < 0) { Leave(s, id); return; }
            ref readonly Building b = ref Buildings.items[bs];
            var k = Tables.Buildings[b.Kind];
            var pos = new Vec2(u.x[s], u.y[s]);
            float half = k.Size * Grid.CellSize * 0.5f;
            if (Vec2.Dist(pos, b.Rally) <= DoorMetres || (Math.Abs(pos.x - b.Pos.x) <= half && Math.Abs(pos.y - b.Pos.y) <= half))
            {
                int entry = EntryOf(k, u.kind[s]);
                if (entry >= 0)
                {
                    garrisonInside ??= new Dictionary<int, int[]>();
                    if (!garrisonInside.TryGetValue(home, out var n)) garrisonInside[home] = n = new int[k.Recipes.Length];
                    n[entry]++;
                    ArmedIn(home, k, u.kind[s]);   // FTT-330
                }
                Leave(s, id);
                return;
            }
            u.focus[s] = 0; u.attackMove[s] = false; u.following[s] = false;
            u.orderX[s] = b.Rally.x; u.orderY[s] = b.Rally.y;
        }

        /// <summary>The soldier leaves the map (in its barracks, or gone with it): no death, no loss counted.</summary>
        void Leave(int s, int id)
        {
            soldierOf?.Remove(id);
            soldiersBack?.Remove(id);
            Units.slots.Free(s);
        }

        /// <summary>Fighting: drop a monster past the leash, walk back, else take the nearest monster in the ring. True when it has one or walks back.</summary>
        bool StepSoldierFight(int s, int id, BuildingKind k, Vec2 door, Dictionary<int, int> on)
        {
            var u = Units;
            var pos = new Vec2(u.x[s], u.y[s]);
            float cell = Grid.CellSize, leash = k.LeashTiles * cell, stroll = k.StrollTiles * cell;
            // Past the leash, or its monster gone off the door's floor (up a cliff, onto a rock top): dropped (rules 124's Reaches, ReachWay.Floor).
            if (u.focus[s] != 0 && (Vec2.Dist(pos, door) > leash || (Enemies.TryResolve(u.focus[s], out int fs) && !Tables.Enemies[Enemies.kind[fs]].Flies && !Reaches(door, new Vec2(Enemies.x[fs], Enemies.y[fs]), ReachWay.Floor))))
            {
                if (on.TryGetValue(u.focus[s], out int n)) on[u.focus[s]] = n - 1;
                u.focus[s] = 0; u.attackMove[s] = false;
                (soldiersBack ??= new HashSet<int>()).Add(id);
            }
            if (soldiersBack != null && soldiersBack.Contains(id))
            {
                if (Vec2.Dist(pos, door) > stroll) { u.orderX[s] = door.x; u.orderY[s] = door.y; return true; }
                soldiersBack.Remove(id);
            }
            if (u.focus[s] != 0) return true;
            int best = NearestInRing(s, k, door, on);
            if (best < 0) return false;
            int eid = Enemies.IdOf(best);
            on.TryGetValue(eid, out int had); on[eid] = had + 1;
            OrderUnit(s, eid, null);
            return true;
        }

        /// <summary>The monster within AlertTiles of the door nearest to it, on the door's floor (a flyer on any), that this soldier can hit and that has room for one more soldier; -1 none.</summary>
        int NearestInRing(int s, BuildingKind k, Vec2 door, Dictionary<int, int> on)
        {
            var e = Enemies;
            float alert = k.AlertTiles * Grid.CellSize, bd = alert * alert;
            int best = -1;
            for (int t = 0; t < e.High; t++)
            {
                if (!e.IsAlive(t) || e.hp[t] <= 0) continue;
                var ek = Tables.Enemies[e.kind[t]];
                if (ek.Stationary || (ek.Flies && !Units.hitsAir[s])) continue;
                var at = new Vec2(e.x[t], e.y[t]);
                float d = Vec2.DistSq(at, door);
                if (d > bd || (!ek.Flies && !Reaches(door, at, ReachWay.Floor))) continue;   // a walker on another floor than the door is not in the ring
                if (!ek.Great && on.TryGetValue(e.IdOf(t), out int n) && n >= k.WarriorsPerMonster) continue;
                bd = d; best = t;
            }
            return best;
        }

        /// <summary>Walks about within this radius of the door: a new spot when it stands at its own a while, or when its spot is outside.</summary>
        void Stroll(int s, int id, Vec2 door, float radius)
        {
            var u = Units;
            if (u.focus[s] != 0) return;
            var pos = new Vec2(u.x[s], u.y[s]);
            var spot = new Vec2(u.orderX[s], u.orderY[s]);
            bool outside = Vec2.Dist(spot, door) > radius + 0.01f;
            if (!outside && (Vec2.Dist(pos, spot) > 0.3f || (Tick + id) % StrollEveryTicks != 0)) return;
            uint h = (uint)id * 2654435761u ^ (uint)Tick * 40503u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            float angle = (h % 3600u) * (2f * (float)Math.PI / 3600f), r = radius * ((h >> 12) % 1000u) / 1000f;
            var next = new Vec2(door.x + DetMath.Cos(angle) * r, door.y + DetMath.Sin(angle) * r);
            if (!Grid.InMap(next) || Grid.Solid(Grid.CellOf(next), lakesFrozen) || !Reaches(door, next, ReachWay.Floor)) next = door;   // on the door's own floor
            u.attackMove[s] = false;
            u.orderX[s] = next.x; u.orderY[s] = next.y;
        }

        /// <summary>Called out (to stroll or to fight), the ones inside come out at the door, at full life.</summary>
        void ComeOut()
        {
            if (garrisonInside == null || garrisonInside.Count == 0) return;
            foreach (var kv in garrisonInside)
            {
                int bs = StandingBarracks(kv.Key);
                if (bs < 0) continue;
                ref readonly Building b = ref Buildings.items[bs];
                var k = Tables.Buildings[b.Kind];
                long room = (long)FedSoldiers(kv.Key, k) - SoldiersOut(kv.Key);   // FTT-324: a fed barracks lets out only as many as its fish feeds
                for (int r = 0; r < kv.Value.Length && r < k.Recipes.Length; r++)
                    while (kv.Value[r] > 0 && !Units.slots.IsFull && room-- > 0)
                    {
                        int id = SpawnUnit(ArmedOut(kv.Key, k, r), b.Rally, b.Rally);   // FTT-330: the better ones come out as they went in
                        if (id == 0) break;
                        Units.TryResolve(id, out int us);
                        Units.madeBy[us] = b.Id;
                        MarkSoldier(id, b.Id);
                        kv.Value[r]--;
                    }
            }
        }
    }
}
