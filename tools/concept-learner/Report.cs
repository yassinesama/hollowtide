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
    /// <summary>What he reads: nights held against the lane bot, and the learnt chooser as advice (when each concept is on, what tips it).</summary>
    public static class Report
    {
        static string Out(string name) { Directory.CreateDirectory(Path.Combine(Program.Here(), "out")); return Path.Combine(Program.Here(), "out", name); }

        /// <summary>The best chooser so far, or the mean when none is kept yet.</summary>
        static PlanBot.Plan Best(PlanBot.Plan lane, out Policy policy)
        {
            var st = Learn.State.Load(lane);
            policy = new Policy(st.BestW ?? st.Mean);
            var p = policy.Into(lane); p.Name = "concept-learner";
            return p;
        }

        public static int Eval(string content, Dictionary<string, string> a)
        {
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "7"));
            var lane = PlanBot.Plan.Read(Games.Lane);
            var mine = Best(lane, out var policy);
            var recs = seeds.Select(_ => new Recorder()).ToArray();
            var laneGames = new Tournament.GameResult[seeds.Count];
            var myGames = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, 2 * seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, k =>
            {
                int i = k % seeds.Count;
                if (k < seeds.Count) laneGames[i] = Games.Play(content, lane, seeds[i], nights);
                else myGames[i] = Games.Play(content, mine, seeds[i], nights, recs[i]);
            });
            var rec = new Recorder();
            foreach (var r in recs) rec.Merge(r);
            var sb = new StringBuilder();
            sb.AppendLine($"Concept learner against the lane bot, abbey, seeds {a.GetValueOrDefault("seeds", "1-4")}, nights 1 to {nights} (generation {Learn.State.Load(lane).Generation})");
            for (int i = 0; i < seeds.Count; i++)
                sb.AppendLine($"  seed {seeds[i]}: lane holds {Games.Held(laneGames[i])}, concept learner holds {Games.Held(myGames[i])} (fire never under {Games.FireLow(myGames[i]):0}%, lane {Games.FireLow(laneGames[i]):0}%)");
            sb.AppendLine($"  in all: lane {laneGames.Sum(Games.Held)} nights, concept learner {myGames.Sum(Games.Held)} nights");
            sb.AppendLine();
            sb.Append(Advice(policy, rec));
            File.WriteAllText(Out("advice.txt"), sb.ToString());
            File.WriteAllText(Out("best-chooser.json"), policy.Json().ToString());
            Console.Write(sb.ToString());
            return 0;
        }

        /// <summary>
        /// The chooser in words. Per concept: the nights it ran on (more than half the times it was asked), and the part of the situation that
        /// pushes it most (the biggest weight after its own leaning). Then per situation: the three concepts it leans on most.
        /// </summary>
        public static string Advice(Policy policy, Recorder rec)
        {
            var sb = new StringBuilder();
            var cs = Policy.Concepts;
            sb.AppendLine("Advice, concept by concept (on: the nights it ran on in the test games; pushed by: what in the situation moves it most)");
            for (int c = 0; c < cs.Length; c++)
            {
                var nightsOn = rec.ByNight.Where(kv => kv.Key.concept == c && kv.Value.Asks > 0).OrderBy(kv => kv.Key.night).Select(kv => (kv.Key.night, on: kv.Value.Yes * 2 > kv.Value.Asks)).ToList();
                string when = nightsOn.Count == 0 ? "never asked" : nightsOn.All(x => x.on) ? "always" : nightsOn.All(x => !x.on) ? "never" : "on nights " + Ranges(nightsOn.Where(x => x.on).Select(x => x.night).ToList());
                int strongest = Enumerable.Range(1, Situation.Size - 1).OrderByDescending(i => Math.Abs(policy.W[c * Situation.Size + i])).First();
                double w = policy.W[c * Situation.Size + strongest];
                sb.AppendLine($"  {cs[c],-12} {when}; pushed {(w >= 0 ? "on" : "off")} by {Situation.Parts[strongest].Name} ({w:+0.0;-0.0}): {Situation.Parts[strongest].What}");
            }
            sb.AppendLine();
            sb.AppendLine("Which concepts weigh most in which situation (mean score when asked; above 0 means it runs)");
            foreach (var tag in rec.Cells.Keys.Select(k => k.tag).Distinct().OrderBy(TagOrder))
            {
                var top = rec.Cells.Where(kv => kv.Key.tag == tag && kv.Value.Asks > 0).Select(kv => (c: kv.Key.concept, s: kv.Value.Score / kv.Value.Asks)).OrderByDescending(x => x.s).ToList();
                var off = top.Where(x => x.s <= 0).Select(x => cs[x.c]).ToList();
                sb.AppendLine($"  {tag,-18} first {string.Join(", ", top.Take(3).Select(x => $"{cs[x.c]} {x.s:0.0}"))}{(off.Count > 0 ? "; off: " + string.Join(", ", off) : "")}");
            }
            return sb.ToString();
        }

        static int TagOrder(string t) => t.StartsWith("nights") ? 0 : 1;

        static string Ranges(List<int> n)
        {
            var parts = new List<string>();
            for (int i = 0; i < n.Count;)
            {
                int j = i;
                while (j + 1 < n.Count && n[j + 1] == n[j] + 1) j++;
                parts.Add(i == j ? $"{n[i]}" : $"{n[i]} to {n[j]}");
                i = j + 1;
            }
            return string.Join(", ", parts);
        }

        /// <summary>
        /// Its best and worst test game as films, written by the bots' own film writer (hash checked), then added to his Replays menu next to
        /// the films already there (install_films.sh replaces the whole folder, so this adds instead): its old films and their index lines go,
        /// the others stay.
        /// </summary>
        public static int Films(string content, Dictionary<string, string> a)
        {
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "7"));
            var lane = PlanBot.Plan.Read(Games.Lane);
            var mine = Best(lane, out _);
            var results = new Tournament.GameResult[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => results[i] = Games.Play(content, mine, seeds[i], nights));
            var ranked = results.OrderByDescending(Games.Reward).ThenBy(r => r.Seed).ToList();   // the reward, so games that all fall on the same night are told apart by how long they lasted
            string Line(Tournament.GameResult r) => (Games.Held(r) == 0 ? "falls on night 1" : $"holds night {Games.Held(r)}") + (r.LostNight > 0 ? $", falls on night {r.LostNight}" : "") + $", fire never under {Games.FireLow(r):0}%";
            var picks = new List<(Tournament.GameResult, string)> { (ranked[0], $"best of {ranked.Count}: {Line(ranked[0])}"), (ranked[^1], $"worst of {ranked.Count}: {Line(ranked[^1])}") };
            string outDir = Out("films-run");
            Console.WriteLine(Tournament.Films(content, outDir, picks.Select(p => p.Item1).ToArray(), new[] { "concept" }, new[] { Games.Map }, 1, nights, Games.Threads, false,
                                               new Dictionary<string, PlanBot.Plan> { ["concept"] = mine }, picks, _ => "Concept learner"));
            return Install(Path.Combine(outDir, "films"));
        }

        static int Install(string src)
        {
            string dst = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "hollowtide", "Hollowtide", "films");
            Directory.CreateDirectory(dst);
            var mine = JArray.Parse(File.ReadAllText(Path.Combine(src, "index.json")));
            var index = File.Exists(Path.Combine(dst, "index.json")) ? JArray.Parse(File.ReadAllText(Path.Combine(dst, "index.json"))) : new JArray();
            foreach (var old in index.Where(e => (string)e["personality"] == "Concept learner").ToList())
            {
                var f = Path.Combine(dst, (string)old["file"]);
                if (File.Exists(f)) File.Delete(f);
                index.Remove(old);
            }
            foreach (var e in mine) { File.Copy(Path.Combine(src, (string)e["file"]), Path.Combine(dst, (string)e["file"]), true); index.Add(e); }
            File.WriteAllText(Path.Combine(dst, "index.json"), "[\n" + string.Join(",\n", index.Select(e => e.ToString(Newtonsoft.Json.Formatting.None))) + "\n]\n");
            Console.WriteLine($"films: {mine.Count} Concept learner films added to his Replays ({index.Count} in all) in {dst}");
            return 0;
        }
    }
}
