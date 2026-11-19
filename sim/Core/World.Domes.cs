using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 19 Nov, rules 49 (Yassine via design, "Spice" 1): an enemy kind with a dome (EnemyKind.DomeRadius) holds it up while its shield stands.
    // Others on foot gather in it, up to its capacity, and keep inside as it walks on; inside, a tower's shot does nothing to them unless that
    // tower pierces domes. Traps, units and melee are not stopped by it, and the holder itself has only its shield.
    public sealed partial class World
    {
        /// <summary>The enemies holding a dome up now, by id, in the order they raised it.</summary>
        [SaveAdded(23)] List<int> domes;
        /// <summary>Who shelters in whose dome: enemy id to the holder's id.</summary>
        [SaveAdded(23)] Dictionary<int, int> shelterOf;

        /// <summary>19 Nov, rules 52 (a wave row's "follows"): enemy id to the kind of dome holder it keeps under, from wherever it is.</summary>
        [SaveAdded(23)] Dictionary<int, int> followOf;

        /// <summary>This enemy keeps under a dome held by this kind: it joins the nearest such dome with room, however far.</summary>
        public void Follows(int enemyId, int holderKind) { if (Rules >= RulesWaveRows) (followOf ??= new Dictionary<int, int>())[enemyId] = holderKind; }

        /// <summary>The holder of the dome this enemy shelters in, 0 for none. Read by the snapshot.</summary>
        public int ShelterOf(int enemyId) => shelterOf != null && shelterOf.TryGetValue(enemyId, out int h) ? h : 0;

        /// <summary>The enemies holding a dome up now (ids).</summary>
        public IReadOnlyList<int> Domes => (IReadOnlyList<int>)domes ?? Array.Empty<int>();

        bool HoldsDome(int s) => Enemies.IsAlive(s) && Enemies.hp[s] > 0 && !Enemies.shieldGone[s] && Tables.Enemies[Enemies.kind[s]].DomeRadius > 0;

        /// <summary>A shot from this source on this enemy is stopped by the dome it shelters in.</summary>
        bool DomeStops(int s, int sourceId)
        {
            if (Rules < RulesDomes || !Buildings.TryResolve(sourceId, out int b) || Tables.Buildings[Buildings.items[b].Kind].PiercesDome) return false;
            if (Rules >= RulesDomeHolder && HoldsDome(s)) return !Cracked(Enemies.IdOf(s));   // rules 90 (him: "the giant shielding should be shielded too"): the holder too
            if (shelterOf == null) return false;
            if (!shelterOf.TryGetValue(Enemies.IdOf(s), out int holder) || !Enemies.TryResolve(holder, out int hs)) return false;
            if (Cracked(holder)) return false;   // rules 90: cracked, it stops nothing
            float r = Tables.Enemies[Enemies.kind[hs]].DomeRadius;
            float dx = Enemies.x[s] - Enemies.x[hs], dy = Enemies.y[s] - Enemies.y[hs];
            return dx * dx + dy * dy <= r * r;
        }

        /// <summary>Rules 90: seconds each cracked dome stays down, by its holder's id.</summary>
        [SaveAdded(26)] Dictionary<int, float> domeCrack;
        [NotSaved] List<int> crackDone;

        bool Cracked(int holderId) => domeCrack != null && domeCrack.TryGetValue(holderId, out float left) && left > 0;

        /// <summary>Rules 90 (him: "it cracks it for like 3 seconds"): a splash that cracks domes, landing here: every dome whose holder or circle it touches is down for its crack time; a second rock starts it over.</summary>
        void CrackDomes(ShotKind shot, Vec2 at, int sourceId, EventBuffer events)
        {
            if (Rules < RulesDomeHolder || !shot.CracksDome || domes == null || domes.Count == 0) return;
            foreach (int id in domes)
            {
                if (!Enemies.TryResolve(id, out int hs) || !HoldsDome(hs)) continue;
                var k = Tables.Enemies[Enemies.kind[hs]];
                float reach = shot.Splash + k.DomeRadius;
                if (Vec2.DistSq(at, new Vec2(Enemies.x[hs], Enemies.y[hs])) > reach * reach) continue;
                (domeCrack ??= new Dictionary<int, float>())[id] = k.DomeCrackSeconds;
                events.Add(CoreEvents.DomeCracked, id, Enemies.kind[hs], sourceId, k.DomeCrackSeconds, new Vec2(Enemies.x[hs], Enemies.y[hs]));
            }
        }

        void StepCracks(EventBuffer events)
        {
            if (domeCrack == null || domeCrack.Count == 0) return;
            (crackDone ??= new List<int>()).Clear();
            var ids = new List<int>(domeCrack.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                float left = domeCrack[id] - SimTime.Dt;
                if (left > 0) { domeCrack[id] = left; continue; }
                domeCrack.Remove(id);
                if (Enemies.TryResolve(id, out int hs) && HoldsDome(hs)) events.Add(CoreEvents.DomeRestored, id, Enemies.kind[hs], 0, 0, new Vec2(Enemies.x[hs], Enemies.y[hs]));
            }
        }

        /// <summary>A tower's shot at this enemy would be stopped by a dome (rules 90: towers do not aim there).</summary>
        internal bool DomeStopsTower(int s, int towerSlot) => Rules >= RulesDomeHolder && !CracksDomes(Buildings.items[towerSlot]) && DomeStops(s, Buildings.IdOf(towerSlot));

        /// <summary>Rules 90: a tower whose ammo now cracks domes aims at them all the same (the crack is its job).</summary>
        bool CracksDomes(in Building b)
        {
            var k = Tables.Buildings[b.Kind];
            int ammo = BestAmmo(b, k);
            return ammo >= 0 && k.FeedByItem[ammo] != null && k.FeedByItem[ammo].CracksDome;
        }

        /// <summary>
        /// Rules 90 (him: "the ballista should focus them"): for a tower that pierces domes, the nearest dome holder in its reach that its ammo
        /// can hurt, or -1. Its default pick; a focus the player set comes first.
        /// </summary>
        int NearestDomeHolder(in Building b, BuildingKind k, float range, int towerSlot)
        {
            int best = -1; float bestD = range * range, min2 = k.MinRange * k.MinRange;
            for (int hs = 0; hs < Enemies.High; hs++)   // every one holding a dome now (one that came this tick has not reached the domes list yet)
            {
                if (!HoldsDome(hs) || Enemies.hp[hs] - Enemies.pending[hs] <= 0) continue;
                var ek = Tables.Enemies[Enemies.kind[hs]];
                if (ek.Flies ? !k.HitsAir : !k.HitsGround) continue;
                if (!CanHurt(b, Enemies.kind[hs])) continue;
                float dx = Enemies.x[hs] - b.Pos.x, dy = Enemies.y[hs] - b.Pos.y, d2 = dx * dx + dy * dy;
                if (d2 < min2 || d2 > bestD) continue;
                best = hs; bestD = d2;
            }
            return best;
        }

        void StepDomes(EventBuffer events)
        {
            if (Rules < RulesDomes) return;
            StepCracks(events);
            var e = Enemies;
            if (followOf != null && followOf.Count > 0 && Tick % SimTime.TicksPerSecond == 0)
            {
                List<int> dead = null;
                foreach (var kv in followOf) if (!e.TryResolve(kv.Key, out int fs) || e.hp[fs] <= 0) (dead ??= new List<int>()).Add(kv.Key);
                if (dead != null) foreach (int id in dead) followOf.Remove(id);
            }
            // Up and down.
            for (int s = 0; s < e.High; s++)
            {
                if (!HoldsDome(s)) continue;
                int id = e.IdOf(s);
                if (domes != null && domes.Contains(id)) continue;
                (domes ??= new List<int>()).Add(id);
                var k = Tables.Enemies[e.kind[s]];
                events.Add(CoreEvents.DomeUp, id, e.kind[s], k.DomeCapacity, k.DomeRadius, new Vec2(e.x[s], e.y[s]));
            }
            if (domes == null || domes.Count == 0) { if (shelterOf != null && shelterOf.Count > 0) ReleaseAll(events); return; }
            for (int i = domes.Count - 1; i >= 0; i--)
            {
                int id = domes[i];
                bool up = e.TryResolve(id, out int hs) && HoldsDome(hs);
                if (up) continue;
                domes.RemoveAt(i);
                bool there = e.TryResolve(id, out hs);
                events.Add(CoreEvents.DomeDown, id, there ? e.kind[hs] : -1, 0, 0, there ? new Vec2(e.x[hs], e.y[hs]) : default);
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
                        events.Add(CoreEvents.Unsheltered, id, alive ? e.kind[ss] : -1, holder, 0, alive ? new Vec2(e.x[ss], e.y[ss]) : default);
                    }
                }
            }
            if (domes.Count == 0) return;
            // Room left in each dome.
            var room = new int[domes.Count];
            for (int i = 0; i < domes.Count; i++) { e.TryResolve(domes[i], out int hs); room[i] = Tables.Enemies[e.kind[hs]].DomeCapacity; }
            if (shelterOf != null) foreach (var kv in shelterOf) { int i = domes.IndexOf(kv.Value); if (i >= 0) room[i]--; }
            // Newcomers: on foot, not a boss, not one with a dome of its own, within gathering reach of a dome with room; the nearest such dome.
            // Rules 52: those whose row follows a kind of holder first, from any distance, to a dome of that kind only.
            for (int pass = 0; pass < 2; pass++)
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                    var k = Tables.Enemies[e.kind[s]];
                    if (k.Flies || k.Ethereal || k.Boss || k.Stationary || k.DomeRadius > 0 || e.homeR[s] > 0) continue;
                    int id = e.IdOf(s);
                    if (shelterOf != null && shelterOf.ContainsKey(id)) continue;
                    int follows = followOf != null && followOf.TryGetValue(id, out int fk) ? fk : -1;
                    if ((pass == 0) != (follows >= 0)) continue;
                    int best = -1; float bestD = float.MaxValue;
                    for (int i = 0; i < domes.Count; i++)
                    {
                        if (room[i] <= 0) continue;
                        e.TryResolve(domes[i], out int hs);
                        if (follows >= 0 && e.kind[hs] != follows) continue;
                        float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), new Vec2(e.x[hs], e.y[hs]));
                        if (Rules >= RulesDomeAhead && !DomeOnItsWay(s, k, hs)) continue;   // rules 66: never back for a dome
                        if ((follows >= 0 || d <= Tables.Enemies[e.kind[hs]].DomeGather) && d < bestD) { bestD = d; best = i; }
                    }
                    if (best < 0) continue;
                    room[best]--;
                    (shelterOf ??= new Dictionary<int, int>())[id] = domes[best];
                    events.Add(CoreEvents.Sheltered, id, e.kind[s], domes[best], 0, new Vec2(e.x[s], e.y[s]));
                }
        }

        void ReleaseAll(EventBuffer events)
        {
            var ids = new List<int>(shelterOf.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                int holder = shelterOf[id];
                bool alive = Enemies.TryResolve(id, out int ss);
                events.Add(CoreEvents.Unsheltered, id, alive ? Enemies.kind[ss] : -1, holder, 0, alive ? new Vec2(Enemies.x[ss], Enemies.y[ss]) : default);
            }
            shelterOf.Clear();
        }

        /// <summary>Rules 66: how many tiles behind on its road a dome may be and still count as beside it.</summary>
        const int DomeBesideTiles = 2;

        /// <summary>Rules 66: this holder is ahead of the enemy in slot s on its road, or beside it (within DomeBesideTiles), and its road reaches it.</summary>
        bool DomeOnItsWay(int s, EnemyKind k, int hs)
        {
            // rules 89 (design, the Range: domes sheltered nobody there, lane walkers use no road): along its lane, a dome ahead or beside it
            int lane = Rules >= RulesLaneDomes ? LaneOf(Enemies.IdOf(s)) : -1;
            if (lane >= 0) return LaneDone(lane, Enemies.x[hs], Enemies.y[hs]) >= LaneDone(lane, Enemies.x[s], Enemies.y[s]) - DomeBesideTiles * Grid.CellSize;
            var f = FieldFor(Enemies.kind[s]);
            int a = Grid.CellOf(new Vec2(Enemies.x[s], Enemies.y[s])), b = Grid.CellOf(new Vec2(Enemies.x[hs], Enemies.y[hs]));
            if (a < 0 || b < 0 || f.dist[a] == FlowField.Unreachable || f.dist[b] == FlowField.Unreachable) return false;
            return f.dist[b] <= f.dist[a] + DomeBesideTiles * FlowField.StraightCost;
        }

        /// <summary>How far inside its rim a sheltering enemy keeps (a share of the radius): it walks back in from beyond this.</summary>
        const float DomeKeepIn = 0.75f;

        /// <summary>
        /// A sheltering enemy's walk: outside the inner ring it heads for the holder; inside, its own way, but a step that would leave the dome is not
        /// taken (it waits for the holder to come on). True when the walk was decided here.
        /// </summary>
        bool DomeWalk(int s, EnemyKind k, Vec2 pos, ref Vec2 dir, float step, EventBuffer events)
        {
            if (Rules < RulesDomes || shelterOf == null || shelterOf.Count == 0) return false;
            if (!shelterOf.TryGetValue(Enemies.IdOf(s), out int holder) || !Enemies.TryResolve(holder, out int hs)) return false;
            var at = new Vec2(Enemies.x[hs], Enemies.y[hs]);
            float r = Tables.Enemies[Enemies.kind[hs]].DomeRadius;
            float d = Vec2.Dist(pos, at);
            // 19 Nov night, rules 66 (Yassine via design; his night 6: ten siege engines stood all night in a rock corner, pulled toward a dome beyond
            // the rock): a dome never pulls one back. At a wall's rows or climbing it ignores domes; with the holder behind it on its road, or
            // outside the dome with no straight walk back in, it leaves the dome and goes its own way.
            if (Rules >= RulesDomeAhead)
            {
                int id = Enemies.IdOf(s);
                bool leave = PileRow(id) >= 0 || Climbing(id) || !DomeOnItsWay(s, k, hs) || (d > r * DomeKeepIn && !LineWalkable(k, pos, at));
                if (leave)
                {
                    shelterOf.Remove(id);
                    followOf?.Remove(id);
                    events.Add(CoreEvents.Unsheltered, id, Enemies.kind[s], holder, 0, pos);
                    return false;
                }
            }
            if (d > r * DomeKeepIn) { dir = (at - pos).Normalized; return false; }   // back in, by the straight way
            var to = pos + dir * step;
            if (Vec2.Dist(to, at) > r * DomeKeepIn) return true;   // that step leaves: it holds
            return false;
        }
    }
}
