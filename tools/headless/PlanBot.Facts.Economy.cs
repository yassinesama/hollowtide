#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The economy part of the facts (feed-the-towers-bots): supply per item, lines, the planner, what the hero carries.
    /// </summary>
    public sealed partial class PlanBot
    {
        static void SupplyNames(Tables T, List<(string, string)> names)
        {
            // every item a build, an upgrade, a wall, a belt, a recipe or a tower's feed can need or make, zeros included, in the items' order
            // (the concept learner, his "why is iron not among the inputs, even if it's 0")
            var used = new HashSet<int>();
            void AddCost(Cost? c) { if (c != null) foreach (int it in c.Items) used.Add(it); }
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var b = T.Buildings[k];
                if (b.Retired) continue;
                AddCost(b.Cost);
                if (b.Tiers != null) foreach (var tr in b.Tiers) AddCost(tr.Cost);
                if (b.FeedByItem != null) for (int it = 0; it < b.FeedByItem.Length; it++) if (b.FeedByItem[it] != null) used.Add(it);
                foreach (var r in b.Recipes) { foreach (int it in r.In) used.Add(it); foreach (int it in r.Out) used.Add(it); }
            }
            for (int wk = 0; wk < T.Walls.Count; wk++) { AddCost(T.Walls[wk].CostPerTile); AddCost(T.Walls[wk].FixedCost); }
            AddCost(T.Belt.CostPerTile);
            var items = used.Where(it => it >= 0 && it < T.Items.Count).OrderBy(it => it).Select(it => T.Items[it]).ToList();
            foreach (var i in items)
            {
                names.Add(("supply:" + i, "what makers give a minute over what towers use while shooting (1 when neither)"));
                names.Add(("projected:" + i, "the same once everything ordered stands (rising makers and towers counted)"));
                names.Add(("lands:" + i, "minutes until what is ordered stands"));
                names.Add(("covers:" + i, "minutes the pile covers what towers use beyond what makers give (99: no gap)"));
            }
            names.Add(("dusk", "minutes to the next dusk (0 at dusk and night)"));
            names.Add(("nightfall", "seconds to the night (the dusk's length counted from the first dusk seen; 0 at night)"));
            names.Add(("towers:firstshot", "seconds a tower asked now would take to hold its first shots: the hero's walk, its build, the wood's way along the line (0: no line with room)"));
        }
        static void LineNames(List<(string, string)> names)
        {
            names.Add(("lines", "supply lines standing"));
            foreach (var l in new[] { "balance", "full", "stuck" })
                foreach (var m in new[] { "worst", "mean" }) names.Add(($"line:{l}:{m}", $"the {m} over the lines of: " + (l == "balance" ? "makers give over towers use" : l == "full" ? "share of towers with a full store of shots" : "share of makers idle with their output full")));
        }
        static void PlanNames(List<(string, string)> names)
        {
            names.Add(("plan:camps", "the economy planner: more camps the best plan adds today (the most fed towers at nightfall)"));
            names.Add(("plan:camp:net", "wood one more camp now adds by nightfall, its price and belt paid (negative: too late)"));
            names.Add(("plan:towers:best", "towers fed at nightfall with the best plan"));
            names.Add(("plan:towers:none", "towers fed at nightfall with no more camps"));
            names.Add(("mill:dry", "seconds the worst sawmill has stood with no wood (0: none does)"));
            names.Add(("built:red", "buildings the bot built that show the red light now"));
            StoneNames(names);
        }
        static void CarryNames(List<(string, string)> names)
        {
            names.Add(("hero:carrying", "items the hero holds now"));
            names.Add(("hero:room", "items he can still take on before his hands are full"));
            names.Add(("tower:emptiest:shots", "shots the emptiest tower holds (0 without a tower)"));
            names.Add(("tower:emptiest:walk", "seconds of the hero's walk to the emptiest tower (99 without one)"));
            names.Add(("wood:near:walk", "seconds of the hero's walk to the nearest wood he can gather by hand (99 none)"));
        }

        (Dictionary<int, float> giveAll, Dictionary<int, float> useAll) MeasureSupply(List<(string, string, float)> facts)
        {
            var w = sim.World;
            // per item: what makers give a minute (built, and built plus rising) against what the towers use while they shoot
            var give = new Dictionary<int, float>(); var giveAll = new Dictionary<int, float>();
            var use = new Dictionary<int, float>(); var useAll = new Dictionary<int, float>();
            float landSeconds = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (b.Wrecked) continue;
                if (k.Role == BuildingRole.Extractor)
                {
                    int item = b.NodeSlot >= 0 && St.Nodes.IsAlive(b.NodeSlot) ? St.Nodes.Items[b.NodeSlot].Item : ItemOfExtractor(k);
                    if (item < 0) continue;
                    float g = GivesPerMinute(k);
                    giveAll[item] = giveAll.GetValueOrDefault(item) + g;
                    if (!b.Rising) give[item] = give.GetValueOrDefault(item) + g; else landSeconds = Math.Max(landSeconds, k.BuildSeconds);
                }
                else if (k.Role == BuildingRole.Refiner && k.Recipes.Length > 0)
                {
                    var r = k.Recipes[0];
                    for (int o = 0; o < r.Out.Length; o++)
                    {
                        float g = 60f * r.OutCount[o] / Math.Max(0.1f, r.Seconds);
                        giveAll[r.Out[o]] = giveAll.GetValueOrDefault(r.Out[o]) + g;
                        if (!b.Rising) give[r.Out[o]] = give.GetValueOrDefault(r.Out[o]) + g;
                    }
                }
                else if (k.Role == BuildingRole.Tower)
                {
                    int item = FeedItem(k);
                    float u = UsesPerMinute(T, k);
                    if (item >= 0) { useAll[item] = useAll.GetValueOrDefault(item) + u; if (!b.Rising) use[item] = use.GetValueOrDefault(item) + u; else landSeconds = Math.Max(landSeconds, k.BuildSeconds); }
                }
            }
            foreach (int item in give.Keys.Concat(giveAll.Keys).Concat(use.Keys).Concat(useAll.Keys).Distinct().OrderBy(i => i))
            {
                string name = T.Items[item];
                float g = give.GetValueOrDefault(item), u = use.GetValueOrDefault(item), ga = giveAll.GetValueOrDefault(item), ua = useAll.GetValueOrDefault(item);
                facts.Add(("supply:" + name, $"what makers give a minute over what towers use while shooting ({g:0} of {u:0})", Ratio(g, u)));
                facts.Add(("projected:" + name, $"the same once everything ordered stands ({ga:0} of {ua:0})", Ratio(ga, ua)));
                facts.Add(("lands:" + name, "minutes until what is ordered stands (its build time, at most)", landSeconds / 60f));
                int pile = item < St.PileByItem.Length ? St.PileByItem[item] : 0;
                facts.Add(("covers:" + name, $"minutes the pile ({pile}) covers what towers use beyond what makers give (99: no gap)", u > g ? Math.Min(99f, pile / (u - g)) : 99f));
            }
            float dusk = St.Clock.Phase == Phase.Day ? St.Clock.SecondsLeftInPhase / 60f : 0;
            facts.Add(("dusk", "minutes to the next dusk (0 at dusk and night)", dusk));
            if (St.Clock.Phase == Phase.Dusk) duskSeconds = Math.Max(duskSeconds, St.Clock.SecondsLeftInPhase);
            facts.Add(("nightfall", "", St.Clock.Phase == Phase.Night ? 0 : St.Clock.Phase == Phase.Dusk ? St.Clock.SecondsLeftInPhase : St.Clock.SecondsLeftInPhase + duskSeconds));
            facts.Add(("towers:firstshot", "", FirstShotSeconds()));
            return (giveAll, useAll);
        }
        void MeasureLines(List<(string, string, float)> facts, Dictionary<int, float> giveAll, Dictionary<int, float> useAll)
        {
            var w = sim.World;
            var lines = LinesOf(sim);
            facts.Add(("lines", "supply lines standing", lines.Count));
            if (lines.Count > 0)
            {
                var bal = lines.Select(l => Ratio(l.Given, l.Used)).ToList();
                facts.Add(("line:balance:worst", "the lowest of makers give over towers use, over the lines", bal.Min()));
                facts.Add(("line:balance:mean", "the mean of the same", bal.Average()));
                var full = lines.Select(l => l.Towers.Count == 0 ? 0f : l.Towers.Count(t => Full(t)) / (float)l.Towers.Count).ToList();
                facts.Add(("line:full:worst", "the highest share of a line's towers with a full store of shots", full.Max()));
                facts.Add(("line:full:mean", "the mean of the same", full.Average()));
                var stuck = lines.Select(l => l.Makers.Count == 0 ? 0f : l.Makers.Count(m => w.Buildings.TryResolve(m, out int x) && w.Buildings.items[x].Stall == StallReason.OutputFull) / (float)l.Makers.Count).ToList();
                facts.Add(("line:stuck:worst", "the highest share of a line's makers idle with their output full", stuck.Max()));
                facts.Add(("line:stuck:mean", "the mean of the same", stuck.Average()));
            }
            facts.Add(("need:supply", "", lines.Count == 0 ? 1f : lines.Min(l => Ratio(l.Given, l.Used))));
            int wood = T.Items.Find("wood");
            facts.Add(("need:income", "", Ratio(giveAll.GetValueOrDefault(wood), useAll.GetValueOrDefault(wood))));
        }
        void MeasurePlan(List<(string, string, float)> facts)
        {
            float dry = MillCheck();
            MeasureStone(facts);
            facts.Add(("need:stone", "", stone.First ? 1f : stone.Try != null && stone.Try.Next > 0 ? 0.5f : 0f));
            facts.Add(("built:red", "", redNow));
            facts.Add(("mill:dry", "", dry));
            facts.Add(("need:planks", "", MillThere() && dry < 30 ? (NoSecondMill() == null ? 0.5f : 1f) : 0f));   // 1 once a sawmill stands or is ordered and gets wood, half while a second is wanted
            if (St.Clock.Phase != Phase.Night && (planTick < 0 || sim.TickCount - planTick >= 10 * SimTime.TicksPerSecond)) { planRows = PlanToday(); planTick = sim.TickCount; }
            if (planRows != null && planRows.Count > 0 && Best(planRows) is EconomyRow best)
            {
                facts.Add(("plan:camps", "", best.Camps));
                facts.Add(("plan:camp:net", "", planRows.Count > 1 && !float.IsNaN(planRows[1].WoodAtNightfall) ? planRows[1].WoodAtNightfall - planRows[0].WoodAtNightfall : -99));
                facts.Add(("plan:towers:best", "", best.TowersFed));
                facts.Add(("plan:towers:none", "", planRows[0].TowersFed));
            }
        }
        void MeasureCarry(List<(string, string, float)> facts)
        {
            var hero = St.Hero;
            facts.Add(("hero:carrying", "", hero.StackCount));
            facts.Add(("hero:room", "", Math.Max(0, sim.Content.Hero.StackMax - hero.StackCount)));
            var (_, eshots, ewalk) = EmptiestTower();
            facts.Add(("tower:emptiest:shots", "", eshots)); facts.Add(("tower:emptiest:walk", "", ewalk));
            int wn = NearestWoods(hero.Pos); float ww = 99;
            if (wn != 0) for (int s = 0; s < St.Nodes.High; s++) if (St.Nodes.IsAlive(s) && St.Nodes.Items[s].Id == wn) { ww = Vec2.Dist(St.Nodes.Items[s].Pos, hero.Pos) / Math.Max(0.1f, sim.Content.Hero.Speed); break; }
            facts.Add(("wood:near:walk", "", ww));
        }

        float duskSeconds;
        List<EconomyRow>? planRows; int planTick = -1;

        /// <summary>
        /// Seconds an arrow tower asked now would take to hold its first shots: the hero's walk from where he is to the line's cell nearest
        /// the road (6 m a second), its build, then the wood's way from the line's nearest maker along the belt (the belt's speed). 0 when
        /// no line has room for one.
        /// </summary>
        float FirstShotSeconds()
        {
            int k = T.FindBuilding("arrow_tower");
            if (k < 0) return 0;
            float use = UsesPerMinute(T, T.Buildings[k]);
            var line = LinesOf(sim).Where(l => l.Spare >= use && l.Cells.Count > 0).OrderByDescending(l => l.Spare).FirstOrDefault();
            if (line == null) return 0;
            var grid = sim.World.Grid; var road = RoadNear(45);
            var cell = line.Cells.Select(c => grid.CellCentre(c)).OrderBy(c => road.Count == 0 ? 0 : road.Min(q => Vec2.Dist(q, c))).First();
            var maker = line.Makers.Select(m => St.Buildings.TryResolve(m, out int s) ? St.Buildings.Items[s].Pos : cell).OrderBy(p => Vec2.Dist(p, cell)).First();
            float walk = Vec2.Dist(St.Hero.Pos, cell) / 6f;
            float travel = Vec2.Dist(maker, cell) * 1.3f / Math.Max(0.1f, T.Belt.Speed);
            return walk + T.Buildings[k].BuildSeconds + travel;
        }

    }
}
