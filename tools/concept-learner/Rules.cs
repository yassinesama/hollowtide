using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// His balance rules as tests (23 Nov, "I want the rules that I give about the game to be kind of coded ... Is it codable as a test?").
    /// The list is data: tools/concept-learner/balance-rules.json, one entry per rule: his words, the date, what is measured, the allowed
    /// range, and the way it is measured: BENCH (a scripted setup, no learning: N towers behind the wall, or camps only with the hero
    /// fighting), BRAIN (the trained chooser's saved weights, for rules about a balanced player; on demand with --brain yes), ARITHMETIC
    /// (the bots' planner, no game played; none yet). One command measures them on the live content and prints rule by rule.
    ///   make concept-learner-chunk ARGS="rules"            the bench rules
    ///   make concept-learner-chunk ARGS="rules --brain yes" and the brain rules, naming the weights used
    /// </summary>
    public static class Rules
    {
        public static int Run(string content, Dictionary<string, string> a)
        {
            var rules = JArray.Parse(File.ReadAllText(Path.Combine(Program.Here(), "balance-rules.json")));
            bool brain = a.GetValueOrDefault("brain", "no") == "yes";
            string live = Bench.WaveContent(content, Path.Combine(Program.Here(), "out", "bench-content", "live"), null, false, false, 3000);
            var sb = new StringBuilder();
            sb.AppendLine($"Balance rules on {(a.ContainsKey("content") || Environment.GetEnvironmentVariable("PROOF_SRC") != null ? "the content" : "the live content")} {Program.ContentStamp(content)}, day 1 lasts {Program.Day1Seconds:0} s, {DateTime.Now:yyyy-MM-dd HH:mm}");
            int red = 0, gated = 0;   // gated: rules marked "gate": true (settled with him) that are out of range: the command then fails, and the push refuses
            BrainNumbers bn = null;
            foreach (JObject rule in rules)
            {
                string way = (string)rule["way"], measured, verdict;
                try
                {
                    bool ok;
                    switch ((string)rule["measure"])
                    {
                        case "night1-towers":
                        {
                            Bench.Timed(live, "night 1", "arrow_tower", (int)rule["towers"]);
                            var t = Bench.LastTimed; bool clean = t.fire <= 0 && t.wallsLost == 0 && !t.fell;
                            measured = $"fire damage {t.fire:0}, wall pieces lost {t.wallsLost}, wall damage {t.wallTaken:0}{(t.seconds >= 0 ? $", cleared in {t.seconds:0} s" : "")}";
                            ok = ((string)rule["expect"] == "clean") == clean;
                            break;
                        }
                        case "tower-speed":
                        {
                            string dir = Bench.WaveContent(content, Path.Combine(Program.Here(), "out", "bench-content", "rule-" + (string)rule["id"]), Bench.ParseWave((string)rule["wave"]), false, true, 3000);
                            var times = new Dictionary<string, double>();
                            foreach (var k in new[] { "arrow_tower", "volley_tower", "ballista_mast" }) { Bench.Timed(dir, "", k, (int)rule["towers"]); times[k] = Bench.LastTimed.seconds; }
                            measured = string.Join(", ", times.Select(kv => $"{kv.Key.Replace('_', ' ')} {(kv.Value < 0 ? "does not clear" : kv.Value.ToString("0") + " s")}"));
                            string f = (string)rule["fastest"];
                            ok = times[f] >= 0 && times.All(kv => kv.Key == f || kv.Value < 0 || kv.Value > times[f]);
                            break;
                        }
                        case "economy-ceiling":
                        {
                            // 24 Nov (design): the rows' price alone (175 wood) is not when stone can be had: a row says the fire's level
                            // that opens it ("level"), and that level has its own price on the fire's row. So the second is worked out:
                            // pure economy first pays the fire's level (Level2Second, the same sum the level 2 rule uses, its camps and
                            // sawmills read from that rule so they are typed once), then earns the gated makers' price.
                            var rows = JObject.Parse(File.ReadAllText(Path.Combine(content, "buildings.json")));
                            var saw = rows["sawmill"]["recipes"][0]; double woodPerPlank = (double)saw["in"]["wood"] / (double)saw["out"]["plank"];
                            double Price(string k) => (double)(rows[k]["cost"]["wood"] ?? 0) + woodPerPlank * (double)(rows[k]["cost"]["plank"] ?? 0);
                            var kinds = ((JArray)rule["rows"]).Select(k => (string)k).ToList();
                            int gate = kinds.Max(k => (int)(rows[k]["level"] ?? 1));
                            if (gate > 2) throw new InvalidOperationException($"the rule {rule["id"]} lists a row opened by the fire's level {gate}: the sum here knows the way to level 2 only");
                            var days = Days(content); double dawn2 = days.day1 + days.dusk + days.night, dusk2 = dawn2 + days.day2;
                            var level = rules.First(r => (string)r["measure"] == "fire-level-2"); int camps = (int)level["camps"];
                            double second;
                            if (gate < 2) { var w = Bench.EcoWood(content); double start = StartWood(content), cost = kinds.Sum(Price); second = w.day1 + start >= cost ? 0 : dawn2; measured = $"no fire level gates these rows; they cost {cost:0} wood, pure economy earns {w.day1} on day 1 (plus {start:0} at the start)"; }
                            else
                            {
                                double atLevel = Level2Second(content, camps, (int)level["sawmills"], 0), after = kinds.Where(k => (int)(rows[k]["level"] ?? 1) == gate).Sum(Price);
                                second = atLevel + after / (camps * WoodPerCampSecond(content));
                                measured = $"the fire's level {gate} opens {string.Join(" and ", kinds.Where(k => (int)(rows[k]["level"] ?? 1) == gate))}: pure economy ({camps} camps) has its price at {atLevel:0} s, then earns their {after:0} wood by {second:0} s; day 2 runs from {dawn2:0} to {dusk2:0} s";
                            }
                            ok = second >= dawn2 && second <= dusk2;
                            break;
                        }
                        case "fire-level-2":
                        {
                            double pure = Level2Second(content, (int)rule["camps"], (int)rule["sawmills"], 0), bal = Level2Second(content, (int)rule["camps"], (int)rule["sawmills"], (double)rule["balancedSpends"]);
                            var days = Days(content);
                            double dawn2 = days.day1 + days.dusk + days.night, dusk2 = dawn2 + days.day2;
                            measured = $"pure economy has the fire's level 2 price at {pure:0} s, a balanced player at {bal:0} s; day 2 runs from {dawn2:0} to {dusk2:0} s";
                            ok = pure >= dawn2 && pure <= dawn2 + (double)rule["firstMinutes"] && bal >= dawn2 + days.day2 / 2 && bal <= dusk2;
                            break;
                        }
                        case "hero-alone":
                        {
                            var h = Bench.HeroAlone(content);
                            measured = $"the hero alone on night {rule["night"]}: {(h.held ? "the fire stands" : "the fire falls")}, fire damage {h.fire:0}, his kills {h.kills}";
                            string want = (string)rule["expect"];   // "holds", "holds, not clean" (the fire stands but is hurt), or "fails"
                            ok = want == "fails" ? !h.held : want == "holds, not clean" ? h.held && h.fire > 0 : h.held;
                            break;
                        }
                        case "balanced-wood":
                        case "camps-joined":
                        case "camp-first":
                        {
                            if (!brain) { sb.AppendLine($"  skipped (BRAIN, on demand: --brain yes) | {rule["words"]}"); continue; }
                            bn ??= Brain(content);
                            if ((string)rule["measure"] == "balanced-wood")
                            {
                                measured = $"wood left at nightfall {bn.Left:0}, wood into the pile over day 1 {bn.Earned:0} (weights: generation {bn.Generation})";
                                ok = bn.Left >= (double)rule["leftMin"] && bn.Left <= (double)rule["leftMax"] && bn.Earned >= (double)rule["earnedMin"] && bn.Earned <= (double)rule["earnedMax"];
                            }
                            else if ((string)rule["measure"] == "camp-first")
                            {
                                measured = $"{bn.CampFirst.Count(x => x.ok)} of {bn.CampFirst.Count} test games rank the camp first (weights: generation {bn.Generation}); " + string.Join("; ", bn.CampFirst.Select(x => $"seed {x.seed} {x.line}"));
                                ok = bn.CampFirst.All(x => x.ok);
                            }
                            else
                            {
                                measured = $"{bn.NotJoined:0.#} camps or makers not joined at dusk, of {bn.Camps:0.#} camps (weights: generation {bn.Generation})";
                                ok = bn.NotJoined <= (double)rule["max"];
                            }
                            break;
                        }
                        default: measured = "no such measure"; ok = false; break;
                    }
                    verdict = ok ? "in range" : "OUT";
                    if (!ok) { red++; if ((bool?)rule["gate"] == true) gated++; }
                }
                catch (Exception e) { measured = "could not measure: " + e.Message; verdict = "OUT"; red++; }
                sb.AppendLine($"  {verdict,-8} | {way,-5} | {rule["words"]}");
                sb.AppendLine($"           measured: {measured}");
            }
            sb.AppendLine($"{red} out of range{(gated > 0 ? $", {gated} of them settled rules (gate)" : "")}");
            File.WriteAllText(Path.Combine(Program.Here(), "out", "balance-rules.txt"), sb.ToString());
            Console.Write(sb.ToString());
            return gated > 0 ? 1 : 0;
        }

        static (double day1, double dusk, double night, double day2) Days(string content)
        {
            var s = JObject.Parse(File.ReadAllText(Path.Combine(content, "seasons.json")));
            var list = s["daySecondsByNight"] as JArray;
            double d1 = list != null && list.Count > 0 ? (double)list[0] : (double)(s["daySeconds"] ?? 120), d2 = list != null && list.Count > 1 ? (double)list[1] : d1;
            return (d1, (double)(s["duskSeconds"] ?? 30), (double)(s["nightSeconds"] ?? 120), d2);
        }

        /// <summary>
        /// The arithmetic of the economy's ceiling, from the rows: camps up to the cap as early as the wood allows (each gives what its 4
        /// trees regrow), then the sawmills, then wood and planks pile up; the second both parts of the fire's level 2 price are there.
        /// spends: wood a balanced player also pays (towers, a wall), taken as soon as it is there after the camps.
        /// </summary>
        /// <summary>Wood a second one lumber camp sustains (its cutting rate, or what 4 trees regrow if that is less), from the rows.</summary>
        static double WoodPerCampSecond(string content)
        {
            var nodes = JObject.Parse(File.ReadAllText(Path.Combine(content, "nodes.json")));
            return Math.Min(1.0 / (double)nodes["woods"]["secondsPerItem"], 4 * (double)nodes["woods"]["regrowPerSecond"]);
        }
        static double StartWood(string content) => (double)(JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")))["startPile"]?["wood"] ?? 0);

        static double Level2Second(string content, int camps, int sawmills, double spends)
        {
            var rows = JObject.Parse(File.ReadAllText(Path.Combine(content, "buildings.json")));
            var map = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")));
            double wood = (double)(map["startPile"]?["wood"] ?? 0), planks = 0;
            double perCamp = WoodPerCampSecond(content);
            double campPrice = (double)rows["lumber_camp"]["cost"]["wood"], millPrice = (double)rows["sawmill"]["cost"]["wood"];
            var recipe = rows["sawmill"]["recipes"][0]; double inWood = (double)recipe["in"]["wood"], outPlank = (double)recipe["out"]["plank"], seconds = (double)recipe["seconds"];
            double needWood = 0, needPlank = 0;
            foreach (var c in (JArray)rows["hearthfire"]["levels"][0]["toNext"]) { if ((string)c["item"] == "wood") needWood = (double)c["count"]; if ((string)c["item"] == "plank") needPlank = (double)c["count"]; }
            int haveCamps = 0, haveMills = 0;
            for (int t = 0; t < 3000; t++)
            {
                while (haveCamps < camps && wood >= campPrice) { wood -= campPrice; haveCamps++; }
                if (haveCamps == camps && spends > 0 && wood >= spends) { wood -= spends; spends = 0; }
                while (haveCamps == camps && spends <= 0 && haveMills < sawmills && wood >= millPrice) { wood -= millPrice; haveMills++; }
                if (wood >= needWood && planks >= needPlank) return t;
                wood += haveCamps * perCamp;
                // the sawmills take wood only while planks are still short and the wood for the price is not touched
                double made = Math.Min(haveMills * outPlank / seconds, Math.Max(0, needPlank - planks));
                double takes = made * inWood / outPlank;
                if (wood - takes >= 0) { wood -= takes; planks += made; }
            }
            return 3000;
        }

        sealed class BrainNumbers { public double Left, Earned, NotJoined, Camps; public int Generation; public List<(ulong seed, bool ok, string line)> CampFirst; }

        /// <summary>The trained chooser on night 1 of the four test games: the means of what the brain rules read.</summary>
        static BrainNumbers Brain(string content)
        {
            var basePlan = Games.BasePlan();
            var st = Learn.State.Load(basePlan);
            var mine = new Policy(st.Played).Into(basePlan);
            var seeds = Games.Seeds("1-4");
            var recs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
            var games = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => games[i] = Games.Play(content, mine, seeds[i], 1, recs[i]));
            var first = games.Select(g => g.Nights.FirstOrDefault()).Where(n => n != null).ToList();
            return new BrainNumbers
            {
                Generation = st.Generation,
                CampFirst = Enumerable.Range(0, seeds.Count).Select(i => { bool ok = Games.CampFirst(games[i], out string l); return (seeds[i], ok, l); }).ToList(),
                Left = recs.Average(r => r.WoodAtNightfall.TryGetValue(1, out int w) ? w : 0),
                Earned = first.Count == 0 ? 0 : first.Average(n => n.PileAdded),
                NotJoined = first.Count == 0 ? 0 : first.Average(n => n.NotConnectedAtDusk),
                Camps = first.Count == 0 ? 0 : first.Average(n => n.StandingAtDusk.TryGetValue("lumber_camp", out int c) ? c : 0),
            };
        }
    }
}
