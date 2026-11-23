using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hollowtide.Game;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The concept learner. Modes (each run by make concept-learner-chunk ARGS="..." under the build lock):
    ///   train [--minutes 4] [--pop 16] [--seeds 4]   learn a few minutes, resumed from out/state.json (seeds 10000 and up)
    ///   eval [--seeds 1-4]                            the best chooser and the lane bot on the test seeds, and the advice (out/advice.txt)
    ///   films [--seeds 1-4]                           its best and worst test game as films, added to his Replays menu as "Concept learner"
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string mode = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "train";
            var a = new Dictionary<string, string>();
            for (int i = 0; i < args.Length - 1; i++) if (args[i].StartsWith("--")) a[args[i].Substring(2)] = args[i + 1];
            string content = a.GetValueOrDefault("content", Path.Combine(Root(), "content"));
            // the concepts of this content, the generated ones included, from a game made once to read its tables
            Policy.Use(Sim.Create(MapData.FromFile(Path.Combine(content, "maps", Games.Map + ".json")), ContentSet.FromDirectory(content), 1).Content.Tables);
            switch (mode)
            {
                case "train": return Learn.Run(content, a);
                case "eval": return Report.Eval(content, a);
                case "films": return Report.Films(content, a);
                default: Console.WriteLine("modes: train, eval, films"); return 2;
            }
        }

        /// <summary>This tool's folder (out/ lives here) and the repo root.</summary>
        public static string Here()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Hollowtide.ConceptLearner.csproj"))) d = d.Parent;
            return d?.FullName ?? ".";
        }
        public static string Root() => Path.GetFullPath(Path.Combine(Here(), "..", ".."));
        public static string Stamp() => DateTime.Now.ToString("HH:mm:ss");
    }

    /// <summary>Plays the plan bot with a chooser through the headless game loop (Tournament.Play), so the games, stats and films are the bots' own.</summary>
    public static class Games
    {
        public const string Map = "abbey";
        /// <summary>The base the chooser drives: no moves of its own, every concept known (tools/concept-learner/base.json); the chooser alone decides what is done.</summary>
        public static string Base => Path.Combine(Program.Here(), "base.json");
        static readonly ThreadLocal<ContentSet> Sets = new ThreadLocal<ContentSet>();

        public static Tournament.GameResult Play(string content, PlanBot.Plan plan, ulong seed, int nights, Recorder rec = null)
        {
            Sets.Value ??= ContentSet.FromDirectory(content);
            Recorder.Current = rec;
            try { return Tournament.Play(content, Sets.Value, "concept", Map, seed, nights, plan: plan.Copy()); }
            finally { Recorder.Current = null; }
        }

        /// <summary>Nights held: the last night played, or the one before the fire fell.</summary>
        public static int Held(Tournament.GameResult r) => r.LostNight > 0 ? r.LostNight - 1 : r.LastNight;
        public static float FireLow(Tournament.GameResult r) => r.Nights.Where(n => n.Night <= Held(r)).Select(n => n.LowestCorePct).DefaultIfEmpty(100f).Min();

        /// <summary>
        /// The reward: 100 per night held, up to 50 for the fire's mean lowest life over the nights played, a quarter point per second the
        /// game lasted (so a night that falls later scores more), and a twentieth of a point per kill (a quarter on the night it fell). Without
        /// the last two, every chooser fell on night 4 alike and the learning had nothing to tell them apart (23 Nov, first chunk).
        /// </summary>
        public static double Reward(Tournament.GameResult r)
        {
            double low = r.Nights.Count == 0 ? 0 : r.Nights.Average(n => Math.Max(0, n.LowestCorePct));
            double lasted = 0.25 * r.Ticks / 20.0;
            double kills = r.Nights.Sum(n => n.KillsBy.Values.Sum() * (n.Night == r.LostNight ? 0.25 : 0.05));
            return 100.0 * Held(r) + 0.5 * low + lasted + kills;
        }

        /// <summary>"1-4" or "1,3,7-9" as a list of seeds.</summary>
        public static List<ulong> Seeds(string s) => s.Split(',').SelectMany(part => { var ab = part.Split('-'); ulong lo = ulong.Parse(ab[0]), hi = ab.Length > 1 ? ulong.Parse(ab[1]) : lo; var l = new List<ulong>(); for (ulong x = lo; x <= hi; x++) l.Add(x); return l; }).ToList();
        public static int Threads => Math.Max(1, Environment.ProcessorCount - 2);
    }
}
