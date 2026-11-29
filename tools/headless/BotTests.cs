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
    public static partial class BotTests
    {
        /// <summary>A small map built in code: the fire at (0,0), one rift, trees, a start set, a pile; day 1 at dawn.</summary>
        public sealed class Scene
        {
            public Vec2 Rift = new Vec2(2, -44);
            public readonly List<Vec2> Trees = new List<Vec2>();
            /// <summary>Wood in each tree. FTT-397: since rules 146 a cut tree is gone (it no longer regrows under its camp), so a scene about balance, not about a grove running out, gives its trees more.</summary>
            public int TreeAmount = 40;
            /// <summary>Quarries (stone in the ground a mine works).</summary>
            public readonly List<Vec2> Quarries = new List<Vec2>();
            /// <summary>Other ground a mine works, by its node kind (iron, coal ...), 600 in each.</summary>
            public readonly List<(string kind, Vec2 at)> Ground = new List<(string, Vec2)>();
            public readonly List<(string kind, Vec2 at, int rot)> Buildings = new List<(string, Vec2, int)>();
            public readonly List<List<Vec2>> Belts = new List<List<Vec2>>();
            public readonly List<(Vec2 a, Vec2 b, string kind)> Walls = new List<(Vec2, Vec2, string)>();
            /// <summary>Rock on the ground, as rectangles from one corner to the other: nothing is built there and nothing walks there.</summary>
            public readonly List<(Vec2 a, Vec2 b)> Rocks = new List<(Vec2, Vec2)>();
            public readonly Dictionary<string, int> Pile = new Dictionary<string, int>();
            /// <summary>Night 1's monsters from the rift (none when empty): kind and count, in one group.</summary>
            public readonly List<(string enemy, int count)> Night1 = new List<(string, int)>();
            /// <summary>The game's options for this scene (the hero as an extra: HeroDoesNotAttack).</summary>
            public SimOptions? Options;

            /// <summary>
            /// FTT-397: from rules 146 a camp or mine whose row says onNode stands on a node it works. A prebuilt one drawn beside its trees or
            /// rocks (before that) gets a node of its row's first kind at its middle, so the scene loads and the camp still has its grove.
            /// </summary>
            void UnderGatherers(ContentSet set)
            {
                foreach (var b in Buildings)
                {
                    if (set.Buildings[b.kind] is not JObject row || row["onNode"]?.Value<bool>() != true || row["nodeKinds"] is not JArray kinds || kinds.Count == 0) continue;
                    string kind = (string)kinds[0]!; float h = (row["tiles"]?.Value<float>() ?? 2) / 2, work = row["workRadius"]?.Value<float>() ?? 0;
                    bool Under(Vec2 n) => Math.Abs(n.x - b.at.x) <= h && Math.Abs(n.y - b.at.y) <= h;
                    var mine = kinds.Select(k => (string)k!).ToHashSet();
                    var nodes = (mine.Contains("woods") ? Trees : Enumerable.Empty<Vec2>()).Concat(mine.Contains("quarry") ? Quarries : Enumerable.Empty<Vec2>()).Concat(Ground.Where(g => mine.Contains(g.kind)).Select(g => g.at)).ToList();
                    // FTT-504: from rules 156 (a row with a workRadius) the gatherer stands BESIDE its nodes: the rules leave out a node under its
                    // footprint (World.LeaveOutNodesBeneath), so it needs one within its work radius that is not under it; else one goes beside it
                    int rules = Options?.Rules ?? 0;
                    if (work > 0 && (rules == 0 || rules >= World.RulesBeside))
                    {
                        if (nodes.Any(n => !Under(n) && Vec2.Dist(n, b.at) <= work)) continue;
                        var at = BesideFree(b.at, h);
                        if (kind == "woods") Trees.Add(at); else if (kind == "quarry") Quarries.Add(at); else Ground.Add((kind, at));
                        continue;
                    }
                    if (nodes.Any(Under)) continue;
                    if (kind == "woods") Trees.Add(b.at); else if (kind == "quarry") Quarries.Add(b.at); else Ground.Add((kind, b.at));
                }
            }

            /// <summary>FTT-504: a spot just off a gatherer's side (its half size h) that no other prebuilt building or belt of the scene is near: north, east, south, west.</summary>
            Vec2 BesideFree(Vec2 at, float h)
            {
                static float ToSegment(Vec2 p, Vec2 a, Vec2 c) { var d = c - a; float l = d.x * d.x + d.y * d.y; float t = l == 0 ? 0 : Math.Clamp(((p.x - a.x) * d.x + (p.y - a.y) * d.y) / l, 0, 1); return Vec2.Dist(p, a + d * t); }
                foreach (var u in new[] { new Vec2(0, 1), new Vec2(1, 0), new Vec2(0, -1), new Vec2(-1, 0) })
                {
                    var q = at + u * (h + 1.5f);
                    bool clear = Buildings.All(o => Vec2.Dist(o.at, at) < 0.1f || Vec2.Dist(o.at, q) > 3f)
                        && Belts.All(l => l.Zip(l.Skip(1), (a, c) => ToSegment(q, a, c)).All(d => d > 1.6f))
                        && Walls.All(w => ToSegment(q, w.a, w.b) > 1.6f);
                    if (clear) return q;
                }
                return at + new Vec2(0, h + 1.5f);
            }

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
                UnderGatherers(set);
                var j = new JObject
                {
                    ["lengthsIn"] = "tiles", ["tileMetres"] = 1, ["name"] = "bot test", ["width"] = 120, ["height"] = 120, ["origin"] = "centre",
                    ["maxRing"] = 3, ["hearthfire"] = new JObject { ["pos"] = new JArray(0, 0) }, ["startRevealRadius"] = 80, ["fireClearTiles"] = 4,
                    ["startLevel"] = 3, ["riftsAlwaysVisible"] = true,
                    ["startPile"] = new JObject(Pile.Select(kv => new JProperty(kv.Key, kv.Value))),
                    ["nodes"] = new JArray(Trees.Select((t, i) => new JObject { ["id"] = "tree" + i, ["kind"] = "woods", ["pos"] = P(t), ["radius"] = 1.0, ["amount"] = TreeAmount, ["purity"] = 1.0, ["tree"] = "leafy" }).Concat(Quarries.Select((q, i) => new JObject { ["id"] = "quarry" + i, ["kind"] = "quarry", ["pos"] = P(q), ["radius"] = 1.0, ["amount"] = 4000, ["purity"] = 2.0 })).Concat(Ground.Select((g, i) => new JObject { ["id"] = g.kind + i, ["kind"] = g.kind, ["pos"] = P(g.at), ["radius"] = 1.0, ["amount"] = 600, ["purity"] = 1.0 }))),
                    ["water"] = new JArray(), ["mountains"] = new JArray(Rocks.Select((r, i) => new JObject { ["id"] = "rock_" + i, ["passable"] = false, ["polygon"] = new JArray(P(r.a), P(new Vec2(r.b.x, r.a.y)), P(r.b), P(new Vec2(r.a.x, r.b.y))) })), ["forest"] = new JArray(), ["plateaus"] = new JArray(),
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
        /// <summary>
        /// FTT-397: the middle of a refiner unturned (in north, out south) whose entry tile is the tile under this belt end: its width and depth
        /// from the row, the entry the middle of its north side (the west of two), so its exit is the tile straight below its south side.
        /// </summary>
        static Vec2 RefinerUnder(ContentSet set, string kind, Vec2 beltEnd)
        {
            var row = set.Buildings[kind] as JObject; float tiles = row?["tiles"]?.Value<float>() ?? 1, depth = row?["depth"]?.Value<float>() ?? tiles;
            return new Vec2(beltEnd.x + (tiles % 2 == 0 ? 0.5f : 0f), beltEnd.y - 0.5f - depth / 2);
        }
        /// <summary>FTT-397: the tile a refiner from RefinerUnder gives on, straight below its south side.</summary>
        static Vec2 RefinerExit(ContentSet set, string kind, Vec2 beltEnd)
        {
            var row = set.Buildings[kind] as JObject; float tiles = row?["tiles"]?.Value<float>() ?? 1, depth = row?["depth"]?.Value<float>() ?? tiles;
            return new Vec2(beltEnd.x, beltEnd.y - 1 - depth);
        }
        /// <summary>
        /// Where a camp stands by the tree nearest this point, for scenes on a real map. FTT-397: on it (rules 146 to 155). FTT-504: from rules 156
        /// beside it, the nearest spot the rules take (no tree under it, the tree in its work radius).
        /// </summary>
        static Vec2 CampBy(Sim sim, Vec2 near)
        {
            var st = sim.State; int k = sim.Content.Tables.FindBuilding("lumber_camp"); Vec2 best = near; float d = float.MaxValue;
            for (int s = 0; s < st.Nodes.High; s++)
                if (st.Nodes.IsAlive(s) && st.NodeKindName(st.Nodes.Items[s].Kind) == "woods" && st.Nodes.Items[s].OccupiedBy == 0 && Vec2.Dist(st.Nodes.Items[s].Pos, near) < d) { d = Vec2.Dist(st.Nodes.Items[s].Pos, near); best = st.Nodes.Items[s].Pos; }
            if (!sim.World.BesideNow(sim.Content.Tables.Buildings[k])) return sim.SnapBuilding(best, k, 0);
            var tries = new List<Vec2>();
            for (int dx = -5; dx <= 5; dx++) for (int dy = -5; dy <= 5; dy++) tries.Add(sim.SnapBuilding(best + new Vec2(dx, dy), k, 0));
            foreach (var q in tries.Distinct().OrderBy(q => Vec2.DistSq(q, best)))
                if (sim.World.CheckBuilding(k, q, out _) == null) return q;
            return sim.SnapBuilding(best, k, 0);
        }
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
        // Every list of this class whose name ends in Tests, in name order: a new file of tests (BotTests.<Family>.cs) needs no line here.
        static IEnumerable<(string Name, Func<ContentSet, string?> Run)> Tests =>
            typeof(BotTests).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                .Where(f => f.Name.EndsWith("Tests", StringComparison.Ordinal) && f.FieldType == typeof((string, Func<ContentSet, string?>)[]))
                .OrderBy(f => f.Name, StringComparer.Ordinal)
                .SelectMany(f => ((string Name, Func<ContentSet, string?> Run)[])f.GetValue(null)!);

        /// <summary>The tests of what both areas share; the rest are in BotTests.&lt;Family&gt;.cs, one file per family of names.</summary>
        static readonly (string Name, Func<ContentSet, string?> Run)[] SharedTests =
        {
            // The learner's weights are by name: Facts() is exactly FactNames, in order, from the first second.
            ("facts fixed-names", set =>
            {
                var (sim, bot) = Play(set, FullLine(50), Only(), 1);
                var names = PlanBot.FactNames(sim.Content.Tables).Select(n => n.Name).ToList();
                var got = bot.Facts().Select(f => f.Name).ToList();
                return names.SequenceEqual(got) ? null : $"Facts has {got.Count} names, FactNames {names.Count}; first difference: " + names.Zip(got).FirstOrDefault(x => x.First != x.Second);
            }),
            // His "they can build during night too": a need scored at night still acts (slower, not forbidden).
            ("needs act-at-night", set =>
            {
                var sim = OpenLine(200).Make(set);
                PlanBot? bot = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => sim.State.Clock.Phase == Phase.Night && c == "need:damage" && Acts(bot!, c) < 1 ? 1 : 0 });
                for (int t = 0; t < 1500 * SimTime.TicksPerSecond && !(sim.State.Clock.Phase == Phase.Night && Acts(bot, "need:damage") > 0); t++) { bot.Step(); sim.Tick(); }
                return Acts(bot, "need:damage") > 0 && sim.State.Clock.Phase == Phase.Night ? null : $"towers never acted at night (phase {sim.State.Clock.Phase}): " + string.Join("; ", bot.Skipped);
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
            // Facts are measured once a game tick (the learner's Scorer asked them once per need it scored): the cached list equals a fresh one,
            // value for value, through a day and a night with the needs acting.
            ("facts cache-changes-nothing", set =>
            {
                var scene = FullLine(300); scene.Night1.Add(("runner", 12));
                var sim = scene.Make(set);
                PlanBot? bot = null; int checks = 0; string? bad = null;
                bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (b, c) => { var f = b.Facts(); return c == "need:damage" ? 1 : c == "hero:stand" ? 1 : 0; } });
                for (int t = 0; t < 600 * SimTime.TicksPerSecond && bad == null && sim.State.Clock.Day < 2; t++)
                {
                    bot.Step(); sim.Tick();
                    if (t % 97 != 0) continue;
                    var a = bot.Facts().Select(x => x.Value).ToList(); var b = bot.FactsFresh().Select(x => x.Value).ToList(); checks++;
                    for (int i = 0; i < a.Count; i++) if (!(a[i] == b[i] || (float.IsNaN(a[i]) && float.IsNaN(b[i])))) { bad = $"{bot.Facts()[i].Name}: cached {a[i]} fresh {b[i]} at tick {t}"; break; }
                }
                return bad;
            }),
        };

        /// <summary>
        /// Bot tests turned off, their code kept (the bots' twin of sim-tests/Off.cs): name and why. Every run skips them and prints
        /// "off  name: why"; HT_TESTS_OFF=1 runs them too. This is the one place the switch lives.
        /// </summary>
        static readonly Dictionary<string, string> Off = new Dictionary<string, string>
        {
            // FTT-441: fishing is off since FTT-431 (d848d8d7, his call 28 Nov: the fishery is hidden, the barracks need no fish).
            ["need:fish machine-and-belt"] = "fishing off, his call 28 Nov (FTT-431)",
            ["hero:fish brings-fish-to-the-barracks"] = "fishing off, his call 28 Nov (FTT-431)",
            ["garrison raiders-killed-before-the-stock"] = "fishing off, his call 28 Nov (FTT-431): its stock is fish",
        };
        static bool OffRuns => Environment.GetEnvironmentVariable("HT_TESTS_OFF") == "1";

        /// <summary>
        /// FTT-441 (the lead, 28 Nov: no new red, as FTT-448 for the rules): the bot tests red at the last commit, written in
        /// docs/tools/architecture/known-red/bots.txt (one name per line, "#" lines are notes, the list only shrinks). They still run; a red one
        /// prints "red" and does not fail the run, a green one prints "now green, take it off the list". Any other red test fails the run.
        /// </summary>
        static HashSet<string> KnownRed(string contentDir)
        {
            var path = System.IO.Path.Combine(contentDir, "..", "docs", "tools", "architecture", "known-red", "bots.txt");
            return System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToHashSet() : new HashSet<string>();
        }

        static string contentDir = "";
        static string FindContentDir() => contentDir;

        /// <summary>make bots-test [ONLY=name]: every test, or the one named.</summary>
        public static int Run(string contentDir, string[] args)
        {
            string? only = null;
            for (int i = 1; i < args.Length; i++) if (args[i] == "--only" && i + 1 < args.Length) only = args[++i];
            BotTests.contentDir = contentDir;
            var set = ContentSet.FromDirectory(contentDir);
            int failed = 0; var known = KnownRed(contentDir);
            foreach (var stale in Off.Keys.Except(Tests.Select(t => t.Name))) { Console.WriteLine($"FAIL off list: no test named \"{stale}\""); failed++; }
            foreach (var (name, run) in Tests)
            {
                if (only != null && !only.Split(',').Any(part => name.Contains(part))) continue;   // FTT-441: ONLY=a,b runs the tests named with a or b
                if (!OffRuns && Off.TryGetValue(name, out var off)) { Console.WriteLine($"off  {name}: {off}"); continue; }
                string? why;
                try { why = run(set); } catch (Exception e) { why = "threw " + e.GetType().Name + ": " + e.Message; }
                if (known.Contains(name)) { Console.WriteLine(why == null ? $"ok   {name} (now green, take it off known-red/bots.txt)" : $"red  {name} (known red): {why}"); continue; }
                Console.WriteLine(why == null ? $"ok   {name}" : $"FAIL {name}: {why}");
                if (why != null) failed++;
            }
            Console.WriteLine(failed == 0 ? "bot tests: all pass" : $"bot tests: {failed} failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
