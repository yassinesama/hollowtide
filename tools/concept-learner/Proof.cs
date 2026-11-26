using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// A standard run and its curve (23 Nov, his "come up with a number that is enough so that we do the same number each time ... plot a
    /// graph"). A run is counted in rounds and tested at fixed rounds (proof.sh: 0, 5, 10, 20, 40, 80, 120, 160, 200): the four test games in
    /// the three kinds of game on the real wave, and held out variants of the wave. Each test adds a point to a tracked file,
    /// tools/concept-learner/proofs/night N-name.json: the recipe (content and code commits, stage, reward version, population, seeds,
    /// kinds, variant range, fresh or kept weights), the points, the training curve, where it saturated (the first point after which the
    /// test score gains less than 2 percent of its range over the next two points), the standard amount (that round plus a quarter), and
    /// the result in one plain line.
    ///   proof-point --name N --night 1 --state S [--fresh yes --code C]   one test of the state S, added to the file
    /// </summary>
    public static class Proof
    {
        /// <summary>
        /// seed-classes --seeds 1-40 --nights N --state S: which seeds give the SAME game (by the game's course: the night it falls on and what was built, in order), the towers alone and the full
        /// game, with the weights that are played. To pick a test set of seeds that are really different games.
        /// </summary>
        /// <summary>
        /// night-rows --seeds S --nights N --state W --file F [--brain "shown name"]: one line per game and night into out/F.jsonl, for his
        /// question of 24 Nov on wall pieces ("losing wall pieces is actually ok ... how can we weight that correctly?"): the night's
        /// own record as the bots' runner writes it (walls lost, wall damage, the breach account, fire damage, wood spent rebuilding,
        /// what stood at dusk) with the setting, the brain's name and the night the game falls on. Measured, nothing judged here.
        /// </summary>
        public static int NightRows(string content, Dictionary<string, string> a)
        {
            int night = int.Parse(a.GetValueOrDefault("nights", "12")); var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-40"));
            var basePlan = Games.BasePlan(); var mine = new Policy(Learn.State.Load(basePlan).Played).Into(basePlan);
            string brain = a.GetValueOrDefault("brain", "").Replace('_', ' '), path = Path.Combine(Program.Here(), "out", a.GetValueOrDefault("file", "night-rows") + ".jsonl");
            var lines = new List<string>(); int games = 0, threw = 0;
            foreach (var kd in Games.Kinds.Where(k => !k.Drill))
            {
                var g = new Tournament.GameResult[seeds.Count]; var recs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
                Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => g[i] = Games.PlayCaught(content, mine, seeds[i], night, recs[i], kd.Hero, false));
                for (int gi = 0; gi < g.Length; gi++)
                {
                    var r = g[gi];
                    if (!Games.Ok(r)) { threw++; continue; }
                    games++;
                    foreach (var n in r.Nights)
                    {
                        var j = JObject.Parse(r.NightJson(n));
                        j["setting"] = kd.Name; j["brain"] = brain; j["falls_on"] = r.LostNight; j["nights_asked"] = night; j["breach_count"] = n.Breaches.Count;
                        // the bot's own night line: the fight session's wall numbers of 24 Nov (1ba6d1af: seconds the road stood open, monsters
                        // let in, pieces put back, the price of the pieces lost), the mends, and the wall facts of 26 Nov (FTT-120: seconds any way stood open, the
                        // damage a second let in, the towers lost and their price). Read by name, so this program also builds on
                        // scripts older than those numbers (the rows then simply lack them).
                        var line = recs[gi].Bot?.Nights.FirstOrDefault(x => x.Night == n.Night);
                        if (line != null)
                            foreach (string f in new[] { "RoadOpen", "RoadClear", "LetIn", "PutBack", "LostWood", "WallsMended", "BuildingsMended", "RepairCost", "LostPrice", "Open", "LetInDamage", "TowersLostPrice", "TowersLost" })
                            {
                                var fi = line.GetType().GetField(f); if (fi == null) continue;
                                object v = fi.GetValue(line);
                                j["bot_" + f] = v is System.Collections.IDictionary dct ? JObject.FromObject(dct) : JToken.FromObject(v);
                            }
                        j.Remove("breaches");   // the list itself is long; its count, its first tick and the monsters alive then are kept
                        lines.Add(j.ToString(Newtonsoft.Json.Formatting.None));
                    }
                }
            }
            File.AppendAllLines(path, lines);
            Console.WriteLine($"night-rows: {lines.Count} rows of {games} games ({threw} threw, left out) added to {path}");
            return 0;
        }

        public static int SeedClasses(string content, Dictionary<string, string> a)
        {
            int night = int.Parse(a.GetValueOrDefault("nights", "6")); var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-40"));
            var basePlan = Games.BasePlan(); var mine = new Policy(Learn.State.Load(basePlan).Played).Into(basePlan);
            foreach (var kd in Games.Kinds.Where(k => !k.Drill))
            {
                var g = new Tournament.GameResult[seeds.Count];
                Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => g[i] = Games.PlayCaught(content, mine, seeds[i], night, new Recorder { Light = true }, kd.Hero, false));
                var threw = Enumerable.Range(0, seeds.Count).Where(i => !Games.Ok(g[i])).ToList();
                if (threw.Count > 0) Console.WriteLine($"  {threw.Count} games threw (seeds {string.Join(",", threw.Select(i => seeds[i]))}), left out: {g[threw[0]].Error}");
                var classes = Enumerable.Range(0, seeds.Count).Where(i => Games.Ok(g[i])).GroupBy(i => Course(g[i])).OrderBy(gr => seeds[gr.First()]).ToList();
                Console.WriteLine($"seed classes, {kd.Name}, {night} nights: {classes.Count} different games among {seeds.Count} seeds");
                foreach (var c in classes) Console.WriteLine($"  seeds {string.Join(",", c.Select(i => seeds[i]))}: falls on {(g[c.First()].LostNight > 0 ? g[c.First()].LostNight.ToString() : "none")}, {g[c.First()].Ticks} ticks, hash {g[c.First()].SimHash:x16}");
                Console.WriteLine($"  one seed per different game: {string.Join(",", classes.Select(c => seeds[c.First()]))}");
            }
            return 0;
        }

        /// <summary>
        /// The course of a game: the night it falls on and everything the bot built, in order (its own log without the hero's lines). Two
        /// seeds with the same course are the same game for a test, even when a few rolls differ (the game's hash differs for every seed:
        /// on 24 Nov 40 seeds gave 40 hashes and about 9 courses).
        /// </summary>
        public static string Course(Tournament.GameResult g) =>
            g.LostNight + ":" + string.Join("|", g.PlanLog.Where(l => l.StartsWith("[need:") || l.StartsWith("[belts]") || l.StartsWith("[red]") || l.StartsWith("[rebuild]") || l.StartsWith("[grow]")));

        /// <summary>
        /// The need a line of the bot's log belongs to: its own tag "[need:x]", or the need of the concept the line is logged under
        /// ("[repair]" is need:repair), read from the bots' own list (PlanBot.NeedOfConcept), never typed here. Null for any other line.
        /// (24 Nov: counted by the bracket's text alone, need:repair read 0 acts a game while it mended 50 to 224 times.)
        /// </summary>
        static Dictionary<string, string> needOfConcept;
        public static string NeedOfLine(string l)
        {
            if (needOfConcept == null)
            {
                var f = typeof(PlanBot).GetField("NeedOfConcept", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                needOfConcept = f?.GetValue(null) as Dictionary<string, string> ?? throw new InvalidOperationException("the bots' list of which concept serves which need (PlanBot.NeedOfConcept) is not there any more: ask the bots session where it went");
            }
            if (l == null || l.Length < 3 || l[0] != '[') return null;
            int end = l.IndexOf(']'); if (end < 2) return null;
            string tag = l.Substring(1, end - 1);
            return tag.StartsWith("need:") ? tag : needOfConcept.TryGetValue(tag, out string need) ? need : null;
        }

        /// <summary>Games of a test point that threw: written into the point (how many, of which part, which seeds, the first message), so they are seen and never read as a result.</summary>
        static void NoteErrors(JObject point, string part, Tournament.GameResult[] g, List<ulong> seeds)
        {
            var e = point["errorGames"] as JObject; if (e == null) point["errorGames"] = e = new JObject { ["count"] = 0, ["parts"] = new JArray() };
            var bad = Enumerable.Range(0, g.Length).Where(i => !Games.Ok(g[i])).ToList();
            e["count"] = (int)e["count"] + bad.Count;
            ((JArray)e["parts"]).Add($"{part}: {bad.Count} of {g.Length} threw (seeds {string.Join(", ", bad.Select(i => seeds[i]))})");
            if (e["first"] == null) e["first"] = g[bad[0]].Error;
        }

        public static int Point(string content, Dictionary<string, string> a)
        {
            int night = int.Parse(a.GetValueOrDefault("night", "1"));
            string name = a["name"], dir = Path.Combine(Program.Here(), "proofs"), file = Path.Combine(dir, a.GetValueOrDefault("file", $"night{night}-{name}") + ".json");
            Directory.CreateDirectory(dir);
            var basePlan = Games.BasePlan();
            var st = Learn.State.Load(basePlan);
            var mine = new Policy(st.Played).Into(basePlan);
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            var j = File.Exists(file) ? JObject.Parse(File.ReadAllText(file)) : new JObject
            {
                ["night"] = night,
                ["recipe"] = new JObject
                {
                    ["content"] = a.GetValueOrDefault("content-commit", Program.ContentStamp(content)), ["code"] = a.GetValueOrDefault("code", "working tree"),
                    ["stage"] = Games.Stage, ["allow"] = Games.Stages["stages"][Games.Stage]["allow"], ["campCap"] = Policy.CampCap, ["reward"] = Games.RewardVersion,
                    ["hiddenUnits"] = Policy.Shape, ["masks"] = Policy.MasksFile, ["draw"] = int.Parse(a.GetValueOrDefault("draw", "0")), ["weights"] = Policy.Size, ["population"] = int.Parse(a.GetValueOrDefault("pop", "48")), ["seedsPerRound"] = int.Parse(a.GetValueOrDefault("train-seeds", "3")),
                    ["kinds"] = new JArray(Games.Kinds.Select(k => $"{k.Name} x{k.Weight}")), ["variants"] = "the wave's size and each monster kind times 0.75 to 1.5, drawn per seed from the round's number",
                    ["lostEarningsFrom"] = Games.BestWoodFrom, ["stateFile"] = "tools/concept-learner/out/" + Path.GetFileName(Learn.StateFile), ["startedFrom"] = a.GetValueOrDefault("fresh", "yes") == "yes" ? "fresh weights" : "kept weights", ["day1Seconds"] = Program.Day1Seconds, ["testSeeds"] = a.GetValueOrDefault("seeds", "1-4"),
                    ["nudges"] = "drawn in mirrored pairs; the best copy is the round's top on the same seeds",
                    ["plays"] = Learn.Play != "best" ? "the centre of the bell curve (since 24 Nov)" : "the best copy so far",
                    ["race"] = a.GetValueOrDefault("race", "no") == "yes" ? "every copy plays the round's first seed, the better half plays the others, the top quarter is taken from those; the two copies not nudged always play every seed" : "no: every copy plays every seed",
                    ["floor"] = a.TryGetValue("floor", out string fl) ? $"shrinking, {fl}" : "a third of the start, constant",
                    ["move"] = a.GetValueOrDefault("move", "0.7") + " of the way to the top quarter each round",
                },
                ["points"] = new JArray(),
            };
            // the commits this curve played, in order (a run goes on from the one before on a newer commit, taken only at a test point)
            {
                var pins = j["pins"] as JArray; if (pins == null) j["pins"] = pins = new JArray();
                string code = a.GetValueOrDefault("code", "working tree"), cc = a.GetValueOrDefault("content-commit", Program.ContentStamp(content));
                if (pins.Count == 0 || (string)pins.Last["code"] != code || (string)pins.Last["content"] != cc)
                    pins.Add(new JObject { ["fromRound"] = st.Generation, ["code"] = code, ["content"] = cc, ["reward"] = Games.RewardVersion, ["stage"] = Games.Stage });
            }
            // the hero's strike (the hero session's script): the two numbers it works with, kept in every curve's recipe (design, 24 Nov)
            j["recipe"]["heroStrike"] = $"looks every {PlanBot.StrikeReact} s; strikes only when the blow leaves him {PlanBot.StrikeKeeps:0.##} of his life";
            if (st.Leans.Count > 0) j["recipe"]["leans"] = st.Leans;   // starting leans set by hand on these weights, once each
            // the test: every kind of game on the real wave
            var point = new JObject { ["round"] = st.Generation, ["games"] = st.Games, ["seconds"] = Math.Round(st.Seconds) };
            double total = 0, weights = Games.Kinds.Sum(k => k.Weight);
            var held = new JObject(); var heroTogether = new JObject();
            foreach (var kd in Games.Kinds)
            {
                var ks = seeds;   // the seeds whose game of this kind played to its end (a game that throws is reported and left out)
                var recs = ks.Select(_ => new Recorder { Light = true }).ToArray();
                var g = new Tournament.GameResult[ks.Count];
                Parallel.For(0, ks.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => g[i] = Games.PlayCaught(content, mine, ks[i], night, recs[i], kd.Hero, kd.Drill));
                if (g.Any(x => !Games.Ok(x)))
                {
                    var okAt = Enumerable.Range(0, g.Length).Where(i => Games.Ok(g[i])).ToList();
                    NoteErrors(point, kd.Name, g, seeds);
                    if (okAt.Count == 0) throw new InvalidOperationException($"every test game of the kind \"{kd.Name}\" threw, nothing to average: {g[0].Error}");
                    ks = okAt.Select(i => ks[i]).ToList(); recs = okAt.Select(i => recs[i]).ToArray(); g = okAt.Select(i => g[i]).ToArray();
                }
                // how many of the test games are really different games (24 Nov, found by the hero session: ks 1 to 12 gave only 5
                // different games, so "4 of 4" could be 2 games counted twice): by the game's own hash
                if (point["distinctGames"] == null) point["distinctGames"] = new JObject();
                point["distinctGames"][kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together"] = g.Select(Course).Distinct().Count();
                var termSum = new Dictionary<string, double>();
                double score = Enumerable.Range(0, ks.Count).Average(i => kd.Drill ? Games.DrillReward(g[i], recs[i], termSum) : Games.Reward(g[i], recs[i], termSum));
                // the score term by term (reward.json's keys; costs as minus), a mean over the test games: where a kind of game's points come from
                if (point["terms"] == null) point["terms"] = new JObject();
                point["terms"][kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together"] = new JObject(termSum.Where(kv => kv.Value != 0).OrderBy(kv => kv.Value).Select(kv => new JProperty(kv.Key, Math.Round(kv.Value / ks.Count, 1))));
                // each night apart: where the test games stand after it, and the towers by kind that fought it (first test game)
                string key0 = kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together";
                var perNight = new JArray();
                for (int nn = 1; nn <= night; nn++)
                {
                    // means over the test games that played this night (23 Nov, asked by the pages session: the first game alone read wrong);
                    // seconds to clear over the games that held it only
                    var bs = recs.Select(r => r.Bot?.Nights.FirstOrDefault(x => x.Night == nn)).Where(b => b != null).ToList();
                    var ns = g.Select(x => x.Nights.FirstOrDefault(y => y.Night == nn)).Where(n => n != null).ToList();
                    var heldHere = Enumerable.Range(0, g.Length).Where(i => g[i].LostNight == 0 ? g[i].LastNight >= nn : g[i].LostNight > nn).ToList();
                    double Mean<T>(List<T> xs, Func<T, double> f) => xs.Count == 0 ? 0 : Math.Round(xs.Average(f), 1);
                    var woodFall = recs.Where(r => r.WoodAtNightfall.ContainsKey(nn)).ToList(); var woodDawn = recs.Where(r => r.WoodAtDawn.ContainsKey(nn)).ToList();
                    var clear = heldHere.Select(i => recs[i].HeroFightSeconds(nn)).Where(x => x >= 0).ToList();
                    perNight.Add(new JObject
                    {
                        ["night"] = nn, ["held"] = heldHere.Count, ["of"] = g.Length, ["over"] = "means over the test games that played this night; secondsToClear over the games that held it",
                        ["fireDamage"] = Math.Round(g.Average(x => x.Nights.Where(y => y.Night == nn).Sum(y => y.CoreDamage)), 1),
                        ["towersByKind"] = new JObject(bs.SelectMany(b => b.Towers.Values).GroupBy(t => t.Kind).OrderBy(gr => gr.Key).Select(gr => new JProperty(gr.Key, Math.Round(gr.Count() / (double)bs.Count, 1)))),
                        ["wallDamage"] = Mean(bs, b => b.WallsTaken), ["piecesLost"] = Mean(bs, b => b.WallsLost), ["heroKills"] = Mean(ns, n => Games.HeroKills(n)), ["towerKills"] = Mean(ns, n => Games.TowerKills(n)),
                        ["planksAtDawn"] = Mean(recs.Where(r => r.AtDawn.ContainsKey(nn)).ToList(), r => r.AtDawn[nn].planks),
                        ["towersFed"] = Mean(Enumerable.Range(0, recs.Length).Where(i => recs[i].Bot?.Nights.Any(x => x.Night == nn) == true).ToList(), i => Games.Fed(recs[i].Bot.Nights.First(x => x.Night == nn), recs[i]).fed),
                        ["towersFedShare"] = Math.Round(Enumerable.Range(0, recs.Length).Where(i => recs[i].Bot?.Nights.Any(x => x.Night == nn) == true).Select(i => Games.Fed(recs[i].Bot.Nights.First(x => x.Night == nn), recs[i]).share).DefaultIfEmpty(0).Average(), 2),
                        ["towers"] = Mean(bs, b => b.Towers.Count),
                        // goods that came onto a belt ending at a tower that cannot take them, that day (the bots' own count, 9da86170; wanted 0)
                        ["wrongGoodsEntered"] = Mean(ns, n => n.Wrong.Entered.Values.Sum()), ["wrongGoodsSeconds"] = Mean(ns, n => n.Wrong.Seconds.Values.Sum()),
                        // goods that left a split toward the base or a refiner while a tower behind it was short of them (the bots' count, 9ebc1598;
                        // wanted 0, a few either way is noise)
                        ["splitLeakItems"] = Mean(ns, n => n.Leaks.Items.Values.Sum()), ["splitLeakFirst"] = ns.Select(n => n.Leaks.First).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "",
                        ["wrongGoodsFirst"] = ns.Select(n => n.Wrong.First).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "",
                        ["sawmillsAtDusk"] = Mean(ns, n => n.StandingAtDusk.TryGetValue("sawmill", out int sm) ? sm : 0),
                        ["towersThatFiredByKind"] = new JObject(bs.SelectMany(b => b.Towers.Values).Where(t => t.Shots > 0).GroupBy(t => t.Kind).OrderBy(gr => gr.Key).Select(gr => new JProperty(gr.Key, Math.Round(gr.Count() / (double)bs.Count, 1)))),
                        ["towerEmptySecondsWorst"] = Mean(bs, b => b.Towers.Count == 0 ? 0 : b.Towers.Values.Max(t => t.EmptySeconds)),
                        ["blocksAtNightfall"] = Mean(recs.Where(r => r.BlocksAtNightfall.ContainsKey(nn)).ToList(), r => r.BlocksAtNightfall[nn]),
                        ["woodAtNightfall"] = Mean(woodFall, r => r.WoodAtNightfall[nn]), ["woodAtDawnAfter"] = Mean(woodDawn, r => r.WoodAtDawn[nn]),
                        // the hero's damage by weapon (from the game's hit events, never the seconds a weapon is in hand)
                        ["heroDamageByWeapon"] = new JObject(ns.SelectMany(n => n.DamageBy.Where(kv => kv.Key.StartsWith("hero"))).GroupBy(kv => kv.Key).OrderBy(gr => gr.Key).Select(gr => new JProperty(gr.Key, Math.Round(gr.Sum(kv => kv.Value) / ns.Count)))),
                        ["secondsToClear"] = clear.Count == 0 ? 0 : Math.Round(clear.Average()),
                    });
                }
                point[key0 + "Nights"] = perNight;
                // the red report: what was built and did not work, by reason (not for the hero drill, which builds nothing)
                if (!kd.Drill) { if (point["red"] == null) point["red"] = new JObject(); point["red"][key0] = Red.Of(g, recs, night); }
                // the first sawmill of each test game (the bot's own log line: the day and the second it was placed), "none" when never
                point[key0 + "FirstSawmill"] = new JArray(g.Select(x => { string l = x.PlanLog.FirstOrDefault(y => y.StartsWith("[need:planks]") && y.Contains("sawmill")); if (l == null) return "none"; var w = l.Split(' '); return w.Length > 3 ? $"{w[1]} {w[2]} {w[3]}" : l; }));
                total += kd.Weight / weights * score;
                string key = kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together";
                point[key] = Math.Round(score, 1);
                held[key] = new JArray(g.Select(x => x.LostNight > 0 ? x.LostNight : 99));   // 99: held every night played
                var firsts = g.Select(x => x.Nights.LastOrDefault()).Where(n => n != null).ToList();
                var bots = recs.Select(r => r.Bot?.Nights.LastOrDefault()).Where(b => b != null).ToList();
                if (kd.Name == "base alone")
                {
                    point["toBar"] = new JArray(Enumerable.Range(0, ks.Count).Select(i => Games.HeldToBar(g[i], recs[i], out _)));
                    point["fireDamage"] = Math.Round(g.Average(x => x.Nights.Sum(n => n.CoreDamage)), 1);
                    point["wallDamage"] = bots.Count == 0 ? 0 : Math.Round(bots.Average(b => b.WallsTaken), 1);
                    point["towers"] = bots.Count == 0 ? 0 : Math.Round(bots.Average(b => (double)b.Towers.Count), 1);
                    point["camps"] = firsts.Count == 0 ? 0 : Math.Round(firsts.Average(n => (double)(n.StandingAtDusk.TryGetValue("lumber_camp", out int c) ? c : 0)), 1);
                    point["woodLeft"] = Math.Round(recs.Average(r => (double)(r.WoodAtNightfall.Count == 0 ? 0 : r.WoodAtNightfall.Values.Last())), 1);
                }
                if (kd.Name == "together")
                {
                    // the camp first rule (BRAIN), on the real game, in his words: the first thing built on day 1 is a lumber camp
                    var cf = Enumerable.Range(0, ks.Count).Select(i => { bool ok = Games.CampFirst(g[i], out string l); return (seed: ks[i], ok, l); }).ToList();
                    point["economyFirst"] = new JObject
                    {
                        ["secondsToFirstCamp"] = new JArray(g.Select(x => Games.FirstCampSecond(x))),
                        ["campsAt60"] = Math.Round(g.Average(x => (double)Games.CampsBy(x, 56)), 1), ["campsAt120"] = Math.Round(g.Average(x => (double)Games.CampsBy(x, 116)), 1),
                        ["woodByCampsDay1"] = Math.Round(g.Average(x => (double)((x.Nights.FirstOrDefault(n => n.Night == 1)?.PileAdded ?? 0) - Games.HeroHands(x, 1)))),
                        ["woodByHeroHandsDay1"] = Math.Round(g.Average(x => (double)Games.HeroHands(x, 1))),
                        ["firstBuilt"] = new JArray(g.Select(x => { Games.CampFirst(x, out string l); return l; })),
                    };
                    // what the repair need did, per test game (the bot's own log lines), and of those the wall pieces
                    // the repair need's acts are logged under the tag of the concept it runs, "[repair]" (24 Nov, the fight session: counted by
                    // "[need:repair]" they read 0 a game while the need acted 50 to 224 times)
                    bool IsRepair(string l) => NeedOfLine(l) == "need:repair";
                    // the counts are the night record's own numbers (the fight session's NightLine.WallsMended and BuildingsMended, be800c02), not words in a log line
                    double Mended(Func<PlanBot.NightLine, int> of) => recs.Any(r => r.Bot != null) ? Math.Round(recs.Where(r => r.Bot != null).Average(r => (double)r.Bot.Nights.Sum(of)), 1) : 0;
                    point["repairs"] = new JObject { ["perGame"] = Mended(n => n.WallsMended + n.BuildingsMended), ["ofWalls"] = Mended(n => n.WallsMended), ["ofBuildings"] = Mended(n => n.BuildingsMended), ["first"] = g.SelectMany(x => x.PlanLog).FirstOrDefault(IsRepair) ?? "" };
                    // what each need DID, from the bot's own log: lines a game, a mean over the test games (a new need shows here the day it first acts)
                    point["needsDid"] = new JObject(g.SelectMany(x => x.PlanLog).Select(NeedOfLine).Where(n => n != null).GroupBy(n => n).OrderBy(gr => gr.Key).Select(gr => new JProperty(gr.Key, Math.Round(gr.Count() / (double)g.Length, 1))));
                    // what the blocks bought (design, 24 Nov: 80 blocks were spent by nightfall 7 on the fire's next level, not on walls): the
                    // fire's growth lines of the bot's log, a game, beside what each need did and the blocks left at each nightfall
                    point["fireGrew"] = new JObject { ["perGame"] = Math.Round(g.Average(x => (double)x.PlanLog.Count(l => l.StartsWith("[grow]"))), 1), ["lines"] = new JArray(g[0].PlanLog.Where(l => l.StartsWith("[grow]")).Select(l => l.Length > 90 ? l.Substring(0, 90) : l)) };
                    point["campFirst"] = new JObject { ["passes"] = cf.Count(x => x.ok), ["of"] = cf.Count, ["rule"] = "on day 1 the first thing the bot builds is a lumber camp, nothing else before it (the first five things built are listed)", ["asks"] = new JArray(cf.Select(x => $"seed {x.seed} {(x.ok ? "passes" : "FAILS")}: {x.l}")) };
                }
                if (kd.Name == "together") heroTogether = new JObject(recs[0].HeroSeconds.Select(kv => new JProperty(kv.Key.Replace("hero:", ""), kv.Value)));
                if (kd.Name == "hero drill")
                {
                    point["heroSecondsByChoiceDrill"] = new JObject(recs[0].HeroSeconds.Select(kv => new JProperty(kv.Key.Replace("hero:", ""), kv.Value)));
                    point["heroLifeLost"] = firsts.Count == 0 ? 0 : Math.Round(firsts.Average(n => n.HeroDamageTaken), 1);
                    point["heroSwordSeconds"] = Math.Round(recs.Average(r => (double)r.SwordSeconds), 1);
                    point["heroWallSeconds"] = Math.Round(recs.Average(r => (double)(r.HeroSeconds.TryGetValue("hero:wall", out int w) ? w : 0)), 1);
                    point["heroFireDamage"] = Math.Round(g.Average(x => x.Nights.Sum(n => n.CoreDamage)), 1);
                    point["drillWallDamage"] = bots.Count == 0 ? 0 : Math.Round(bots.Average(b => b.WallsTaken), 1);
                    point["drillPiecesLost"] = bots.Count == 0 ? 0 : Math.Round(bots.Average(b => (double)b.WallsLost), 1);
                    point["heroDamage"] = firsts.Count == 0 ? 0 : Math.Round(firsts.Average(n => (double)n.DamageBy.Where(kv => kv.Key.StartsWith("hero")).Sum(kv => kv.Value)), 1);
                    point["heroSecondsToClear"] = Math.Round(recs.Average(r => Math.Max(0, r.HeroFightSeconds(night))), 1);
                }
            }
            point["score"] = Math.Round(total, 1);
            // the wide test (24 Nov, design): beside the 4 test seeds, a set of seeds chosen to give different games (--wide, from
            // seed-classes), the towers alone and the full game on the real wave; from round 100 design judges the pass on it
            if (a.TryGetValue("wide", out string wideArg) && wideArg != "")
            {
                var ws = Games.Seeds(wideArg); var wide = new JObject { ["seeds"] = wideArg };
                foreach (var kd in Games.Kinds.Where(k => !k.Drill))
                {
                    var wr = ws.Select(_ => new Recorder { Light = true }).ToArray(); var wg = new Tournament.GameResult[ws.Count];
                    Parallel.For(0, ws.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => wg[i] = Games.PlayCaught(content, mine, ws[i], night, wr[i], kd.Hero, false));
                    if (wg.Any(x => !Games.Ok(x))) { NoteErrors(point, "wide test, " + kd.Name, wg, ws); wg = wg.Where(Games.Ok).ToArray(); }
                    string key = kd.Name == "base alone" ? "base" : "together";
                    wide[key] = new JObject
                    {
                        ["distinct"] = wg.Select(Course).Distinct().Count(), ["of"] = wg.Length, ["threw"] = ws.Count - wg.Length,
                        ["falls"] = new JArray(wg.Select(x => x.LostNight > 0 ? x.LostNight : 99)),
                        ["heldByNight"] = new JArray(Enumerable.Range(1, night).Select(nn => wg.Count(x => x.LostNight == 0 ? x.LastNight >= nn : x.LostNight > nn))),
                    };
                }
                point["wide"] = wide;
            }
            // the centre of the bell curve on the same test games (23 Nov, from a Codex review of the method): everything above plays the
            // best so far, one copy picked on three training seeds; the centre is the average the training really moves, never measured before
            {
                bool playsCentre = Learn.Play != "best";
                point["plays"] = playsCentre ? "the centre of the bell curve" : "the best copy so far";
                var centre = new JObject { ["what"] = playsCentre ? "the best copy so far (one of a round's 48, picked on 3 training seeds) on the same test games; everything else in this point plays the centre of the bell curve" : "the centre of the bell curve (the weights' averages) on the same test games; everything else in this point plays the best copy so far" };
                if (st.NotPlayed == null) { centre["score"] = point["score"]; centre["same"] = "no best copy yet: the point itself plays the centre"; }
                else
                {
                    var cplan = new Policy(st.NotPlayed).Into(basePlan); double ctotal = 0; var cheld = new JObject();
                    foreach (var kd in Games.Kinds)
                    {
                        var recs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
                        var g = new Tournament.GameResult[seeds.Count];
                        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => g[i] = Games.PlayCaught(content, cplan, seeds[i], night, recs[i], kd.Hero, kd.Drill));
                        if (g.Any(x => !Games.Ok(x)))
                        {
                            var okAt = Enumerable.Range(0, g.Length).Where(i => Games.Ok(g[i])).ToList();
                            NoteErrors(point, "the other weights, " + kd.Name, g, seeds);
                            if (okAt.Count == 0) { centre[kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together"] = "every game threw"; continue; }
                            recs = okAt.Select(i => recs[i]).ToArray(); g = okAt.Select(i => g[i]).ToArray();
                        }
                        double score = Enumerable.Range(0, g.Length).Average(i => kd.Drill ? Games.DrillReward(g[i], recs[i]) : Games.Reward(g[i], recs[i]));
                        string key = kd.Name == "base alone" ? "base" : kd.Name == "hero drill" ? "hero" : "together";
                        ctotal += kd.Weight / weights * score; centre[key] = Math.Round(score, 1);
                        cheld[key] = new JArray(g.Select(x => x.LostNight > 0 ? x.LostNight : 99));
                        if (kd.Name == "base alone") centre["toBar"] = new JArray(Enumerable.Range(0, g.Length).Select(i => Games.HeldToBar(g[i], recs[i], out _)));
                        if (kd.Name == "together") { centre["campFirst"] = Enumerable.Range(0, g.Length).Count(i => Games.CampFirst(g[i], out _)); centre["secondsToFirstCamp"] = new JArray(g.Select(x => Games.FirstCampSecond(x))); }
                    }
                    centre["score"] = Math.Round(ctotal, 1); centre["held"] = cheld;
                }
                point[playsCentre ? "bestCopy" : "centre"] = centre;
            }
            point["heroSecondsByChoiceTogether"] = heroTogether;
            point["held"] = held;
            // held out variants of the wave (never trained on), the base alone on the first test seed: towers built and held or not
            var outs = new JArray();
            foreach (var sc in a.GetValueOrDefault("scales", "0.75,1.25,1.5").Split(','))
            {
                double x = double.Parse(sc, System.Globalization.CultureInfo.InvariantCulture);
                string vdir = Games.Variant(content, Path.Combine(Program.Here(), "out", "variant-content", $"proof-{name}-{sc}"), night, x, _ => 1.0);
                var vrec = new Recorder { Light = true };
                var vg = Games.PlayCaught(vdir, mine, seeds[0], night, vrec, Games.Kinds[0].Hero, false);
                if (!Games.Ok(vg)) { outs.Add(new JObject { ["scale"] = x, ["threw"] = vg.Error }); continue; }
                var vb = vrec.Bot?.Nights.LastOrDefault();
                outs.Add(new JObject { ["scale"] = x, ["falls"] = vg.LostNight > 0 ? vg.LostNight : 99, ["towers"] = vb?.Towers.Count ?? 0, ["fireDamage"] = Math.Round(vg.Nights.Sum(n => n.CoreDamage)), ["wallsLost"] = vb?.WallsLost ?? 0 });
            }
            point["heldOut"] = outs;
            var points = (JArray)j["points"];
            foreach (var old in points.Where(p => (int)p["round"] == st.Generation).ToList()) points.Remove(old);
            points.Add(point);
            j["trainBest"] = new JArray(st.History.Select(h => h["top"]));
            j["trainMean"] = new JArray(st.History.Select(h => h["mean"]));
            // saturation: the first point after which the test score gains less than 2 percent of its range over the next two points
            var sc2 = points.Select(p => (round: (int)p["round"], score: (double)p["score"])).OrderBy(p => p.round).ToList();
            double range = sc2.Count == 0 ? 0 : sc2.Max(p => p.score) - sc2.Min(p => p.score);
            int saturated = -1;
            for (int i = 0; i + 2 < sc2.Count && saturated < 0; i++)
                if (range > 0 && sc2[i + 1].score - sc2[i].score < 0.02 * range && sc2[i + 2].score - sc2[i].score < 0.02 * range) saturated = sc2[i].round;
            j["saturatedAt"] = saturated < 0 ? null : saturated;
            j["standardRounds"] = saturated < 0 ? null : (int)(Math.Ceiling(saturated * 1.25 / 5.0) * 5);
            var bar = ((JArray)point["toBar"]).Select(x => (int)x).ToList();
            j["result"] = bar.All(x => x >= night)
                ? $"round {st.Generation}: night {night} held to his bar on all {bar.Count} test games (towers alone); score {point["score"]}"
                : $"round {st.Generation}: night {night} to his bar on {bar.Count(x => x >= night)} of {bar.Count} test games (towers alone); score {point["score"]}";
            File.WriteAllText(file, j.ToString());
            Console.WriteLine("nights: " + string.Join(" | ", new[] { "base", "hero", "together" }.Select(k => k + " " + string.Join(", ", ((JArray)point[k + "Nights"]).Select(x => $"n{x["night"]} held {x["held"]}/{x["of"]} {x["towersByKind"].ToString(Newtonsoft.Json.Formatting.None)}")))));
            {
                // the brief he reads in ten seconds, numbers only
                JToken N(string k, int nn, string f) => ((JArray)point[k + "Nights"]).FirstOrDefault(x => (int)x["night"] == nn)?[f];
                string Kinds(JToken t) => t == null ? "-" : t.ToString(Newtonsoft.Json.Formatting.None).Replace("\"", "").Replace("_tower", "");
                int last = night;
                double hk = (double?)N("together", last, "heroKills") ?? 0, tk = (double?)N("together", last, "towerKills") ?? 0;
                Console.WriteLine($"brief: round {st.Generation} | first camp at second {string.Join(", ", point["economyFirst"]?["secondsToFirstCamp"] ?? new JArray())} | test game 1 {((JArray)point["economyFirst"]?["firstBuilt"])?.FirstOrDefault()} | camps at second 60: {point["economyFirst"]?["campsAt60"]}, at 120: {point["economyFirst"]?["campsAt120"]} | wood the camps brought in on day 1: {point["economyFirst"]?["woodByCampsDay1"]} (the hero's hands: {point["economyFirst"]?["woodByHeroHandsDay1"]}) | towers fed night {last}: {N("together", last, "towersFed")} of {N("together", last, "towers")}, {100 * ((double?)N("together", last, "towersFedShare") ?? 0):0} percent of the night (towers alone: {N("base", last, "towersFed")} of {N("base", last, "towers")}, {100 * ((double?)N("base", last, "towersFedShare") ?? 0):0} percent) | sawmill (full game, per test game): {string.Join(", ", point["togetherFirstSawmill"])} | sawmills standing night {last}: {N("together", last, "sawmillsAtDusk")} | towers night {last}: {Kinds(N("together", last, "towersByKind"))}, that fired: {Kinds(N("together", last, "towersThatFiredByKind"))}, worst seconds empty {N("together", last, "towerEmptySecondsWorst")} | camp first {point["campFirst"]?["passes"]} of {point["campFirst"]?["of"]} | "
                    + string.Join(" | ", new[] { "base", "hero", "together" }.Select(k => k + ": " + string.Join(", ", ((JArray)point[k + "Nights"]).Select(x => $"n{x["night"]} {x["held"]}/{x["of"]}"))))
                    + $" | {point["red"]?["together"]?["brief"]}"
                    + $" | goods leaving a split while a tower behind it is short, per night: {string.Join(", ", ((JArray)point["togetherNights"]).Select(x => $"n{x["night"]} {x["splitLeakItems"]}"))}"
                    + $" | blocks in the pile at each nightfall: {string.Join(", ", ((JArray)point["togetherNights"]).Select(x => $"n{x["night"]} {x["blocksAtNightfall"]}"))}; the fire grew {point["fireGrew"]?["perGame"]} times a game ({string.Join("; ", ((JArray)point["fireGrew"]?["lines"] ?? new JArray()).Select(x => (string)x))})"
                    + $" | repairs a game: {point["repairs"]?["perGame"]} (wall pieces {point["repairs"]?["ofWalls"]}, buildings {point["repairs"]?["ofBuildings"]}; before 24 Nov this line read 0 by a wrong count of mine)"
                    + $" | what each need did, log lines a game: {string.Join(", ", ((JObject)point["needsDid"] ?? new JObject()).Properties().Select(p => p.Name.Replace("need:", "") + " " + p.Value))}"
                    + $" | goods on a belt to a tower that cannot take them, all days: {((JArray)point["togetherNights"]).Sum(x => (double?)x["wrongGoodsEntered"] ?? 0)}{(((JArray)point["togetherNights"]).Select(x => (string)x["wrongGoodsFirst"]).FirstOrDefault(x => !string.IsNullOrEmpty(x)) is string wf ? " (first: " + wf + ")" : "")}"
                    + $" | towers alone night {last}: {Kinds(N("base", last, "towersByKind"))}, sawmill {string.Join(", ", point["baseFirstSawmill"])} | wood unspent at nightfall {last}: {N("together", last, "woodAtNightfall")} | hero's share of kills night {last}: {(hk + tk > 0 ? 100 * hk / (hk + tk) : 0):0}%");
            }
            {
                bool pc = Learn.Play != "best"; var c = (JObject)point[pc ? "bestCopy" : "centre"]; string a1 = pc ? "the centre (played)" : "best copy so far (played)", a2 = pc ? "the best copy so far" : "the centre";
                string H(JToken t) => t == null ? "-" : string.Join(",", ((JArray)t).Select(x => (int)x == 99 ? "all" : "falls n" + x));
                Console.WriteLine(c["held"] == null ? $"brief: best and centre: {c["same"]}"
                    : $"brief: {a1} against {a2}, same test games: score {point["score"]} against {c["score"]} (base {point["base"]} / {c["base"]}, hero {point["hero"]} / {c["hero"]}, together {point["together"]} / {c["together"]}); {a2} holds: base {H(c["held"]["base"])}; hero {H(c["held"]["hero"])}; together {H(c["held"]["together"])}; to his bar {string.Join(",", c["toBar"])}; camp first {c["campFirst"]} of {seeds.Count}, first camp at second {string.Join(", ", c["secondsToFirstCamp"])}");
            }
            Console.WriteLine($"brief: different games among the {seeds.Count} test seeds (by the game's course: the night it falls on and what was built, in order): towers alone {point["distinctGames"]?["base"]}, full game {point["distinctGames"]?["together"]}, hero drill {point["distinctGames"]?["hero"]}"
                + (point["wide"] is JObject wd ? $" | wide test, seeds {wd["seeds"]}: full game {wd["together"]["distinct"]} different games of {wd["together"]["of"]}, night {night} held in {((JArray)wd["together"]["heldByNight"]).Last} (each night: {string.Join(", ", (JArray)wd["together"]["heldByNight"])}); towers alone {wd["base"]["distinct"]} different of {wd["base"]["of"]}, night {night} held in {((JArray)wd["base"]["heldByNight"]).Last} (each night: {string.Join(", ", (JArray)wd["base"]["heldByNight"])})" : ""));
            if (point["errorGames"] is JObject eg)
                Console.WriteLine($"brief: ERROR GAMES: {eg["count"]} games threw and are left out of every number above (never counted as held or lost): {string.Join("; ", (JArray)eg["parts"])}; the first: {eg["first"]}");
            foreach (var k in new[] { "base", "hero", "together" })
                Console.WriteLine($"terms {k} ({point[k]}): " + string.Join(", ", ((JObject)point["terms"][k]).Properties().Select(x => $"{x.Name} {x.Value}")));
            Console.WriteLine($"proof point: round {st.Generation}, {st.Games} games, {st.Seconds:0} s trained: score {point["score"]} (base {point["base"]}, hero {point["hero"]}, together {point["together"]}); to his bar {string.Join(",", bar)}; towers {point["towers"]}, camps {point["camps"]}, wood left {point["woodLeft"]}; hero drill: fire damage {point["heroFireDamage"]}, life lost {point["heroLifeLost"]}, sword {point["heroSwordSeconds"]} s, at the wall {point["heroWallSeconds"]} s; saturated at {(saturated < 0 ? "not yet" : saturated.ToString())}");
            return 0;
        }
    }
}
