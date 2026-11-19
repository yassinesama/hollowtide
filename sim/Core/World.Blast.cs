using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 19 Nov, rules 54 (Yassine via design, "Spice" 4: the exploder): a kind with a blast (EnemyKind.BlastRadius) never strikes. When it would,
    // at a wall, a building or one of ours, it lights its fuse (FuseLit) and stands; when the fuse has burnt it blows up (Exploded), hurting
    // buildings, walls, belts and units within the radius, and is gone that tick. Killed while the fuse burns, it blows up all the same;
    // killed on its way, before any fuse, it does nothing.
    public sealed partial class World
    {
        /// <summary>The fuses burning: enemy id to the seconds left.</summary>
        [SaveAdded(23)] Dictionary<int, float> fuses;

        /// <summary>Those that blew up this tick (no body left behind). Cleared by SweepDead.</summary>
        [NotSaved] HashSet<int> blown;

        /// <summary>True when this one's fuse is burning.</summary>
        public bool FuseBurning(int enemyId) => fuses != null && fuses.ContainsKey(enemyId);

        /// <summary>At its target: the fuse is lit instead of a blow. True for a kind with a blast (the caller strikes nothing).</summary>
        bool LightFuse(int s, EnemyKind k, EventBuffer events)
        {
            if (Rules < RulesExploder || k.BlastRadius <= 0) return false;
            int id = Enemies.IdOf(s);
            if (fuses != null && fuses.ContainsKey(id)) return true;
            (fuses ??= new Dictionary<int, float>())[id] = Math.Max(SimTime.Dt, k.FuseSeconds);
            events.Add(CoreEvents.FuseLit, id, Enemies.kind[s], 0, k.FuseSeconds, new Vec2(Enemies.x[s], Enemies.y[s]));
            return true;
        }

        /// <summary>A burning fuse: it stands, and blows when the time is out. True while it burns (the enemy does nothing else).</summary>
        bool StepFuse(int s, EnemyKind k, EventBuffer events)
        {
            if (fuses == null || fuses.Count == 0) return false;
            int id = Enemies.IdOf(s);
            if (!fuses.TryGetValue(id, out float left)) return false;
            left -= SimTime.Dt;
            Enemies.state[s] = (byte)EnemyState.Attacking;
            if (left > 0) { fuses[id] = left; return true; }
            fuses.Remove(id);
            Blast(s, k, events);
            Enemies.hp[s] = 0;   // gone this tick; SweepDead leaves no body
            return true;
        }

        /// <summary>SweepDead: one killed while its fuse burned blows up where it fell. True when it blew (no body).</summary>
        bool BlastOnDeath(int s, EventBuffer events)
        {
            int id = Enemies.IdOf(s);
            if (blown != null && blown.Remove(id)) return true;
            if (fuses == null || !fuses.Remove(id)) return false;
            Blast(s, Tables.Enemies[Enemies.kind[s]], events);
            blown?.Remove(id);
            return true;
        }

        void Blast(int s, EnemyKind k, EventBuffer events)
        {
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            float reach = k.BlastRadius;
            float dmg = EnemyDamage(s, k.BlastDamage), wallDmg = EnemyDamage(s, k.BlastWallDamage);
            if (wallDmg > 0)
                for (int w = 0; w < Walls.High; w++)
                    if (Walls.IsAlive(w) && DistPointSegment(pos, Walls.items[w].From, Walls.items[w].To) <= reach) Walls.items[w].Hp -= wallDmg;
            if (dmg > 0)
            {
                for (int b = 0; b < Buildings.High; b++)
                    if (Working(b) && RectGap(pos, Buildings.items[b]) <= reach) HurtBuilding(ref Buildings.items[b], dmg, Enemies.kind[s]);
                for (int p = 0; p < BeltPieces.High; p++)
                    if (BeltPieces.IsAlive(p) && DistPointSegment(pos, BeltPieces.items[p].From, BeltPieces.items[p].To) <= reach) BeltPieces.items[p].Hp -= dmg;
                for (int p = 0; p < Splitters.High; p++)
                    if (Splitters.IsAlive(p) && Vec2.Dist(pos, Splitters.items[p].Pos) <= reach) Splitters.items[p].Hp -= dmg;
                var u = Units;
                for (int i = 0; i < u.High; i++)
                    if (u.IsAlive(i) && u.hp[i] > 0 && !u.invulnerable[i] && Vec2.Dist(pos, new Vec2(u.x[i], u.y[i])) <= reach) u.hp[i] -= EnemyDamage(s, k.BlastDamage, i);
            }
            (blown ??= new HashSet<int>()).Add(Enemies.IdOf(s));
            events.Add(CoreEvents.Exploded, Enemies.IdOf(s), Enemies.kind[s], 0, reach, pos);
        }
    }
}
