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
    /// The red report (23 Nov, his "If a tower or smtg is red for too long. It should be removed and you should investigate why that was the
    /// case after the game"): after the test games, each thing the bot built that did not work, grouped by reason, with counts.
    /// Until the bots' own red watch logs each building (kind, place, seconds red, reason), it is built from what the game record has:
    /// towers that never fired, towers' seconds empty, makers' idle seconds by the game's reason, makers not joined at dusk.
    /// Counts are means over the test games of that kind, per night (a maker's idle time is of the day before the night).
    /// </summary>
    public static class Red
    {
        /// <summary>A tower counts as starved when it stood empty this many seconds of a night; makers' idle time counts from this many maker-seconds a day.</summary>
        const int EmptyFrom = 30, IdleFrom = 60;
        static readonly Dictionary<string, string> IdleWords = new Dictionary<string, string>
        {
            ["OutputFull"] = "output full, nothing takes its goods away", ["NoInput"] = "nothing comes in to work on", ["NodeEmpty"] = "nothing left to cut or dig",
        };

        /// <summary>The report of one kind of game: lines "night N: count reason", and the one line for the brief.</summary>
        public static JObject Of(Tournament.GameResult[] g, Recorder[] recs, int nights)
        {
            var rows = new JArray(); var brief = new List<string>();
            for (int nn = 1; nn <= nights; nn++)
            {
                var bs = recs.Select(r => r.Bot?.Nights.FirstOrDefault(x => x.Night == nn)).Where(b => b != null).ToList();
                var ns = g.Select(x => x.Nights.FirstOrDefault(y => y.Night == nn)).Where(n => n != null).ToList();
                var found = new List<(double count, string unit, string reason)>();
                if (bs.Count > 0)
                {
                    double never = bs.Average(b => (double)b.Towers.Values.Count(t => t.Shots == 0 && t.EmptySeconds < EmptyFrom));
                    double starved = bs.Average(b => (double)b.Towers.Values.Count(t => t.Shots == 0 && t.EmptySeconds >= EmptyFrom));
                    double ranOut = bs.Average(b => (double)b.Towers.Values.Count(t => t.Shots > 0 && t.EmptySeconds >= EmptyFrom));
                    if (never > 0) found.Add((never, "towers", "never fired: no monster came within reach (it had ammo)"));
                    if (starved > 0) found.Add((starved, "towers", "never fired: no ammo reached them"));
                    if (ranOut > 0) found.Add((ranOut, "towers", $"fired, then stood empty {EmptyFrom} seconds or more"));
                }
                if (ns.Count > 0)
                {
                    double notJoined = ns.Average(n => (double)n.NotConnectedAtDusk);
                    if (notJoined > 0) found.Add((notJoined, "buildings", "idle for lack of belt, input or shots at dusk"));
                    foreach (string why in ns.SelectMany(n => n.IdleProducerSeconds.Keys).Distinct().OrderBy(x => x))
                    {
                        double secs = ns.Average(n => (double)(n.IdleProducerSeconds.TryGetValue(why, out int s) ? s : 0));
                        if (secs >= IdleFrom) found.Add((secs, "maker-seconds", "camps and sawmills idle by day: " + (IdleWords.TryGetValue(why, out var w) ? w : why)));
                    }
                }
                foreach (var f in found)
                {
                    rows.Add(new JObject { ["night"] = nn, ["count"] = Math.Round(f.count, 1), ["unit"] = f.unit, ["reason"] = f.reason });
                    if (nn == nights) brief.Add($"{f.count:0.#} {f.unit} {f.reason}");
                }
            }
            return new JObject
            {
                ["from"] = "the game record (the bots' red watch is not in yet): means over the test games",
                ["rows"] = rows,
                ["brief"] = brief.Count == 0 ? "nothing built stood useless" : "built and not working: " + string.Join("; ", brief),
            };
        }

        /// <summary>
        /// The red report alone, for a point already written: plays the test games of the towers alone and of the full game with the state's
        /// weights and writes "red" into the curve's point of that round. Usage: red-report --night 2 --file nights1-2-sawmill [--state ...]
        /// </summary>
        public static int Run(string content, Dictionary<string, string> a)
        {
            int night = int.Parse(a.GetValueOrDefault("night", "1"));
            var basePlan = Games.BasePlan();
            var st = Learn.State.Load(basePlan);
            var mine = new Policy(st.BestW ?? st.Mean).Into(basePlan);
            var seeds = Games.Seeds(a.GetValueOrDefault("seeds", "1-4"));
            var red = new JObject();
            foreach (var kd in Games.Kinds.Where(k => !k.Drill))
            {
                var recs = seeds.Select(_ => new Recorder { Light = true }).ToArray();
                var g = new Tournament.GameResult[seeds.Count];
                Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => g[i] = Games.Play(content, mine, seeds[i], night, recs[i], kd.Hero, kd.Drill));
                red[kd.Name == "base alone" ? "base" : "together"] = Of(g, recs, night);
                Console.WriteLine($"red report, round {st.Generation}, {kd.Name}: {red[kd.Name == "base alone" ? "base" : "together"]["brief"]}");
                foreach (var row in (JArray)red[kd.Name == "base alone" ? "base" : "together"]["rows"]) Console.WriteLine($"  night {row["night"]}: {row["count"]} {row["unit"]} {row["reason"]}");
            }
            if (a.TryGetValue("file", out var fname))
            {
                string file = Path.Combine(Program.Here(), "proofs", fname + ".json");
                var j = JObject.Parse(File.ReadAllText(file));
                var point = ((JArray)j["points"]).FirstOrDefault(p => (int)p["round"] == st.Generation);
                if (point == null) { Console.WriteLine($"no point of round {st.Generation} in {file}: nothing written"); return 1; }
                point["red"] = red;
                File.WriteAllText(file, j.ToString());
                Console.WriteLine($"written into the point of round {st.Generation} in {file}");
            }
            return 0;
        }
    }
}
