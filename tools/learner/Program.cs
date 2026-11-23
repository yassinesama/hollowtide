using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Learner
{
    /// <summary>
    ///   train  [--minutes 4] [--pop 32] [--seeds 4] [--map abbey] [--state out/state.json]   one chunk of training, resumed from the state
    ///   eval   [--policy best|mean|file.json] [--seeds 1-12] [--map abbey] [--nights 7]       the policy on the test seeds, one line per game
    ///   play   --seed 1 [--policy ...] [--map abbey]                                           one game with every move it made
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                string mode = args.Length > 0 ? args[0] : "train";
                var a = new Dictionary<string, string>();
                for (int i = 1; i + 1 < args.Length; i += 2) a[args[i].TrimStart('-')] = args[i + 1];
                if (a.TryGetValue("threads", out var th)) Games.Threads = int.Parse(th);
                string content = FindContent();
                if (mode == "train") return Train.Run(content, a);
                if (mode == "eval" || mode == "play" || mode == "films") return Eval(content, a, mode);
                Console.WriteLine("modes: train, eval, play, films");
                return 1;
            }
            catch (Exception e) { Console.WriteLine("FAILED: " + e); return 1; }
        }

        static int Eval(string content, Dictionary<string, string> a, string mode)
        {
            string map = a.GetValueOrDefault("map", "abbey");
            int nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var layout = Layout.From(Sim.Create(MapData.FromFile(Path.Combine(content, "maps", map + ".json")), ContentSet.FromDirectory(content), 1).Content);
            string which = a.GetValueOrDefault("policy", "best");
            double[] w;
            if (which == "best" || which == "mean")
            {
                var j = JObject.Parse(File.ReadAllText(a.GetValueOrDefault("state", Path.Combine(Train.Here(), "out", "state.json"))));
                w = Policy.Read(layout, (JObject)j[which == "best" ? "bestPolicy" : "mean"]);
            }
            else if (which == "zero") w = new double[layout.Size];
            else w = Policy.FromFile(layout, which).W;
            bool play = mode == "play";
            var seeds = Games.Seeds(play ? a.GetValueOrDefault("seed", "1") : a.GetValueOrDefault("seeds", mode == "films" ? "1-4" : "1-12"));
            if (mode == "films") return Films.Run(content, map, nights, seeds, new Policy(layout, w));
            var watch = Stopwatch.StartNew();
            var outs = new Outcome1[seeds.Count];
            Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, i => outs[i] = Games.Play(content, map, seeds[i], nights, w, layout, play));
            foreach (var o in outs)
            {
                Console.WriteLine($"seed {o.Seed}: {(o.LostNight > 0 ? $"fire out on night {o.LostNight} ({o.LastNightShare * 100:0}% into it)" : $"held all {nights} nights")}, held {o.Held}, kills {o.Kills}; fire lowest per night {string.Join(" ", o.LowestFire.Select(f => $"{f:0}%"))}; {o.Seconds:0.0} s, thinking {o.ThinkSeconds:0.0} s; moves {string.Join(", ", o.Done.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"))}");
                if (o.Log != null) Console.WriteLine($"    {o.Seconds:0.0} s for {o.Ticks} ticks, thinking {o.ThinkSeconds:0.0} s: " + string.Join(", ", o.ThinkMs.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key} {kv.Value / 1000:0.0} s")));
                if (o.Log != null) Console.WriteLine("    tried " + string.Join(", ", o.Tried.Select(kv => $"{kv.Key} {kv.Value}")) + "; refused " + string.Join(", ", o.Refused.Select(kv => $"{kv.Key} {kv.Value}")));
                if (o.Log != null) foreach (var l in o.Log) Console.WriteLine("    " + l);
            }
            Console.WriteLine($"{seeds.Count} games, nights held {outs.Sum(o => o.Held)} ({outs.Average(o => o.Held):0.00} a game), worst {outs.Min(o => o.Held)}, reward {outs.Average(o => o.Reward):0.0}, {watch.Elapsed.TotalSeconds:0} s");
            return 0;
        }

        static string FindContent()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "buildings.json"))) d = d.Parent;
            if (d == null) throw new FileNotFoundException("content/ not found above " + AppContext.BaseDirectory);
            return Path.Combine(d.FullName, "content");
        }
    }
}
