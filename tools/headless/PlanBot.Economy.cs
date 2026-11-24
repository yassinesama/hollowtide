#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov, his "a way for it to figure out the amount of lumber jack it should add and still have enough to add turret and supply them":
    /// the day played forward in wood only, no game. For k = 0, 1, 2 ... more camps, each built as soon as the pile pays it and its belt,
    /// the wood in hand at nightfall, the arrow towers that buys, and how many towers the camps then keep fed through the night (a camp
    /// gives what its row says, a firing tower eats what its row says). The best k gives the most fed towers at nightfall. Every number
    /// from the content rows, the map (the camp spots and their belts, from the income script) and the clock (his day lengths change by
    /// night: read, never typed). Given to the learner as facts (his "give it the fact and also some computed things").
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class EconomyRow
        {
            public int Camps;                 // more camps than now
            public float WoodAtNightfall;     // in hand when the night starts
            public int TowersBought, TowersFed, FedLimit;
            public readonly List<(int second, string what)> Order = new List<(int, string)>();
            public readonly List<float> WoodBySecond = new List<float>();
        }

        /// <summary>
        /// The day forward for 0 to most more camps. seconds: time left before the night; wood: the pile; rate: wood a second the camps
        /// standing give; towers: towers standing; joins: the belt metres each next camp needs to reach a belt (the income script's spots, in order).
        /// </summary>
        public static List<EconomyRow> PlanDay(Tables T, float seconds, float wood, float rate, int towers, IReadOnlyList<float> joins, int most = 5)
        {
            int ck = T.FindBuilding("lumber_camp"), tk = T.FindBuilding("arrow_tower"), woodItem = T.Items.Find("wood");
            float campCost = ck >= 0 ? T.Buildings[ck].Cost.Count(woodItem) : 45, campRate = ck >= 0 ? GivesPerMinute(T.Buildings[ck]) / 60f : 1;
            float campBuild = ck >= 0 ? T.Buildings[ck].BuildSeconds : 4, beltPerTile = Math.Max(0, T.Belt.CostPerTile.Count(woodItem)), beltSpeed = Math.Max(0.1f, T.Belt.Speed);
            float towerCost = tk >= 0 ? T.Buildings[tk].Cost.Count(woodItem) : 40, towerUse = tk >= 0 ? UsesPerMinute(T, T.Buildings[tk]) / 60f : 0.5f;
            var rows = new List<EconomyRow>();
            for (int k = 0; k <= most && k <= joins.Count; k++)
            {
                var row = new EconomyRow { Camps = k };
                float w = wood, r = rate; int built = 0;
                var startsAt = new List<float>();
                for (int s = 0; s < (int)seconds; s++)
                {
                    if (built < k)
                    {
                        float price = campCost + beltPerTile * joins[built];
                        if (w >= price) { w -= price; startsAt.Add(s + campBuild + joins[built] / beltSpeed); row.Order.Add((s, $"camp {built + 1} ({price:0} wood, its belt {joins[built]:0} m)")); built++; }
                    }
                    w += r + startsAt.Count(x => x <= s) * campRate;
                    row.WoodBySecond.Add(w);
                }
                if (built < k) { row.WoodAtNightfall = float.NaN; rows.Add(row); continue; }   // the day ends before the pile pays them all
                row.WoodAtNightfall = w;
                row.TowersBought = (int)Math.Floor(w / Math.Max(1, towerCost));
                float fullRate = rate + k * campRate;
                row.FedLimit = (int)Math.Floor(fullRate / Math.Max(0.01f, towerUse));
                row.TowersFed = Math.Min(towers + row.TowersBought, row.FedLimit);
                if (row.TowersBought > 0) row.Order.Add(((int)seconds, $"{row.TowersBought} arrow towers at dusk ({towerCost:0} wood each)"));
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>This game's day ahead: seconds to the night, the pile, the camps' rate, the towers, the next camp spots' belts.</summary>
        public List<EconomyRow> PlanToday(int most = 5)
        {
            float seconds = St.Clock.Phase == Phase.Day ? St.Clock.SecondsLeftInPhase + duskSeconds : St.Clock.Phase == Phase.Dusk ? St.Clock.SecondsLeftInPhase : 0;
            float rate = LinesOf(sim).Sum(l => l.Given) / 60f;
            int towers = CountBuildings(b => !b.Wrecked && St.IsTower(b));
            var camps = CampsKnown(); var deliver = BaseBelts(); var joins = new List<float>();
            for (int i = 0; i < most; i++)
            {
                var next = IncomeSpotsLazy(camps, deliver).FirstOrDefault();
                if (next.p.x == 0 && next.p.y == 0 && next.share == 0) break;
                joins.Add(deliver.Min(d => Vec2.Dist(d, next.p)));
                camps.Add(next.p); deliver.Add(next.p);
            }
            return PlanDay(T, seconds, St.PileByItem[St.ItemIndex("wood")], rate, towers, joins, most);
        }

        /// <summary>The best plan: the most fed towers at nightfall, the fewest camps among equals.</summary>
        public static EconomyRow? Best(List<EconomyRow> rows) => rows.Where(r => !float.IsNaN(r.WoodAtNightfall)).OrderByDescending(r => r.TowersFed).ThenBy(r => r.Camps).FirstOrDefault();
    }
}
