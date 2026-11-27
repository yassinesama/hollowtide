using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov, rules 49 (Yassine via design, "Spice" 1): an enemy kind with a dome (GameEnemyKind.DomeRadius) holds it up while its shield stands.
    // Others on foot gather in it, up to its capacity, and keep inside as it walks on; inside, a tower's shot does nothing to them unless that
    // tower pierces domes. Traps, units and melee are not stopped by it, and the holder itself has only its shield.
    public sealed partial class GameHooks
    {
        /// <summary>The enemies holding a dome up now, by id, in the order they raised it.</summary>
        [SaveAdded(23)] List<int> domes;
        /// <summary>Who shelters in whose dome: enemy id to the holder's id.</summary>
        [SaveAdded(23)] Dictionary<int, int> shelterOf;

        /// <summary>The holder of the dome this enemy shelters in, 0 for none. Read by the snapshot.</summary>
        public int ShelterOf(int enemyId) => shelterOf != null && shelterOf.TryGetValue(enemyId, out int h) ? h : 0;

        /// <summary>The enemies holding a dome up now (ids).</summary>
        public IReadOnlyList<int> Domes => (IReadOnlyList<int>)domes ?? Array.Empty<int>();

        /// <summary>This game's row of the enemy in this slot (every row of a game's tables is one).</summary>
        static GameEnemyKind Row(World w, int slot) => (GameEnemyKind)w.Tables.Enemies[w.Enemies.kind[slot]];

        bool HoldsDome(World w, int s) => w.Enemies.IsAlive(s) && w.Enemies.hp[s] > 0 && !w.Enemies.shieldGone[s] && w.Tables.Enemies[w.Enemies.kind[s]] is GameEnemyKind g && g.DomeRadius > 0;

        /// <summary>A shot from this source on this enemy is stopped by the dome it shelters in.</summary>
        bool DomeStops(World w, int s, int sourceId)
        {
            var e = w.Enemies;
            if (w.Rules < GameRules.RulesDomes || !w.Buildings.TryResolve(sourceId, out int b) || (w.Tables.Buildings[w.Buildings.items[b].Kind] is GameBuildingKind bk && bk.PiercesDome)) return false;
            if (w.Rules >= GameRules.RulesDomeHolder && HoldsDome(w, s)) return !Cracked(e.IdOf(s));   // rules 90 (him: "the giant shielding should be shielded too"): the holder too
            if (shelterOf == null) return false;
            if (!shelterOf.TryGetValue(e.IdOf(s), out int holder) || !e.TryResolve(holder, out int hs)) return false;
            if (Cracked(holder)) return false;   // rules 90: cracked, it stops nothing
            float r = Row(w, hs).DomeRadius;
            float dx = e.x[s] - e.x[hs], dy = e.y[s] - e.y[hs];
            return dx * dx + dy * dy <= r * r;
        }

        public override bool StopsHit(World w, int slot, int sourceId) => DomeStops(w, slot, sourceId);   // rules 49: a tower's shot into a dome

        /// <summary>Rules 90: seconds each cracked dome stays down, by its holder's id.</summary>
        [SaveAdded(26)] Dictionary<int, float> domeCrack;
        [NotSaved] List<int> crackDone;

        bool Cracked(int holderId) => domeCrack != null && domeCrack.TryGetValue(holderId, out float left) && left > 0;

        public override void ShotLands(World w, ShotKind shot, Vec2 at, int sourceId, EventBuffer events)
        {
            if (shot is GameShotKind g && g.CracksDome) CrackDomes(w, g, at, sourceId, events);
        }

        /// <summary>Rules 90 (him: "it cracks it for like 3 seconds"): a splash that cracks domes, landing here: every dome whose holder or circle it touches is down for its crack time; a second rock starts it over.</summary>
        void CrackDomes(World w, GameShotKind shot, Vec2 at, int sourceId, EventBuffer events)
        {
            if (w.Rules < GameRules.RulesDomeHolder || !shot.CracksDome || domes == null || domes.Count == 0) return;
            var e = w.Enemies;
            foreach (int id in domes)
            {
                if (!e.TryResolve(id, out int hs) || !HoldsDome(w, hs)) continue;
                var k = Row(w, hs);
                float reach = shot.Splash + k.DomeRadius;
                if (Vec2.DistSq(at, new Vec2(e.x[hs], e.y[hs])) > reach * reach) continue;
                (domeCrack ??= new Dictionary<int, float>())[id] = k.DomeCrackSeconds;
                events.Add((int)EventType.DomeCracked, id, e.kind[hs], sourceId, k.DomeCrackSeconds, new Vec2(e.x[hs], e.y[hs]));
            }
        }

        void StepCracks(World w, EventBuffer events)
        {
            if (domeCrack == null || domeCrack.Count == 0) return;
            (crackDone ??= new List<int>()).Clear();
            var e = w.Enemies;
            var ids = new List<int>(domeCrack.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                float left = domeCrack[id] - SimTime.Dt;
                if (left > 0) { domeCrack[id] = left; continue; }
                domeCrack.Remove(id);
                if (e.TryResolve(id, out int hs) && HoldsDome(w, hs)) events.Add((int)EventType.DomeRestored, id, e.kind[hs], 0, 0, new Vec2(e.x[hs], e.y[hs]));
            }
        }

        /// <summary>A tower's shot at this enemy would be stopped by a dome (rules 90: towers do not aim there).</summary>
        public override bool TowerSkips(World w, int slot, int towerSlot) => w.Rules >= GameRules.RulesDomeHolder && !CracksDomes(w, w.Buildings.items[towerSlot]) && DomeStops(w, slot, w.Buildings.IdOf(towerSlot));

        /// <summary>Rules 90: a tower whose ammo now cracks domes aims at them all the same (the crack is its job).</summary>
        bool CracksDomes(World w, in Building b)
        {
            var k = w.Tables.Buildings[b.Kind];
            int ammo = World.BestAmmo(b, k);
            return ammo >= 0 && k.FeedByItem[ammo] is GameShotKind g && g.CracksDome;
        }

        /// <summary>Rules 90: a tower that pierces domes, with no focus set by the player, goes for the dome holders first.</summary>
        public override int FirstTarget(World w, in Building b, BuildingKind k, float range, int towerSlot)
            => k is GameBuildingKind g && g.PiercesDome && w.Rules >= GameRules.RulesDomeHolder ? NearestDomeHolder(w, b, k, range) : -1;

        /// <summary>
        /// Rules 90 (him: "the ballista should focus them"): for a tower that pierces domes, the nearest dome holder in its reach that its ammo
        /// can hurt, or -1. Its default pick; a focus the player set comes first.
        /// </summary>
        int NearestDomeHolder(World w, in Building b, BuildingKind k, float range)
        {
            var e = w.Enemies;
            int best = -1; float far = w.Rules >= World.RulesHeightReach ? w.HighestReach(b, range) : range, bestD = far * far, min2 = k.MinRange * k.MinRange;   // rules 124: the high ground's longer reach too
            for (int hs = 0; hs < e.High; hs++)   // every one holding a dome now (one that came this tick has not reached the domes list yet)
            {
                if (!HoldsDome(w, hs) || e.hp[hs] - e.pending[hs] <= 0) continue;
                var ek = w.Tables.Enemies[e.kind[hs]];
                if (ek.Flies ? !k.HitsAir : !k.HitsGround) continue;
                if (!w.CanHurt(b, e.kind[hs])) continue;
                float dx = e.x[hs] - b.Pos.x, dy = e.y[hs] - b.Pos.y, d2 = dx * dx + dy * dy;
                if (d2 < min2 || d2 > bestD || (w.Rules >= World.RulesHeightReach && !w.Reaches(b, hs, range))) continue;   // rules 124: its own pick's cliff and rock rule
                best = hs; bestD = d2;
            }
            return best;
        }

        public override void BeforeEnemies(World w, EventBuffer events) => StepDomes(w, events);

        void StepDomes(World w, EventBuffer events)
        {
            if (w.Rules < GameRules.RulesDomes) return;
            StepCracks(w, events);
            var e = w.Enemies;
            var followOf = w.followOf;
            if (followOf != null && followOf.Count > 0 && w.Tick % SimTime.TicksPerSecond == 0)
            {
                List<int> dead = null;
                foreach (var kv in followOf) if (!e.TryResolve(kv.Key, out int fs) || e.hp[fs] <= 0) (dead ??= new List<int>()).Add(kv.Key);
                if (dead != null) foreach (int id in dead) followOf.Remove(id);
            }
            if (!DomesUpAndDown(w, events)) return;
            DomesTakeNewcomers(w, events);
        }

        /// <summary>Which domes go up and which come down this tick, and who is out of a dome that fell. False: no dome stands.</summary>
        bool DomesUpAndDown(World w, EventBuffer events)
        {
            var e = w.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!HoldsDome(w, s)) continue;
                int id = e.IdOf(s);
                if (domes != null && domes.Contains(id)) continue;
                (domes ??= new List<int>()).Add(id);
                var k = Row(w, s);
                events.Add((int)EventType.DomeUp, id, e.kind[s], k.DomeCapacity, k.DomeRadius, new Vec2(e.x[s], e.y[s]));
            }
            if (domes == null || domes.Count == 0) { if (shelterOf != null && shelterOf.Count > 0) ReleaseAll(w, events); return false; }
            for (int i = domes.Count - 1; i >= 0; i--)
            {
                int id = domes[i];
                bool up = e.TryResolve(id, out int hs) && HoldsDome(w, hs);
                if (up) continue;
                domes.RemoveAt(i);
                bool there = e.TryResolve(id, out hs);
                events.Add((int)EventType.DomeDown, id, there ? e.kind[hs] : -1, 0, 0, there ? new Vec2(e.x[hs], e.y[hs]) : default);
            }
            // Those whose dome is down, or who died, are out.
            if (shelterOf != null && shelterOf.Count > 0)
            {
                List<int> gone = null;
                foreach (var kv in shelterOf)
                    if (!domes.Contains(kv.Value) || !e.TryResolve(kv.Key, out int ss) || e.hp[ss] <= 0) (gone ??= new List<int>()).Add(kv.Key);
                if (gone != null)
                {
                    gone.Sort();
                    foreach (int id in gone)
                    {
                        int holder = shelterOf[id];
                        shelterOf.Remove(id);
                        bool alive = e.TryResolve(id, out int ss);
                        events.Add((int)EventType.Unsheltered, id, alive ? e.kind[ss] : -1, holder, 0, alive ? new Vec2(e.x[ss], e.y[ss]) : default);
                    }
                }
            }
            return domes.Count > 0;
        }

        /// <summary>Those who come under a dome this tick: the nearest dome with room, each newcomer once.</summary>
        void DomesTakeNewcomers(World w, EventBuffer events)
        {
            var e = w.Enemies;
            var followOf = w.followOf;
            // Room left in each dome.
            var room = new int[domes.Count];
            for (int i = 0; i < domes.Count; i++) { e.TryResolve(domes[i], out int hs); room[i] = Row(w, hs).DomeCapacity; }
            if (shelterOf != null) foreach (var kv in shelterOf) { int i = domes.IndexOf(kv.Value); if (i >= 0) room[i]--; }
            // Newcomers: on foot, not a boss, not one with a dome of its own, within gathering reach of a dome with room; the nearest such dome.
            // Rules 52: those whose row follows a kind of holder first, from any distance, to a dome of that kind only.
            for (int pass = 0; pass < 2; pass++)
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                    var k = w.Tables.Enemies[e.kind[s]];
                    if (k.Flies || k.Ethereal || k.Stationary || (k is GameEnemyKind own && (own.Boss || own.DomeRadius > 0)) || e.homeR[s] > 0) continue;
                    int id = e.IdOf(s);
                    if ((shelterOf != null && shelterOf.ContainsKey(id)) || (w.Rules >= World.RulesRushOut && w.BrokeOff(id))) continue;   // rules 143: one that broke off its pace runs wild
                    int follows = followOf != null && followOf.TryGetValue(id, out int fk) ? fk : -1;
                    if ((pass == 0) != (follows >= 0)) continue;
                    int best = -1; float bestD = float.MaxValue;
                    for (int i = 0; i < domes.Count; i++)
                    {
                        if (room[i] <= 0) continue;
                        e.TryResolve(domes[i], out int hs);
                        if (follows >= 0 && e.kind[hs] != follows) continue;
                        float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), new Vec2(e.x[hs], e.y[hs]));
                        if (w.Rules >= GameRules.RulesDomeAhead && !DomeOnItsWay(w, s, hs)) continue;   // rules 66: never back for a dome
                        if ((follows >= 0 || d <= Row(w, hs).DomeGather) && d < bestD) { bestD = d; best = i; }
                    }
                    if (best < 0) continue;
                    room[best]--;
                    (shelterOf ??= new Dictionary<int, int>())[id] = domes[best];
                    events.Add((int)EventType.Sheltered, id, e.kind[s], domes[best], 0, new Vec2(e.x[s], e.y[s]));
                }
        }

        void ReleaseAll(World w, EventBuffer events)
        {
            var e = w.Enemies;
            var ids = new List<int>(shelterOf.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                int holder = shelterOf[id];
                bool alive = e.TryResolve(id, out int ss);
                events.Add((int)EventType.Unsheltered, id, alive ? e.kind[ss] : -1, holder, 0, alive ? new Vec2(e.x[ss], e.y[ss]) : default);
            }
            shelterOf.Clear();
        }

        /// <summary>Rules 66: how many tiles behind on its road a dome may be and still count as beside it.</summary>
        // how far behind still counts as beside is the holder's row (DomeBesideTiles)

        /// <summary>Rules 66: this holder is ahead of the enemy in slot s on its road, or beside it (within DomeBesideTiles), and its road reaches it.</summary>
        bool DomeOnItsWay(World w, int s, int hs)
        {
            var e = w.Enemies;
            // rules 89 (design, the Range: domes sheltered nobody there, lane walkers use no road): along its lane, a dome ahead or beside it
            int lane = w.Rules >= GameRules.RulesLaneDomes ? w.LaneOf(e.IdOf(s)) : -1;
            if (lane >= 0) return w.LaneDone(lane, e.x[hs], e.y[hs]) >= w.LaneDone(lane, e.x[s], e.y[s]) - Row(w, hs).DomeBesideTiles * w.Grid.CellSize;
            var f = w.FieldFor(e.kind[s]);
            int a = w.Grid.CellOf(new Vec2(e.x[s], e.y[s])), b = w.Grid.CellOf(new Vec2(e.x[hs], e.y[hs]));
            if (a < 0 || b < 0 || f.dist[a] == FlowField.Unreachable || f.dist[b] == FlowField.Unreachable) return false;
            return f.dist[b] <= f.dist[a] + Row(w, hs).DomeBesideTiles * FlowField.StraightCost;
        }

        /// <summary>How far inside its rim a sheltering enemy keeps (a share of the radius): it walks back in from beyond this.</summary>
        // how far inside its rim one keeps is the holder's row (DomeKeepIn)

        /// <summary>Rules 89: one sheltering under a dome keeps inside it along its lane: near its holder, within the inner ring.</summary>
        public override bool KeepsNear(World w, int slot, out int nearSlot, out float keep)
        {
            nearSlot = -1; keep = 0f;
            if (w.Rules < GameRules.RulesLaneDomes || shelterOf == null || !shelterOf.TryGetValue(w.Enemies.IdOf(slot), out int holder) || !w.Enemies.TryResolve(holder, out nearSlot)) return false;
            keep = Row(w, nearSlot).DomeRadius * Row(w, nearSlot).DomeKeepIn;
            return true;
        }

        /// <summary>One picked up by a thrower is out of its dome: it is in the sling now.</summary>
        public override void PickedUp(World w, int enemyId, int kind, Vec2 from, EventBuffer events)
        {
            if (shelterOf != null && shelterOf.Remove(enemyId)) events.Add((int)EventType.Unsheltered, enemyId, kind, 0, 0, from);
        }

        public override bool HoldsStep(World w, int slot, EnemyKind k, Vec2 pos, ref Vec2 dir, float step, EventBuffer events) => DomeWalk(w, slot, k, pos, ref dir, step, events);   // rules 49: it keeps inside the dome

        /// <summary>
        /// A sheltering enemy's walk: outside the inner ring it heads for the holder; inside, its own way, but a step that would leave the dome is not
        /// taken (it waits for the holder to come on). True when the walk was decided here.
        /// </summary>
        bool DomeWalk(World w, int s, EnemyKind k, Vec2 pos, ref Vec2 dir, float step, EventBuffer events)
        {
            var e = w.Enemies;
            if (w.Rules < GameRules.RulesDomes || shelterOf == null || shelterOf.Count == 0) return false;
            if (!shelterOf.TryGetValue(e.IdOf(s), out int holder) || !e.TryResolve(holder, out int hs)) return false;
            var at = new Vec2(e.x[hs], e.y[hs]);
            float r = Row(w, hs).DomeRadius;
            float d = Vec2.Dist(pos, at);
            // 19 Nov night, rules 66 (Yassine via design; his night 6: ten siege engines stood all night in a rock corner, pulled toward a dome beyond
            // the rock): a dome never pulls one back. At a wall's rows or climbing it ignores domes; with the holder behind it on its road, or
            // outside the dome with no straight walk back in, it leaves the dome and goes its own way.
            if (w.Rules >= GameRules.RulesDomeAhead)
            {
                int id = e.IdOf(s);
                bool leave = (w.Rules >= World.RulesRushOut && w.BrokeOff(id)) || w.PileRow(id) >= 0 || w.Climbing(id) || !DomeOnItsWay(w, s, hs) || (d > r * Row(w, hs).DomeKeepIn && !w.LineWalkable(k, pos, at));
                if (leave)
                {
                    shelterOf.Remove(id);
                    w.followOf?.Remove(id);
                    events.Add((int)EventType.Unsheltered, id, e.kind[s], holder, 0, pos);
                    return false;
                }
            }
            if (d > r * Row(w, hs).DomeKeepIn) { dir = (at - pos).Normalized; return false; }   // back in, by the straight way
            var to = pos + dir * step;
            if (Vec2.Dist(to, at) > r * Row(w, hs).DomeKeepIn) return true;   // that step leaves: it holds
            return false;
        }
    }
}
