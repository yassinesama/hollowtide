using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// headless night-bench (12 Nov, game design: "the bench must include a night with hunters and breakers"): Yassine's save shape. The valley at
    /// 1 m cells, real content, night; walkers, breakers and hunters from both rifts (they cannot die, so the night stays full); 20 build actions
    /// spread over the timed ticks (each one makes the enemy roads stale). Reports the average and the worst single tick, best of three runs, with
    /// the hashes; budget: worst tick under 10 ms. Where the time goes: the phase profile of the last run.
    /// </summary>
    static class NightBench
    {
        const int TimedTicks = 1200;
        const double WorstBudgetMs = 10.0;

        public static int Run(string contentDir)
        {
            Console.WriteLine("Hollowtide night bench: valley at 1 m cells, a night of hunters and breakers, 20 build actions, 1200 timed ticks, three runs");
            var runs = new (ulong hash, double avg, double worst, int worstTick)[3];
            Sim last = null;
            for (int i = 0; i < runs.Length; i++)
            {
                runs[i] = Once(contentDir, out last);
                Console.WriteLine($"run {i + 1}: avg {runs[i].avg:0.000} ms, worst tick {runs[i].worst:0.000} ms (at tick {runs[i].worstTick}), hash {runs[i].hash:x16}");
            }
            bool same = true;
            double best = double.MaxValue;
            foreach (var r in runs) { same &= r.hash == runs[0].hash; best = Math.Min(best, r.worst); }
            double f = 1000.0 / Stopwatch.Frequency;
            Console.WriteLine($"where the time goes (last run, a tick on average): " + string.Join(", ", PhaseLines(last, f)));
            Console.WriteLine("the worst tick of the last run: " + string.Join(", ", WorstPhases));
            Console.WriteLine($"roads: {last.World.BreakClassCount} classes, {last.World.ClassBuilds} built in the run");
            Console.WriteLine($"hashes {(same ? "all match" : "DIFFER")}; best worst tick {best:0.000} ms");
            bool ok = same && best <= WorstBudgetMs;
            Console.WriteLine(ok ? "NIGHT BENCH PASS" : $"NIGHT BENCH FAIL (budget: worst tick {WorstBudgetMs} ms, hashes must match)");
            return ok ? 0 : 1;
        }

        /// <summary>The worst tick of the last run, phase by phase (ms).</summary>
        static string[] WorstPhases = new string[0];

        static IEnumerable<string> PhaseLines(Sim sim, double f)
        {
            for (int i = 0; i < sim.World.PhaseTime.Length; i++) yield return $"{World.PhaseNames[i]} {sim.World.PhaseTime[i] * f / Math.Max(1, sim.TickCount):0.000} ms";
        }

        static (ulong hash, double avg, double worst, int worstTick) Once(string contentDir, out Sim sim)
        {
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", "valley.json"));
            sim = Sim.Create(map, ContentSet.FromDirectory(contentDir), 2, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true, StartLevel = 5, CrowdSpacingScale = 1f });
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 5000));
            sim.Apply(new DebugBuildRadius(0));
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugHeroGodMode(true));
            sim.World.EnemiesImmortal = true;
            var core = sim.Map.Hearthfire;
            // The night: from both rifts, walkers, breakers and hunters (the kinds in content today; a missing one is skipped).
            var mix = new[] { ("runner", 40), ("husk", 12), ("golem", 6), ("shield_husk", 8), ("bone_hound", 10), ("drowned", 8), ("rift_ox", 2) };
            foreach (var rift in sim.Map.Rifts)
                foreach (var (kind, n) in mix)
                    if (sim.Content.Tables.FindEnemy(kind) >= 0) sim.Apply(new DebugSpawnEnemyAt(kind, rift.Pos, n, 1f));
            for (int i = 0; i < 40; i++) sim.Tick();                                              // warm up
            sim.World.Profile = true;
            Array.Clear(sim.World.PhaseTime, 0, sim.World.PhaseTime.Length);
            var times = new double[TimedTicks];
            double worstSeen = 0;
            int built = 0;
            double f = 1000.0 / Stopwatch.Frequency;
            for (int t = 0; t < TimedTicks; t++)
            {
                if (t % 60 == 30 && built < 20)
                {
                    // A build action: a palisade piece beside the core, one after another round it (each one makes the roads stale).
                    double a = built * 2 * Math.PI / 20;
                    var at = core + new Vec2((float)Math.Cos(a) * 12f, (float)Math.Sin(a) * 12f);
                    sim.Apply(new PlaceWall(at, at + new Vec2(2, 0), "palisade"));
                    built++;
                }
                var before = (long[])sim.World.PhaseTime.Clone();
                long t0 = Stopwatch.GetTimestamp();
                sim.Tick();
                times[t] = (Stopwatch.GetTimestamp() - t0) * f;
                if (times[t] > worstSeen)
                {
                    worstSeen = times[t];
                    WorstPhases = new string[before.Length];
                    for (int i = 0; i < before.Length; i++) WorstPhases[i] = $"{World.PhaseNames[i]} {(sim.World.PhaseTime[i] - before[i]) * f:0.0}";
                }
            }
            double sum = 0, worst = 0; int worstTick = 0;
            for (int t = 0; t < times.Length; t++) { sum += times[t]; if (times[t] > worst) { worst = times[t]; worstTick = t; } }
            return (sim.Hash(), sum / times.Length, worst, worstTick);
        }
    }
}
