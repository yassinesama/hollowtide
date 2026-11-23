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
            sb.AppendLine($"Balance rules on the live content {Program.ContentStamp(content)}, day 1 lasts {Program.Day1Seconds:0} s, {DateTime.Now:yyyy-MM-dd HH:mm}");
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
                            var rows = JObject.Parse(File.ReadAllText(Path.Combine(content, "buildings.json")));
                            var saw = rows["sawmill"]["recipes"][0]; double woodPerPlank = (double)saw["in"]["wood"] / (double)saw["out"]["plank"];
                            double cost = ((JArray)rule["rows"]).Sum(k => (double)(rows[(string)k]["cost"]["wood"] ?? 0) + woodPerPlank * (double)(rows[(string)k]["cost"]["plank"] ?? 0));
                            var w = Bench.EcoWood(content);
                            double start = (double)(JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Games.Map + ".json")))["startPile"]?["wood"] ?? 0);
                            measured = $"the move to stone costs {cost:0} wood; pure economy earns {w.day1} on day 1 (plus {start:0} at the start) and {w.day2} on day 2";
                            ok = w.day1 + start < cost && w.day2 >= 0 && w.day1 + start + w.day2 >= cost;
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
                        {
                            if (!brain) { sb.AppendLine($"  skipped (BRAIN, on demand: --brain yes) | {rule["words"]}"); continue; }
                            bn ??= Brain(content);
                            if ((string)rule["measure"] == "balanced-wood")
                            {
                                measured = $"wood left at nightfall {bn.Left:0}, wood into the pile over day 1 {bn.Earned:0} (weights: generation {bn.Generation})";
                                ok = bn.Left >= (double)rule["leftMin"] && bn.Left <= (double)rule["leftMax"] && bn.Earned >= (double)rule["earnedMin"] && bn.Earned <= (double)rule["earnedMax"];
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

        sealed class BrainNumbers { public double Left, Earned, NotJoined, Camps; public int Generation; }

        /// <summary>The trained chooser on night 1 of the four test games: the means of what the brain rules read.</summary>
        static BrainNumbers Brain(string content)
        {
            var basePlan = Games.BasePlan();
            var st = Learn.State.Load(basePlan);
            var mine = new Policy(st.BestW ?? st.Mean).Into(basePlan);
            var seeds = Games.Seeds("1-4");
            var recs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
            var games = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => games[i] = Games.Play(content, mine, seeds[i], 1, recs[i]));
            var first = games.Select(g => g.Nights.FirstOrDefault()).Where(n => n != null).ToList();
            return new BrainNumbers
            {
                Generation = st.Generation,
                Left = recs.Average(r => r.WoodAtNightfall.TryGetValue(1, out int w) ? w : 0),
                Earned = first.Count == 0 ? 0 : first.Average(n => n.PileAdded),
                NotJoined = first.Count == 0 ? 0 : first.Average(n => n.NotConnectedAtDusk),
                Camps = first.Count == 0 ? 0 : first.Average(n => n.StandingAtDusk.TryGetValue("lumber_camp", out int c) ? c : 0),
            };
        }
    }
}
