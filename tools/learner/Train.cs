using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Learner
{
    /// <summary>One game's result: nights held, the fire's lowest life each night, how far into the losing night it lasted.</summary>
    public sealed class Outcome1
    {
        public ulong Seed;
        public int Held, LostNight, Kills, Ticks;
        public double Seconds, ThinkSeconds;
        public Dictionary<string, double> ThinkMs;
        public float LastNightShare;
        public readonly List<float> LowestFire = new List<float>();
        public Dictionary<string, int> Done, Refused, Tried;
        public List<string> Log;
        /// <summary>The reward: 100 per night held, up to 50 for how far into the losing night it lasted, up to 50 for the fire's mean lowest life,
        /// and a quarter point per monster killed (a hint on the way: without it the first generations learn that walls alone last longest and never
        /// find that a fed tower kills).</summary>
        public double Reward => 0.25 * Kills + 100.0 * Held + 50.0 * LastNightShare + 0.5 * (LowestFire.Count == 0 ? 0 : LowestFire.Average());
    }

    public static class Games
    {
        /// <summary>A game that has run this long on the clock stops where it is and is scored there (a chunk must stay a few minutes).</summary>
        public static double MaxSeconds = 60;
        /// <summary>23 Nov (his Mac: 6 fast cores, 6 slow): games run 6 at a time, the rest of the Mac stays free. --threads changes it.</summary>
        public static int Threads = 6;
        static readonly ThreadLocal<ContentSet> Sets = new ThreadLocal<ContentSet>();

        public static Outcome1 Play(string contentDir, string map, ulong seed, int nights, double[] w, Layout layout, bool log = false)
        {
            Sets.Value ??= ContentSet.FromDirectory(contentDir);
            var md = MapData.FromFile(Path.Combine(contentDir, "maps", map + ".json"));
            var probe = Sim.Create(md, Sets.Value, seed);
            var options = new SimOptions { ExtraNights = Math.Max(0, nights - probe.Content.Calendar.TotalNights), CrowdSpacingScale = 1f };
            var sim = Sim.Create(md, Sets.Value, seed, options);
            var res = new Outcome1 { Seed = seed, Log = log ? new List<string>() : null };
            var player = new Player(sim, new Policy(layout, w), res.Log);
            var watch = Stopwatch.StartNew();
            int nightStart = -1; float nightLen = 1; float lowest = 101; int lastDay = 0;
            int maxTicks = 20 * 60 * 15 * nights;
            while (sim.Outcome == Hollowtide.Game.Outcome.Running && sim.TickCount < maxTicks && (sim.TickCount % 200 != 0 || watch.Elapsed.TotalSeconds < MaxSeconds))
            {
                player.Step();
                sim.Tick();
                var st = sim.State;
                if (st.Clock.Day > nights) break;
                if (log && st.Clock.Phase != Phase.Day && sim.TickCount % (5 * SimTime.TicksPerSecond) == 0) res.Log.Add(Trace(sim));
                if (st.Clock.Phase == Phase.Night)
                {
                    if (nightStart < 0) { nightStart = sim.TickCount; nightLen = Math.Max(1, st.Clock.SecondsLeftInPhase * SimTime.TicksPerSecond); lowest = 101; lastDay = st.Clock.Day; }
                    if (st.Hearthfire.MaxHp > 0) lowest = Math.Min(lowest, Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp * 100f);
                }
                else if (nightStart >= 0)
                {   // dawn: the night was held
                    res.Held++; res.LowestFire.Add(Math.Min(100, lowest)); nightStart = -1;
                }
            }
            if (sim.Outcome == Hollowtide.Game.Outcome.Lost)
            {
                res.LostNight = Math.Max(lastDay, sim.State.Clock.Day);
                if (nightStart >= 0) res.LastNightShare = Math.Min(1f, (sim.TickCount - nightStart) / nightLen);
                res.LowestFire.Add(0);
            }
            res.Seconds = watch.Elapsed.TotalSeconds; res.ThinkSeconds = player.Thinking.Elapsed.TotalSeconds; res.ThinkMs = player.ThinkMs; res.Ticks = sim.TickCount;
            res.Kills = sim.World.Stats.EnemiesKilled;
            res.Done = player.Done; res.Refused = player.Refused; res.Tried = player.Tried;
            return res;
        }

        /// <summary>A line every 5 s of dusk and night when a game is logged: the fire, the hero, monsters alive and near the fire, each tower's store.</summary>
        static string Trace(Sim sim)
        {
            var st = sim.State; var f = st.Hearthfire.Pos; int alive = 0, near = 0;
            for (int s = 0; s < st.Enemies.High; s++) if (st.Enemies.IsAlive(s)) { alive++; if (Vec2.Dist(new Vec2(st.Enemies.X[s], st.Enemies.Y[s]), f) < 8) near++; }
            var towers = new List<string>();
            for (int s = 0; s < st.Buildings.High; s++) if (st.Buildings.IsAlive(s) && st.IsTower(st.Buildings.Items[s])) towers.Add($"{st.Buildings.Items[s].StockTotal}{(st.Buildings.Items[s].Wrecked ? "w" : "")}");
            return $"  {st.Clock.Phase} {st.Clock.SecondsLeftInPhase:0}s left: fire {st.Hearthfire.Hp:0}/{st.Hearthfire.MaxHp:0}, hero {st.Hero.Hp:0} {st.Hero.State} at ({st.Hero.Pos.x:0},{st.Hero.Pos.y:0}), monsters {alive} ({near} by the fire), tower stores [{string.Join(" ", towers)}], wood {(st.Pile.TryGetValue("wood", out int w) ? w : 0)}";
        }

        public static List<ulong> Seeds(string s)
        {
            var l = new List<ulong>();
            foreach (var part in s.Split(','))
            {
                var ab = part.Split('-');
                ulong a = ulong.Parse(ab[0]), b = ab.Length > 1 ? ulong.Parse(ab[1]) : a;
                for (ulong x = a; x <= b; x++) l.Add(x);
            }
            return l;
        }
    }

    /// <summary>
    /// The learning: the cross-entropy method, a kind of reinforcement learning that needs no gradient and no GPU. The learner keeps a
    /// bell curve over every weight (a mean and a spread). Each generation it draws a population of policies from it, each plays the same
    /// handful of fresh seeds, and the curve moves to the mean of the best quarter (its spread to theirs). Policies that hold more nights
    /// pull the curve, so the next generation plays more like them. The state lives in out/state.json so training goes in chunks of a few
    /// minutes and picks up where it stopped.
    /// </summary>
    public static class Train
    {
        public static int Run(string contentDir, Dictionary<string, string> a)
        {
            string map = a.GetValueOrDefault("map", "abbey");
            string stateFile = a.GetValueOrDefault("state", Path.Combine(Here(), "out", "state.json"));
            double minutes = double.Parse(a.GetValueOrDefault("minutes", "4"));
            int pop = int.Parse(a.GetValueOrDefault("pop", "24")), seedsPer = int.Parse(a.GetValueOrDefault("seeds", "4"));
            int nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var layout = Layout.From(ContentSet.FromDirectory(contentDir) is var cs ? Sim.Create(MapData.FromFile(Path.Combine(contentDir, "maps", map + ".json")), cs, 1).Content : null);
            Directory.CreateDirectory(Path.GetDirectoryName(stateFile));

            int gen = 0; double best = double.MinValue; double[] mean = new double[layout.Size], spread = Enumerable.Repeat(1.0, layout.Size).ToArray(), bestW = null;
            var history = new JArray();
            if (File.Exists(stateFile))
            {
                var j = JObject.Parse(File.ReadAllText(stateFile));
                gen = (int)j["generation"]; best = (double)j["best"];
                mean = Policy.Read(layout, (JObject)j["mean"]); spread = Policy.Read(layout, (JObject)j["spread"]); bestW = Policy.Read(layout, (JObject)j["bestPolicy"]);
                history = (JArray)j["history"] ?? new JArray();
                for (int i = 0; i < spread.Length; i++) if (!(((JObject)j["spread"]["weights"])[layout.Name(i)] is JToken)) spread[i] = 0.5;   // a new action: a fresh spread (23 Nov: half, so 30 new actions at once do not drown what it knows)
            }
            var watch = Stopwatch.StartNew();
            int elite = Math.Max(2, pop / 4);
            Console.WriteLine($"{Stamp()} chunk starts at generation {gen}: {layout.Size} weights, {layout.Actions.Count} actions, {pop} policies x {seedsPer} seeds a generation, {minutes} min");
            double lastGen = 0;
            while (watch.Elapsed.TotalMinutes + lastGen / 60 < minutes)   // no round starts that would end past the chunk's minutes
            {
                double genStart = watch.Elapsed.TotalSeconds;
                var rnd = new Random(1000 + gen);
                var seeds = Enumerable.Range(0, seedsPer).Select(i => (ulong)(10000 + gen * seedsPer + i)).ToList();   // fresh seeds each generation, never the test seeds 1 to 12
                var cands = new List<double[]>();
                if (bestW != null) cands.Add(bestW);   // the best so far plays again on the new seeds (no luck kept)
                cands.Add((double[])mean.Clone());
                while (cands.Count < pop)
                {
                    var w = new double[mean.Length];
                    for (int i = 0; i < w.Length; i++) w[i] = mean[i] + spread[i] * Gauss(rnd);
                    cands.Add(w);
                }
                var rewards = new double[cands.Count];
                var held = new double[cands.Count];
                var jobs = cands.SelectMany((w, ci) => seeds.Select(s => (ci, s))).ToList();
                var outs = new Outcome1[jobs.Count];
                Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Games.Threads }, k =>
                    outs[k] = Games.Play(contentDir, map, jobs[k].s, nights, cands[jobs[k].ci], layout));
                for (int k = 0; k < jobs.Count; k++) { rewards[jobs[k].ci] += outs[k].Reward / seedsPer; held[jobs[k].ci] += outs[k].Held / (double)seedsPer; }
                var order = Enumerable.Range(0, cands.Count).OrderByDescending(i => rewards[i]).ToList();
                var top = order.Take(elite).ToList();
                for (int i = 0; i < mean.Length; i++)
                {
                    double m = top.Average(t => cands[t][i]);
                    double v = top.Average(t => (cands[t][i] - m) * (cands[t][i] - m));
                    mean[i] = 0.7 * m + 0.3 * mean[i];
                    spread[i] = Math.Max(0.05, 0.7 * Math.Sqrt(v) + 0.3 * spread[i]) + 0.02;   // a floor and a little noise so it keeps trying
                }
                if (rewards[order[0]] > best || (bestW != null && order[0] == 0)) { best = rewards[order[0]]; bestW = cands[order[0]]; }
                gen++;
                history.Add(new JObject { ["gen"] = gen, ["top"] = Math.Round(rewards[order[0]], 1), ["mean"] = Math.Round(rewards.Average(), 1), ["topHeld"] = held[order[0]], ["meanHeld"] = Math.Round(held.Average(), 2) });
                Console.WriteLine($"{Stamp()} generation {gen}: best {rewards[order[0]]:0.0} (held {held[order[0]]:0.00} nights a game), population mean {rewards.Average():0.0} (held {held.Average():0.00}); {jobs.Count} games in {watch.Elapsed.TotalSeconds:0} s so far");
                Save(stateFile, layout, gen, best, mean, spread, bestW, history);
                lastGen = watch.Elapsed.TotalSeconds - genStart;
            }
            Console.WriteLine($"{Stamp()} chunk ends at generation {gen}, best so far {best:0.0}");
            return 0;
        }

        static void Save(string file, Layout l, int gen, double best, double[] mean, double[] spread, double[] bestW, JArray history)
        {
            var o = new JObject
            {
                ["generation"] = gen, ["best"] = best,
                ["mean"] = new Policy(l, mean).Json(), ["spread"] = new Policy(l, spread).Json(), ["bestPolicy"] = new Policy(l, bestW).Json(), ["history"] = history,
            };
            File.WriteAllText(file + ".tmp", o.ToString());
            File.Move(file + ".tmp", file, true);
        }

        static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
        public static string Stamp() => DateTime.Now.ToString("HH:mm:ss");
        public static string Here()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Hollowtide.Learner.csproj"))) d = d.Parent;
            return d?.FullName ?? ".";
        }
    }
}
