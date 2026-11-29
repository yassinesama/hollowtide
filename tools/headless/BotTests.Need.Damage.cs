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
    /// The bot tests of where a new tower stands: the road it covers, its reach, the ramps, the flat, the blast.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedDamageTests =
        {
            // His "preferable on height and cover the most walking distance of monsters": on the start line (fire to y -16.5 along x -4.5,
            // the road along x 2 from y -44), the tower goes toward the monsters' side, not by the fire.
            ("need:damage covers-the-most-road", set =>
            {
                var (sim, bot) = PlayNeeds(set, OpenLine(200), NeedTimes("need:damage", 1), 60);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                return fresh[0].at.y <= -10 ? null : $"the tower stands at ({fresh[0].at.x:0},{fresh[0].at.y:0}), by the fire, not down the line toward the road";
            }),
            // His stage 1, "wood first supply + arrow towers only": with "allow" [lumber_camp, arrow_tower], a night of runners still gets an
            // arrow tower, never the volley tower counter would ask for.
            ("need:damage stage-allows-arrow-only", set =>
            {
                var scene = OpenLine(300);
                scene.Pile["plank"] = 100;
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (Standing(sim, "volley_tower").Any()) return "a volley tower stands in stage 1";
                return New(sim, "arrow_tower", StartTower).Count == 1 ? null : "no arrow tower: " + string.Join("; ", bot.Skipped);
            }),
            // His "Build the towers at dusk maybe. That's ok" (23 Nov): a tower asked at mid dusk on a line with room holds shots when the night starts.
            ("need:damage dusk-tower-holds-shots-at-night", set =>
            {
                var sim = OpenLine(200).Make(set);
                bool ask = false; float duskStart = -1;
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (b, c) => ask && c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 1200 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++)
                {
                    if (sim.State.Clock.Phase == Phase.Dusk) { if (duskStart < 0) duskStart = sim.State.Clock.SecondsLeftInPhase; ask = sim.State.Clock.SecondsLeftInPhase <= duskStart / 2; }
                    bot.Step(); sim.Tick();
                }
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} towers at nightfall (dusk {duskStart:0} s): " + string.Join("; ", bot.Skipped);
                var w = sim.World; w.Buildings.TryResolve(fresh[0].id, out int s);
                return w.Buildings.items[s].Shots != null && w.Buildings.items[s].Shots.Sum() > 0 ? null : $"the dusk tower at {At(fresh)} holds no shots at nightfall (dusk {duskStart:0} s, rising {w.Buildings.items[s].Rising})";
            }),
            // Concept learner, 23 Nov, fault F (9 of 12 towers in a ring round the fire): with the line only round the base, the next towers
            // still each reach the road 10 m or more from the fire (the line lengthened toward the road).
            ("need:damage reach-the-road-ahead", set =>
            {
                // fault D too ("no free tile beside a line"): the line is a stub by the fire, so it must be lengthened for the towers
                var scene = OpenLine(400); scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -4.5f) };
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 4), 200);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 2) return $"{fresh.Count} towers at {At(fresh)}: " + string.Join("; ", bot.Skipped) + " | " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need")).Take(6));
                var near = fresh.Where(t => Vec2.Dist(t.at, sim.State.Hearthfire.Pos) < 10).ToList();
                if (near.Count > 0) return "towers by the fire: " + At(near);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : "unfed: " + At(hungry);
            }),
            // The bench's oddity (23 Nov: with three towers asked the third never fired, the crowd held at the map's wall): every tower the need
            // puts up reaches the road just outside the map's wall, where the crowd stands.
            ("need:damage reach-the-crowd-at-the-wall", set =>
            {
                var scene = OpenLine(400);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));   // a second camp on the line's start: room for three towers
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 3), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 3) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                var crowd = new Vec2(2.5f, -18);
                var far = fresh.Where(t => Vec2.Dist(t.at, crowd) > 20).ToList();
                return far.Count == 0 ? null : "towers that cannot reach the crowd at the wall (2,-18): " + At(far);
            }),
            // Concept learner, night 2 trail: the line was lengthened along x 5.5, 3.5 m from the road (x 2), and towers put up at x 4, beside the
            // road; none of them ever got wood. X
            ("need:damage keeps-off-the-road", set =>
            {
                var scene = OpenLine(900); scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));
                var first = scene.Make(set); var startCells = new HashSet<int>(PlanBot.LinesOf(first).SelectMany(l => l.Cells));
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:damage", 12), 240);
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var grid = sim.World.Grid;
                var near = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Where(c => !startCells.Contains(c)).Select(c => grid.CellCentre(c)).Where(c => road.Any(q => Vec2.Dist(q, c) < 3.6f)).ToList();
                // belts the rules route (a camp's join) may pass nearer; the bot's own lengthening keeps 5 m (code), towers are checked here
                var close = New(sim, "arrow_tower", StartTower).Where(t => road.Any(q => Vec2.Dist(q, t.at) < 3)).ToList();
                return close.Count == 0 ? null : "towers beside the road: " + At(close);
            }),
            // The silent fallback (23 Nov): the blast gap's best tower could not be paid and the script quietly built another. It says which and what
            // is lacking, a fact tells the brain (cover:tonight:lacks:<item>), and with the goods in the pile the best tower itself goes up.
            ("need:damage fallback-says-what-it-lacks", set =>
            {
                (Sim sim, PlanBot bot, Dictionary<string, float> first) Go(int planks)
                {
                    var scene = OpenLine(300); scene.Pile["plank"] = planks; scene.Night1.Add(("runner", 40));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                    var first = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                    for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    return (sim, bot, first);
                }
                var none = Go(0); var some = Go(100);
                if (New(none.sim, "arrow_tower", StartTower).Count != 1) return "no planks: no arrow tower either: " + string.Join("; ", none.bot.Skipped);
                if (!none.bot.Log.Any(l => l.Contains("volley tower") && l.Contains("plank"))) return "fell back without a word: " + string.Join("; ", none.bot.Log);
                if (!none.first.TryGetValue("cover:tonight:lacks:plank", out float lacks) || lacks <= 0) return $"no planks: cover:tonight:lacks:plank reads {lacks}";
                if (some.first["cover:tonight:lacks:plank"] != 0) return $"100 planks: cover:tonight:lacks:plank reads {some.first["cover:tonight:lacks:plank"]}";
                if (!Standing(some.sim, "volley_tower").Any()) return "100 planks: no volley tower: " + string.Join("; ", some.bot.Skipped);
                return some.bot.Log.Any(l => l.Contains("instead")) ? "100 planks: says it fell back" : null;
            }),
            // His "he also builds towers at the base itself, instead of where the walls stop enemies" (the round 50 replay): on the abbey at its
            // start, the first two towers asked reach the stack point, just outside the map's wall on the monsters' road.
            ("need:damage abbey-first-two-reach-the-stack-point", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var old = Standing(sim, "arrow_tower").Select(t => t.id).ToHashSet();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 1 : 0 });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var fresh = Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id)).OrderBy(t => t.id).Take(2).ToList();
                string log = string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:")).Take(8)) + " | " + string.Join("; ", bot.Skipped.TakeLast(4));
                if (fresh.Count < 2) return $"{fresh.Count} towers: " + log;
                var stack = new Vec2(2.5f, -18);
                float Reach((int id, Vec2 at) x) => sim.World.TowerReach(sim.World.Buildings.items[sim.World.Buildings.TryResolve(x.id, out int s) ? s : 0]);
                var far = fresh.Where(t => Vec2.Dist(t.at, stack) > Reach(t)).ToList();
                Console.WriteLine("     the first towers: " + At(Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id))));
                float heldShare = bot.Facts().First(f => f.Name == "cover:tonight:held").Value;
                if (heldShare <= 0.5f) return $"cover:tonight:held reads {heldShare:0.00} with fed towers at the wall";
                return far.Count == 0 ? null : $"towers that cannot reach the stack point (reach {Reach(far[0]):0}): {At(far)}: " + log;
            }),
            // ... and they go on: the abbey's start line with its end taken by the first wall tower still grows to the wall. Six asked with the wood
            // there: at least five reach the stack point.
            // Set aside on 26 Nov, back on with FTT-197: since rules 129 the first tower stands on the ramp top at (-3,-15) and closes the junction side
            // the line's camp reached; the camp waited to be joined by need:supply, which has no spot while a camp waits, so it was taken down and the
            // bot stopped at 3 towers. A camp for a line is now joined every round (PlanBot.Needs.cs).
            ("need:damage abbey-more-towers-reach-the-stack-point", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 3000, ["plank"] = 200 };
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var old = Standing(sim, "arrow_tower").Select(t => t.id).ToHashSet(); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:supply" ? 1 : c == "need:income" && SenseRules.Camps(sim).Count < 4 ? 3 : 0 });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var fresh = Standing(sim, "arrow_tower").Where(t => !old.Contains(t.id)).ToList(); var stack = new Vec2(2.5f, -18);
                int reach = fresh.Count(x => Vec2.Dist(x.at, stack) <= 20);
                return reach >= 5 ? null : $"{reach} of {fresh.Count} reach it: {At(fresh)}: " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:damage")).TakeLast(8)) + " | " + string.Join("; ", bot.Skipped.Where(l => l.Contains("damage")).TakeLast(5));
            }),
            // "Every need that cannot act says why, and its spots read 0": the build bench's volley game to the second dusk. The damage need is never
            // offered for more than 30 s on end while the pile pays a volley and it builds nothing (it read 20 spots for all of day 2).
            ("need:damage never-offered-when-it-cannot-act", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:income"] = 3, ["need:planks"] = 2.6, ["need:damage"] = 2.4, ["need:supply"] = 2 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => order.GetValueOrDefault(c) });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                int worst = 0, run = 0, acts = 0, at = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2 && sim.State.Clock.Phase == Phase.Dusk); t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 20 != 0) continue;
                    int n = Acts(bot, "need:damage"); bool pays = sim.State.PileByItem[sim.State.ItemIndex("wood")] >= 100 && sim.State.PileByItem[sim.State.ItemIndex("plank")] >= 20;
                    // the dusk and the night are for other needs' time too: only by day
                    if (n == acts && pays && sim.State.Clock.Phase == Phase.Day && bot.SpotsLeft("need:damage") > 0 && bot.Facts().First(f => f.Name == "cover:next:gap").Value > 0) { if (++run > worst) { worst = run; at = t / 20; } } else run = 0;
                    acts = n;
                }
                Console.WriteLine($"     the damage need was offered and idle at most {worst} s on end (at {at} s)");
                return worst <= 30 ? null : $"offered for {worst} s on end (at {at} s) while it could not act: " + string.Join("; ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(3));
            }),
            // Nights 4 to 6 (his "go up to night 6"): the gap's best tower by the rows for the armoured and the giant (ballista), a flyer is met by a
            // tower that reaches it, and a crowd beside them does not hide them.
            ("need:damage big-bodies-get-ballistas", set =>
            {
                var bad = new List<string>();
                foreach (var (name, night, want) in new[]
                {
                    ("2 husks", new[] { ("husk", 2) }, "ballista_mast"), ("6 husks", new[] { ("husk", 6) }, "ballista_mast"), ("the ox", new[] { ("rift_ox", 1) }, "ballista_mast"),
                    ("40 runners and 2 husks", new[] { ("runner", 40), ("husk", 2) }, "ballista_mast"), ("40 runners and the ox", new[] { ("runner", 40), ("rift_ox", 1) }, "ballista_mast"),
                })
                {
                    var scene = OpenLine(600); scene.Pile["plank"] = 200; foreach (var n in night) scene.Night1.Add(n);
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 4 ? 1 : 0 });
                    for (int t = 0; t < 90 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                    var got = bot.Log.Where(l => l.StartsWith("[need:damage]") && l.Contains(" on the line")).Select(l => l.Split("s ", 2).Last()).ToList();
                    int ball = got.FindIndex(l => l.StartsWith("ballista") || l.Contains("ballista")), arrow = got.FindIndex(l => l.Contains("arrow tower"));
                    Console.WriteLine($"     {name}: " + string.Join(" | ", bot.Log.Select(l => l.Length > 110 ? l.Substring(0, 110) : l)));
                    if (ball < 0 || arrow >= 0 && arrow < ball) bad.Add($"{name}: ballista at {ball}, arrow at {arrow}");
                }
                return bad.Count == 0 ? null : string.Join("; ", bad);
            }),
            ("need:damage drakelings-get-a-tower-that-reaches-them", set =>
            {
                var scene = OpenLine(600); scene.Pile["plank"] = 200; scene.Night1.Add(("bone_drakeling", 6));
                var sim = scene.Make(set); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                var first = bot.CoverNight(0).ByKind["air"];
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var after = bot.CoverNight(0).ByKind["air"];
                string got = $"air need {first.need:0.0} have {first.have:0.0} to {after.have:0.0}; " + string.Join(" | ", bot.Log);
                Console.WriteLine("     " + got);
                return first.need > 0 && after.have > first.have ? null : got + " / " + string.Join(" | ", bot.Skipped.TakeLast(2));
            }),
            // "A pick that cannot be paid never blocks a payable one" (design, 24 Nov; found by the bots session): a spot on a slope asks stone its row does
            // not, and one such spot ended the whole call ("not_enough_stone", no tower that day). The abbey with its fire at level 2, wood and planks in
            // the pile, no stone, a belt up the east side where the slope is: towers go up, and no spot's own price ends the search.
            // 26 Nov (FTT-114): rules 127 put no building on a slope, so this plays the rules before 127, where such spots exist (a spot dear
            // for any reason must still not end the search). Rules 130 price the slope again, but the bot keeps towers off it (FTT-207).
            ("need:damage a-dear-spot-never-blocks-a-payable-one", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true, Rules = World.RulesNoSlope - 1 }); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                int dear = 0; float widest = 0;
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 40 != 0) continue;
                    foreach (var name in new[] { "arrow_tower", "volley_tower" })
                        for (int x = 4; x <= 12; x++) for (int y = -14; y <= -5; y++) { var c = sim.Check(new PlaceBuilding(name, new Vec2(x, y), 0)); if (c.Reason == "not_enough_stone") dear++; }
                }
                int up = New(sim, "arrow_tower", StartTower).Count + Standing(sim, "volley_tower").Count() + Standing(sim, "ballista_mast").Count();
                string got = $"{up} towers, {dear} checks found a spot that asks stone; " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(4));
                Console.WriteLine("     " + got);
                return dear > 0 && up >= 4 && !bot.Skipped.Any(l => l.Contains("need:damage: not_enough_stone")) ? null : got;
            }),
            // 26 Nov (FTT-181): the same opening on today's rules (127, no building on a sloped tile, a junction included). The start belt runs
            // down the west slope; every branch was tried from its sloped tiles and refused, so it built 1 tower by dusk ("no spot beside a line
            // reaches where the monsters are held"). Branching from a flat tile of the belt, at least 4 towers stand by dusk (180 s).
            ("need:damage abbey-towers-on-the-flat", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true }); PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++) { bot.Step(); sim.Tick(); }
                var fresh = New(sim, "arrow_tower", StartTower).Concat(Standing(sim, "volley_tower")).Concat(Standing(sim, "ballista_mast")).ToList();
                string got = $"{fresh.Count} towers by {sim.State.Clock.Tick / SimTime.TicksPerSecond} s: {At(fresh)}; " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need:damage")).TakeLast(6)) + " | " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:damage")).TakeLast(4));
                Console.WriteLine("     " + got);
                return fresh.Count >= 4 ? null : got;
            }),
            // FTT-207 (26 Nov, card bot-ramps-130): rules 130 take a building on a leaning ramp tile again, for a stone extra. The bot put a tower on
            // the abbey's east ramp beside a junction at its edge (guard seed 124, day 4, (14,-18)), and the guard lost that night: 208/219 of 576 with
            // ramp towers, 209/219 with its towers kept on level ground. Here a camp east of the ramp is belted across it with junctions on the
            // ramp's belt, and stone in the pile pays the slope: towers go up, none on a tile that asks the slope's stone. Red before: (11,-21).
            ("need:damage towers-off-the-ramps", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200, ["stone"] = 400 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true, FireCannotGoOut = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                var campAt = CampBy(sim, new Vec2(24, -20));   // by the tree nearest (24,-20): on it (rules 146), beside it (rules 156)
                if (!sim.Apply(new PlaceBuilding("lumber_camp", campAt, 0)).Ok) return $"the scene is wrong: no camp at ({campAt.x},{campAt.y})";
                int camp = Standing(sim, "lumber_camp").OrderBy(x => Vec2.Dist(x.at, campAt)).First().id;
                var way = sim.RouteBelt(camp, sim.State.Hearthfire.Id);
                if (!way.Ok || !sim.Apply(new PlaceBelt(new List<Vec2>(way.Points))).Ok) return "the scene is wrong: no belt from the east camp " + way.Reason;
                foreach (var jp in new[] { new Vec2(14.5f, -19.5f), new Vec2(11.5f, -19.5f), new Vec2(8.5f, -16.5f), new Vec2(8.5f, -11.5f) })
                    if (!sim.Apply(new PlaceBuilding(CommandLog.Junction, jp, 0)).Ok) return $"the scene is wrong: no junction at ({jp.x},{jp.y})";
                while (sim.State.Clock.Day <= 2) { bot.Step(); sim.Tick(); }
                var w = sim.World; var fresh = new List<(int id, Vec2 at)>();
                foreach (var name in new[] { "arrow_tower", "volley_tower", "ballista_mast" }) fresh.AddRange(New(sim, name, StartTower));
                var onRamp = fresh.Where(x => w.Buildings.TryResolve(x.id, out int s) && !w.SlopeExtra(w.Buildings.items[s].Kind, x.at).IsFree).ToList();
                string got = $"{fresh.Count} towers {At(fresh)}; on a ramp for stone: {onRamp.Count} {At(onRamp)}";
                Console.WriteLine("     " + got);
                return fresh.Count >= 4 && onRamp.Count == 0 ? null : got;
            }),
            // Card bot-iron-blast B6 (FTT-116): towers where a blast cannot take them all. On the abbey's first day, no new tower stands within the widest
            // blast of the monsters' rows (a crush, a fuse, a splash) of a wall on the road on its own level (the rules' Reaches: higher ground is safe), and
            // no blast of that size on the road (where the monsters are) takes three towers.
            ("need:damage towers-out-of-one-blast", set =>
            {
                var mj = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")));
                mj["startPile"] = new JObject { ["wood"] = 2000, ["plank"] = 200 }; mj["startLevel"] = 2;
                var sim = Sim.Create(MapData.FromJson(mj.ToString(), "abbey"), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "volley_tower", "ballista_mast" }, Scorer = (b, c) => c == "need:damage" ? 2 : c == "need:income" || c == "need:supply" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json"));
                for (int t = 0; t < 240 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Day; t++) { bot.Step(); sim.Tick(); }
                var w = sim.World; float r = sim.Content.Tables.Enemies.Max(e => Math.Max(Math.Max(e.BlastRadius, e.SmashRadius), e.Shot?.Splash ?? 0));
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), bot.Live);
                var walls = new List<Vec2>(); for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && w.Walls.items[s].Hp > 0) { var c = (w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f; if (road.Any(q => Vec2.Dist(q, c) <= r)) walls.Add(c); }   // the wall across the road, as far as a monster standing on the road at it reaches
                var towers = Standing(sim, "arrow_tower").Concat(Standing(sim, "volley_tower")).Concat(Standing(sim, "ballista_mast")).ToList();
                var fresh = towers.Where(x => Vec2.Dist(x.at, StartTower) > 0.5f).ToList();
                var byWall = fresh.Where(x => walls.Any(c => Vec2.Dist(c, x.at) <= r && w.Reaches(c, x.at, ReachWay.Floor))).ToList();
                // a blast lands where the monsters are: on the road
                var rows = road.Where(q => towers.Count(y => Vec2.Dist(q, y.at) <= r && w.Reaches(q, y.at, ReachWay.Floor)) >= 3).Select(q => (0, q)).ToList();
                string got = $"blast {r:0.#} m, {walls.Count} road wall pieces, {fresh.Count} new towers {At(fresh)}; within a blast of a road wall: {At(byWall)}; road points where one blast takes three: {rows.Count} {At(rows.Take(4))}";
                Console.WriteLine("     " + got);
                if (fresh.Count < 3) return "too few towers to judge: " + got;
                return byWall.Count == 0 && rows.Count == 0 ? null : got;
            }),
        };
    }
}
