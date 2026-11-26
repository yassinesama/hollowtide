#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 134 (card lightning-rework, his orders on FTT-140): a tower whose kind lists enemy projectiles (BuildingKind.InterceptsProjectiles)
    /// zaps the nearest such shot in the air within its reach, apart from its reload: the shot is gone, it costs one charge of the ammo it
    /// would fire, and the tower then waits its kind's InterceptWaitSeconds before it can zap again (it still shoots enemies meanwhile).
    /// Also here: a stun never holds a great enemy.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Tower id to the tick from which it may zap again.</summary>
        [SaveAdded(37)] internal Dictionary<int, int>? zapReady;

        /// <summary>
        /// Zaps the nearest listed enemy shot in its reach, if its wait is over and it holds ammo: a reflex, apart from its reload (a stone
        /// crosses its reach in half a second, between two of its shots). One charge of the ammo it would fire is spent.
        /// </summary>
        void Intercept(ref Building b, BuildingKind k, EventBuffer events)
        {
            if (Rules < RulesLightning || k.InterceptsProjectiles == null) return;
            if (zapReady != null && zapReady.TryGetValue(b.Id, out int ready) && Tick < ready) return;
            int ammo = BestAmmo(b, k);
            if (ammo < 0) return;
            float range = TowerReach(b);
            var p = Projectiles;
            int best = -1;
            float bestD2 = range * range;
            for (int s = 0; s < p.High; s++)
            {
                if (!p.IsAlive(s) || Ids.Kind(p.sourceId[s]) != Ids.KindEnemy || Array.IndexOf(k.InterceptsProjectiles, p.kind[s]) < 0) continue;
                float dx = p.x[s] - b.Pos.x, dy = p.y[s] - b.Pos.y, d2 = dx * dx + dy * dy;
                if (d2 < bestD2 || (best < 0 && d2 <= bestD2)) { best = s; bestD2 = d2; }
            }
            if (best < 0) return;
            events.Add(CoreEvents.ShotZapped, b.Id, p.kind[best], p.sourceId[best], 0, new Vec2(p.x[best], p.y[best]));
            p.slots.Free(best);
            (zapReady ??= new Dictionary<int, int>())[b.Id] = Tick + (int)Math.Ceiling(k.InterceptWaitSeconds * SimTime.TicksPerSecond);
            SpendCharge(ref b, k, ammo);
        }

        /// <summary>One shot's worth of this ammo out of the tower: one item gives ShotsPerItem shots, a new one is opened only when the last is spent.</summary>
        void SpendCharge(ref Building b, BuildingKind k, int ammo)
        {
            if (InfiniteAmmo) return;
            if (b.Shots[ammo] > 0) b.Shots[ammo]--;
            else { b.Stock[ammo]--; b.StockTotal--; b.Shots[ammo] = k.FeedByItem[ammo].ShotsPerItem - 1; CountRate(ref b, 1, ammo, 1); }
        }

        /// <summary>Stuns this enemy for these seconds (the longest stun wins); from rules 134 a great enemy is never held.</summary>
        void Stun(int s, float seconds)
        {
            if (Rules >= RulesLightning && Tables.Enemies[Enemies.kind[s]].Great) return;
            Enemies.stunLeft[s] = Math.Max(Enemies.stunLeft[s], seconds);
        }
    }
}
