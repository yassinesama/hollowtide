#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The fault tests of the economy and supply (feed-the-towers-bots): camps, lines, belts, sawmill, planner, the hero's day carrying.
    /// </summary>
    public static partial class BotTests
    {
        // 26 Nov (FTT-168): a tower's store is the rules' (World.StoreOf: the row's storeMax, 30 shots since the scarce ammunition, times its step).
        // The tests fill and read it by share, never a typed 100.
        static int StoreOfSlot(Sim sim, int q, int item) => sim.World.StoreOf(sim.World.Buildings.items[q], sim.Content.Tables.Buildings[sim.World.Buildings.items[q].Kind], item);
        static void FillTowers(Sim sim, int item, float share) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[item] = (int)(StoreOfSlot(sim, q, item) * share); }
        /// <summary>Full as the rules say: one more item would not fit.</summary>
        static bool TowerFull(Sim sim, int q, int item) => sim.World.Buildings.items[q].Shots[item] + sim.Content.Tables.Buildings[sim.World.Buildings.items[q].Kind].FeedByItem[item].ShotsPerItem > StoreOfSlot(sim, q, item);
        static string Stall(Sim sim, string kind) => string.Join(" ", Standing(sim, kind).Select(x => sim.World.Buildings.TryResolve(x.id, out int s) ? $"({x.at.x:0.#},{x.at.y:0.#}) {sim.World.Buildings.items[s].Stall} out {sim.World.Buildings.items[s].OutWayCount}" : "?"));
        static readonly (string Name, Func<ContentSet, string?> Run)[] EconomyTests =
        {
            // Concept learner, 23 Nov, fault B: a camp 11 m from the road south of the wall while a safe grove was free.
            ("build:lumber_camp out-of-archer-shot", set =>
            {
                var (sim, bot) = Play(set, Scene.Start(45), Only("build:lumber_camp"), 60);
                var open = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), null);
                float reach = SenseRules.ArcherReach(sim);
                var fresh = New(sim, "lumber_camp", StartCamp);
                if (fresh.Count == 0) return "no new camp in 60 s: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var bad = fresh.Where(c => !SenseRules.CampSafe(c.at, open, reach)).ToList();
                return bad.Count == 0 ? null : "camp in an archer's shot of the open road at " + At(bad);
            }),
            // Combined: a line whose towers use all it gives gets a maker before the next tower (his "multiple lumberjack at their input").
            ("line:maker+build:arrow_tower starved-line-gets-maker", set =>
            {
                var scene = FullLine(400); scene.TreeAmount = 200;   // FTT-397: the grove lasts the 100 s (rules 146 takes a cut tree away; the camps cut 60 a minute)
                var (sim, bot) = Play(set, scene, Only("build:arrow_tower", "line:maker"), 100);   // day 1 only: the small grove runs bare after that
                var old = new[] { new Vec2(-3, -9), new Vec2(-3, -13) };
                var fresh = Standing(sim, "arrow_tower").Where(t => old.All(o => Vec2.Dist(t.at, o) > 0.5f)).ToList();
                // the new camp's goods reach the start line: its output network meets the start camp's
                var camps = Standing(sim, "lumber_camp").ToList();
                var start = camps.FirstOrDefault(c => Vec2.Dist(c.at, StartCamp) < 0.5f);
                var (sj, sc) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(start.id, sj, sc);
                var joined = camps.Where(c => c.id != start.id).Where(c => { var (j2, c2) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(c.id, j2, c2); return j2.Intersect(sj).Any() || c2.Intersect(sc).Any(); }).ToList();
                if (joined.Count == 0) return $"no new camp joined to the full line (camps {At(camps)}): " + string.Join("; ", bot.Skipped);
                if (fresh.Count == 0) return "the line got a maker but no third tower: " + string.Join("; ", bot.Skipped);
                // the line's balance: its towers use no more than its makers give (a camp 60 a minute, an arrow tower 30)
                var over = PlanBot.LinesOf(sim).Where(l => l.Used > l.Given + 0.1f).ToList();
                if (over.Count > 0) return "a line uses more than it gets: " + string.Join(", ", over.Select(l => $"{l.Used:0} of {l.Given:0}"));
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : "new towers unfed: " + At(hungry);
            }),
            // Facts (the concept learner's Scorer reads them; his "supply takes time to arrive"): a camp still rising counts in projected:wood, not in supply:wood.
            ("facts projected-counts-a-rising-camp", set =>
            {
                var sim = FullLine(50).Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Chooser = (_, c) => c == "build:lumber_camp" && Acts(bot!, c) < 1 });
                bool rising = false;
                for (int t = 0; t < 60 * SimTime.TicksPerSecond && !rising; t++)
                {
                    bot.Step(); sim.Tick();
                    rising = Enumerable.Range(0, sim.World.Buildings.High).Any(x => sim.World.Buildings.IsAlive(x) && sim.World.Buildings.items[x].Rising && sim.Content.Tables.Buildings[sim.World.Buildings.items[x].Kind].Name == "lumber_camp");
                }
                if (!rising) return "no camp rose in 60 s: " + string.Join("; ", bot.Skipped);
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                return f["projected:wood"] > f["supply:wood"] + 0.01f ? null : $"projected:wood {f["projected:wood"]:0.00} does not count the rising camp (supply:wood {f["supply:wood"]:0.00})";
            }),
            ("facts nothing-ordered-projects-the-same", set =>
            {
                var (sim, bot) = Play(set, FullLine(50), Only(), 10);
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                if (Math.Abs(f["supply:wood"] - 1f) > 0.01f) return $"the full line (one camp, two arrow towers) gives supply:wood {f["supply:wood"]:0.00}, not 1";
                return Math.Abs(f["projected:wood"] - f["supply:wood"]) < 0.01f ? null : $"projected:wood {f["projected:wood"]:0.00} with nothing ordered, supply:wood {f["supply:wood"]:0.00}";
            }),
            // His "lumber jack only by trees out of the archers' reach ... a static value of grid on the map": the camp is out of reach of every road, walls aside.
            ("need:income camp-on-the-safe-grid", set =>
            {
                var (sim, bot) = PlayNeeds(set, Scene.Start(45), NeedTimes("need:income", 1), 60);
                var fresh = New(sim, "lumber_camp", StartCamp);
                if (fresh.Count != 1) return $"{fresh.Count} new camps: " + string.Join("; ", bot.Skipped);
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                return SenseRules.CampSafe(fresh[0].at, road, SenseRules.ArcherReach(sim)) ? null : $"camp at ({fresh[0].at.x:0},{fresh[0].at.y:0}) in an archer's reach ({SenseRules.ArcherReach(sim):0} m) of the road, nearest road point {road.Min(q => Vec2.Dist(q, fresh[0].at)):0.0} m: " + string.Join("; ", bot.Log.Where(l => l.Contains("camp")).Take(4));
            }),
            // His "4 trees ... it's the minimum !" (23 Nov): a camp only with 4 trees of its own. The start camp keeps its own grove; the only
            // other trees stand in a safe grove of 3 (no camp) or 8 (two camps, a third refused).
            ("need:income three-trees-no-camp", set =>
            {
                var scene = Scene.Start(300); scene.Trees.Clear(); scene.Grove(new Vec2(-12, -5), 2); scene.Trees.Add(new Vec2(-12, -1));
                scene.Trees.AddRange(new[] { new Vec2(6, 18), new Vec2(8, 18), new Vec2(10, 18) });
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:income", 3), 60);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 0 ? null : $"a camp on 3 trees at {At(fresh)}";
            }),
            ("need:income eight-trees-two-camps", set =>
            {
                var scene = Scene.Start(90); scene.Trees.Clear(); scene.Grove(new Vec2(-12, -5), 2); scene.Trees.Add(new Vec2(-12, -1));
                for (int x = 0; x < 4; x++) for (int y = 0; y < 2; y++) scene.Trees.Add(new Vec2(-2 + 2 * x, 13 + 2 * y));   // FTT-397: a camp stands on a tree now (rules 146), so the grove lies out of the archers' reach of the road
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:income", 3), 120);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 2 ? null : $"{fresh.Count} camps on a grove of 8, not 2: {At(fresh)}; " + string.Join("; ", bot.Skipped);
            }),
            // His "once we reached the max, it should say no": every camp spot taken, income is not available, is never scored, builds nothing.
            ("need:income says-no-at-the-max", set =>
            {
                var scene = Scene.Start(90); scene.Trees.Clear(); scene.Grove(new Vec2(-12, -5), 2); scene.Trees.Add(new Vec2(-12, -1));
                for (int x = 0; x < 4; x++) for (int y = 0; y < 2; y++) scene.Trees.Add(new Vec2(-2 + 2 * x, 13 + 2 * y));   // FTT-397: a camp stands on a tree now (rules 146), so the grove lies out of the archers' reach of the road
                bool askedAtZero = false;
                PlanBot? bot = null;
                var (sim, b2) = PlayNeeds(set, scene, (b, c) => { bot = b; if (c == "need:income" && b.SpotsLeft(c) == 0) askedAtZero = true; return c == "need:income" ? 1 : 0; }, 120);
                int camps = New(sim, "lumber_camp", StartCamp).Count, left = b2.SpotsLeft("need:income");
                if (camps != 2) return $"{camps} camps on a grove that carries 2";
                if (left != 0) return $"spots:income reads {left} with the grove full";
                return askedAtZero ? "income was scored while it had no spot left" : null;
            }),
            // Concept learner, 23 Nov, fault H (towers empty 26 to 54 s with 11 camps): a line that also runs on to the fire must feed its towers
            // first (his overflow: towers first, the rest to the base). One camp far out, its belt down to the fire; two towers asked by day; a
            // night of runners: no new tower stands empty more than 10 s.
            ("need:damage line-to-the-fire-feeds-towers-first", set =>
            {
                var scene = new Scene();
                scene.Grove(new Vec2(-16, -27), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -21), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, -21.5f), new Vec2(-4.5f, -21.5f), new Vec2(-4.5f, 1.5f), new Vec2(-3.5f, 1.5f) });
                scene.Pile["wood"] = 200;
                scene.Night1.Add(("runner", 60));
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 2 ? 1 : 0 });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                if (bot.Nights.Count == 0) return "no night";
                var n = bot.Nights[0];
                var rd = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var ff = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                int ak = sim.Content.Tables.FindBuilding("arrow_tower");
                var probe = new Building { Kind = ak, Pos = new Vec2(-3, -10) };
                string see = $" sees from (-3,-10): {SenseRules.SeesRoad(sim, probe, null)}, reach {sim.World.TowerReach(probe):0}, check {sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-3, -10), 0)).Reason}";
                string dbg = $"{see} spots:damage {ff["spots:damage"]}, lines {string.Join(",", PlanBot.LinesOf(sim).Select(l => $"{l.Makers.Count}m {l.Cells.Count}c {l.Given:0}/{l.Used:0}"))}, roads {sim.State.EnemyRoad.Count} pts {string.Join("/", sim.State.EnemyRoad.Select(r => r.Points.Count))}";
                if (n.Towers.Count != 2) return string.Join(" | ", bot.Log.Where(l => l.Contains("need") || l.StartsWith("[")).Take(8)) + $" ;; {n.Towers.Count} towers at night{dbg} (road points {rd.Count}, first {(rd.Count > 0 ? $"({rd[0].x:0},{rd[0].y:0})" : "-")}, last {(rd.Count > 0 ? $"({rd[^1].x:0},{rd[^1].y:0})" : "-")}): " + n.Line() + " " + string.Join("; ", bot.Skipped);
                var empty = n.Towers.Values.Where(t => t.EmptySeconds > 10).ToList();
                return empty.Count == 0 ? null : "towers empty at night: " + n.Line();
            }),
            // Concept learner, 23 Nov, fault I (12 camps, two with nowhere to send wood, 322 belt pieces): a grove 4 trees strong 28 m out with no
            // belt near is not taken (his "never one belt per maker": a camp joins a belt going to the base, close by, or is not built).
            ("need:income far-grove-not-taken", set =>
            {
                var scene = Scene.Start(300); scene.Trees.Clear(); scene.Grove(new Vec2(-12, -5), 2); scene.Trees.Add(new Vec2(-12, -1));
                scene.Grove(new Vec2(20, 20), 2);
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:income", 1), 60);
                var fresh = New(sim, "lumber_camp", StartCamp);
                if (fresh.Count > 0) return $"a camp at {At(fresh)}, far from any belt to the base";
                return bot.SpotsLeft("need:income") == 0 ? null : $"spots:income reads {bot.SpotsLeft("need:income")}";
            }),
            // His "it shouldn't have 12 camps to start with": a base whose pile holds enough asks for no storage camp.
            ("need:income full-pile-asks-none", set =>
            {
                var scene = Scene.Start(300); scene.Grove(new Vec2(-2, 9), 3);
                var (sim, bot) = PlayNeeds(set, scene, (_, c) => c == "need:income" ? 1 : 0, 60);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count <= 1 ? null : $"{fresh.Count} storage camps with 300 wood in the pile";   // the first of its own is always offered (offered-with-no-camp-of-its-own)
            }),
            // ... and a line short of wood gets one camp, the next ask is "covered" (the camp counts from its order).
            ("need:supply one-camp-then-covered", set =>
            {
                var scene = FullLine(200); scene.Grove(new Vec2(-14, -12), 3);
                var (sim, bot) = PlayNeeds(set, scene, (_, c) => c == "need:supply" ? 1 : 0, 90);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 1 ? null : $"{fresh.Count} camps for a line short of 30 a minute: {At(fresh)}; " + string.Join("; ", bot.Skipped);
            }),
            // His economy planner ("the more you build early, the more you make along the way"), the pure arithmetic:
            ("economy one-more-camp-pays-with-time", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                var rows = PlanBot.PlanDay(T, 600, 50, 0, 0, new float[] { 5, 5, 5 });
                return rows[1].WoodAtNightfall > rows[0].WoodAtNightfall ? null : $"a camp with 600 s left does not pay: {rows[0].WoodAtNightfall:0} without, {rows[1].WoodAtNightfall:0} with";
            }),
            ("economy one-more-camp-too-late", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                var rows = PlanBot.PlanDay(T, 30, 100, 1, 0, new float[] { 5 });
                return rows[1].WoodAtNightfall < rows[0].WoodAtNightfall ? null : $"a camp with 30 s left pays: {rows[0].WoodAtNightfall:0} without, {rows[1].WoodAtNightfall:0} with";
            }),
            ("economy camp-refused-when-it-costs-a-tower", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                // 20 s left, wood for 3 towers and camps that already feed 3: one more camp would leave too little wood for the third tower
                var rows = PlanBot.PlanDay(T, 20, 125, 1.5f, 0, new float[] { 5, 5, 5 });
                var best = PlanBot.Best(rows)!;
                return best.Camps == 0 ? null : $"the plan takes {best.Camps} camps with 20 s left and the towers' wood in hand: " + string.Join(", ", rows.Select(r => $"k{r.Camps}: {r.WoodAtNightfall:0} wood {r.TowersFed} fed"));
            }),
            // His "the sawmill on the line of a lumberjack to storage": one camp belted to the base, a sawmill asked: it stands by that belt,
            // planks reach the pile, and wood still does.
            ("need:planks sawmill-on-the-storage-belt", MillOnStorageBelt),
            // FTT-389: the bots read a refiner's footprint and sides from its row (PlanBot.Foot.cs), so a sawmill row of another size still gets its wood
            // in and its planks out with no bot edit (FTT-300 made it 2 by 1 and the bots, which took every building square, fed it from a tile off)
            ("need:planks a-sawmill-of-another-size", _ =>
            {
                foreach (var (tiles, depth) in new[] { (2, 3), (4, 2), (3, 2), (1, 3) })
                {
                    string src = Path.Combine(Path.GetTempPath(), $"ht-mill-size-{tiles}x{depth}-{Environment.ProcessId}");
                    CopyDir(FindContentDir(), src);
                    try
                    {
                        string file = Path.Combine(src, "buildings.json");
                        var rows = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
                        rows["sawmill"]!["tiles"] = tiles; rows["sawmill"]!["depth"] = depth;
                        File.WriteAllText(file, rows.ToString());
                        if (MillOnStorageBelt(ContentSet.FromDirectory(src)) is string bad) return $"a sawmill {tiles} wide and {depth} deep: {bad}";
                    }
                    finally { Directory.Delete(src, true); }
                }
                return null;
            }),
            // Concept learner, round 40: every camp's belt feeds a tower line too, so the sawmill was never offered all day 2. It goes on the
            // stretch after the last tower: the towers stay full, planks reach the pile.
            ("need:planks after-the-last-tower", set =>
            {
                var scene = FullLine(300); scene.Buildings.RemoveAll(b => b.kind == "belt_overflow");
                // the start overflow by the fire, its stretch to the fire 10 m long so a sawmill fits beside it
                scene.Buildings.Add(("belt_overflow", new Vec2(-4.5f, -0.5f), 0));
                scene.Belts[2] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, 8.5f), new Vec2(-3.5f, 8.5f), new Vec2(-3.5f, 1.5f) };
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
                bool offered = false;
                for (int t = 0; t < 170 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (!offered) offered = bot.SpotsLeft("need:planks") > 0 || Standing(sim, "sawmill").Any(); }
                if (!offered) return "never offered: " + string.Join("; ", bot.Skipped);
                if (!Standing(sim, "sawmill").Any()) return "no sawmill: " + string.Join("; ", bot.Skipped);
                var hungry = Standing(sim, "arrow_tower").Where(x => Hungry(sim, x.id)).ToList();
                if (hungry.Count > 0) return "towers with no shots: " + At(hungry);
                int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")];
                return planks > 0 ? null : "no planks in the pile; " + string.Join("; ", bot.Log.TakeLast(4)) + " | " + string.Join("; ", bot.Skipped.TakeLast(4));
            }),
            // ... the same on the abbey itself, its start belts and what the bot lays in two days: need:planks is offered on day 2 with no sawmill before,
            // and planks come out.
            ("need:planks abbey-day-2-gives-planks", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:damage"] = 4, ["need:supply"] = 3, ["need:income"] = 2 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => c == "need:planks" ? (b.Game.State.Clock.Day >= 2 ? 9 : 0)
                    // towers on day 1 only: with a tower street their places never run out and each 40 wood goes before the sawmill's price is there (the
                    // brain's ranking decides that, design 24 Nov); this test is about the sawmill's place, its feeding and its planks
                    : c == "need:damage" && b.Game.State.Clock.Day >= 2 ? 0 : order.GetValueOrDefault(c) });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int offeredAt = -1;
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Night); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    if (offeredAt < 0 && sim.State.Clock.Day >= 2 && bot.SpotsLeft("need:planks") > 0) offeredAt = t;
                }
                int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")];
                // on a belt that also feeds towers it is paused by night: the towers' wood stays theirs
                for (int t = 0; t < 15 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                // 26 Nov (FTT-168): the one on the tower belt is paused; a first sawmill on the belt to the base works on (two stand since the second
                // sawmill no longer goes upstream of the first)
                foreach (var l in bot.Log.Where(l => l.Contains("that also feeds towers")))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(l, @"a sawmill at \((-?[\d.]+),(-?[\d.]+)\)"); if (!m.Success) continue;
                    var at = new Vec2(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
                    if (Standing(sim, "sawmill").Any(x => Vec2.Dist(x.at, at) < 1 && sim.World.Buildings.TryResolve(x.id, out int q) && !sim.World.Buildings.items[q].Paused)) return "the sawmill on a tower belt is not paused 15 s into the night: " + l;
                }
                return planks > 0 ? null : $"offered {(offeredAt < 0 ? "never" : "at " + offeredAt / 20 + " s")}, sawmills {At(Standing(sim, "sawmill"))}, planks 0: " + string.Join("; ", bot.Log.Where(l => l.Contains("sawmill") || l.StartsWith("[need:planks]")).TakeLast(4)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("planks")).TakeLast(6)) + " | " + bot.BaseStretchText();
            }),
            // Guard, stage 2: the sawmill went up at second 5 of day 1, before any camp.
            ("need:planks never-before-a-camp-of-its-own", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => c == "need:planks" ? 1 : 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                return Standing(sim, "sawmill").Any() ? "a sawmill in the first minute, with no camp of its own" : null;
            }),
            // His "it goes from a tree to the turret but does nothing besides taking space": a belt no maker feeds is taken back, the fed ones stay.
            ("optimise takes-back-a-belt-nothing-feeds", set =>
            {
                int Pieces(Sim x) { int n = 0; for (int s = 0; s < x.World.BeltPieces.High; s++) if (x.World.BeltPieces.IsAlive(s)) n++; return n; }
                // one dead belt of the map's own (it stays) and one laid in the game (it goes)
                var scene = OpenLine(200); scene.Belts.Add(new List<Vec2> { new Vec2(-12.5f, -14.5f), new Vec2(-12.5f, -18.5f) });
                var sim = scene.Make(set); int before = Pieces(sim);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 10 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var r = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-9.5f, -8.5f), new Vec2(-9.5f, -14.5f) })); if (!r.Ok) return "the dead belt: " + r.Reason;
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (Pieces(sim) <= before) return "the dead belt was never laid";
                for (int t = 0; t < 110 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int now = Pieces(sim);
                return now == before ? null : $"{now} belt tiles, {before} at the start; " + string.Join("; ", bot.Log.TakeLast(3));
            }),
            // Guard trail, stage 2: a branch from (-4.5,-15.5) was laid on through the start tower; the 6 tiles past it were fed by nothing.
            ("optimise never-lays-a-belt-nothing-feeds", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 600, ["plank"] = 30 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var fed = new HashSet<int>(); var js = new List<int>(); var cells = new List<int>();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 3 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 20 != 0) continue;
                    fed.Clear();
                    for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.Content.Tables.Buildings[sim.World.Buildings.items[s].Kind].Role == BuildingRole.Extractor) { sim.World.OutputNetwork(sim.World.Buildings.items[s].Id, js, cells); fed.UnionWith(cells); }
                    for (int s = 0; s < sim.World.BeltPieces.High; s++)
                        if (sim.World.BeltPieces.IsAlive(s) && !sim.World.Pinned(sim.World.BeltPieces.items[s].Cell) && !fed.Contains(sim.World.BeltPieces.items[s].Cell)) return $"at {t / 20} s a belt tile at ({sim.World.BeltPieces.items[s].Pos.x:0.#},{sim.World.BeltPieces.items[s].Pos.y:0.#}) nothing feeds; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthens")).TakeLast(2));
                }
                return null;
            }),
            // Fight session: the abbey's start line, its end tile carrying a junction: the line still grows toward where a wall holds the monsters.
            ("optimise line-grows-from-a-standing-junction", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => 0 }); bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var j = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-4.5f, -15.5f), 0)); if (!j.Ok) return "junction: " + j.Reason;
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (!bot.GrowLine(new Vec2(2.5f, -18))) return "did not grow: " + string.Join("; ", bot.Skipped.TakeLast(4));
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var far = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Select(c => sim.World.Grid.CellCentre(c)).Where(c => Vec2.Dist(c, new Vec2(2.5f, -18)) <= 16 && c.y < -12 && !(Math.Abs(c.x + 4.5f) < 0.6f)).ToList();
                return far.Count >= 3 ? null : $"{far.Count} new tiles near the wall: " + string.Join("; ", bot.Log.TakeLast(3));
            }),
            // Learner's trace, round 60: the sawmill out of wood 109 s of day 2 while the fire took half of what its junction saw. A whole abbey day 2.
            ("need:planks mill-fed-first-all-day-2", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:income"] = 6, ["need:planks"] = 5, ["need:damage"] = 4, ["need:supply"] = 3, ["hero:gather"] = 1 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => order.GetValueOrDefault(c) }); bot.Live = SenseRules.LiveRifts(sim, dir);
                int dry = 0, day = 0; int? first = null;
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Dusk); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    if (t % 20 != 0 || sim.State.Clock.Day < 2 || sim.State.Clock.Phase != Phase.Day) continue;
                    // 26 Nov (FTT-168): the first sawmill, the one on the belt to the base, is the one fed first. The second one now goes on a tower belt
                    // and waits while its towers fill (by design); before, it went upstream of the first and took all its wood
                    first ??= Standing(sim, "sawmill").Select(m => (int?)m.id).FirstOrDefault();
                    if (first is int f && sim.World.Buildings.TryResolve(f, out int x)) { day++; if (sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++; }
                }
                return day > 60 && dry * 10 <= day ? null : $"the sawmill had no wood {dry} of {day} s of day 2";
            }),
            // His film game: "it ends up feeding planks to turret", "It built many turrets on the right ... but it fed it planks so they didn't shoot":
            // the wood line is full, a sawmill's belt runs to the fire with room beside it. No tower goes on it, no junction, no plank stops.
            ("need:damage never-on-a-plank-belt", set =>
            {
                var scene = FullLine(600); scene.Pile["plank"] = 60;
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0));   // FTT-397: one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                scene.Belts.Add(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -12.5f), new Vec2(8.5f, -12.5f), new Vec2(8.5f, 0.5f), new Vec2(3.5f, 0.5f) });
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 9999, Allow = new HashSet<string> { "arrow_tower", "volley_tower" }, Scorer = (_, c) => c == "need:damage" ? 1 : 0 });
                int plank = sim.Content.Tables.Items.Find("plank"), had = sim.State.PileByItem[sim.State.ItemIndex("plank")], arrived = 0;
                for (int t = 0; t < 170 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); int now = sim.State.PileByItem[sim.State.ItemIndex("plank")]; if (now > had) arrived += now - had; had = now; }
                var w = sim.World; var still = new List<string>();
                for (int i = 0; i < w.BeltItems.High; i++)
                    if (w.BeltItems.IsAlive(i) && w.BeltItems.Item[i] == plank && w.BeltPieces.items[w.BeltItems.Piece[i]] is var pc && pc.Stopped) still.Add($"({pc.Pos.x:0.#},{pc.Pos.y:0.#})");
                var empty = Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Where(x => Hungry(sim, x.id)).ToList();
                string log = "; " + string.Join("; ", bot.Log.TakeLast(4)) + " | " + string.Join("; ", bot.Skipped.TakeLast(2));
                if (arrived == 0) return "the scene is wrong: no plank reached the pile" + log;
                if (empty.Count > 0) return "towers with no shots: " + At(empty) + log;
                if (still.Count > 0) return "planks stand still at " + string.Join(" ", still.Distinct().Take(8)) + log;
                int mill = Standing(sim, "sawmill").First().id;
                return PlanBot.LinesOf(sim).Any(l => l.Makers.Contains(mill)) ? "the sawmill counts as a tower line's maker" : null;
            }),
            // His planks rule: the count reads a plank branch that ends at a tower; the branch is cleared, the log says why.
            ("optimise wrong-goods-cleared", set =>
            {
                var scene = FullLine(300);
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0));   // FTT-397: one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                var sim = scene.Make(set); var w = sim.World; int plank = sim.Content.Tables.Items.Find("plank");
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 9999, Scorer = (_, _) => 0 });
                var seen = new PlanBot.WrongGoods(); int routes = 0; bool laid = false;
                for (int t = 0; t < 170 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick(); seen.Observe(sim);
                    // as a player would: after 10 s a tower at the end of the sawmill's belt
                    if (!laid && t > 10 * SimTime.TicksPerSecond) { laid = true; var a = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(17, -6), 0)); var r = sim.Apply(new PlaceBelt(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -4.5f) })); if (!a.Ok || !r.Ok) return $"the scene is wrong: {a.Reason} {r.Reason}"; }
                    routes = Math.Max(routes, PlanBot.WrongRoutes(sim).Count);
                }
                if (routes == 0) return "a sawmill's belt into a tower is no wrong route";
                if (PlanBot.WrongRoutes(sim).Count > 0) return $"{PlanBot.WrongRoutes(sim).Count} wrong routes still stand; " + string.Join("; ", bot.Log.TakeLast(3));
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("wrong item on its branch (plank)")) ? null : "the log does not say why";
            }),
            ("facts wrong-goods-counted", set =>
            {
                var scene = FullLine(300);
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(17, -6), 0));   // FTT-397: the mill one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                scene.Belts.Add(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -4.5f) });
                var sim = scene.Make(set); var seen = new PlanBot.WrongGoods(); var fine = new PlanBot.WrongGoods(); var ok = FullLine(300).Make(set);
                for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++) { sim.Tick(); seen.Observe(sim); ok.Tick(); fine.Observe(ok); }
                if (fine.Entered.Count > 0) return "wood on its way to arrow towers is counted: " + fine.First;
                return seen.Entered.GetValueOrDefault("plank") > 0 && seen.First != "" ? null : "no plank counted on a plank belt that ends at a tower";
            }),
            // His "the thing that should be ranked highest is lumberjack in the first seconds": on the abbey the first ask of the game read no camp spot
            // (worked out before the monsters' roads were known, kept 10 s), so an arrow tower went up at 5 s, the camp at 10 s.
            ("need:income offered-at-the-first-ask", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:income"] = 9, ["need:damage"] = 5 };
                string first = ""; var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => { if (first == "" && c.StartsWith("need:")) first = $"tick {b.Game.TickCount}: income {b.SpotsLeft("need:income")}, damage {b.SpotsLeft("need:damage")}, roads known {SenseRules.RoadsKnown(b.Game)}"; return order.GetValueOrDefault(c); } });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 40 * SimTime.TicksPerSecond; t++) { bot.Step(); if (t % 20 == 0) bot.FactsFresh(); sim.Tick(); }
                var acted = bot.Log.FirstOrDefault(l => l.StartsWith("[need:"));
                return acted != null && acted.StartsWith("[need:income]") ? null : $"first act: {acted}; first ask {first}";
            }),
            // His "we could have a second sawmill to support better the economy": one sawmill stands and is fed, 2,000 wood unspent, the fire's next
            // level short of planks: a second goes up and both get wood. With a first one that gets no wood, no second.
            ("need:planks second-sawmill-with-wood-to-spare", set =>
            {
                Scene Rich(bool fed)
                {
                    var s = OpenLine(2000); s.Belts.RemoveAt(1); s.Buildings.RemoveAll(b => b.kind == "lumber_camp" || b.kind == "belt_overflow"); s.Trees.Clear();
                    s.Grove(new Vec2(-30, -7), 4); s.Buildings.Add(("lumber_camp", new Vec2(-25, -3), 0)); s.Grove(new Vec2(-30, 9), 4); s.Buildings.Add(("lumber_camp", new Vec2(-25, 9), 0));
                    s.Belts.Clear();
                    s.Belts.Add(new List<Vec2> { new Vec2(-24.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -0.5f), new Vec2(-3.5f, -0.5f) });
                    s.Belts.Add(new List<Vec2> { new Vec2(-24.5f, 8.5f), new Vec2(-3.5f, 8.5f), new Vec2(-3.5f, 3.5f) });
                    if (!fed) s.Buildings.Add(("sawmill", new Vec2(20, 20), 0));
                    return s;
                }
                // at fire level 1, whose next level asks planks (a scene starts at level 3)
                (Sim sim, PlanBot bot) PlayLow(Scene scene, Func<PlanBot, string, double> score, int seconds)
                {
                    var sm = scene.Make(set); sm.Apply(new DebugSetCoreLevel(1));
                    var b = new PlanBot(sm, new PlanBot.Plan { Name = "test", Scorer = score });
                    for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++) { b.Step(); sm.Tick(); }
                    return (sm, b);
                }
                string Say(PlanBot b) => string.Join("; ", b.Log.Where(l => l.Contains("need:planks") || l.StartsWith("[belts]")).TakeLast(4)) + " | " + string.Join("; ", b.Skipped.Where(l => l.Contains("planks")).TakeLast(4));
                Func<PlanBot, string, double> planks = (_, c) => c == "need:planks" ? 1 : 0;
                var (sim, bot) = PlayLow(Rich(true), (b, c) => c == "need:income" && Acts(b, c) < 1 ? 2 : planks(b, c), 200);
                var mills = Standing(sim, "sawmill").ToList();
                if (mills.Count != 2) return $"{mills.Count} sawmills, two wanted; {Say(bot)}";
                var dry = mills.Where(m => sim.World.Buildings.TryResolve(m.id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput).ToList();
                if (dry.Count > 0) return $"a sawmill with no wood at {At(dry)}; {Say(bot)}";
                var (sim2, bot2) = PlayLow(Rich(false), (b, c) => c == "need:income" && Acts(b, c) < 1 ? 2 : planks(b, c), 120);
                if (Standing(sim2, "sawmill").Count() != 1) return "a second sawmill while the first gets no wood";
                return bot2.Skipped.Any(l => l.Contains("need:planks") && l.Contains("first sawmill")) ? null : "nothing says why no second: " + Say(bot2);
            }),
            // Round 81 guard: the second sawmill waits at night while the towers take their wood; the red watch counted those seconds, laid it a second
            // and a third belt to the fire at dawn and took it down on day 4. A bot built sawmill dry through the night only keeps its place and its belts.
            ("optimise red-watch-leaves-a-mill-dry-by-night", set =>
            {
                var scene = OpenLine(2000); scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 20, Allow = new HashSet<string> { "lumber_camp", "sawmill", "arrow_tower" }, Scorer = (b, c) => c == "need:planks" && Acts(bot!, c) < 1 ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
                int belts = -1, dry = 0; bool night = false, dawn = false;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(dawn && sim.State.Clock.Phase == Phase.Day && t % 1200 == 0 && sim.TickCount > 280 * 20); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    var mills = Standing(sim, "sawmill").ToList();
                    if (!dawn && sim.State.Clock.Phase != Phase.Day && mills.Count > 0)
                    {
                        // the towers take it all: the camps rest from dusk (a night with no monsters is 30 s)
                        if (!night) { night = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, true)); var js = new List<int>(); var cs = new List<int>(); sim.World.OutputNetwork(mills[0].id, js, cs); belts = cs.Count; }
                        if (sim.World.Buildings.TryResolve(mills[0].id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++;
                    }
                    if (night && !dawn && sim.State.Clock.Phase == Phase.Day) { dawn = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, false)); }
                }
                // FTT-397: since rules 150 the one belt wide mill is fed from the wood already on its belt for 20 s of the 30 s night: dry 5 s is
                // enough to show the night left it dry (was 15)
                if (!night || dry < 5 * 20) return $"the scene is wrong: night {night}, dry {dry / 20} s of it";
                var left = Standing(sim, "sawmill").ToList(); string log = "; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]") || l.Contains("belted")).TakeLast(4));
                if (left.Count != 1) return "the sawmill was taken down" + log;
                var j2 = new List<int>(); var c2 = new List<int>(); sim.World.OutputNetwork(left[0].id, j2, c2);
                return c2.Count <= belts ? null : $"its belts went from {belts} to {c2.Count} tiles" + log;
            }),
            // Design, round 72 and 81: the fire's next level took 500 wood and 300 planks in the middle of a day that still lacked towers. With the bill in
            // the pile and tonight's gap open, the towers go first, the fire after; with no monsters coming the fire grows at once.
            ("need:grow waits-for-tonights-towers", set =>
            {
                // 26 Nov (FTT-168): the pile is read from the rows. 505 wood was typed when tonight's best tower cost more than the 305 left after the
                // fire's bill; now it is the 40 wood arrow tower, so the busy day gets the fire's bill plus one wood short of that tower (the bot is right
                // to grow the fire when both fit). The calm day keeps 505.
                int BusyWood(Sim s)
                {
                    var T = s.Content.Tables; var bill = s.Content.HearthfireLevels[0].ToNext; int wood = T.Items.Find("wood");
                    return bill.Where(x => x.item == wood).Sum(x => x.count) + (int)T.Buildings[T.FindBuilding("arrow_tower")].Cost.Count(wood) - 1;
                }
                (int tower, int grow, string said) Run(int husks)
                {
                    var scene = OpenLine(husks > 0 ? BusyWood(OpenLine(505).Make(set)) : 505); scene.Pile["plank"] = 305; if (husks > 0) scene.Night1.Add(("husk", husks));
                    var sim = scene.Make(set); sim.Apply(new DebugSetCoreLevel(1));
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower" }, Scorer = (_, c) => c == "need:grow" ? 2 : c == "need:damage" && husks > 0 ? 1 : 0 });   // the calm day asks no towers: the counter would spend the wood
                    int tower = -1, grow = -1;
                    for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++)
                    {
                        bot.Step(); sim.Tick();
                        if (tower < 0 && Standing(sim, "arrow_tower").Any()) tower = t;
                        if (grow < 0 && bot.Log.Any(l => l.StartsWith("[grow]"))) grow = t;
                    }
                    return (tower, grow, string.Join("; ", bot.Log.Where(l => l.StartsWith("[need") || l.StartsWith("[grow]")).Take(4)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("need:")).TakeLast(4)));
                }
                var busy = Run(40); var calm = Run(0);
                if (calm.grow < 0) return "with no monsters coming the fire never grew: " + calm.said;
                if (busy.tower < 0) return "no tower in a day with an open gap: " + busy.said;
                if (busy.grow >= 0 && busy.grow < busy.tower) return $"the fire grew at {busy.grow / 20} s, the first tower at {busy.tower / 20} s: " + busy.said;
                return busy.said.Contains("need:grow") ? null : "nothing says why the fire waits: " + busy.said;
            }),
            // ... and by day while a tower of its line is short of a full store: the sawmill waits its turn, it is not taken down.
            ("optimise red-watch-leaves-a-mill-while-towers-fill", set =>
            {
                var scene = OpenLine(2000); scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 15, Allow = new HashSet<string> { "sawmill" }, Scorer = (_, c) => c == "need:planks" ? 1 : 0 });
                bool cut = false; int dry = 0; string tower = "";
                for (int t = 0; t < 175 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    var mills = Standing(sim, "sawmill").ToList();
                    if (!cut && t > 60 * SimTime.TicksPerSecond && mills.Count == 1)
                    {
                        // a tower put up by the player beside the belt, and the camp rests: nothing for either
                        cut = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(c.id, true));
                        var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-13, -2), 0)); tower = $"{r.Ok} {r.Reason}";
                    }
                    if (cut && mills.Count == 1 && sim.World.Buildings.TryResolve(mills[0].id, out int x) && sim.World.Buildings.items[x].Stall == StallReason.NoInput) dry++;
                }
                string log = "; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]")).TakeLast(3));
                if (!cut) return "the scene is wrong: no sawmill was built; " + string.Join("; ", bot.Skipped.TakeLast(3));
                if (!Standing(sim, "sawmill").Any()) return $"the sawmill was taken down after {dry / 20} s dry while a tower of its line was not full (tower {tower})" + log;
                return dry < 40 * 20 ? $"the scene is wrong: the sawmill was dry {dry / 20} s only (tower {tower})" + log : null;
            }),
            // His "no ratio typed anywhere": the makers for an item come from the rows. On the abbey, for blocks and stone arrows: every step is given at least
            // what the step above eats, one maker fewer would not do, the leaves stand on ground the map has, and a slower extractor row asks for more of them.
            ("economy chain-from-the-rows", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var T = sim.Content.Tables;
                string? Wrong(string item, float asked)
                {
                    var root = PlanBot.PlanChain(sim, T.Items.Find(item), asked);
                    if (root == null) return $"no chain gives {item} on the abbey";
                    if (root.Rate < asked - 0.01f) return $"{item}: {root.Rate:0.#} a minute of {asked:0.#}";
                    foreach (var n in root.All())
                    {
                        var row = T.Buildings[n.Kind]; float each = n.Rate / n.Count;
                        if (n.Recipe < 0) { if (row.Role != BuildingRole.Extractor) return $"{row.Name} is no extractor"; continue; }
                        var rec = row.Recipes[n.Recipe]; int o = Array.IndexOf(rec.Out, n.Item);
                        if (Math.Abs(each - 60f / rec.Seconds * rec.OutCount[o]) > 0.01f) return $"{row.Name} gives {each} {T.Items[n.Item]} a minute";
                        if (n.Inputs.Count != rec.In.Length) return $"{row.Name} has {n.Inputs.Count} inputs of {rec.In.Length}";
                    }
                    if (root.Recipe >= 0)
                    {
                        var rec = T.Buildings[root.Kind].Recipes[root.Recipe]; int o = Array.IndexOf(rec.Out, root.Item);
                        for (int i = 0; i < rec.In.Length; i++)
                        {
                            float need = asked / rec.OutCount[o] * rec.InCount[i]; var c = root.Inputs[i];
                            if (c.Item != rec.In[i] || c.Rate < need - 0.01f) return $"{T.Items[rec.In[i]]}: {c.Rate:0.#} a minute of {need:0.#}";
                            if (c.Count > 1 && c.Rate / c.Count * (c.Count - 1) >= need) return $"one {T.Buildings[c.Kind].Name} too many for {need:0.#} {T.Items[c.Item]} a minute";
                        }
                    }
                    return null;
                }
                foreach (var item in new[] { "block", "stone_arrow" }) foreach (float asked in new[] { 1f, 7f, 30f, 90f }) if (Wrong(item, asked) is string w) return w;
                if (PlanBot.PlanChain(sim, T.Items.Find("block"), 30, k => T.Buildings[k].Name != "mason") != null) return "blocks with no mason allowed";
                // the mine's number is the one the rules rate a standing mine at, on the map's own ground
                var stone = PlanBot.PlanChain(sim, T.Items.Find("stone"), 1)!; float low = 999, high = 0;
                for (int i = 0; i < sim.State.Nodes.High; i++)
                    if (sim.State.Nodes.IsAlive(i) && sim.State.Nodes.Items[i] is var g && g.Item == stone.Item && T.Buildings[stone.Kind].Works(g.Kind))
                    { float m = 60f * sim.World.ExtractSpeedScale * g.Purity / (g.SecondsPerItem > 0 ? g.SecondsPerItem : T.Buildings[stone.Kind].SecondsPerItem); low = Math.Min(low, m); high = Math.Max(high, m); }
                if (stone.Rate / stone.Count < low - 0.01f || stone.Rate / stone.Count > high + 0.01f) return $"a mine gives {stone.Rate / stone.Count:0.##} a minute by the chain, {low:0.##} to {high:0.##} on the quarries";
                int Masons() => PlanBot.PlanChain(sim, T.Items.Find("block"), 60)!.Count;
                var recipe = T.Buildings[T.FindBuilding("mason")].Recipes[0]; int before = Masons(); float was = recipe.Seconds;
                recipe.Seconds = was * 2; int slower = Masons(); recipe.Seconds = was;
                return slower > before ? null : $"a mason half as fast asks for {slower} masons, {before} before";
            }),
            // The stone facts on the abbey, read from the rules: with the fire at level 1 no mine may go up, at level 2 some quarry takes one; with no mason no
            // blocks and never the fire's; nothing is kept while no chain is ordered.
            ("facts stone-from-the-rules", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                float F(string n) => bot.FactsFresh().First(f => f.Name == n).Value;
                void Play(int sec) { for (int t = 0; t < sec * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                Play(8); if (F("stone:mines:spots") != 0) return $"{F("stone:mines:spots")} mine spots at fire level 1";
                sim.Apply(new DebugSetCoreLevel(2)); Play(12);
                if (F("stone:mines:spots") <= 0) return "no mine spot on any quarry at fire level 2";
                if (F("stone:blocks:rate") != 0 || F("stone:blocks:seconds") != 999) return $"no mason stands: rate {F("stone:blocks:rate")}, seconds {F("stone:blocks:seconds")}";
                return bot.StoneKept(sim.Content.Tables.Items.Find("block")) == 0 ? null : "blocks are kept with no chain ordered";
            }),
            // Round 90: "planks to a tower", 189 a game, and no wrong route: a plank belt crosses a tower's wood belt on a bridge, the count followed the belt
            // below. Planks that cross and go on to the fire are none, and they reach the pile.
            ("facts wrong-goods-cross-a-tower-belt", set =>
            {
                var scene = FullLine(300); scene.Trees.Clear();
                scene.Grove(new Vec2(24, 8), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(23, 5), 0));
                scene.Buildings.Add(("sawmill", RefinerUnder(set, "sawmill", new Vec2(16.5f, 2.5f)), 0));   // FTT-397: one belt wide, its entry under the wood belt (rules 150)
                scene.Belts.Add(new List<Vec2> { new Vec2(21.5f, 4.5f), new Vec2(16.5f, 4.5f), new Vec2(16.5f, 2.5f) });
                scene.Belts.Add(new List<Vec2> { RefinerExit(set, "sawmill", new Vec2(16.5f, 2.5f)), new Vec2(16.5f, -5.5f), new Vec2(-9.5f, -5.5f), new Vec2(-9.5f, 6.5f), new Vec2(6.5f, 6.5f), new Vec2(6.5f, 0.5f), new Vec2(3.5f, 0.5f) });
                scene.Buildings.RemoveAll(b => b.kind == "lumber_camp" && b.at.x < 0); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -1), 0)); scene.Grove(new Vec2(-24, -5), 4);
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); var w = sim.World; var seen = new PlanBot.WrongGoods(); int had = 0, arrived = 0, pk = sim.State.ItemIndex("plank"), bridges = 0;
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { sim.Tick(); seen.Observe(sim); int now = sim.State.PileByItem[pk]; if (now > had) arrived += now - had; had = now; }
                for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s) && w.BridgeOn(w.BeltPieces.items[s].Cell) >= 0) bridges++;
                if (bridges == 0 || arrived == 0) return $"the scene is wrong: {bridges} bridge tiles, {arrived} planks in the pile";
                return seen.Entered.Count == 0 ? null : $"{string.Join(" ", seen.Entered)} counted, first {seen.First}, while {arrived} planks reached the pile and {PlanBot.WrongRoutes(sim).Count} wrong routes stand";
            }),
            // Round 90: front volleys stood empty for days, wrecked and rebuilt in turns; each wreck started the red watch's clock again. A tower with no line
            // that is wrecked and put back while it counts is taken down in the time one that only stands would be.
            ("optimise red-watch-a-wreck-is-no-fresh-start", set =>
            {
                var scene = Scene.Start(400); var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 25, Allow = new HashSet<string> { "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 2 : c == "need:rebuild" ? 1 : 0 });
                bool cut = false; int cutAt = 0, wrecks = 0, gone = -1; int tower = 0;
                for (int t = 0; t < 178 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    var fresh = New(sim, "arrow_tower", StartTower);
                    if (!cut && fresh.Count > 0) { cut = true; cutAt = t; tower = fresh[0].id; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new Remove(c.id)); for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p)) sim.Apply(new Remove(sim.World.BeltPieces.items[p].Id)); }
                    // every 30 s a blow wrecks it, the bot puts it back
                    if (cut && (t - cutAt) % (30 * SimTime.TicksPerSecond) == 15 * SimTime.TicksPerSecond && t > cutAt && sim.World.Buildings.TryResolve(tower, out int x) && !sim.World.Buildings.items[x].Wrecked) { sim.World.Buildings.items[x].Hp = 0; wrecks++; }
                    if (cut && gone < 0 && !sim.World.Buildings.TryResolve(tower, out _)) gone = t - cutAt;
                }
                if (!cut || wrecks < 2) return $"the scene is wrong: cut {cut}, {wrecks} blows";
                return gone >= 0 ? null : $"the red tower still stands after {wrecks} wrecks and rebuilds; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]") || l.StartsWith("[rebuild]")).TakeLast(4));
            }),
            // Wood probe, round 90, day and night 5: a plain junction laid by the routed growth sent half of 56 wood a minute into the fire while 5 of 7 towers
            // on its branch were not full, 3 empty. The branch is fed first: while a tower at its end is hungry the pile gets next to nothing.
            ("optimise grown-branch-is-fed-first", set =>
            {
                var scene = OpenLine(300); scene.Pile["plank"] = 10; scene.Belts.RemoveAt(1); scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Trees.Clear();
                scene.Grove(new Vec2(-22, -7), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set); var w = sim.World; var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                void Play(float sec, int tower = 0) { for (int t = 0; t < sec * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (tower != 0 && w.Buildings.TryResolve(tower, out int x) && !w.Buildings.items[x].Rising) { ref var b = ref w.Buildings.items[x]; if (b.Shots != null) Array.Clear(b.Shots, 0, b.Shots.Length); if (b.Stock != null) Array.Clear(b.Stock, 0, b.Stock.Length); } } }
                Play(8); var before = new HashSet<int>(PlanBot.LinesOf(sim).SelectMany(l => l.Cells));
                if (!bot.GrowRouted(new Vec2(-10, -20))) return "did not grow: " + string.Join("; ", bot.Skipped.TakeLast(3));
                Play(30); var fresh = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Where(c => !before.Contains(c)).ToList();
                if (fresh.Count < 3) return $"the scene is wrong: {fresh.Count} new tiles";
                // a tower the player puts where the branch runs out, always hungry (its shots are taken each tick); a plank is there for the overflow
                int tower = 0; Vec2 end = default;
                foreach (int c in fresh)
                {
                    if (w.BeltOn(c) < 0) continue;
                    int n = w.Neighbour(c, w.BeltPieces.items[w.BeltOn(c)].Out); if (n < 0 || !w.TileEmpty(n)) continue;
                    end = w.Grid.CellCentre(n);
                    foreach (var off in new[] { new Vec2(0.5f, 0.5f), new Vec2(-0.5f, 0.5f), new Vec2(0.5f, -0.5f), new Vec2(-0.5f, -0.5f) })
                        if (tower == 0 && sim.Apply(new PlaceBuilding("arrow_tower", end + off, 0)).Ok) { Play(20); tower = Standing(sim, "arrow_tower").Select(x => x.id).FirstOrDefault(); }
                }
                if (tower == 0) return $"the scene is wrong: no tower at the branch's end ({end.x},{end.y})";
                Play(40, tower); if (Hungry(sim, tower) is var h && w.LightOfId(tower, out var lw) == BuildingLight.Red && lw == LightReason.NoBelt) return "the scene is wrong: the tower has no belt"; int pile = sim.State.PileByItem[sim.State.ItemIndex("wood")]; Play(40, tower); int gained = sim.State.PileByItem[sim.State.ItemIndex("wood")] - pile;
                return gained <= 6 ? null : $"the pile got {gained} wood in 40 s (the camp makes about 40) while the tower at the branch's end is hungry; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthens")).TakeLast(1));
            }),
            // The general check from the wood probe: a junction beside the fire with a hungry tower on its branch. A plain one leaks to the fire and is counted,
            // by its place; an overflow facing the branch is not; with the tower kept full nothing is counted.
            ("facts split-leaks-counted", set =>
            {
                (float leaked, string first, int pile) Run(string kind, bool hungry)
                {
                    var scene = OpenLine(100); scene.Belts.Clear(); scene.Buildings.Clear(); scene.Trees.Clear();
                    scene.Grove(new Vec2(-24, -4), 4); scene.Buildings.Add(("lumber_camp", new Vec2(-19, 0), 0));
                    // FTT-397: the split beside the fire's west door at y -0.5 (rules 150: a building hands into the fire at its doors only)
                    scene.Buildings.Add((kind, new Vec2(-3.5f, -0.5f), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-3, -16), 0));
                    scene.Belts.Add(new List<Vec2> { new Vec2(-18.5f, -0.5f), new Vec2(-3.5f, -0.5f) });
                    scene.Belts.Add(new List<Vec2> { new Vec2(-3.5f, -0.5f), new Vec2(-3.5f, -15.5f) });
                    var sim = scene.Make(set); var w = sim.World; var seen = new PlanBot.SplitLeaks(); int tower = Standing(sim, "arrow_tower").First().id;
                    for (int t = 0; t < 120 * SimTime.TicksPerSecond; t++)
                    {
                        sim.Tick(); if (w.Buildings.TryResolve(tower, out int x) && w.Buildings.items[x].Shots != null) { if (hungry) Array.Clear(w.Buildings.items[x].Shots, 0, w.Buildings.items[x].Shots.Length); else for (int i = 0; i < w.Buildings.items[x].Shots.Length; i++) if (PlanBot.Takes(sim.Content.Tables.Buildings[w.Buildings.items[x].Kind], i)) w.Buildings.items[x].Shots[i] = 100; }
                        seen.Observe(sim);
                    }
                    return (seen.Items.Values.Sum(), seen.First, sim.State.PileByItem[sim.State.ItemIndex("wood")]);
                }
                var plain = Run("belt_junction", true); var fed = Run("belt_overflow", true); var full = Run("belt_junction", false);
                if (plain.leaked < 15) return $"a plain junction beside the fire leaked {plain.leaked:0} (pile {plain.pile}) while its branch's tower was empty: {plain.first}";
                if (fed.leaked > 5) return $"an overflow facing the branch is counted: {fed.leaked:0} (pile {fed.pile}), {fed.first}";
                return full.leaked == 0 ? null : $"counted {full.leaked:0} while the tower was full";
            }),
            // The first stone chain (design, 24 Nov): on the abbey at fire level 2, one mine and one mason with straight belts, planned whole, blocks reach
            // the pile; a belt leg is straight, every piece where the plan has it.
            ("economy first-stone-chain-brings-blocks", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 600, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred: once a chain stands it takes a mine of its own (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int block = sim.Content.Tables.Items.Find("block"); var root = PlanBot.PlanChain(sim, block, 1);
                string why = ""; var last = PlanBot.LayoutStep.Waiting; int pile0 = sim.State.PileByItem[sim.State.ItemIndex("block")];
                for (int t = 0; t < 120 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); if (last == PlanBot.LayoutStep.Refused) return "refused: " + why + " (" + bot.LastChainWhy + ")"; sim.Tick(); }
                if (last != PlanBot.LayoutStep.Done) return $"not done: {last} {why}";
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int blocks = sim.State.PileByItem[sim.State.ItemIndex("block")] - pile0;
                if (Standing(sim, "mine").Count() != 1 || Standing(sim, "mason").Count() != 1) return $"{Standing(sim, "mine").Count()} mines, {Standing(sim, "mason").Count()} masons";
                string ls = string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(110, l.Length))));
                if (blocks < 8) return $"{blocks} blocks in 150 s: mine {Stall(sim, "mine")}, mason {Stall(sim, "mason")}; {ls}";
                return null;
            }),
            // FTT-397, after FTT-376 (one mine feeds one of each of its users, the node speeds read from the recipes): the first chain's one mine gives what
            // the mason's recipe takes, so no second mine is ordered (the bot reads both from the rows and the ground, PlanNextMine), and the blocks keep
            // coming at the first rate. Before (design, 24 Nov): three mines a mason, one by one.
            ("economy stone-chain-one-mine-is-enough", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 1500, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int block = sim.Content.Tables.Items.Find("block"), at = sim.State.ItemIndex("block"); var root = PlanBot.PlanChain(sim, block, 1); string why = ""; float first = 0, all; int mines0 = 0;
                // one step a second, waiting 100 s after each whole mine so the two rates are read from blocks in the pile
                int Blocks(int secs) { int b = sim.State.PileByItem[at]; for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } return sim.State.PileByItem[at] - b; }
                bool Lay(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); if (t % 20 == 0 && bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why) == PlanBot.LayoutStep.Done) return true; sim.Tick(); } return false; }
                if (!Lay(90)) return "the scene is wrong: first chain " + why;
                mines0 = Standing(sim, "mine").Count(); Blocks(40); first = Blocks(60);
                int more = 0; while (more < 4 && Lay(40)) more++;
                string end = why + " / " + bot.LastChainWhy; Blocks(60); all = Blocks(60);
                string got = $"{mines0} mine {first:0} blocks a minute, {Standing(sim, "mine").Count()} mines {all:0}; phase {sim.State.Clock.Phase}; mines {Stall(sim, "mine")}; mason {Stall(sim, "mason")}; end: {end}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]") || l.StartsWith("[red]")).Skip(6).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                Console.WriteLine("     " + got);
                // no mine more, and what the one gives holds (a tenth for the belts' fill)
                return mines0 == 1 && Standing(sim, "mine").Count() == 1 && first > 0 && all >= 0.9f * first ? null : got;
            }),
            // Guard, round 90, towers alone, seed 15: the order for a mine was taken (the hero still had to walk there), the chain read as whole and the same mine
            // was ordered again with belts of its own, six times. A mine of the chain that does not stand yet: no other is planned, that one is ordered again.
            // FTT-397, after FTT-376: one mine is the whole chain now, so that one is taken away (it was the second, laid for the mason's share).
            ("economy stone-chain-waits-for-a-mine-not-built-yet", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 1500, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);   // the arrow workshop barred (card bot-storage)
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = "";
                bool Lay(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { bot.Step(); if (t % 20 == 0 && bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why) == PlanBot.LayoutStep.Done) return true; sim.Tick(); } return false; }
                if (!Lay(60)) return "the scene is wrong: " + why;
                var second = Standing(sim, "mine").OrderBy(m => m.id).Last(); sim.Apply(new Remove(second.id));
                for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int before = Standing(sim, "mine").Count(), belts = 0, after = 0; for (int q = 0; q < sim.World.BeltPieces.High; q++) if (sim.World.BeltPieces.IsAlive(q)) belts++;
                Lay(30);
                for (int q = 0; q < sim.World.BeltPieces.High; q++) if (sim.World.BeltPieces.IsAlive(q)) after++;
                string got = $"belt tiles {belts} to {after}, mines {before} to {Standing(sim, "mine").Count()}; {why} / {bot.LastChainWhy}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).TakeLast(4).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                Console.WriteLine("     " + got);
                if (after > belts) return got;
                // FTT-397: the chain orders a missing piece again once it has been missing 60 s (by day), then the hero walks there and builds it
                Lay(120); return Standing(sim, "mine").Any(m => Vec2.Dist(m.at, second.at) < 0.1f) ? null : "the mine was not ordered again: " + got;
            }),
            // Guard, round 90: by day 3 every free way to the fire is closed by the bot's own belts and the chain found none in 16 games. It joins a belt that
            // leads only to the fire, from the side; blocks still reach the pile, and the belt's own goods too.
            ("economy stone-chain-joins-a-base-belt", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                // a camp to the fire from the east, its belt rings the fire's east and south side
                var ring = new PlaceBelt(new List<Vec2> { new Vec2(8.5f, 12.5f), new Vec2(8.5f, -3.5f), new Vec2(3.5f, -3.5f) });
                var r = sim.Apply(ring); string rr = r.Reason ?? "ok";
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = ""; var last = PlanBot.LayoutStep.Waiting; int at = sim.State.PileByItem[sim.State.ItemIndex("block")];
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); sim.Tick(); if (last == PlanBot.LayoutStep.Refused) return $"refused: {why} ({bot.LastChainWhy}), ring {rr}"; }
                if (last != PlanBot.LayoutStep.Done) return $"not done: {last} {why}, ring {rr}";
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int blocks = sim.State.PileByItem[sim.State.ItemIndex("block")] - at;
                return blocks >= 8 ? null : $"{blocks} blocks in 150 s; mine {Stall(sim, "mine")} mason {Stall(sim, "mason")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(100, l.Length))));
            }),
            // Guard, round 90, 5 games of 8: the mason was "blocked" for a moment after the trees for it began to fall, the plan was dropped and a lone mine
            // stood. Something in the way for 12 s after the mine lies: the chain waits for it and is laid whole.
            ("economy stone-chain-waits-for-a-blocked-piece", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); string why = ""; var last = PlanBot.LayoutStep.Waiting; int blocker = 0, until = 0; bool refused = false;
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++)
                {
                    bot.Step();
                    if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why);
                    if (last == PlanBot.LayoutStep.Refused) refused = true;
                    // once the mine is ordered something is put where the mason goes, for 12 s
                    if (blocker == 0 && bot.Log.Any(l => l.Contains("lays mine")) && bot.ChainPieceAt("mason") is Vec2 m) { var r = sim.Apply(new PlaceBuilding("palisade", m, 0)); r = r.Ok ? r : sim.Apply(new PlaceBuilding("arrow_tower", m + new Vec2(0.5f, 0.5f), 0)); blocker = r.Id == 0 ? -1 : r.Id; until = t + 12 * SimTime.TicksPerSecond; }
                    if (blocker > 0 && t == until) { sim.Apply(new Remove(blocker)); blocker = -2; }
                    sim.Tick();
                }
                if (blocker != -2 && blocker != 0) return $"the scene is wrong: nothing could be put on the mason's ground ({blocker})";
                if (blocker == 0) return "the scene is wrong: the mine was never ordered";
                if (Standing(sim, "mine").Count() != 1) return $"{Standing(sim, "mine").Count()} mines at {At(Standing(sim, "mine"))}, one wanted";
                return last == PlanBot.LayoutStep.Done ? null : $"{(refused ? "refused" : "not done")}: {last} {why}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(80, l.Length))));
            }),
            // Round 90, 5 games of 8: a tree stood on the mason's ground that the plan did not list (how it came is not known), and the chain stopped on it for
            // good. A tree on its ground no camp needs is felled whether the plan listed it or not (here the plan's list is emptied).
            ("economy stone-chain-fells-an-unlisted-tree", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                // the near quarries to the east are taken away, so the chain goes to one among trees
                var nodes = (JArray)mj["nodes"]!; foreach (var n in nodes.Where(n => (string)n["kind"]! == "quarry" && (float)n["pos"]![0]! > 15 && (float)n["pos"]![1]! < 20 && (float)n["pos"]![1]! != 9f).ToList()) n.Remove();
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var w = sim.World;
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "combiner" }, Scorer = (_, _) => 0 });   // no arrow workshop: it starts once the chain stands (FTT-116) bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1);
                if (bot.ChainRoom(root, PlanBot.ChainEnd.Pile) == 0) return "no plan: " + bot.LastChainWhy;
                var at = bot.ChainPieceAt("mason"); bot.ChainForgetTrees();
                int inWay = at is Vec2 m ? sim.PlacementBlockers(sim.Content.Tables.FindBuilding("mason"), m).Count(b => b.Kind == "tree") : 0;
                if (inWay == 0) return $"the scene is wrong: no tree on the mason's ground {at}";
                string why = ""; var last = PlanBot.LayoutStep.Waiting;
                bool Stands() => bot.Facts().Any(f => f.Name == "need:stone" && f.Value == 1);   // the bot's own goods watch may lay its last piece (FTT-116)
                for (int t = 0; t < 150 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) { if (Stands()) last = PlanBot.LayoutStep.Done; else last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); } sim.Tick(); }
                if (Standing(sim, "mine").Count() != 1) return $"{Standing(sim, "mine").Count()} mines at {At(Standing(sim, "mine"))}, one wanted; {why}; " + string.Join("; ", bot.Log.Where(l => l.Contains("mine")).Select(l => l.Substring(0, Math.Min(90, l.Length))));
                return last == PlanBot.LayoutStep.Done ? null : $"{last}: {why}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:stone]")).Select(l => l.Substring(0, Math.Min(80, l.Length))));
            }),
            // Round 90, seed 3, day 6 with the stone chain: need:damage ordered 46 volleys in turn on the mine's belt ("the line gives 300") and the goods watch
            // took them down again, wood 1,874 at nightfall 6 to 33 at nightfall 7. The stone belt is no line: with the chain standing and the towers asked all day none goes on it.
            ("need:damage never-on-the-stone-belt", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 4000, ["plank"] = 400 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); bool chain = false;
                PlanBot? bot = null; bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast", "mine", "mason" }, Scorer = (b, c) => c == "need:damage" && chain ? 5 : 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var root = PlanBot.PlanChain(sim, sim.Content.Tables.Items.Find("block"), 1); var last = PlanBot.LayoutStep.Waiting; string why = "";
                for (int t = 0; t < 120 * SimTime.TicksPerSecond && last != PlanBot.LayoutStep.Done; t++) { bot.Step(); if (t % 20 == 0) last = bot.LayChain("need:stone", root, PlanBot.ChainEnd.Pile, out why); sim.Tick(); }
                if (last != PlanBot.LayoutStep.Done) return "the scene is wrong: the chain is " + last + " " + why;
                chain = true; for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int mine = Standing(sim, "mine").First().id;
                if (PlanBot.LinesOf(sim).Any(l => l.Makers.Contains(mine))) return "the mine counts as a tower line's maker";
                var wrong = bot.Log.Where(l => l.StartsWith("[red]") && l.Contains("wrong item")).ToList();
                return wrong.Count == 0 ? null : $"{wrong.Count} towers on the stone belt: {wrong[0]}";
            }),
            // Round 90, towers alone, to night 8: a maker that gives onto a belt stone runs along left a line with no tile of its own, and the tower spots threw on it.
            ("need:damage a-line-with-no-tile-left", set =>
            {
                foreach (float cx in new[] { 8f })
                {
                    var s = new Scene(); s.Grove(new Vec2(6, 12), 3); s.Pile["wood"] = 400; s.Pile["plank"] = 50; s.Quarries.Add(new Vec2(18, 6)); s.Night1.Add(("runner", 60));
                    s.Buildings.Add(("mine", new Vec2(18, 6), 0)); s.Buildings.Add(("lumber_camp", new Vec2(cx, 8), 0));
                    s.Belts.Add(new List<Vec2> { new Vec2(16.5f, 6.5f), new Vec2(6.5f, 6.5f), new Vec2(6.5f, 0.5f), new Vec2(3.5f, 0.5f) });
                    var sim = s.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => c == "need:damage" ? 1 : 0 });
                    int empty = 0; for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (t % 100 == 0) empty = Math.Max(empty, PlanBot.LinesOf(sim).Count(l => l.Cells.Count == 0)); }
                    string got = $"{empty} lines with no tile, {PlanBot.LinesOf(sim).Count} lines, mine {Stall(sim, "mine")}, camp {Stall(sim, "lumber_camp")}"; Console.WriteLine("     " + got);
                    if (empty > 0) return got;
                }
                return null;
            }),
            // His "the unloader floods the belt when the attack comes" (design, 24 Nov): a full pile, an empty line, dusk: the towers fill from the pile, the unloader
            // rests by day and once they are full, and while the pile is under 100; nothing is laid while all are full.
            ("economy unloader-fills-a-short-line", set =>
            {
                string? Run1(int wood, bool empty, out string got)
                {
                    var scene = FullLine(wood); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    scene.Night1.Add(("runner", 2)); scene.Rift = new Vec2(2, -58);
                    var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); int at = sim.State.ItemIndex("wood");
                    // 26 Nov (FTT-168): full and empty are shares of the tower's store (rules 119 and the 30 shot stores), not 100 typed
                    int Max(int q) => sim.World.StoreOf(sim.State.Buildings.Items[q], sim.Content.Tables.Buildings[sim.State.Buildings.Items[q].Kind], wi);
                    void Shots(float share) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[wi] = (int)(Max(q) * share); }
                    int[] Held() => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); return sim.World.Buildings.items[q].Shots[wi] * 100 / Math.Max(1, Max(q)); }).ToArray();
                    int byDay = 0, dark = 0, filled = -1, low = 9999;
                    for (int t = 0; t < 700 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++)
                    {
                        if (sim.State.Clock.Phase == Phase.Day) { Shots(1); if (Standing(sim, "unloader").Any()) byDay++; }
                        else if (dark++ == 0) { Shots(empty ? 0.6f : 1); foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true)); }   // the camp rests, so what comes is the pile's
                        bot.Step(); bot.Credit.Observe(sim.Tick());
                        low = Math.Min(low, (int)sim.State.PileByItem[at]);
                        if (dark > 0 && filled < 0 && Held().All(h => h >= 90)) filled = dark / 20;
                    }
                    got = $"wood {wood}, empty {empty}: unloaders {Standing(sim, "unloader").Count()} (by day {byDay}), all full after {filled} s of dark ({dark / 20} s), held {string.Join(" ", Held())}, pile lowest {low}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]")).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastUnloadWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("unloader")).TakeLast(2));
                    Console.WriteLine("     " + got);
                    return null;
                }
                Run1(900, true, out var a); Run1(900, false, out var b); Run1(0, true, out var c);
                if (a.Contains("unloaders 0") || a.Contains("after -1")) return a;
                if (!a.Contains("by day 0")) return "it stood by day: " + a;
                if (!b.Contains("unloaders 0")) return "laid with every tower full: " + b;
                return c.Contains("unloaders 0") ? null : "laid with a low pile: " + c;
            }),
            // Round 91, night 8: a camp's trees grow back a quarter as fast in winter (nights 7 to 9 by seasons.json), its wood falls from 50 to about 20 a minute, and
            // need:income stayed shut on days 5 and 6 with 649 to 1,280 wood in the pile. With the pile full it opens on the days before a season whose wood is less
            // than what the camps make now, and shuts again when the next season's wood is made up or no season comes near.
            ("need:income camps-before-the-winter", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"); var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 1500, ["plank"] = 100 }; mj["startLevel"] = 3;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); PlanBot? bot = null; bool may = false;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp" }, Scorer = (b, c) => c == "need:income" && (may || Acts(bot!, c) < 5) ? 1 : 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                var said = new SortedDictionary<int, int>(); var facts = new SortedDictionary<int, string>(); float now5 = 0, next5 = 0;
                for (int t = 0; t < 3600 * 20 && sim.State.Clock.Day < 8; t++)
                {
                    if (t % 20 == 0 && sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight());
                    if (t % 20 == 0) sim.Apply(new DebugFireImmortal(true));
                    if (t % 20 == 0 && sim.State.PileByItem[sim.State.ItemIndex("wood")] < 1200) sim.Apply(new DebugGive("wood", 300));
                    may = sim.State.Clock.Day >= 5; bot.Step(); sim.Tick();
                    if (t % 100 == 0 && sim.State.Clock.Phase == Phase.Day && sim.State.Clock.SecondsLeftInPhase > 60) said[sim.State.Clock.Day] = Math.Max(said.GetValueOrDefault(sim.State.Clock.Day), bot.SpotsLeft("need:income"));
                    if (t % 100 == 0 && sim.State.Clock.Day is 4 or 5 or 6 or 7) { var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value); facts[sim.State.Clock.Day] = $"{f["wood:rate:now"]:0}/{f["wood:rate:next"]:0}"; if (sim.State.Clock.Day == 5 && now5 == 0) { now5 = f["wood:rate:now"]; next5 = f["wood:rate:next"]; } }
                }
                string got = "offered by day " + string.Join(" ", said.Select(k => $"{k.Key}:{k.Value}")) + ", wood now/next " + string.Join(" ", facts.Select(k => $"{k.Key}:{k.Value}")) + $", camps {Standing(sim, "lumber_camp").Count()}, acts " + Acts(bot, "need:income") + " | " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:income]")).Select(l => l.Substring(0, Math.Min(60, l.Length)))) + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("need:income")).TakeLast(2));
                Console.WriteLine("     " + got);
                if (!(next5 < now5) || now5 <= 0) return "the scene is wrong: " + got;
                // FTT-397: the first five camps are the opening (the scorer allows them any day); on their trees (rules 146) the safe spots lie further
                // out and the opening runs into day 2 or 3, so only the acts after it (Acts, as the scorer counts) count: none on days 2 to 4 or 7 to 8, some on days 5 and 6
                int On(int from, int to) => bot.Log.Where(l => l.StartsWith("[need:income]")).Skip(5).Count(l => Enumerable.Range(from, to - from + 1).Any(d => l.Contains($"day {d} ")));
                // the winter's wood is made up to what day 5's camps make, then it stops
                return On(5, 6) > 0 && On(2, 4) == 0 && On(7, 8) == 0 && Standing(sim, "lumber_camp").Count() > 2 ? null : got;
            }),
            // His stone arrows through the cache (26 Nov, card bot-storage A1): three arrow towers on one wood line, stone in the ground near the base. The bot
            // builds the workshop by itself: a mine, the combiner fed with the pile's wood by an unloader, its arrows into a storehouse of their own, a belt
            // out of the storehouse onto the line. The towers get stone arrows, none go to the fire, no wrong goods reach a tower, and once the towers are
            // full the storehouse keeps what is made.
            ("economy arrows-through-the-storehouse", set =>
            {
                var s = OpenLine(900); s.Pile["plank"] = 200; s.Pile["block"] = 20; s.Rift = new Vec2(2, -58); s.Walls.Clear(); s.Options = new SimOptions { HeroDoesNotAttack = true };
                foreach (var q in new[] { new Vec2(-16, 8), new Vec2(10, 10), new Vec2(18, 4) }) s.Quarries.Add(q);
                s.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -19.5f) }; float y = -19.5f;
                foreach (float ty in new[] { -19.5f, -23.5f, -27.5f }) { s.Buildings.Add(("belt_junction", new Vec2(-4.5f, ty), 0)); s.Buildings.Add(("arrow_tower", new Vec2(-3, ty + 0.5f), 0)); if (ty != y) s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, y), new Vec2(-4.5f, ty) }); y = ty; }
                var sim = s.Make(set); var T = sim.Content.Tables; int wi = T.Items.Find("wood"), ai = T.Items.Find("stone_arrow");
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader", "belt_filter" }, Scorer = (_, _) => 0 });   // FTT-397: the filter on the maker's out belt
                bool shoot = true;   // the towers use their wood every 10 s, as in a fight, so the line moves
                void Go(int secs) { for (int t = 0; t < secs * SimTime.TicksPerSecond; t++) { if (t % 20 == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); } if (shoot && sim.TickCount % 200 == 0) FillTowers(sim, wi, 0); bot.Step(); sim.Tick(); } }
                (int w, int a)[] Held() => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); var b = sim.World.Buildings.items[q]; return (b.Shots[wi], b.Shots[ai]); }).ToArray();
                int half = T.Buildings[T.FindBuilding("arrow_tower")].FeedByItem[ai].StoreMax / 2;
                int secs = 0; for (; secs < 900 && (Held().Length != 3 || Held().Any(h => h.a < half)); secs += 5) Go(5);
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[ai] : 0);
                string got() => $"after {secs} s: held " + string.Join(" ", Held().Select(h => $"w{h.w}/a{h.a}")) + $", storehouse {Stock()} arrows, fire's share {sim.World.FireShare(ai)}; mine {Stall(sim, "mine")}, unloader {Stall(sim, "unloader")}, combiner {Stall(sim, "combiner")}, storehouse {Stall(sim, "storehouse")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(6).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("arrows")).Select(l => l.Substring(l.IndexOf("arrows"))).Distinct().Take(8));
                Console.WriteLine("     " + got());
                foreach (var kind in new[] { "mine", "unloader", "combiner", "storehouse" }) if (!Standing(sim, kind).Any()) return $"no {kind}: " + got();
                if (Held().Length != 3 || Held().Any(h => h.a == 0)) return "a tower has no stone arrows: " + got();
                if (sim.World.FireShare(ai) > 0) return "stone arrows went to the fire: " + got();
                if (PlanBot.WrongRoutes(sim).Count > 0) return "a wrong route: " + got();
                // the towers are full: what the combiner makes now stays in the storehouse
                shoot = false; Go(90); Console.WriteLine("     then: " + got());
                return Stock() > 0 ? null : "the storehouse keeps nothing with the towers full: " + got();
            }),
            // His iron arrows (26 Nov, card bot-iron-arrows, left from FTT-116): on the abbey at fire level 3 with iron in the pile, the arrow workshop
            // the bot builds for stone arrows is also handed the pile's iron, so its maker makes iron arrows (it takes the better recipe whose inputs are
            // all there) and they reach a tower by the workshop's line.
            ("economy iron-arrows-reach-a-tower", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300, ["iron"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader", "belt_filter" }, Scorer = (_, _) => 0 });   // FTT-397: the filter on the maker's out belt
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int ia = sim.State.ItemIndex("iron_arrow"), sa = sim.State.ItemIndex("stone_arrow");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(3));
                int Held(int item) => Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Shots[item] : 0);
                int most = 0, stoneMost = 0, secs = 0;
                for (; secs < 900 && most == 0; secs++)
                    for (int t = 0; t < SimTime.TicksPerSecond; t++)
                    {
                        if (t == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); }
                        bot.Step(); sim.Tick();
                        if (t == 0) { most = Math.Max(most, Held(ia)); stoneMost = Math.Max(stoneMost, Held(sa)); }
                    }
                string got = $"after {secs} s: iron arrow shots in towers {most}, stone arrow shots {stoneMost}, fire share iron arrows {sim.World.FireShare(ia)} stone arrows {sim.World.FireShare(sa)}, iron in the pile {sim.State.PileByItem[sim.State.ItemIndex("iron")]:0}; combiner {Stall(sim, "combiner")}, unloader {Stall(sim, "unloader")}, mine {Stall(sim, "mine")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(6).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("arrows")).Select(l => l.Substring(l.IndexOf("arrows"))).Distinct().Take(4)) + " why " + bot.LastArrowsWhy;
                Console.WriteLine("     " + got);
                if (!Standing(sim, "combiner").Any()) return "no workshop: " + got;
                if (PlanBot.WrongRoutes(sim).Count > 0) return "a wrong route: " + got;
                return most > 0 ? null : got;
            }),
            // The workshop's arrows go to towers, not into the fire (26 Nov, card arrows-to-towers, found on FTT-201): on the abbey the workshop joined
            // the start belt, which ends at the fire, and 757 stone arrows of 900 s fed the fire. Red before (468 in 600 s), green with the belt into a tower.
            ("economy workshop-arrows-not-into-the-fire", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                PlanBot? bot = null; bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "combiner", "storehouse", "unloader" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 3 ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int sa = sim.State.ItemIndex("stone_arrow"), wi = sim.Content.Tables.Items.Find("wood");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(2));
                int Held() => Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Shots[sa] : 0);
                int most = 0;
                for (int secs = 0; secs < 600; secs++)
                    for (int t = 0; t < SimTime.TicksPerSecond; t++)
                    {
                        if (t == 0) { if (sim.State.Clock.Phase != Phase.Day) sim.Apply(new DebugSkipNight()); sim.Apply(new DebugFireImmortal(true)); if (secs % 10 == 0) FillTowers(sim, wi, 0); }
                        bot.Step(); sim.Tick();
                        if (t == 0) most = Math.Max(most, Held());
                    }
                int fire = sim.World.FireShare(sa), stored = Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[sa] : 0);
                string got = $"stone arrows into the fire {fire}, most held by towers {most} shots, in storehouses {stored}; combiner {Stall(sim, "combiner")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[arrows]")).TakeLast(4).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastArrowsWhy;
                Console.WriteLine("     " + got);
                if (!Standing(sim, "combiner").Any()) return "no workshop: " + got;
                if (most == 0) return "no stone arrows in a tower: " + got;
                return fire <= 10 ? null : got;
            }),
            // His overflow rule at the end of a tower line (arrow chain, 24 Nov): a line of full towers stands still, the camp stops, nothing passes. With the outlet
            // the surplus reaches the pile; a tower that empties is fed first and is full again, the others not left short.
            ("economy outlet-at-the-end-of-a-line", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };   // the camp's belt feeds the towers only
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"), at = sim.State.ItemIndex("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                for (int i = 0; i < 100 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int before = sim.State.PileByItem[at]; Go(40); int came = sim.State.PileByItem[at] - before;
                string got = $"wood into the pile in 40 s {came}; camp {Stall(sim, "lumber_camp")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(2));
                Console.WriteLine("     " + got);
                if (came < 15) return got;
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = StoreOfSlot(sim, q, wi) * 4 / 10;
                int p0 = sim.State.PileByItem[at]; Go(60);
                var held = Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); return sim.World.Buildings.items[q].Shots[wi]; }).ToArray();
                bool allFull = Standing(sim, "arrow_tower").All(x => sim.World.Buildings.TryResolve(x.id, out int q) && TowerFull(sim, q, wi));
                return allFull ? null : $"towers not filled first: {string.Join(" ", held)} after 60 s, {sim.State.PileByItem[at] - p0} wood to the pile; " + got;
            }),
            // His "also send to storage if overflow" (26 Nov, card bot-storage A2): a line of full towers whose camp stands full ends through an overflow into a
            // storehouse of its own good, beside its end, not into the fire. Its tower is fed first; what is left fills the storehouse, the fire's share stays.
            ("economy outlet-into-a-storehouse", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "storehouse" }, Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[wi] : 0);
                for (int i = 0; i < 120 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int fire0 = sim.World.FireShare(wi); Go(40);
                string got() => $"storehouses {Standing(sim, "storehouse").Count()} holding {Stock()} wood, fire's share {fire0} to {sim.World.FireShare(wi)}; camp {Stall(sim, "lumber_camp")}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(110, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(2));
                Console.WriteLine("     " + got());
                if (Stock() < 15 || sim.World.FireShare(wi) > fire0) return got();
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = StoreOfSlot(sim, q, wi) * 4 / 10;
                Go(60);
                bool allFull = Standing(sim, "arrow_tower").All(x => sim.World.Buildings.TryResolve(x.id, out int q) && TowerFull(sim, q, wi));
                return allFull ? null : "towers not filled first: " + got();
            }),
            // His "unloader for the winter" (26 Nov, card bot-storage-rest A3): the storehouse at a line's end is the line's winter reserve. By summer it
            // only fills (it gives nothing); its belt out is laid into the line by day; in the coldest season's dark, with towers short, it gives them its
            // stock, and the fire's unloader is not laid for the towers it serves.
            ("economy storehouse-feeds-the-line-in-winter", set =>
            {
                var scene = FullLine(900); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "storehouse", "unloader" }, Scorer = (_, _) => 0 });
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                int Stock() => Standing(sim, "storehouse").Sum(x => sim.World.Buildings.TryResolve(x.id, out int q) ? sim.World.Buildings.items[q].Stock[wi] : 0);
                int Max(int q) => sim.World.StoreOf(sim.State.Buildings.Items[q], sim.Content.Tables.Buildings[sim.State.Buildings.Items[q].Kind], wi);
                string got() => $"storehouse holds {Stock()}, unloaders {Standing(sim, "unloader").Count()}, day {sim.State.Clock.Day} {sim.State.Clock.Phase} season {sim.State.Clock.SeasonIndex}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]") || (l.StartsWith("[outlet]") && l.Contains("gives what"))).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " why " + bot.LastUnloadWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("unloader")).TakeLast(2));
                // summer by day: the storehouse fills, and its belt into the line is laid but gives nothing
                for (int i = 0; i < 170 && sim.State.Clock.Phase == Phase.Day && !(Stock() >= 30 && bot.Log.Any(l => l.StartsWith("[unloader]") && l.Contains("storehouse"))); i++) Go(1);
                Console.WriteLine("     summer: " + got());
                if (Stock() < 30 || !bot.Log.Any(l => l.StartsWith("[unloader]") && l.Contains("storehouse"))) return "no reserve laid by day: " + got();
                int kept = Stock(); Go(20);
                if (Stock() < kept) return $"the reserve gave in summer ({kept} to {Stock()}): " + got();
                // winter dark, towers at 40 percent, the camp at rest: what reaches them is the storehouse's
                string cold = sim.Content.Calendar.Seasons.OrderBy(s => s.RegrowMultiplier).First().Name;
                void Winter() { if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night")); sim.Apply(new DebugSetSeason(cold)); }   // a night with no monster ends at once: held by hand
                Winter();
                foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true));
                foreach (var x in Standing(sim, "arrow_tower")) if (sim.World.Buildings.TryResolve(x.id, out int q)) sim.World.Buildings.items[q].Shots[wi] = Max(q) * 4 / 10;
                kept = Stock(); for (int i = 0; i < 40; i++) { Winter(); Go(1); }
                Console.WriteLine("     winter: " + got());
                if (Stock() >= kept) return $"the reserve gave nothing in winter ({kept} to {Stock()}): " + got();
                if (Standing(sim, "unloader").Any()) return "the fire's unloader was laid for towers the storehouse serves: " + got();
                return null;
            }),
            // Probe, round 91: 11 of 18 line ends were closed by the bot's own belts and open with one to three bridges. A running belt rings the line's end: the outlet
            // rides over it, the surplus reaches the pile and the ring's own goods stay on it (no item of the line on the ring, none of the ring's on the outlet).
            ("economy outlet-rides-over-a-belt", set =>
            {
                var scene = FullLine(400); scene.Pile["plank"] = 60; scene.Walls.Clear(); scene.Belts.RemoveAt(2); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                scene.Buildings.RemoveAll(b => b.kind == "belt_overflow"); scene.Belts[1] = new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-4.5f, -3.5f), new Vec2(-4.5f, -9.5f) }; scene.Belts.RemoveAt(0);
                scene.Belts.Add(new List<Vec2> { new Vec2(-5.5f, -5.5f), new Vec2(-6.5f, -5.5f), new Vec2(-6.5f, -22.5f), new Vec2(1.5f, -22.5f), new Vec2(1.5f, -5.5f), new Vec2(-3.5f, -5.5f) });   // a belt all the way round it
                var sim = scene.Make(set); int wi = sim.Content.Tables.Items.Find("wood"), at = sim.State.ItemIndex("wood"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Exclude = new HashSet<string> { "storehouse" }, Scorer = (_, _) => 0 });   // the end into a storehouse barred: this is the way to the base over bridges (card bot-storage)
                void Go(int s) { for (int t = 0; t < s * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); } }
                for (int i = 0; i < 110 && !bot.Log.Any(l => l.StartsWith("[outlet]") && l.Contains("gives what")); i++) Go(1);
                int before = sim.State.PileByItem[at]; Go(60); int came = sim.State.PileByItem[at] - before; int bridges = 0; for (int c = 0; c < sim.World.Grid.CellCount; c++) if (sim.World.BridgeOn(c) >= 0) bridges++;
                string got = $"wood into the pile in 60 s {came}, bridges {bridges}, wrong routes {PlanBot.WrongRoutes(sim).Count}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[outlet]")).Select(l => l.Substring(0, Math.Min(90, l.Length)))) + " why " + bot.LastOutletWhy + " " + string.Join("; ", bot.Skipped.Where(l => l.Contains("outlet")).TakeLast(1));
                Console.WriteLine("     " + got);
                return came >= 20 && bridges > 0 && PlanBot.WrongRoutes(sim).Count == 0 ? null : got;
            }),
            // Design, 24 Nov (the arrow chain through the pile): the unloader gives its line's towers the best ammunition the pile holds, by the rows' damage an item;
            // wood when there is none or it has run out, and no arrow is sent to a tower that is full of them.
            ("economy unloader-gives-the-best-ammunition", set =>
            {
                string Run1(int arrows, out int[] held, out int[] wood, out int left)
                {
                    var scene = FullLine(900); scene.Pile["plank"] = 60; if (arrows > 0) scene.Pile["stone_arrow"] = arrows; scene.Walls.Clear(); scene.Options = new SimOptions { HeroDoesNotAttack = true };
                    scene.Night1.Add(("runner", 2)); scene.Rift = new Vec2(2, -58);
                    var sim = scene.Make(set); var T = sim.Content.Tables; int wi = T.Items.Find("wood"), ai = T.Items.Find("stone_arrow"); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 });
                    bool dark = false;
                    for (int t = 0; t < 700 * SimTime.TicksPerSecond && !(dark && sim.State.Clock.Phase == Phase.Day); t++)
                    {
                        // 26 Nov (FTT-168): shares of the tower's store (stores went 100 to 30 shots), read back as a hundredth of it
                        if (sim.State.Clock.Phase == Phase.Day) { for (int q = 0; q < sim.State.Buildings.High; q++) if (sim.State.Buildings.IsAlive(q) && sim.State.IsTower(sim.State.Buildings.Items[q])) sim.State.Buildings.Items[q].Shots[wi] = sim.World.StoreOf(sim.State.Buildings.Items[q], T.Buildings[sim.State.Buildings.Items[q].Kind], wi) * 6 / 10; }
                        else if (!dark) { dark = true; foreach (var m in Standing(sim, "lumber_camp").ToList()) sim.Apply(new SetPaused(m.id, true)); }
                        bot.Step(); bot.Credit.Observe(sim.Tick());
                    }
                    int[] Of(int item) => Standing(sim, "arrow_tower").Select(x => { sim.World.Buildings.TryResolve(x.id, out int q); var b = sim.World.Buildings.items[q]; return b.Shots[item] * 100 / Math.Max(1, sim.World.StoreOf(b, T.Buildings[b.Kind], item)); }).ToArray();
                    held = Of(ai); wood = Of(wi); left = (int)sim.State.PileByItem[sim.State.ItemIndex("stone_arrow")];
                    string got = $"arrows in the pile {arrows}: towers hold arrows {string.Join(" ", held)} wood {string.Join(" ", wood)}, left {left}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[unloader]") && !l.Contains("lays")).Select(l => l.Substring(0, Math.Min(110, l.Length))));
                    Console.WriteLine("     " + got); return got;
                }
                string a = Run1(200, out var ha, out var wa, out int la), b = Run1(0, out var hb, out var wb, out _), c = Run1(8, out var hc, out var wc, out int lc);
                if (ha.Sum() < 60) return "the best in the pile is not given: " + a;
                // 26 Nov (FTT-168): with 30 shot stores the night empties a tower faster than one unloader refills it, so "wood as before" is the
                // unloader giving wood (its own line says so), not a tower found nine tenths full at dawn
                if (hb.Any(h => h > 0) || !b.Contains("gives wood")) return "no arrows: wood as before, " + b;
                return lc == 0 && hc.Sum() > 0 && (wc.Any(w => w >= 90) || c.Contains("gives wood")) ? null : "arrows run out, then wood: " + c;
            }),
            // For fight's catapult lane: each source is a mine the rules take, its stone leaves by the tile and way it says (a belt laid there carries stone), no source
            // stands on a mine already there, and one says why at fire level 1.
            ("economy stone-sources-for-a-lane", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"); var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 900, ["plank"] = 60 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, _) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (bot.StoneSources(new Vec2(0, 0)).Count > 0 || bot.LastStoneWhy == "") return "offered at fire level 1";
                sim.Apply(new DebugSetCoreLevel(2)); for (int t = 0; t < 3 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var l = bot.StoneSources(new Vec2(20, 0), 6); if (l.Count == 0) return "none: " + bot.LastStoneWhy;
                var s = l[0]; int item = sim.Content.Tables.Items.Find("stone");
                var r = sim.Apply(new PlaceBuilding("mine", s.Mine, s.Rotation)); if (!r.Ok) return $"the mine at ({s.Mine.x:0.#},{s.Mine.y:0.#}): {r.Reason}";
                var b = sim.Apply(new PlaceBelt(new List<Vec2> { s.From + s.Along, s.From + s.Along * 5 })); if (!b.Ok) return $"a belt from its way out: {b.Reason}";
                bool carried = false; for (int t = 0; t < 60 * SimTime.TicksPerSecond && !carried; t++) { bot.Step(); sim.Tick(); for (int i = 0; i < sim.World.BeltItems.High; i++) carried |= sim.World.BeltItems.IsAlive(i) && sim.World.BeltItems.Item[i] == item; }
                var again = bot.StoneSources(new Vec2(20, 0), 6);
                string got = $"{l.Count} sources, first mine ({s.Mine.x:0.#},{s.Mine.y:0.#}) from ({s.From.x:0.#},{s.From.y:0.#}) along ({s.Along.x:0},{s.Along.y:0}) rate {s.Rate:0}; carried {carried}; afterwards {again.Count}"; Console.WriteLine("     " + got);
                return carried && s.Rate > 0 && again.All(x => Vec2.Dist(x.Mine, s.Mine) > 0.5f) ? null : got;
            }),
            // need:stone: at fire level 1 no; at level 2 with the price it is offered and the chain is laid to its end though the score falls after its first
            // piece; short of planks it says so and waits; barred kinds, no.
            // Card bot-iron-blast B5 (his "set things properly to have arrows coming"): on the abbey, once the fire's level opens the forge, the bot lays
            // the iron chain the rows ask (a mine on iron ore, a mine on coal, the forge) and iron reaches the pile. Read from the recipes: nothing typed.
            // FTT-397 (the lead's test for the one-port rule, rules 150): a forge one belt wide takes at one entry tile, so its two inputs share one belt.
            // By hand, as a player would: the ore belt runs straight through a junction into the forge's entry, the coal joins at the junction's side,
            // the forge's exit belt runs into the fire's west door. Iron reaches the pile: the rules can feed a two-input refiner through one port.
            ("economy forge-fed-through-one-junction", set =>
            {
                var scene = new Scene(); scene.Pile["wood"] = 200;
                var entry = new Vec2(-10.5f, 6.5f); var junction = new Vec2(-10.5f, 9.5f);
                scene.Ground.Add(("iron", new Vec2(-11, 16))); scene.Buildings.Add(("mine", new Vec2(-11, 16), 0));
                scene.Ground.Add(("coal", new Vec2(-4, 10))); scene.Buildings.Add(("mine", new Vec2(-4, 10), 0));
                scene.Buildings.Add(("belt_junction", junction, 0));
                scene.Buildings.Add(("forge", RefinerUnder(set, "forge", entry), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, 14.5f), junction });
                scene.Belts.Add(new List<Vec2> { junction, entry });
                scene.Belts.Add(new List<Vec2> { new Vec2(-5.5f, 9.5f), new Vec2(-9.5f, 9.5f) });
                var exit = RefinerExit(set, "forge", entry);
                scene.Belts.Add(new List<Vec2> { exit, new Vec2(exit.x, 1.5f), new Vec2(-3.5f, 1.5f) });
                var sim = scene.Make(set); int iron = sim.State.ItemIndex("iron"), before = sim.State.PileByItem[iron];
                for (int t = 0; t < 150 * SimTime.TicksPerSecond; t++) sim.Tick();
                int came = sim.State.PileByItem[iron] - before;
                return came > 0 ? null : $"no iron reached the pile in 150 s; forge {Stall(sim, "forge")}, mines {Stall(sim, "mine")}, junction {Stall(sim, "belt_junction")}";
            }),
            ("economy iron-chain-to-the-pile", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 400, ["block"] = 300 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "mine", "forge" }, Scorer = (_, _) => 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int iron = sim.State.ItemIndex("iron");
                for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                sim.Apply(new DebugSetCoreLevel(3));
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.PileByItem[iron] < 3; t++) { bot.Step(); sim.Tick(); }   // its first day, its night, the next morning
                string got = $"forges {Standing(sim, "forge").Count()} ({string.Join(" ", Standing(sim, "forge").Select(f => $"{f.at.x},{f.at.y} {Stall(sim, "forge")}"))}), mines {At(Standing(sim, "mine"))}, iron in the pile {sim.State.PileByItem[iron]:0}, phase {sim.State.Clock.Phase}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[iron]")).TakeLast(8).Select(l => l.Substring(0, Math.Min(120, l.Length)))) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("iron")).TakeLast(2));
                Console.WriteLine("     " + got);
                return Standing(sim, "forge").Any() && sim.State.PileByItem[iron] >= 3 ? null : got;
            }),
            ("need:stone offered-when-it-can-and-laid-to-its-end", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                (Sim sim, PlanBot bot, int before, int at2) Run(int planks, int level, bool allow)
                {
                    var mj = JObject.Parse(System.IO.File.ReadAllText(dir)); mj["startPile"] = new JObject { ["wood"] = 400, ["plank"] = planks };
                    var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string>(allow ? new[] { "lumber_camp", "arrow_tower", "mine", "mason" } : new[] { "lumber_camp", "arrow_tower" }), Scorer = (b, c) => c == "need:stone" && Acts(b, c) < 1 ? 5 : 0 });
                    bot.Live = SenseRules.LiveRifts(sim, dir);
                    for (int t = 0; t < 8 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    int before = bot.SpotsLeft("need:stone"); if (level > 1) sim.Apply(new DebugSetCoreLevel(level));
                    for (int t = 0; t < 12 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    int at2 = Acts(bot, "need:stone");
                    for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    return (sim, bot, before, at2);
                }
                string Said(PlanBot b) => string.Join("; ", b.Skipped.Where(l => l.Contains("need:stone")).TakeLast(3)) + " | " + string.Join("; ", b.Log.Where(l => l.StartsWith("[need:stone]")).TakeLast(2));
                var go = Run(60, 2, true);
                if (go.before != 0) return $"offered at fire level 1: {go.before}";
                if (!Standing(go.sim, "mine").Any() || !Standing(go.sim, "mason").Any()) return "no chain at level 2: " + Said(go.bot);
                if (!go.bot.Facts().Any(f => f.Name == "need:stone" && f.Value == 1)) return "the chain is not done: " + Said(go.bot);
                var poor = Run(4, 2, true);
                if (Standing(poor.sim, "mine").Any() || !Said(poor.bot).Contains("not_enough_plank")) return "with 4 planks: " + Said(poor.bot);
                return Run(60, 2, false) is var barred && Acts(barred.bot, "need:stone") == 0 && barred.bot.SpotsLeft("need:stone") == 0 ? null : "offered with the kinds barred";
            }),
            // His "if a tower or smtg is red for too long. It should be removed": a tower whose only line has gone goes red, is taken down, the log
            // says why; the map's own tower and a fed one stay.
            ("optimise red-tower-taken-down", set =>
            {
                var sim = Scene.Start(200).Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", RedSeconds = 20, Allow = new HashSet<string> { "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                bool cut = false; float redFact = 0;
                for (int t = 0; t < 160 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (!cut && New(sim, "arrow_tower", StartTower).Count > 0) { cut = true; foreach (var c in Standing(sim, "lumber_camp").ToList()) sim.Apply(new Remove(c.id)); for (int p = 0; p < sim.World.BeltPieces.High; p++) if (sim.World.BeltPieces.IsAlive(p)) sim.Apply(new Remove(sim.World.BeltPieces.items[p].Id)); }
                    if (t % 20 == 0) redFact = Math.Max(redFact, bot.FactsFresh().First(f => f.Name == "built:red").Value);
                }
                if (!cut) return "no tower was built: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count > 0) return $"the red tower still stands at {At(fresh)} (built:red up to {redFact:0}); " + string.Join("; ", bot.Log.TakeLast(3));
                if (!Standing(sim, "arrow_tower").Any(t => Vec2.Dist(t.at, StartTower) < 1)) return "the map's own tower was taken down";
                if (redFact < 1) return "built:red never read 1";
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("taken down") && l.Contains("no wood")) ? null : "the log does not say why: " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]")));
            }),
            ("optimise red-watch-leaves-a-working-base", set =>
            {
                var (sim, bot) = PlayNeeds(set, Scene.Start(300), (b, c) => c == "need:damage" && Acts(b, c) < 1 ? 2 : c == "need:income" ? 1 : 0, 170);
                return bot.Log.Any(l => l.StartsWith("[red]") && l.Contains("taken down")) ? string.Join("; ", bot.Log.Where(l => l.StartsWith("[red]"))) : null;
            }),
            // His "a sawmill that stands and gets no wood": it says so and mill:dry counts.
            ("need:planks dry-mill-says-so", set =>
            {
                var scene = OpenLine(100); scene.Buildings.Add(("sawmill", new Vec2(8, -3), 0));
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 90);
                float dry = bot.FactsFresh().First(f => f.Name == "mill:dry").Value;
                if (dry < 25) return $"mill:dry reads {dry:0} after 90 s with no wood";
                return bot.Skipped.Any(l => l.Contains("gets no wood")) ? null : "nothing said: " + string.Join("; ", bot.Skipped);
            }),
            // Concept learner, round 50 film (his "it starts first by laying a wall"): 110 wood at the start and no camp of the bot's own, income not offered.
            ("need:income offered-with-no-camp-of-its-own", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => 0 }); bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                int wood = sim.State.PileByItem[sim.State.ItemIndex("wood")];
                return bot.SpotsLeft("need:income") > 0 ? null : $"spots:income 0 at 5 s with {wood} wood and no camp of its own";
            }),
            // Concept learner, round 40: need:upgrade was the top need on 27 of 39 ticks with spots 6 to 8, nothing upgraded, nothing said.
            ("need:upgrade unpayable-says-why", set =>
            {
                var (sim, bot) = PlayNeeds(set, Scene.Start(0), (b, c) => c == "need:upgrade" ? 1 : 0, 40);
                int n = bot.SpotsLeft("need:upgrade");
                if (n != 0) return $"spots {n} with an empty pile";
                return bot.Skipped.Any(l => l.Contains("need:upgrade: not_enough")) ? null : "nothing said: " + string.Join("; ", bot.Skipped);
            }),
            ("need:upgrade payable-acts", set =>
            {
                var scene = Scene.Start(400); foreach (var i in new[] { "plank", "block", "stone" }) scene.Pile[i] = 200;
                var (sim, bot) = PlayNeeds(set, scene, (b, c) => c == "need:upgrade" ? 1 : 0, 40);
                return bot.Log.Any(l => l.StartsWith("[upgrade]")) ? null : "nothing upgraded: " + string.Join("; ", bot.Skipped);
            }),
            // His "1 belt per use case won't do ... merge them" (the brown spaghetti of where-towers-abbey.png): two new camps near the start camp's belt
            // join it, so the base has one belt network, not a belt per camp.
            ("optimise camps-join-one-belt", set =>
            {
                var scene = Scene.Start(200);
                scene.Grove(new Vec2(-16, 6), 3); scene.Buildings.Add(("lumber_camp", new Vec2(-12, 9), 0));
                scene.Grove(new Vec2(-16, -14), 3); scene.Buildings.Add(("lumber_camp", new Vec2(-12, -11), 0));
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 120);
                var lines = PlanBot.LinesOf(sim);
                var camps = Standing(sim, "lumber_camp").ToList();
                var lone = camps.Where(c => !lines.Any(l => l.Makers.Contains(c.id) && l.Makers.Count > 1)).ToList();
                return lone.Count == 0 ? null : $"{lines.Count} belt networks for {camps.Count} camps; camps on a belt of their own: {At(lone)}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[belts]")).Take(3));
            }),
            // Concept learner, 23 Nov, two nights: 4 of 13 camps joined to nothing at dusk 1. The abbey itself, income asked all day: every camp
            // standing at dusk sends its wood somewhere.
            ("need:income abbey-camps-all-joined-at-dusk", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (_, c) => c == "need:income" ? 2 : c == "need:damage" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 400 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var lone = Standing(sim, "lumber_camp").Where(c => { var (js, cs) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(c.id, js, cs); return js.Count == 0 && cs.Count == 0; }).ToList();
                return lone.Count == 0 ? null : $"{lone.Count} of {Standing(sim, "lumber_camp").Count()} camps joined to nothing at nightfall: {At(lone)}; " + string.Join("; ", bot.Log.Where(l => lone.Any(c => l.Contains($"({c.at.x:0},{c.at.y:0})"))).Take(6)) + " | " + string.Join("; ", bot.Skipped.TakeLast(3));
            }),
            // Concept learner, 23 Nov, night 2: 16 of 24 towers never fired, all put up on day 2 east of the road and empty 27 to 92 s. The abbey
            // over two days with the needs asked in a fixed order: at the second nightfall every tower that stood 30 s or more holds shots.
            ("need:damage abbey-day-2-towers-fed-at-nightfall", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:damage"] = 4, ["need:supply"] = 3, ["need:income"] = 2, ["need:planks"] = 1 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => b.Game.State.Clock.Day >= 2 && c == "need:damage" ? 9 : order.GetValueOrDefault(c) });   // towers mostly on day 2, as the learner's game
                bot.Live = SenseRules.LiveRifts(sim, dir);
                var stoodAt = new Dictionary<int, int>();
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Night); t++)
                {
                    bot.Step(); bot.Credit.Observe(sim.Tick());
                    if (t % 20 == 0) foreach (var tw in Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower"))) if (!stoodAt.ContainsKey(tw.id) && sim.World.Buildings.TryResolve(tw.id, out int x) && !sim.World.Buildings.items[x].Rising) stoodAt[tw.id] = t;
                }
                int now = (int)sim.TickCount;
                var empty = stoodAt.Where(kv => now - kv.Value >= 30 * SimTime.TicksPerSecond && sim.World.Buildings.TryResolve(kv.Key, out int x) && (sim.World.Buildings.items[x].Shots == null || sim.World.Buildings.items[x].Shots.Sum() == 0))
                                   .Select(kv => { sim.World.Buildings.TryResolve(kv.Key, out int x); return sim.World.Buildings.items[x].Pos; }).ToList();
                return empty.Count == 0 ? null : $"{empty.Count} of {stoodAt.Count} towers empty at the second nightfall: " + string.Join(", ", empty.Select(p => $"({p.x:0},{p.y:0})")) + " | " + string.Join("; ", bot.Log.Where(l => (l.StartsWith("[need:damage]") || l.StartsWith("[belts]") || l.StartsWith("[need:supply]")) && (l.Contains("(7,") || l.Contains("(10,") || l.Contains("lengthen") || l.Contains("(7.5") || l.Contains("(8.5"))).Take(10))+ " | " + string.Join("; ", bot.Skipped.TakeLast(3));
            }),
            // Night 2 trail: a line "lengthened" from a belt's first tile (beside its camp) laid a belt fed by nothing, and towers on it never fired.
            // A camp far from the fire, its belt to the fire; towers asked until the line grows: every new tower is fed.
            ("need:damage never-grows-from-a-belts-start", set =>
            {
                var scene = new Scene();
                scene.Grove(new Vec2(-16, -27), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -21), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, -21.5f), new Vec2(-4.5f, -21.5f), new Vec2(-4.5f, 1.5f), new Vec2(-3.5f, 1.5f) });
                scene.Pile["wood"] = 400;
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 4), 150);
                var fresh = Standing(sim, "arrow_tower").ToList();
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : $"{hungry.Count} of {fresh.Count} towers unfed: {At(hungry)}; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthen")).Take(3));
            }),
            // The concept learner: by day the hero's own work is the brain's: carry scored, he takes wood from the pile to the emptiest tower;
            // nothing scored, he gathers nothing.
            ("hero day-carry-from-the-brain", set =>
            {
                var sim = FullLine(200).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:carry" ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (!bot.Log.Any(l => l.StartsWith("[hero:carry]"))) return "carry scored by day but never done";
                var sim2 = FullLine(200).Make(set);
                var bot2 = new PlanBot(sim2, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot2.Step(); sim2.Tick(); }
                return bot2.Log.Any(l => l.StartsWith("[hero:gather]")) ? "the hero gathered with nothing scored" : null;
            }),
            // His "the optimisation one always kicking in and not depending on priority": with every need at 0, a camp with no belt still gets one.
            ("optimise belts-with-every-need-off", set =>
            {
                var scene = Scene.Start(100);
                scene.Belts.RemoveAt(0);
                var (sim, bot) = PlayNeeds(set, scene, (_, _) => 0, 60);
                var camp = Standing(sim, "lumber_camp").First();
                var (js, cs) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(camp.id, js, cs);
                return cs.Count > 0 || js.Count > 0 ? null : "the start camp is still without a belt: " + string.Join("; ", bot.Log.TakeLast(3));
            }),
            // Combined (map, 23 Nov: the rules bot's day 1 wood went before the first camp): with no camp and wood for one, a tower said yes
            // to first must not leave the first camp unpaid.
            ("build:arrow_tower+build:lumber_camp opening-keeps-camp-wood", set =>
            {
                var scene = Scene.Start(60);
                scene.Buildings.RemoveAll(b => b.kind == "lumber_camp");
                scene.Belts.RemoveAt(0);
                var (sim, bot) = Play(set, scene, Only("build:arrow_tower", "build:lumber_camp"), 60);
                return Standing(sim, "lumber_camp").Any() ? null : "no lumber camp after 60 s; pile wood " + sim.State.PileByItem[sim.State.ItemIndex("wood")] + "; " + string.Join("; ", bot.Log.TakeLast(3));
            }),
        };
        /// <summary>His "the sawmill on the line of a lumberjack to storage": one camp belted to the base, a sawmill asked: planks reach the pile, and wood still does.</summary>
        static string? MillOnStorageBelt(ContentSet set)
        {
            var scene = OpenLine(80); scene.Belts.RemoveAt(1);   // the start camp's belt to the fire only, no tower line
            // the camp further out, so its belt has room beside it (8 m of straight run)
            scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
            scene.Trees.Clear(); scene.Grove(new Vec2(-22, -7), 4);
            scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
            var sim = scene.Make(set);
            PlanBot? bot = null;
            bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" && Acts(bot!, c) < 1 ? 1 : c == "need:income" && Acts(bot!, c) < 1 ? 2 : 0 });
            int woodAtMill = -1, tMill = 0;
            for (int t = 0; t < 240 * SimTime.TicksPerSecond; t++)
            {
                bot.Step(); sim.Tick();
                if (woodAtMill < 0 && Standing(sim, "sawmill").Any(m => sim.World.Buildings.TryResolve(m.id, out int x) && !sim.World.Buildings.items[x].Rising)) { woodAtMill = sim.State.PileByItem[sim.State.ItemIndex("wood")]; tMill = t; }
            }
            if (woodAtMill < 0) return "no sawmill: " + string.Join("; ", bot.Skipped);
            int planks = sim.State.PileByItem[sim.State.ItemIndex("plank")], wood = sim.State.PileByItem[sim.State.ItemIndex("wood")];
            if (planks <= 0) return $"no planks reached the pile ({(240 * 20 - tMill) / 20} s after the sawmill stood; wood {wood})";
            // the hero no longer gathers on his own (his day work is the brain's): the wood is the camp's alone
            return wood > woodAtMill + 5 ? null : $"wood stopped reaching the pile: {woodAtMill} when the sawmill stood, {wood} {(240 * 20 - tMill) / 20} s later";
        }

        /// <summary>A copy of a folder and all below it (a content folder a test changes a row in).</summary>
        static void CopyDir(string from, string to)
        {
            if (Directory.Exists(to)) Directory.Delete(to, true);
            foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)));
        }
    }
}
