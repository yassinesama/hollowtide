#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his rule for every concept fault found in a lost game, DESIGN.md: "create the same situation but easier for tests purposes
    /// ... it fails ... then you build the fix"): the bot tests, one small scene per fault with only what matters, the plan bot run on it
    /// with only the concepts under test switched on, and the check of what it did. make bots-test runs them all in seconds; each prints
    /// "ok name" or "FAIL name: why", and the run fails when one does.
    ///
    /// A new test is a few lines: a Scene (Start() is the abbey's opening in small: the fire, the road from the south, the start camp
    /// belted to the fire and down to the start tower, a palisade with a gate across the road), what to change in it, the concepts to say
    /// yes to and how long to play, then the check.
    /// </summary>
    public static class BotTests
    {
        /// <summary>A small map built in code: the fire at (0,0), one rift, trees, a start set, a pile; day 1 at dawn.</summary>
        public sealed class Scene
        {
            public Vec2 Rift = new Vec2(2, -44);
            public readonly List<Vec2> Trees = new List<Vec2>();
            public readonly List<(string kind, Vec2 at, int rot)> Buildings = new List<(string, Vec2, int)>();
            public readonly List<List<Vec2>> Belts = new List<List<Vec2>>();
            public readonly List<(Vec2 a, Vec2 b, string kind)> Walls = new List<(Vec2, Vec2, string)>();
            public readonly Dictionary<string, int> Pile = new Dictionary<string, int>();
            /// <summary>Night 1's monsters from the rift (none when empty): kind and count, in one group.</summary>
            public readonly List<(string enemy, int count)> Night1 = new List<(string, int)>();
            /// <summary>The game's options for this scene (the hero as an extra: HeroDoesNotAttack).</summary>
            public SimOptions? Options;

            /// <summary>A grove of trees, a square of side n with 2 m between trees, its corner at c.</summary>
            public Scene Grove(Vec2 c, int n = 3) { for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) Trees.Add(c + new Vec2(2 * x, 2 * y)); return this; }

            /// <summary>The abbey's opening in small (as the concept learner gave it, 23 Nov): the road north along x 2 from y -44, the start
            /// camp at (-9,-3) among its trees belted to the overflow by the fire, a belt south along x -4.5 to the start arrow tower at
            /// (-4,-17), a palisade with a gate across the road at y -16, a safe grove at (7,19), wood in the pile.</summary>
            public static Scene Start(int wood)
            {
                var s = new Scene();
                s.Grove(new Vec2(-14, -7), 4);
                s.Grove(new Vec2(5, 17), 3);
                s.Buildings.Add(("lumber_camp", new Vec2(-9, -3), 0));
                s.Buildings.Add(("belt_overflow", new Vec2(-4.5f, -0.5f), 0));
                s.Buildings.Add(("arrow_tower", new Vec2(-4, -17), 0));
                s.Belts.Add(new List<Vec2> { new Vec2(-8.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) });
                s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -16.5f) });
                s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, 1.5f), new Vec2(-3.5f, 1.5f) });
                s.Walls.Add((new Vec2(-2, -16), new Vec2(1, -16), "palisade"));
                s.Walls.Add((new Vec2(1, -16), new Vec2(4, -16), "gate"));
                s.Walls.Add((new Vec2(4, -16), new Vec2(6, -16), "palisade"));
                s.Pile["wood"] = wood;
                return s;
            }

            public Sim Make(ContentSet set)
            {
                JArray P(Vec2 v) => new JArray(v.x, v.y);
                var j = new JObject
                {
                    ["lengthsIn"] = "tiles", ["tileMetres"] = 1, ["name"] = "bot test", ["width"] = 120, ["height"] = 120, ["origin"] = "centre",
                    ["maxRing"] = 3, ["hearthfire"] = new JObject { ["pos"] = new JArray(0, 0) }, ["startRevealRadius"] = 80, ["fireClearTiles"] = 4,
                    ["startLevel"] = 3, ["riftsAlwaysVisible"] = true,
                    ["startPile"] = new JObject(Pile.Select(kv => new JProperty(kv.Key, kv.Value))),
                    ["nodes"] = new JArray(Trees.Select((t, i) => new JObject { ["id"] = "tree" + i, ["kind"] = "woods", ["pos"] = P(t), ["radius"] = 1.0, ["amount"] = 40, ["purity"] = 1.0, ["tree"] = "leafy" })),
                    ["water"] = new JArray(), ["mountains"] = new JArray(), ["forest"] = new JArray(), ["plateaus"] = new JArray(),
                    ["rifts"] = new JArray(new JObject { ["id"] = "rift_1", ["pos"] = P(Rift) }),
                    ["waves"] = new JObject { ["nightlyStrength"] = 1.0, ["nights"] = new JArray(new JObject { ["night"] = 1, ["byRift"] = new JObject { ["rift_1"] = new JArray(Night1.Select(n => new JObject { ["enemy"] = n.enemy, ["count"] = n.count, ["groups"] = 1, ["secondsApart"] = 0, ["delaySeconds"] = 0 })) } }) },
                    ["prebuilt"] = new JObject
                    {
                        ["buildings"] = new JArray(Buildings.Select(b => new JObject { ["kind"] = b.kind, ["pos"] = P(b.at), ["rotation"] = b.rot })),
                        ["belts"] = new JArray(Belts.Select(l => new JArray(l.Select(P)))),
                        ["walls"] = new JArray(Walls.Select(w => new JObject { ["from"] = P(w.a), ["to"] = P(w.b), ["kind"] = w.kind })),
                    },
                };
                return Sim.Create(MapData.FromJson(j.ToString(), "bot-test"), set, 1, Options);
            }
        }

        /// <summary>Plays the scene with a plan of no moves for so many seconds of game; yes(bot, concept) says which concepts act now.</summary>
        static (Sim sim, PlanBot bot) Play(ContentSet set, Scene scene, Func<PlanBot, string, bool> yes, int seconds)
        {
            var sim = scene.Make(set);
            PlanBot? bot = null;
            bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Chooser = (_, c) => yes(bot!, c) });
            for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
            return (sim, bot);
        }
        /// <summary>Plays the scene the needs' way (his decide, execute, optimise): score(bot, need) is the learner's Scorer.</summary>
        static (Sim sim, PlanBot bot) PlayNeeds(ContentSet set, Scene scene, Func<PlanBot, string, double> score, int seconds)
        {
            var sim = scene.Make(set);
            var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = score });
            for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
            return (sim, bot);
        }
        /// <summary>Only this need, until it has acted so many times.</summary>
        static Func<PlanBot, string, double> NeedTimes(string need, int n) => (b, c) => c == need && Acts(b, need) < n ? 1 : 0;

        /// <summary>Only these concepts, always.</summary>
        static Func<PlanBot, string, bool> Only(params string[] concepts) => (_, c) => concepts.Contains(c);
        /// <summary>Only this concept, until it has acted so many times.</summary>
        static Func<PlanBot, string, bool> Times(string concept, int n) => (b, c) => c == concept && Acts(b, concept) < n;
        static int Acts(PlanBot b, string concept) => b.Log.Count(l => l.StartsWith("[" + concept + "]"));

        static IEnumerable<(int id, Vec2 at)> Standing(Sim sim, string kind)
        {
            var w = sim.World; int k = sim.Content.Tables.FindBuilding(kind);
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && w.Buildings.items[s].Kind == k) yield return (w.Buildings.items[s].Id, w.Buildings.items[s].Pos);
        }
        static readonly Vec2 StartTower = new Vec2(-4, -17), StartCamp = new Vec2(-9, -3);
        static List<(int id, Vec2 at)> New(Sim sim, string kind, Vec2 old) => Standing(sim, kind).Where(t => Vec2.Dist(t.at, old) > 0.5f).ToList();
        static bool Hungry(Sim sim, int id) { sim.World.LightOfId(id, out var why); return why == LightReason.NoBelt || why == LightReason.EmptyShots; }
        static string At(IEnumerable<(int id, Vec2 at)> l) => string.Join(", ", l.Select(t => $"({t.at.x:0},{t.at.y:0})"));
        /// <summary>The start scene without its start tower: one line, the start camp's, with 60 wood a minute to spare.</summary>
        static Scene OpenLine(int wood) { var s = Scene.Start(wood); s.Buildings.RemoveAll(b => b.kind == "arrow_tower"); return s; }
        /// <summary>The start line already full: two arrow towers (30 a minute each) on junctions of the start camp's belt (60 a minute).</summary>
        static Scene FullLine(int wood)
        {
            var s = OpenLine(wood);
            s.Buildings.Add(("belt_junction", new Vec2(-4.5f, -9.5f), 0)); s.Buildings.Add(("arrow_tower", new Vec2(-3, -9), 0));
            s.Buildings.Add(("belt_junction", new Vec2(-4.5f, -13.5f), 0)); s.Buildings.Add(("arrow_tower", new Vec2(-3, -13), 0));
            s.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -9.5f) };
            s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -9.5f), new Vec2(-4.5f, -13.5f) });
            s.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -13.5f), new Vec2(-4.5f, -16.5f) });
            return s;
        }

        /// <summary>
        /// The tests, by concept: each named "&lt;concept&gt; &lt;what&gt;", only that concept on. The combined ones (two concepts that make no
        /// sense alone) are named with both. Each returns null when right, else what went wrong.
        /// </summary>
        static readonly (string Name, Func<ContentSet, string?> Run)[] Tests =
        {
            // His "one belt should feed many towers" (23 Nov), and the concept learner's fault A (towers with no belt, no shots on night 1).
            ("build:arrow_tower two-on-one-line", set =>
            {
                var scene = OpenLine(200);
                int piecesBefore = SenseRules.BeltLines(scene.Make(set)).pieces;
                var (sim, bot) = Play(set, scene, Times("build:arrow_tower", 2), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 2) return $"{fresh.Count} new towers, not 2: " + string.Join("; ", bot.Skipped.TakeLast(3));
                var js = Standing(sim, "belt_junction").ToList();
                var off = fresh.Where(t => !js.Any(j => Math.Abs(j.at.x - t.at.x) <= 1.6f && Math.Abs(j.at.y - t.at.y) <= 1.6f)).ToList();
                if (off.Count > 0) return "towers not beside a junction of the line: " + At(off);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                if (hungry.Count > 0) return "unfed after 120 s: " + At(hungry);
                int pieces = SenseRules.BeltLines(sim).pieces;
                return pieces > piecesBefore ? $"laid belt of its own: {pieces - piecesBefore} more pieces" : null;
            }),
            // A line with no flow to spare takes no tower: the start line (one camp, 60 a minute) with the start tower (30) has room for one arrow tower.
            ("build:arrow_tower full-line-takes-none", set =>
            {
                var (sim, bot) = Play(set, Scene.Start(400), Only("build:arrow_tower"), 90);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} new towers on a line with room for 1: " + At(fresh);
                return bot.Skipped.Any(l => l.Contains("no line with flow to spare")) ? null : "never said the line is full: " + string.Join("; ", bot.Skipped.TakeLast(2));
            }),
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
                var (sim, bot) = Play(set, FullLine(400), Only("build:arrow_tower", "line:maker"), 100);   // day 1 only: the small grove runs bare after that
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
            // The learner's weights are by name: Facts() is exactly FactNames, in order, from the first second.
            ("facts fixed-names", set =>
            {
                var (sim, bot) = Play(set, FullLine(50), Only(), 1);
                var names = PlanBot.FactNames(sim.Content.Tables).Select(n => n.Name).ToList();
                var got = bot.Facts().Select(f => f.Name).ToList();
                return names.SequenceEqual(got) ? null : $"Facts has {got.Count} names, FactNames {names.Count}; first difference: " + names.Zip(got).FirstOrDefault(x => x.First != x.Second);
            }),
            ("facts nothing-ordered-projects-the-same", set =>
            {
                var (sim, bot) = Play(set, FullLine(50), Only(), 10);
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                if (Math.Abs(f["supply:wood"] - 1f) > 0.01f) return $"the full line (one camp, two arrow towers) gives supply:wood {f["supply:wood"]:0.00}, not 1";
                return Math.Abs(f["projected:wood"] - f["supply:wood"]) < 0.01f ? null : $"projected:wood {f["projected:wood"]:0.00} with nothing ordered, supply:wood {f["supply:wood"]:0.00}";
            }),
            // His "preferable on height and cover the most walking distance of monsters": on the start line (fire to y -16.5 along x -4.5,
            // the road along x 2 from y -44), the tower goes toward the monsters' side, not by the fire.
            ("need:towers covers-the-most-road", set =>
            {
                var (sim, bot) = PlayNeeds(set, OpenLine(200), NeedTimes("need:towers", 1), 60);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count != 1) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                return fresh[0].at.y <= -10 ? null : $"the tower stands at ({fresh[0].at.x:0},{fresh[0].at.y:0}), by the fire, not down the line toward the road";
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
            // His "take the hero as an extra so the game really learns" (23 Nov): with "hero": "aside" the hero kills nothing at night.
            ("hero aside-kills-nothing", set =>
            {
                var scene = FullLine(100);
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0, Hero = "aside" });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0, kills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by)) { kills++; if (Ids.Kind(by) == Ids.KindUnit) heroKills++; }
                    }
                }
                return heroKills == 0 ? null : $"the hero killed {heroKills} of {kills}; he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
            }),
            // His bar for a night (through design, 23 Nov): the night's numbers per tower and for the walls, from the game's events.
            ("night numbers-per-tower", set =>
            {
                var scene = FullLine(100);
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0, Hero = "aside" });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                if (bot.Nights.Count == 0) return "no night line";
                var n = bot.Nights[0];
                if (n.Towers.Count != 2) return $"{n.Towers.Count} towers in the night line, not 2: " + n.Line();
                if (n.Towers.Values.Sum(x => x.Shots) == 0 || n.Towers.Values.Sum(x => x.Dealt) <= 0 || n.Towers.Values.Sum(x => x.Ammo) <= 0) return "no shots, damage or ammo counted: " + n.Line();
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                return Math.Abs(f["night:dealt"] - n.Towers.Values.Sum(x => x.Dealt)) < 1 ? null : "Facts night:dealt differs from the night line";
            }),
            // His stage 1, "wood first supply + arrow towers only": with "allow" [lumber_camp, arrow_tower], a night of runners still gets an
            // arrow tower, never the volley tower counter would ask for.
            ("need:towers stage-allows-arrow-only", set =>
            {
                var scene = OpenLine(300);
                scene.Pile["plank"] = 100;
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:towers" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (Standing(sim, "volley_tower").Any()) return "a volley tower stands in stage 1";
                return New(sim, "arrow_tower", StartTower).Count == 1 ? null : "no arrow tower: " + string.Join("; ", bot.Skipped);
            }),
            // His "you have to have towers shooting otherwise the wall only slow": no tower, no wall.
            ("need:walls no-tower-no-wall", set =>
            {
                var scene = OpenLine(200); scene.Walls.Clear();
                int before = SenseRules.WallsStanding(scene.Make(set)).Count;
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:walls", 1), 30);
                int after = SenseRules.WallsStanding(sim).Count;
                return after == before ? null : $"{after - before} wall pieces with no tower standing";
            }),
            // ... and with a tower, the wall stands across the road inside its reach.
            ("need:walls inside-the-towers-reach", set =>
            {
                var scene = Scene.Start(200); scene.Walls.Clear();
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:walls", 1), 60);
                var walls = SenseRules.WallsStanding(sim);
                if (walls.Count == 0) return "no wall: " + string.Join("; ", bot.Skipped);
                var tower = Standing(sim, "arrow_tower").First();
                float reach = sim.World.TowerReach(sim.World.Buildings.items[sim.World.Buildings.TryResolve(tower.id, out int ts) ? ts : 0]);
                var far = walls.Where(x => Vec2.Dist((x.Item1 + x.Item2) * 0.5f, tower.at) > reach).ToList();
                return far.Count == 0 ? null : $"{far.Count} wall pieces out of the tower's reach ({reach:0} m)";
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
                for (int x = 0; x < 4; x++) for (int y = 0; y < 2; y++) scene.Trees.Add(new Vec2(-2 + 2 * x, 9 + 2 * y));
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:income", 3), 120);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 2 ? null : $"{fresh.Count} camps on a grove of 8, not 2: {At(fresh)}; " + string.Join("; ", bot.Skipped);
            }),
            // His "Build the towers at dusk maybe. That's ok" (23 Nov): a tower asked at mid dusk on a line with room holds shots when the night starts.
            ("need:towers dusk-tower-holds-shots-at-night", set =>
            {
                var sim = OpenLine(200).Make(set);
                bool ask = false; float duskStart = -1;
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (b, c) => ask && c == "need:towers" && Acts(bot!, c) < 1 ? 1 : 0 });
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
            // His "once we reached the max, it should say no": every camp spot taken, income is not available, is never scored, builds nothing.
            ("need:income says-no-at-the-max", set =>
            {
                var scene = Scene.Start(90); scene.Trees.Clear(); scene.Grove(new Vec2(-12, -5), 2); scene.Trees.Add(new Vec2(-12, -1));
                for (int x = 0; x < 4; x++) for (int y = 0; y < 2; y++) scene.Trees.Add(new Vec2(-2 + 2 * x, 9 + 2 * y));
                bool askedAtZero = false;
                PlanBot? bot = null;
                var (sim, b2) = PlayNeeds(set, scene, (b, c) => { bot = b; if (c == "need:income" && b.SpotsLeft(c) == 0) askedAtZero = true; return c == "need:income" ? 1 : 0; }, 120);
                int camps = New(sim, "lumber_camp", StartCamp).Count, left = b2.SpotsLeft("need:income");
                if (camps != 2) return $"{camps} camps on a grove that carries 2";
                if (left != 0) return $"spots:income reads {left} with the grove full";
                return askedAtZero ? "income was scored while it had no spot left" : null;
            }),
            // His "they can build during night too": a need scored at night still acts (slower, not forbidden).
            ("needs act-at-night", set =>
            {
                var sim = OpenLine(200).Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => sim.State.Clock.Phase == Phase.Night && c == "need:towers" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Phase == Phase.Night && Acts(bot, "need:towers") > 0); t++) { bot.Step(); sim.Tick(); }
                return Acts(bot, "need:towers") > 0 && sim.State.Clock.Phase == Phase.Night ? null : $"towers never acted at night (phase {sim.State.Clock.Phase}): " + string.Join("; ", bot.Skipped);
            }),
            // Concept learner, 23 Nov, fault F (9 of 12 towers in a ring round the fire): with the line only round the base, the next towers
            // still each reach the road 10 m or more from the fire (the line lengthened toward the road).
            ("need:towers reach-the-road-ahead", set =>
            {
                // fault D too ("no free tile beside a line"): the line is a stub by the fire, so it must be lengthened for the towers
                var scene = OpenLine(400); scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -4.5f) };
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:towers", 4), 200);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 2) return $"{fresh.Count} towers at {At(fresh)}: " + string.Join("; ", bot.Skipped) + " | " + string.Join("; ", bot.Log.Where(l => l.StartsWith("[need")).Take(6));
                var near = fresh.Where(t => Vec2.Dist(t.at, sim.State.Hearthfire.Pos) < 10).ToList();
                if (near.Count > 0) return "towers by the fire: " + At(near);
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : "unfed: " + At(hungry);
            }),
            // Concept learner, 23 Nov, fault G: the hero aside still killed (9 and 21) on the abbey. A night of 40 runners at the fire: 0 kills.
            ("hero aside-kills-nothing-when-they-reach-the-fire", set =>
            {
                var scene = OpenLine(100);
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (_, c) => c == "need:towers" ? 1 : 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by) && Ids.Kind(by) == Ids.KindUnit) heroKills++;
                    }
                }
                return heroKills == 0 ? null : $"the hero aside killed {heroKills}; he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
            }),
            // Concept learner, 23 Nov, fault H (towers empty 26 to 54 s with 11 camps): a line that also runs on to the fire must feed its towers
            // first (his overflow: towers first, the rest to the base). One camp far out, its belt down to the fire; two towers asked by day; a
            // night of runners: no new tower stands empty more than 10 s.
            ("need:towers line-to-the-fire-feeds-towers-first", set =>
            {
                var scene = new Scene();
                scene.Grove(new Vec2(-16, -27), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -21), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, -21.5f), new Vec2(-4.5f, -21.5f), new Vec2(-4.5f, 1.5f), new Vec2(-3.5f, 1.5f) });
                scene.Pile["wood"] = 200;
                scene.Night1.Add(("runner", 60));
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "aside", Scorer = (b, c) => c == "need:towers" && Acts(bot!, c) < 2 ? 1 : 0 });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                if (bot.Nights.Count == 0) return "no night";
                var n = bot.Nights[0];
                var rd = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var ff = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                int ak = sim.Content.Tables.FindBuilding("arrow_tower");
                var probe = new Building { Kind = ak, Pos = new Vec2(-3, -10) };
                string see = $" sees from (-3,-10): {SenseRules.SeesRoad(sim, probe, null)}, reach {sim.World.TowerReach(probe):0}, check {sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-3, -10), 0)).Reason}";
                string dbg = $"{see} spots:towers {ff["spots:towers"]}, lines {string.Join(",", PlanBot.LinesOf(sim).Select(l => $"{l.Makers.Count}m {l.Cells.Count}c {l.Given:0}/{l.Used:0}"))}, roads {sim.State.EnemyRoad.Count} pts {string.Join("/", sim.State.EnemyRoad.Select(r => r.Points.Count))}";
                if (n.Towers.Count != 2) return string.Join(" | ", bot.Log.Where(l => l.Contains("need") || l.StartsWith("[")).Take(8)) + $" ;; {n.Towers.Count} towers at night{dbg} (road points {rd.Count}, first {(rd.Count > 0 ? $"({rd[0].x:0},{rd[0].y:0})" : "-")}, last {(rd.Count > 0 ? $"({rd[^1].x:0},{rd[^1].y:0})" : "-")}): " + n.Line() + " " + string.Join("; ", bot.Skipped);
                var empty = n.Towers.Values.Where(t => t.EmptySeconds > 10).ToList();
                return empty.Count == 0 ? null : "towers empty at night: " + n.Line();
            }),
            // Concept learner, 23 Nov, fault E: in a stage that allows no wall kind, walls say so (and have no spot).
            ("need:walls stage-without-walls-says-so", set =>
            {
                var scene = Scene.Start(200); scene.Walls.Clear();
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower" }, Scorer = (b, c) => c == "need:walls" ? 1 : 0 });
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                if (SenseRules.WallsStanding(sim).Count > 0) return "a wall in a stage that allows none";
                return bot.SpotsLeft("need:walls") == 0 ? null : $"spots:walls reads {bot.SpotsLeft("need:walls")} with no wall kind allowed";
            }),
            // The shared fix for scripts that read the roads before they exist (the safe grid, then the tower spots): no need acts before the roads are known.
            ("needs wait-for-the-roads", set =>
            {
                var sim = OpenLine(200).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 1 });
                for (int t = 0; t < 5 * SimTime.TicksPerSecond && !SenseRules.RoadsKnown(sim); t++) { bot.Step(); sim.Tick(); }
                var early = bot.Log.Where(l => l.StartsWith("[need:")).ToList();
                return early.Count == 0 ? null : "acted before the roads were known: " + early[0];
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
                return fresh.Count == 0 ? null : $"{fresh.Count} storage camps with 300 wood in the pile";
            }),
            // ... and a line short of wood gets one camp, the next ask is "covered" (the camp counts from its order).
            ("need:supply one-camp-then-covered", set =>
            {
                var scene = FullLine(200); scene.Grove(new Vec2(-14, -12), 3);
                var (sim, bot) = PlayNeeds(set, scene, (_, c) => c == "need:supply" ? 1 : 0, 90);
                var fresh = New(sim, "lumber_camp", StartCamp);
                return fresh.Count == 1 ? null : $"{fresh.Count} camps for a line short of 30 a minute: {At(fresh)}; " + string.Join("; ", bot.Skipped);
            }),
            // His "We can't mend the fire ... once it takes dmg, it's forever": repair never picks the fire.
            ("need:repair never-the-fire", set =>
            {
                var scene = FullLine(300);
                scene.Night1.Add(("runner", 40));
                scene.Options = new SimOptions { HeroDoesNotAttack = true };
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (_, c) => c == "need:repair" ? 1 : 0 });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); bot.Credit.Observe(sim.Tick()); }
                var fire = bot.Log.Where(l => l.StartsWith("[repair]") && l.Contains(sim.State.Hearthfire.Id.ToString())).ToList();
                return fire.Count == 0 ? null : "the fire was mended: " + fire[0];
            }),
            // Core's HeroDoesNotAttack (2b512a86) with "hero": "extra": the hero kills nothing, and the needs still build at night.
            ("hero extra-kills-nothing", set =>
            {
                var scene = OpenLine(200);
                scene.Night1.Add(("runner", 40));
                scene.Options = new SimOptions { HeroDoesNotAttack = true };
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Scorer = (b, c) => sim.State.Clock.Phase == Phase.Night && c == "need:towers" && Acts(bot!, c) < 1 ? 1 : 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by) && Ids.Kind(by) == Ids.KindUnit) heroKills++;
                    }
                }
                if (heroKills > 0) return $"the hero killed {heroKills}";
                return Acts(bot, "need:towers") > 0 ? null : "no tower ordered at night with the hero an extra: " + string.Join("; ", bot.Skipped);
            }),
            // His stage 1, "to build one more on top of it is accepted too": with the map's own palisade and gate standing and a palisade allowed,
            // walls asked add a piece inside the towers' reach and never rebuild a standing one.
            ("need:walls adds-to-the-maps-wall", set =>
            {
                var scene = Scene.Start(300);
                scene.Buildings.Add(("belt_junction", new Vec2(-4.5f, -9.5f), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-3, -9), 0));
                scene.Belts[1] = new List<Vec2> { new Vec2(-4.5f, -0.5f), new Vec2(-4.5f, -9.5f) };
                scene.Belts.Add(new List<Vec2> { new Vec2(-4.5f, -9.5f), new Vec2(-4.5f, -16.5f) });
                var sim = scene.Make(set);
                var before = SenseRules.WallsStanding(sim);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade" }, Scorer = (b, c) => c == "need:walls" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 90 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var after = SenseRules.WallsStanding(sim);
                var added = after.Where(x => !before.Any(y => Vec2.Dist(x.Item1, y.Item1) < 0.1f && Vec2.Dist(x.Item2, y.Item2) < 0.1f)).ToList();
                if (added.Count == 0) return "no new wall piece: " + string.Join("; ", bot.Skipped);
                var doubled = added.Where(x => before.Any(y => Vec2.Dist((x.Item1 + x.Item2) * 0.5f, (y.Item1 + y.Item2) * 0.5f) < 0.6f)).ToList();
                if (doubled.Count > 0) return $"{doubled.Count} standing pieces built again";
                var towers = Standing(sim, "arrow_tower").ToList();
                var far = added.Where(x => !towers.Any(t => Vec2.Dist(t.at, (x.Item1 + x.Item2) * 0.5f) <= 20)).ToList();
                return far.Count == 0 ? null : $"{far.Count} new pieces out of every tower's reach";
            }),
            // The bench's oddity (23 Nov: with three towers asked the third never fired, the crowd held at the map's wall): every tower the need
            // puts up reaches the road just outside the map's wall, where the crowd stands.
            ("need:towers reach-the-crowd-at-the-wall", set =>
            {
                var scene = OpenLine(400);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));   // a second camp on the line's start: room for three towers
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:towers", 3), 120);
                var fresh = New(sim, "arrow_tower", StartTower);
                if (fresh.Count < 3) return $"{fresh.Count} towers: " + string.Join("; ", bot.Skipped);
                var crowd = new Vec2(2.5f, -18);
                var far = fresh.Where(t => Vec2.Dist(t.at, crowd) > 20).ToList();
                return far.Count == 0 ? null : "towers that cannot reach the crowd at the wall (2,-18): " + At(far);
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
            ("need:planks sawmill-on-the-storage-belt", set =>
            {
                var scene = OpenLine(80); scene.Belts.RemoveAt(1);   // the start camp's belt to the fire only, no tower line
                // the camp further out, so its belt has room beside it (8 m of straight run)
                scene.Buildings.RemoveAll(b => b.kind == "lumber_camp"); scene.Buildings.Add(("lumber_camp", new Vec2(-17, -3), 0));
                scene.Trees.Clear(); scene.Grove(new Vec2(-22, -7), 4);
                scene.Belts[0] = new List<Vec2> { new Vec2(-16.5f, -3.5f), new Vec2(-6.5f, -3.5f), new Vec2(-6.5f, -0.5f), new Vec2(-4.5f, -0.5f) };
                var sim = scene.Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" && Acts(bot!, c) < 1 ? 1 : 0 });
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
            }),
            ("need:planks never-on-a-tower-line", set =>
            {
                var sim = FullLine(200).Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "sawmill" }, Scorer = (b, c) => c == "need:planks" ? 1 : 0 });
                for (int t = 0; t < 60 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                return Standing(sim, "sawmill").Any() ? "a sawmill on a tower line" : null;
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
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (_, c) => c == "need:income" ? 2 : c == "need:towers" ? 1 : 0 });
                bot.Live = SenseRules.LiveRifts(sim, dir);
                for (int t = 0; t < 400 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) { bot.Step(); sim.Tick(); }
                var lone = Standing(sim, "lumber_camp").Where(c => { var (js, cs) = (new List<int>(), new List<int>()); sim.World.OutputNetwork(c.id, js, cs); return js.Count == 0 && cs.Count == 0; }).ToList();
                return lone.Count == 0 ? null : $"{lone.Count} of {Standing(sim, "lumber_camp").Count()} camps joined to nothing at nightfall: {At(lone)}; " + string.Join("; ", bot.Log.Where(l => lone.Any(c => l.Contains($"({c.at.x:0},{c.at.y:0})"))).Take(6)) + " | " + string.Join("; ", bot.Skipped.TakeLast(3));
            }),
            // Concept learner, 23 Nov, night 2: 16 of 24 towers never fired, all put up on day 2 east of the road and empty 27 to 92 s. The abbey
            // over two days with the needs asked in a fixed order: at the second nightfall every tower that stood 30 s or more holds shots.
            ("need:towers abbey-day-2-towers-fed-at-nightfall", set =>
            {
                string dir = System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json");
                var sim = Sim.Create(MapData.FromFile(dir), set, 1, new SimOptions { HeroDoesNotAttack = true });
                var order = new Dictionary<string, double> { ["need:towers"] = 4, ["need:supply"] = 3, ["need:income"] = 2, ["need:planks"] = 1 };
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = new HashSet<string> { "lumber_camp", "arrow_tower", "palisade", "sawmill", "volley_tower" }, Scorer = (b, c) => b.Game.State.Clock.Day >= 2 && c == "need:towers" ? 9 : order.GetValueOrDefault(c) });   // towers mostly on day 2, as the learner's game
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
                return empty.Count == 0 ? null : $"{empty.Count} of {stoodAt.Count} towers empty at the second nightfall: " + string.Join(", ", empty.Select(p => $"({p.x:0},{p.y:0})")) + " | " + string.Join("; ", bot.Log.Where(l => (l.StartsWith("[need:towers]") || l.StartsWith("[belts]") || l.StartsWith("[need:supply]")) && (l.Contains("(7,") || l.Contains("(10,") || l.Contains("lengthen") || l.Contains("(7.5") || l.Contains("(8.5"))).Take(10))+ " | " + string.Join("; ", bot.Skipped.TakeLast(3));
            }),
            // Concept learner, night 2 trail: the line was lengthened along x 5.5, 3.5 m from the road (x 2), and towers put up at x 4, beside the
            // road; none of them ever got wood. X
            ("need:towers keeps-off-the-road", set =>
            {
                var scene = OpenLine(900); scene.Buildings.Add(("lumber_camp", new Vec2(-11, -7), 0));
                var first = scene.Make(set); var startCells = new HashSet<int>(PlanBot.LinesOf(first).SelectMany(l => l.Cells));
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:towers", 12), 240);
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var grid = sim.World.Grid;
                var near = PlanBot.LinesOf(sim).SelectMany(l => l.Cells).Where(c => !startCells.Contains(c)).Select(c => grid.CellCentre(c)).Where(c => road.Any(q => Vec2.Dist(q, c) < 3.6f)).ToList();
                // belts the rules route (a camp's join) may pass nearer; the bot's own lengthening keeps 5 m (code), towers are checked here
                var close = New(sim, "arrow_tower", StartTower).Where(t => road.Any(q => Vec2.Dist(q, t.at) < 3)).ToList();
                return close.Count == 0 ? null : "towers beside the road: " + At(close);
            }),
            // Night 2 trail: a line "lengthened" from a belt's first tile (beside its camp) laid a belt fed by nothing, and towers on it never fired.
            // A camp far from the fire, its belt to the fire; towers asked until the line grows: every new tower is fed.
            ("need:towers never-grows-from-a-belts-start", set =>
            {
                var scene = new Scene();
                scene.Grove(new Vec2(-16, -27), 4);
                scene.Buildings.Add(("lumber_camp", new Vec2(-11, -21), 0));
                scene.Belts.Add(new List<Vec2> { new Vec2(-10.5f, -21.5f), new Vec2(-4.5f, -21.5f), new Vec2(-4.5f, 1.5f), new Vec2(-3.5f, 1.5f) });
                scene.Pile["wood"] = 400;
                var (sim, bot) = PlayNeeds(set, scene, NeedTimes("need:towers", 4), 150);
                var fresh = Standing(sim, "arrow_tower").ToList();
                var hungry = fresh.Where(t => Hungry(sim, t.id)).ToList();
                return hungry.Count == 0 ? null : $"{hungry.Count} of {fresh.Count} towers unfed: {At(hungry)}; " + string.Join("; ", bot.Log.Where(l => l.Contains("lengthen")).Take(3));
            }),
            // The hero bench (23 Nov): parked by the fire the runners reach his bow only at the fire. Night 1's runners, the hero alone behind the
            // map's wall: he stands where the wall holds them in his reach and kills most of them.
            ("hero stands-at-the-stack-point", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 15));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                var lastBy = new Dictionary<int, int>(); int heroKills = 0, kills = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step();
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastBy[e.Id] = e.Other;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.TryGetValue(e.Id, out int by)) { kills++; if (Ids.Kind(by) == Ids.KindUnit) heroKills++; }
                    }
                }
                return heroKills >= 10 ? null : $"the hero killed {heroKills} of 15 (fire {sim.State.Hearthfire.Hp:0}); he stood at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0})";
            }),
            // The hero bench: 40 runners drained his whole life with the 40 percent step back. He keeps some life through the night.
            ("hero steps-back-in-time", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 40));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                float lowest = float.MaxValue;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.State.Clock.Phase == Phase.Night) lowest = Math.Min(lowest, sim.State.Hero.Hp);
                }
                return lowest > 0.2f * sim.State.Hero.MaxHp ? null : $"the hero fell to {lowest:0} of {sim.State.Hero.MaxHp:0} life";
            }),
            // The hero bench, night 1: baby runners slip past while he shoots archers (fire 160). Runners and archers, the hero alone behind the
            // map's wall: the fire takes under 60.
            ("hero meets-the-ones-past-the-wall", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner_baby", 16)); scene.Night1.Add(("bone_archer_blue", 6));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                float fire0 = sim.State.Hearthfire.MaxHp;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); sim.Tick(); }
                float lost = fire0 - sim.State.Hearthfire.Hp;
                return lost < 60 ? null : $"the fire took {lost:0}";
            }),
            // His "once he's at melee with any enemy, should switch weapon", from hero.json's numbers.
            ("hero weapon-by-what-stands-near", set =>
            {
                var h = Scene.Start(0).Make(set).Content.Hero;
                if (PlanBot.WeaponFor(h, 5, 5) != Weapon.Sword) return "five runners within the sword's reach: not the sword";
                if (PlanBot.WeaponFor(h, 0, 1) != Weapon.Bow) return "one archer at 10 m: not the bow";
                return PlanBot.WeaponFor(h, 0, 0) == Weapon.Bow ? null : "nothing near: not the bow";
            }),
            // His "I hope it came from the brain": with a brain the hero only does what it scores; a guard scored with a monster past the wall
            // takes him between it and the fire; with every hero need at 0 he does nothing of his own at night.
            ("hero needs-from-the-brain", set =>
            {
                var scene = Scene.Start(100); scene.Buildings.RemoveAll(b => b.kind == "arrow_tower");
                scene.Night1.Add(("runner", 12));
                var sim = scene.Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:guard" ? 2 : c == "hero:stand" ? 1 : 0 });
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Day < 2 && sim.State.Hearthfire.Hp > 0; t++) { bot.Step(); sim.Tick(); }
                if (!bot.Log.Any(l => l.StartsWith("[hero:stand]"))) return "the hero never stood at the stack point though it was scored";
                var idle = Scene.Start(100).Make(set);
                var bot2 = new PlanBot(idle, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 400 * SimTime.TicksPerSecond && idle.State.Clock.Phase != Phase.Night; t++) { bot2.Step(); idle.Tick(); }
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot2.Step(); idle.Tick(); }
                return bot2.Log.Any(l => l.StartsWith("[hero:")) ? "the hero moved at night with no hero need scored" : null;
            }),
            // His "behind a wall the hero can hit with the weapon and not take damage" (23 Nov): the game checked, numbers printed. A full palisade
            // across the road at y -16, the hero just inside it with the sword, 20 runners piling outside.
            ("hero probe-sword-behind-the-wall", set =>
            {
                // the abbey itself (its cliffs close the road; on the small flat scene the runners walk round the wall's ends)
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
                sim.Apply(new HeroMove(new Vec2(2.5f, -14.6f)));   // just inside the map's gate, where the runners pile
                if (sim.State.Hero.Weapon != Weapon.Sword) sim.Apply(new HeroToggleWeapon());
                float dealt = 0, hp0 = sim.State.Hero.Hp, wallTook = 0; int busy = 0, kills = 0; var lastBy = new Dictionary<int, int>();
                int ticks = 0, near = 0;
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && sim.State.Clock.Phase == Phase.Night; t++)
                {
                    bool hit = false; ticks++;
                    if (t % 20 == 0) { var en = sim.World.Enemies; for (int q = 0; q < en.High; q++) if (en.IsAlive(q) && Vec2.Dist(new Vec2(en.x[q], en.y[q]), sim.State.Hero.Pos) <= 3) { near++; break; } }
                    foreach (var e in sim.Tick())
                    {
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other == sim.State.Hero.Id) { dealt += e.Amount; hit = true; lastBy[e.Id] = e.Other; }
                        if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindWall) wallTook += e.Amount;
                        if (e.Type == CoreEvents.Died && Ids.Kind(e.Id) == Ids.KindEnemy && lastBy.ContainsKey(e.Id)) kills++;
                    }
                    if (hit) busy++;
                }
                Console.WriteLine($"     probe: abbey night 1, the hero just inside the gate with the sword: dealt {dealt:0} ({dealt / Math.Max(1, busy / 20f):0.0} a second while hitting; {near} s with a runner within 3 m of him over a night of {ticks / 20} s), kills {kills}, his life lost {hp0 - sim.State.Hero.Hp:0} of {hp0:0}, the wall took {wallTook:0}, standing walls {SenseRules.WallsStanding(sim).Count}");
                return null;
            }),
            // His hero arithmetic, the facts only: on the abbey's night 1 with runners piled at the gate, the wall place gives the sword more than the
            // stand gives the bow and he takes nothing there.
            ("hero facts-at-the-wall", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "scripted", Scorer = (_, _) => 0 });
                (int sword, int bow, float dpsSword, float dpsBow, float taken) wall = default, stand = default; int seen = 0;
                for (int t = 0; t < 900 * SimTime.TicksPerSecond && !(sim.State.Clock.Day >= 2); t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.State.Clock.Phase != Phase.Night || t % 20 != 0) continue;
                    var w = bot.HeroAt("wall");
                    if (w.sword >= 5) { wall = w; stand = bot.HeroAt("stand"); seen++; break; }
                }
                if (seen == 0) return "never 5 monsters piled at a wall piece on night 1";
                if (wall.dpsSword <= stand.dpsBow) return $"at the wall the sword deals {wall.dpsSword:0} a second, at the stand the bow {stand.dpsBow:0}";
                return wall.taken <= 0.01f ? null : $"at the wall he would take {wall.taken:0} a second ({wall.sword} at the wall)";
            }),
            // Facts are measured once a game tick (the learner's Scorer asked them once per need it scored): the cached list equals a fresh one,
            // value for value, through a day and a night with the needs acting.
            ("facts cache-changes-nothing", set =>
            {
                var scene = FullLine(300); scene.Night1.Add(("runner", 12));
                var sim = scene.Make(set);
                PlanBot? bot = null; int checks = 0; string? bad = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => { var f = b.Facts(); return c == "need:towers" ? 1 : c == "hero:stand" ? 1 : 0; } });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && bad == null && sim.State.Clock.Day < 2; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 97 != 0) continue;
                    var a = bot.Facts().Select(x => x.Value).ToList(); var b = bot.FactsFresh().Select(x => x.Value).ToList(); checks++;
                    for (int i = 0; i < a.Count; i++) if (!(a[i] == b[i] || (float.IsNaN(a[i]) && float.IsNaN(b[i])))) { bad = $"{bot.Facts()[i].Name}: cached {a[i]} fresh {b[i]} at tick {t}"; break; }
                }
                return bad;
            }),
            // His "the hero could go towards the rift and already shoot down the enemy": the forward place lies past every tower's reach, on the road.
            ("hero forward-past-the-towers", set =>
            {
                var sim = FullLine(100).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 5 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                if (!f.ContainsKey("hero:at:forward:taken")) return "no forward facts";
                var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var towers = Standing(sim, "arrow_tower").ToList();
                var spot = road.OrderBy(q => Vec2.Dist(q, sim.State.Hearthfire.Pos)).FirstOrDefault(q => towers.All(t => Vec2.Dist(t.at, q) > 20) && Vec2.Dist(q, sim.State.Hearthfire.Pos) > 10);
                return spot.x == 0 && spot.y == 0 ? "no road past the towers' reach in the scene" : null;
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
            // The coverage arithmetic in damage (his "use dmg as a proxy instead of tower itself"): the abbey's night 2 (70 runners in three groups
            // 30 s apart) is a blast need; 2 fed arrow towers leave a blast gap, the script's pick for it is the volley tower, and 2 fed volley
            // towers close it.
            ("cover night-2-blast-gap", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; var rows = PlanBot.WaveRows(sim, 2);
                int arrow = T.FindBuilding("arrow_tower"), volley = T.FindBuilding("volley_tower");
                var kinds = new List<int> { arrow, volley };
                var a = PlanBot.Cover(T, sim.Content.Hero, rows, new List<int> { arrow, arrow }, kinds);
                var b = PlanBot.Cover(T, sim.Content.Hero, rows, new List<int> { volley, volley }, kinds);
                var (pick, n) = PlanBot.BestFor(T, a, "blast", kinds);
                string got = $"2 arrows: blast need {a.ByKind["blast"].need:0} have {a.ByKind["blast"].have:0}, pick {(pick >= 0 ? T.Buildings[pick].Name : "none")} x{n}; 2 volleys: blast have {b.ByKind["blast"].have:0}";
                Console.WriteLine("     cover: " + got);
                return a.ByKind["blast"].gap > 0 && pick == volley && b.ByKind["blast"].gap <= 0.125f * b.ByKind["blast"].need ? null : got;
            }),
            // His "2 arrow tower today might be 4 tomorrow if we half the dmg": the same wave and stage, the arrow tower's damage halved in this
            // game's rows: the script stands about twice as many to close the same need.
            ("cover halved-damage-doubles-the-towers", set =>
            {
                var sim = Sim.Create(MapData.FromFile(System.IO.Path.Combine(FindContentDir(), "maps", "abbey.json")), set, 1);
                var T = sim.Content.Tables; var rows = PlanBot.WaveRows(sim, 2);
                int arrow = T.FindBuilding("arrow_tower"); var kinds = new List<int> { arrow };
                var (_, n1) = PlanBot.BestFor(T, PlanBot.Cover(T, sim.Content.Hero, rows, new List<int>(), kinds), "blast", kinds);
                int wood = T.Items.Find("wood"); T.Buildings[arrow].FeedByItem[wood].Damage *= 0.5f;
                var (_, n2) = PlanBot.BestFor(T, PlanBot.Cover(T, sim.Content.Hero, rows, new List<int>(), kinds), "blast", kinds);
                T.Buildings[arrow].FeedByItem[wood].Damage *= 2f;
                return n2 >= 2 * n1 - 1 && n2 <= 2 * n1 + 1 ? null : $"arrow towers to close night 2: {n1} at full damage, {n2} at half";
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

        static string contentDir = "";
        static string FindContentDir() => contentDir;

        /// <summary>make bots-test [ONLY=name]: every test, or the one named.</summary>
        public static int Run(string contentDir, string[] args)
        {
            string? only = null;
            for (int i = 1; i < args.Length; i++) if (args[i] == "--only" && i + 1 < args.Length) only = args[++i];
            BotTests.contentDir = contentDir;
            var set = ContentSet.FromDirectory(contentDir);
            int failed = 0;
            foreach (var (name, run) in Tests)
            {
                if (only != null && !name.Contains(only)) continue;
                string? why;
                try { why = run(set); } catch (Exception e) { why = "threw " + e.GetType().Name + ": " + e.Message; }
                Console.WriteLine(why == null ? $"ok   {name}" : $"FAIL {name}: {why}");
                if (why != null) failed++;
            }
            Console.WriteLine(failed == 0 ? "bot tests: all pass" : $"bot tests: {failed} failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
