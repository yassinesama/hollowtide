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
    /// The bot tests of need:income: camps and the wood they bring.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedIncomeTests =
        {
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
                // FTT-504: beside its trees (rules 156) one camp may cover the wood until the winter nears, so the opening is only those of the first five acts made before day 5
                var acts = bot.Log.Where(l => l.StartsWith("[need:income]")).ToList();
                int opening = acts.Take(5).Count(l => Enumerable.Range(1, 4).Any(d => l.Contains($"day {d} ")));
                int On(int from, int to) => acts.Skip(opening).Count(l => Enumerable.Range(from, to - from + 1).Any(d => l.Contains($"day {d} ")));
                // the winter's wood is made up to what day 5's camps make, then it stops
                return On(5, 6) > 0 && On(2, 4) == 0 && On(7, 8) == 0 && Standing(sim, "lumber_camp").Count() > 2 ? null : got;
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
        };
    }
}
