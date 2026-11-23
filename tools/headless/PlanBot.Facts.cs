#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "supply takes time to arrive ... I don't want it to be stuck or build lumber jack non stop"; the concept learner's
    /// Scorer reads these): plain measured numbers about the game now, no "met or not" flag, read only. Supply counts what makers give a
    /// minute; projected counts what is ordered as there (makers and towers still rising). Each fact has a name the learner reads by.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The game this bot plays (read only for a Scorer: the pile, the fire, the day).</summary>
        public Sim Game => sim;

        /// <summary>
        /// The facts' names, fixed before the game starts (the learner's weights are by name): per item that a maker gives or a tower eats
        /// (wood, plank, stone and what the rows add) supply, projected, lands and covers; dusk; towers; lines; need:&lt;need&gt; and
        /// acted:&lt;need&gt; for every need. Facts() gives exactly these, in this order.
        /// </summary>
        public static IReadOnlyList<(string Name, string What)> FactNames(Tables T, ICollection<string>? exclude = null)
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
            var names = new List<(string, string)>();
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
            names.Add(("towers", "towers standing"));
            names.Add(("towers:ready", "towers holding shots"));
            names.Add(("towers:fighting", "towers holding shots with a target now"));
            names.Add(("lines", "supply lines standing"));
            foreach (var l in new[] { "balance", "full", "stuck" })
                foreach (var m in new[] { "worst", "mean" }) names.Add(($"line:{l}:{m}", $"the {m} over the lines of: " + (l == "balance" ? "makers give over towers use" : l == "full" ? "share of towers with a full store of shots" : "share of makers idle with their output full")));
            names.Add(("night:empty:worst", "this night or the last: the most seconds a tower stood with no shots"));
            names.Add(("night:empty:mean", "the same, the mean over the towers"));
            names.Add(("night:ammo", "items the towers shot this night or the last"));
            names.Add(("night:dealt", "damage the towers dealt this night or the last"));
            names.Add(("night:walls:taken", "damage the walls took this night or the last"));
            names.Add(("night:walls:lost", "wall pieces lost this night or the last"));
            names.Add(("night:repair", "what the day's repairs cost before this night or the last (wood, planks and stone)"));
            names.Add(("plan:camps", "the economy planner: more camps the best plan adds today (the most fed towers at nightfall)"));
            names.Add(("plan:camp:net", "wood one more camp now adds by nightfall, its price and belt paid (negative: too late)"));
            names.Add(("plan:towers:best", "towers fed at nightfall with the best plan"));
            names.Add(("plan:towers:none", "towers fed at nightfall with no more camps"));
            names.Add(("hero:life", "the hero's life"));
            names.Add(("hero:sword", "1 with the sword in hand, 0 with the bow"));
            names.Add(("hero:in-sword", "monsters within the sword's reach of the hero"));
            names.Add(("hero:in-bow", "monsters within the bow's reach of the hero"));
            names.Add(("hero:nearest-to-fire", "metres from the fire to the monster nearest it (99: none)"));
            names.Add(("hero:to-nearest", "metres from the hero to that monster (99: none)"));
            names.Add(("hero:to-fire", "metres from the hero to the fire"));
            names.Add(("night:hero:dealt", "damage the hero dealt this night or the last"));
            names.Add(("hero:dps:sword", "damage a second the sword would deal where the monsters stand now"));
            names.Add(("hero:dps:bow", "damage a second the bow would deal where the monsters stand now"));
            names.Add(("hero:past-wall", "1 when a monster on foot is past the innermost wall"));
            names.Add(("hero:carrying", "items the hero holds now"));
            names.Add(("hero:room", "items he can still take on before his hands are full"));
            names.Add(("tower:emptiest:shots", "shots the emptiest tower holds (0 without a tower)"));
            names.Add(("tower:emptiest:walk", "seconds of the hero's walk to the emptiest tower (99 without one)"));
            names.Add(("wood:near:walk", "seconds of the hero's walk to the nearest wood he can gather by hand (99 none)"));
            foreach (var pl in new[] { "stand", "wall", "guard", "back", "forward" })
            {
                names.Add(($"hero:at:{pl}:in-sword", $"monsters within the sword's reach if he stood at {pl}"));
                names.Add(($"hero:at:{pl}:in-bow", $"monsters within the bow's reach at {pl}"));
                names.Add(($"hero:at:{pl}:dps-sword", $"damage a second the sword would deal at {pl}"));
                names.Add(($"hero:at:{pl}:dps-bow", $"damage a second the bow would deal at {pl}"));
                names.Add(($"hero:at:{pl}:taken", $"damage a second he would take at {pl} (melee behind a standing wall does not reach him; archers do)"));
            }
            foreach (var (n, _) in HeroNeedList) names.Add(("acted:" + n, "1 when the hero did it this night"));
            foreach (var when in new[] { "tonight", "next" })
            {
                string w = when == "tonight" ? "the coming night" : "the night after";
                names.Add(($"cover:{when}:need", $"damage a second {w}'s hardest group needs (its life over the time it gives, at least {NightFloor:0} s)"));
                names.Add(($"cover:{when}:have", "what the standing fed towers deal to that group a second"));
                names.Add(($"cover:{when}:gap", "need less have (0: covered)"));
                names.Add(($"cover:{when}:gap-hero", "the gap left once the hero gives his better weapon"));
                names.Add(($"cover:{when}:hero:bow", "what the hero's bow deals to that group a second"));
                names.Add(($"cover:{when}:hero:sword", "what the hero's sword deals to that group a second, the crowd in its arc counted"));
                foreach (var dk in DamageKinds)
                {
                    names.Add(($"cover:{when}:{dk}:need", $"damage a second {w}'s hardest {dk} group needs (0: none comes)"));
                    names.Add(($"cover:{when}:{dk}:have", $"damage a second the standing fed towers deal that group"));
                    names.Add(($"cover:{when}:{dk}:share", "have over need (1: covered or none comes)"));
                    names.Add(($"cover:{when}:{dk}:gap", "need less have (0: covered)"));
                }
                names.Add(($"cover:{when}:payable", "1 when the planner's wood at nightfall and the planks in the pile pay what closes every gap (the script's cheapest picks)"));
            }
            foreach (var (n, _) in Needs) names.Add((n, "how far this need is met, ordered things counted (1 or more: met)"));
            foreach (var (n, _) in Needs) names.Add(("acted:" + n, "1 when it acted today"));
            foreach (var (n, _) in Needs) names.Add(("spots:" + n.Substring(5), "how many more times this need can act now (0: it says no and is not scored)"));
            return names;
        }
        static float NeutralOf(string name) =>
            name.StartsWith("supply:") || name.StartsWith("projected:") || name.StartsWith("line:balance") ? 1f : name.StartsWith("covers:") ? 99f : 0f;

        IReadOnlyList<(string Name, string What)>? factNames;
        List<(string Name, string What, float Value)>? factsCache; long factsTick = -1;
        /// <summary>The facts now, exactly FactNames in its order; a neutral value where there is nothing yet (ratio 1, covers 99, else 0).</summary>
        public IReadOnlyList<(string Name, string What, float Value)> Facts()
        {
            // one measure a game tick: the learner's Scorer asks for the facts once per need it scores, all in the same tick (42 to 44 percent of
            // a training round was spent here); the same tick gives the same list, value for value
            if (factsTick == sim.TickCount && factsCache != null) return factsCache;
            factNames ??= FactNames(T, BarredKinds());
            var have = Measure().GroupBy(f => f.Name).ToDictionary(g => g.Key, g => g.First().Value);
            factsCache = factNames.Select(n => (n.Name, n.What, have.TryGetValue(n.Name, out float v) ? v : NeutralOf(n.Name))).ToList();
            factsTick = sim.TickCount;
            return factsCache;
        }

        /// <summary>The facts measured now, past the tick's cache (for the test that the cache changes no value).</summary>
        public IReadOnlyList<(string Name, string What, float Value)> FactsFresh() { factsCache = null; return Facts(); }

        List<(string Name, string What, float Value)> Measure()
        {
            var facts = new List<(string, string, float)>();
            var w = sim.World;
            // per item: what makers give a minute (built, and built plus rising) against what the towers use while they shoot
            var give = new Dictionary<int, float>(); var giveAll = new Dictionary<int, float>();
            var use = new Dictionary<int, float>(); var useAll = new Dictionary<int, float>();
            float landSeconds = 0;
            int ready = 0, fighting = 0, towers = 0;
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
                    if (b.Rising) continue;
                    towers++;
                    bool holds = b.Shots != null && b.Shots.Sum() > 0;
                    if (holds) ready++;
                    if (holds && b.TargetId != 0) fighting++;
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
            facts.Add(("towers:ready", "towers holding shots", ready));
            facts.Add(("towers:fighting", "towers holding shots with a target now", fighting));
            facts.Add(("towers", "towers standing", towers));
            // his "use dmg as a proxy instead of tower itself": the towers need reads the share of tonight's needed damage the fed towers deal
            var cnow = coverNow ?? CoverNight(0);
            facts.Add(("need:towers", "the lowest share of tonight's needed damage (by kind) the fed towers deal", cnow.ByKind.Values.Where(v => v.need > 0).Select(v => Math.Min(9.99f, v.have / v.need)).DefaultIfEmpty(1).Min()));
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
            if (Nights.Count > 0)
            {
                var nl = Nights[^1]; var tv = nl.Towers.Values;
                facts.Add(("night:empty:worst", "", tv.Count == 0 ? 0 : tv.Max(t => t.EmptySeconds)));
                facts.Add(("night:empty:mean", "", tv.Count == 0 ? 0 : (float)tv.Average(t => t.EmptySeconds)));
                facts.Add(("night:ammo", "", tv.Sum(t => t.Ammo)));
                facts.Add(("night:dealt", "", tv.Sum(t => t.Dealt)));
                facts.Add(("night:walls:taken", "", nl.WallsTaken));
                facts.Add(("night:walls:lost", "", nl.WallsLost));
                facts.Add(("night:repair", "", nl.RepairCost));
            }
            if (St.Clock.Phase != Phase.Night && (planTick < 0 || sim.TickCount - planTick >= 10 * SimTime.TicksPerSecond)) { planRows = PlanToday(); planTick = sim.TickCount; }
            if (planRows != null && planRows.Count > 0 && Best(planRows) is EconomyRow best)
            {
                facts.Add(("plan:camps", "", best.Camps));
                facts.Add(("plan:camp:net", "", planRows.Count > 1 && !float.IsNaN(planRows[1].WoodAtNightfall) ? planRows[1].WoodAtNightfall - planRows[0].WoodAtNightfall : -99));
                facts.Add(("plan:towers:best", "", best.TowersFed));
                facts.Add(("plan:towers:none", "", planRows[0].TowersFed));
            }
            {
                var hero = St.Hero; var fire = St.Hearthfire.Pos; var en = sim.World.Enemies; float nd = 99; Vec2? np = null;
                for (int s = 0; s < en.High; s++) { if (!en.IsAlive(s)) continue; var ep = new Vec2(en.x[s], en.y[s]); float d = Vec2.Dist(ep, fire); if (d < nd) { nd = d; np = ep; } }
                facts.Add(("hero:life", "", hero.Hp));
                facts.Add(("hero:sword", "", hero.Weapon == Weapon.Sword ? 1 : 0));
                facts.Add(("hero:in-sword", "", heroInSword));
                facts.Add(("hero:in-bow", "", heroInBow));
                facts.Add(("hero:nearest-to-fire", "", nd));
                facts.Add(("hero:to-nearest", "", np is Vec2 p ? Vec2.Dist(p, hero.Pos) : 99));
                facts.Add(("hero:to-fire", "", Vec2.Dist(hero.Pos, fire)));
                if (Nights.Count > 0) facts.Add(("night:hero:dealt", "", Nights[^1].HeroDealt));
                facts.Add(("hero:dps:sword", "", heroDpsSword));
                facts.Add(("hero:dps:bow", "", heroDpsBow));
                facts.Add(("hero:past-wall", "", PastTheWall() != null ? 1 : 0));
                facts.Add(("hero:carrying", "", hero.StackCount));
                facts.Add(("hero:room", "", Math.Max(0, sim.Content.Hero.StackMax - hero.StackCount)));
                var (_, eshots, ewalk) = EmptiestTower();
                facts.Add(("tower:emptiest:shots", "", eshots)); facts.Add(("tower:emptiest:walk", "", ewalk));
                int wn = NearestWoods(hero.Pos); float ww = 99;
                if (wn != 0) for (int s = 0; s < St.Nodes.High; s++) if (St.Nodes.IsAlive(s) && St.Nodes.Items[s].Id == wn) { ww = Vec2.Dist(St.Nodes.Items[s].Pos, hero.Pos) / Math.Max(0.1f, sim.Content.Hero.Speed); break; }
                facts.Add(("wood:near:walk", "", ww));
                foreach (var pl in new[] { "stand", "wall", "guard", "back", "forward" })
                {
                    var a = HeroAt(pl);
                    facts.Add(($"hero:at:{pl}:in-sword", "", a.sword)); facts.Add(($"hero:at:{pl}:in-bow", "", a.bow));
                    facts.Add(($"hero:at:{pl}:dps-sword", "", a.dpsSword)); facts.Add(($"hero:at:{pl}:dps-bow", "", a.dpsBow)); facts.Add(($"hero:at:{pl}:taken", "", a.taken));
                }
                foreach (var (n, _) in HeroNeedList) facts.Add(("acted:" + n, "", actedDay.TryGetValue(n, out int dd) && dd == St.Clock.Day ? 1 : 0));
            }
            if (coverTick < 0 || sim.TickCount - coverTick >= 2 * SimTime.TicksPerSecond) { coverNow = CoverNight(0); coverNext = CoverNight(1); coverTick = sim.TickCount; }
            foreach (var (when, cv) in new[] { ("tonight", coverNow!), ("next", coverNext!) })
            {
                facts.Add(($"cover:{when}:need", "", cv.Need)); facts.Add(($"cover:{when}:have", "", cv.Have)); facts.Add(($"cover:{when}:gap", "", cv.Gap));
                facts.Add(($"cover:{when}:gap-hero", "", cv.GapWithHero)); facts.Add(($"cover:{when}:hero:bow", "", cv.HeroBow)); facts.Add(($"cover:{when}:hero:sword", "", cv.HeroSword));
                float cw = 0, cp = 0; int wi = T.Items.Find("wood"), pi2 = T.Items.Find("plank");
                foreach (var dk in DamageKinds)
                {
                    var v = cv.ByKind.TryGetValue(dk, out var vv) ? vv : (0f, 0f, 0f);
                    facts.Add(($"cover:{when}:{dk}:need", "", v.Item1)); facts.Add(($"cover:{when}:{dk}:have", "", v.Item2));
                    facts.Add(($"cover:{when}:{dk}:share", "", v.Item1 <= 0 ? 1 : Math.Min(9.99f, v.Item2 / v.Item1))); facts.Add(($"cover:{when}:{dk}:gap", "", v.Item3));
                    var (bk, bn) = BestFor(T, cv, dk, TowerKinds());
                    if (bk >= 0) { cw += bn * T.Buildings[bk].Cost.Count(wi); cp += bn * (pi2 >= 0 ? T.Buildings[bk].Cost.Count(pi2) : 0); }
                }
                var cheapest = (cw, cp);
                float woodAt = planRows != null && Best(planRows) is EconomyRow br ? br.WoodAtNightfall : St.PileByItem[St.ItemIndex("wood")];
                int pl = St.ItemIndex("plank"); float planks = pl >= 0 ? St.PileByItem[pl] : 0;
                facts.Add(($"cover:{when}:payable", "", woodAt >= cheapest.Item1 && planks >= cheapest.Item2 ? 1 : 0));
            }
            // how far each need is met, ordered things counted
            facts.Add(("need:supply", "", lines.Count == 0 ? 1f : lines.Min(l => Ratio(l.Given, l.Used))));
            int wood = T.Items.Find("wood");
            facts.Add(("need:income", "", Ratio(giveAll.GetValueOrDefault(wood), useAll.GetValueOrDefault(wood))));
            // walls: 1 once a wall across the monsters' road stands where a tower reaches it
            var fullRoad = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            var reachers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && St.IsTower(w.Buildings.items[s])) reachers.Add((w.Buildings.items[s].Pos, w.TowerReach(w.Buildings.items[s])));
            bool held = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).Any(m => fullRoad.Any(q => Vec2.DistSq(q, m) < 2.25f) && reachers.Any(t => Vec2.Dist(t.at, m) <= t.r));
            facts.Add(("need:walls", "", held ? 1f : 0f));
            int ours = 0, whole = 0, standing = 0, top = 0, laddered = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (k.Role == BuildingRole.Sink || k.Role == BuildingRole.Merge) continue;
                ours++;
                if (!b.Wrecked) standing++;
                if (!b.Wrecked && b.Hp >= SenseRules.RepairBelow * b.MaxHp) whole++;
                if (k.Role == BuildingRole.Tower && k.Tiers != null && k.Tiers.Length > 0) { laddered++; if (w.TierCount(b.Id) >= k.Tiers.Length) top++; }
            }
            facts.Add(("need:repair", "", ours == 0 ? 1f : whole / (float)ours));
            facts.Add(("need:rebuild", "", ours == 0 ? 1f : standing / (float)ours));
            facts.Add(("need:grow", "", sim.Check(new GrowHearthfire()).Ok ? 0f : 1f));
            facts.Add(("need:upgrade", "", laddered == 0 ? 1f : top / (float)laddered));
            foreach (var (n, _) in Needs) facts.Add(("spots:" + n.Substring(5), "", SpotsLeft(n)));
            foreach (var (n, _) in Needs)
            {
                bool acted = actedDay.TryGetValue(n, out int d) && d == St.Clock.Day
                    || NeedOfConcept.Any(kv => kv.Value == n && actedDay.TryGetValue(kv.Key, out int d2) && d2 == St.Clock.Day);
                facts.Add(("acted:" + n, "", acted ? 1f : 0f));
            }
            return facts;
        }

        float duskSeconds;
        List<EconomyRow>? planRows; int planTick = -1;
        Coverage? coverNow, coverNext; int coverTick = -1;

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

        static float Ratio(float a, float b) => b <= 0 ? (a > 0 ? 9.99f : 1f) : Math.Min(9.99f, a / b);

        /// <summary>A tower's wood feed item when it has one, else its first feed.</summary>
        int FeedItem(BuildingKind k)
        {
            if (k.FeedByItem == null) return -1;
            int wood = T.Items.Find("wood");
            if (wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null) return wood;
            for (int i = 0; i < k.FeedByItem.Length; i++) if (k.FeedByItem[i] != null) return i;
            return -1;
        }
        /// <summary>A rising extractor has no node yet: a lumber camp gives wood, anything else counts once it stands.</summary>
        int ItemOfExtractor(BuildingKind k) => k.Name == "lumber_camp" ? T.Items.Find("wood") : -1;
        bool Full(int towerId)
        {
            if (!sim.World.Buildings.TryResolve(towerId, out int s)) return false;
            var b = sim.World.Buildings.items[s]; var k = T.Buildings[b.Kind];
            int item = FeedItem(k);
            if (item < 0 || b.Shots == null || item >= b.Shots.Length) return false;
            int max = k.FeedByItem[item].StoreMax > 0 ? k.FeedByItem[item].StoreMax : k.HopperMax * Math.Max(1, k.FeedByItem[item].ShotsPerItem);
            return b.Shots[item] + k.FeedByItem[item].ShotsPerItem > max;
        }
    }
}
