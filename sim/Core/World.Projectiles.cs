using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Projectiles in flight, and walls burning.
    public sealed partial class World
    {
        // ----- projectiles -----

        /// <summary>An enemy's projectile at a building (the bone archer, 8 Nov): flies to its centre, the damage lands on arrival. False when the store is full.</summary>
        bool FireAtBuilding(ShotKind shot, float damage, int sourceId, Vec2 from, int buildingId, Vec2 at, EventBuffer events)
        {
            var ps = Projectiles;
            if (!ps.slots.TryAlloc(out int p, out _)) return false;
            RegisterShot(shot);
            events.Add(CoreEvents.ShotFired, sourceId, shot.Projectile, buildingId, 0, from);
            ps.kind[p] = shot.Projectile;
            ps.shot[p] = shot.Index;
            ps.x[p] = from.x; ps.y[p] = from.y;
            ps.startX[p] = from.x; ps.startY[p] = from.y; ps.age[p] = 0;
            var dir = (at - from).Normalized;
            ps.vx[p] = dir.x * shot.ProjectileSpeed; ps.vy[p] = dir.y * shot.ProjectileSpeed;
            ps.targetX[p] = at.x; ps.targetY[p] = at.y;
            ps.targetId[p] = buildingId;
            ps.sourceId[p] = sourceId;
            ps.damage[p] = damage;
            ps.hitsAir[p] = false;
            ps.pending[p] = 0;
            return true;
        }

        void StepProjectiles(EventBuffer events)
        {
            float dt = SimTime.Dt;
            var p = Projectiles;
            for (int s = 0; s < p.High; s++)
            {
                if (!p.IsAlive(s)) continue;
                var shot = shots[p.shot[s]];
                int target = -1;
                bool targetLives = Enemies.TryResolve(p.targetId[s], out int ts);
                // A thrown pot or rock (splash) lands where it was aimed (8 Nov evening, the slow rock): it never follows its target.
                if (targetLives && Enemies.hp[ts] > 0 && shot.Splash > 0) target = ts;
                else if (targetLives && Enemies.hp[ts] > 0)
                {
                    target = ts;
                    p.targetX[s] = Enemies.x[ts];
                    p.targetY[s] = Enemies.y[ts];
                }
                float dx = F32.Sub(p.targetX[s], p.x[s]), dy = F32.Sub(p.targetY[s], p.y[s]);
                float d = F32.Sqrt(F32.SumSquares(dx, dy));
                float step = F32.Mul(shot.ProjectileSpeed, dt);
                if (d <= step + 0.3f)
                {
                    // Arrived. A lost target (it died first) only matters for splash shots, which still burst on the spot.
                    var at = new Vec2(p.targetX[s], p.targetY[s]);
                    if (targetLives) Enemies.pending[ts] = Math.Max(0f, Enemies.pending[ts] - p.pending[s]); // no longer in flight
                    hitSource = p.sourceId[s];
                    if (Ids.Kind(p.targetId[s]) == Ids.KindBuilding)
                    {
                        // An enemy's arrow at a building: it lands on it if it still stands.
                        bool fromEnemy = Enemies.TryResolve(p.sourceId[s], out int es);
                        if (Buildings.TryResolve(p.targetId[s], out int hb) && Working(hb))
                            HurtBuilding(ref Buildings.items[hb], p.damage[s], fromEnemy ? Enemies.kind[es] : -1);
                        if (fromEnemy) EnemySplash(p.sourceId[s], Tables.Enemies[Enemies.kind[es]], at, p.damage[s], p.targetId[s], events);   // rules 99
                    }
                    else if (target >= 0 || shot.Splash > 0) { Hooks.ShotLands(this, shot, at, p.sourceId[s], events); Land(shot, p.damage[s], target, at, p.hitsAir[s], events); }
                    // Where it came down, hit or miss, for scorch and rime marks.
                    events.Add(CoreEvents.ProjectileLanded, p.sourceId[s], shot.Projectile, (int)(shot.EffectSeconds * 1000), shot.Splash, at);
                    p.slots.Free(s);
                    continue;
                }
                p.age[s] += dt;
                p.vx[s] = F32.Mul(F32.Div(dx, d), shot.ProjectileSpeed);
                p.vy[s] = F32.Mul(F32.Div(dy, d), shot.ProjectileSpeed);
                p.x[s] = F32.MulAdd(F32.Div(dx, d), step, p.x[s]);
                p.y[s] = F32.MulAdd(F32.Div(dy, d), step, p.y[s]);
            }
        }

        // ----- walls burning -----

        void StepWalls()
        {
            float dt = SimTime.Dt;
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref Wall w = ref Walls.items[s];
                if (w.BurnLeft > 0) { w.BurnLeft -= dt; w.Hp -= w.BurnDps * Tables.Walls[w.Kind].BurnRate * dt; if (w.BurnLeft <= 0) w.BurnDps = 0; }   // 18 Nov: burnRate, the plank wall burns slower
            }
            StepBuildingFires();
            StepUnitFires();
        }
    }
}
