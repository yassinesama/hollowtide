#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 133 (FTT-211, his pick on FTT-158): the rules of the new monsters' row words (EnemyKind.NewMonsters.cs). The wraith's
    /// hurtOnlyBy lives in the hit itself (World.Mult, DamageEnemy); here the hoard rat's quarry and meal.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>
        /// The hoard rat's quarry ("targets": "stocks"): a storehouse holding stock of its own; with none, a maker holding items; then a
        /// gatherer holding items; with nothing left to eat anywhere, any maker, then any gatherer (it breaks them). The best scored of the
        /// first group that has one (score: the hunter's walk, World.FindChase). 0: none, it goes for the goal.
        /// </summary>
        int StocksFirst(Func<Vec2, float> score)
        {
            for (int group = 0; group < 5; group++)
            {
                int best = 0; float bestD = float.MaxValue;
                for (int s = 0; s < Buildings.High; s++)
                {
                    if (!Working(s)) continue;
                    ref readonly Building b = ref Buildings.items[s];
                    var k = Tables.Buildings[b.Kind];
                    bool holds = b.StockTotal > 0 || b.OutTotal > 0;
                    bool fits = group switch
                    {
                        0 => OwnStore(k) && b.StockTotal > 0,
                        1 => k.Role == BuildingRole.Refiner && holds,
                        2 => k.Role == BuildingRole.Extractor && holds,
                        3 => k.Role == BuildingRole.Refiner,
                        _ => k.Role == BuildingRole.Extractor,
                    };
                    if (!fits) continue;
                    float d = score(b.Pos);
                    if (d < bestD) { bestD = d; best = b.Id; }
                }
                if (best != 0) return best;
            }
            return 0;
        }

        /// <summary>A new quarry for a stocks hunter: the RaidHeading event ("the rat comes").</summary>
        void RaidHeading(int s, int was, EventBuffer events)
        {
            int now = Enemies.chaseId[s];
            if (now == 0 || now == was || !Buildings.TryResolve(now, out int b)) return;
            events.Add(CoreEvents.RaidHeading, Enemies.IdOf(s), Enemies.kind[s], now, 0f, Buildings.items[b].Pos);
        }

        /// <summary>
        /// An eater's blow (EnemyKind.EatsPerBlow) at a building holding items: up to that many of its first held item go, out stock first
        /// (a storehouse's own stock through StoreMove, so the pile loses them too). True: it ate, and waits its blow's time. False: nothing
        /// to eat here, it strikes as any monster.
        /// </summary>
        bool Eats(int s, EnemyKind k, ref Building b, EventBuffer events)
        {
            if (k.EatsPerBlow <= 0) return false;
            var bk = Tables.Buildings[b.Kind];
            int item = -1, n = 0;
            if (OwnStore(bk))
            {
                item = StoreKindOf(b);
                if (item >= 0) { n = Math.Min(k.EatsPerBlow, b.Stock[item]); StoreMove(ref b, item, -n); }
            }
            else if (b.Id != GoalId)   // the goal's pile is not a meal: it hurts the goal as any monster
            {
                if (b.Out != null) for (int i = 0; i < b.Out.Length && item < 0; i++) if (b.Out[i] > 0) { item = i; n = Math.Min(k.EatsPerBlow, b.Out[i]); b.Out[i] -= n; b.OutTotal -= n; }
                if (item < 0 && b.Stock != null) for (int i = 0; i < b.Stock.Length && item < 0; i++) if (b.Stock[i] > 0) { item = i; n = Math.Min(k.EatsPerBlow, b.Stock[i]); b.Stock[i] -= n; b.StockTotal -= n; }
            }
            if (item < 0 || n <= 0) return false;
            events.Add(CoreEvents.StockEaten, Enemies.IdOf(s), item, b.Id, n, b.Pos);
            Enemies.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            return true;
        }
    }
}
