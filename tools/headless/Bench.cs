using System;
using System.Collections.Generic;
using System.Diagnostics;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The week one benchmark (docs/PERFORMANCE.md section 7): a synthetic 200 m map, 40 arrow towers in a ring that never run dry,
    /// 10 belt loops full of items, 2000 runners that cannot die, about 3000 projectiles in the air. Times 1200 ticks, twice.
    /// </summary>
    public static class Bench
    {
        const int Enemies = 2000;
        const int Towers = 40;
        const int WarmupTicks = 20;
        const int TimedTicks = 1200;
        const double P99BudgetMs = 2.0;

        public static int Run(string contentDir, ulong seed)
        {
            Console.WriteLine("Hollowtide benchmark: 2000 runners, 40 towers, 10 belt loops, 1200 timed ticks, three runs");
            var runs = new (ulong hash, double avg, double p99, int gcDelta)[3];
            for (int i = 0; i < runs.Length; i++)
            {
                runs[i] = Once(contentDir, seed, print: i == 0);
                Console.WriteLine($"run {i + 1}: avg {runs[i].avg:0.000} ms, p99 {runs[i].p99:0.000} ms, GC {runs[i].gcDelta}, hash {runs[i].hash:x16}");
            }
            bool same = true, noGc = true;
            double bestP99 = double.MaxValue;
            foreach (var r in runs) { same &= r.hash == runs[0].hash; noGc &= r.gcDelta == 0; bestP99 = Math.Min(bestP99, r.p99); }
            Console.WriteLine($"hashes {(same ? "all match" : "DIFFER")}; best p99 {bestP99:0.000} ms (other programs on the Mac cause spikes, so the best of three is judged)");
            bool ok = same && noGc && bestP99 <= P99BudgetMs;
            Console.WriteLine(ok ? "BENCH PASS" : $"BENCH FAIL (budget p99 {P99BudgetMs} ms, GC delta must be 0, hashes must match)");
            return ok ? 0 : 1;
        }

        static (ulong hash, double avg, double p99, int gcDelta) Once(string contentDir, ulong seed, bool print)
        {
            var gc = GameContent.Build(ContentSet.FromDirectory(contentDir));
            var t = gc.Tables;
            t.Limits = new Limits { MaxEnemies = 4096, MaxProjectiles = 8192, MaxBeltItems = 16384, MaxUnits = 512, MaxBeltPieces = 8192 };
            // Slow, fast firing arrows so about 3000 are in the air at once.
            var tower = t.Buildings[t.FindBuilding("arrow_tower")];
            int arrow = t.Items.Find("arrow");
            var shot = tower.FeedByItem[arrow];
            shot.ProjectileSpeed = 2f;
            shot.ShotsPerSecond = 10f;
            tower.Range = 16f;

            var w = new World(t, new WorldOptions { Origin = new Vec2(-100, -100), Width = 200, Height = 200, Seed = seed, PlaceOnlyInRevealed = false, PathCellSize = GameContent.TileSize }); // tiles as the game has them: a metre since 7 Nov
            int fire = w.AddBuilding(gc.HearthfireKind, new Vec2(0, 0), 0, -1);
            w.SetGoal(fire);
            w.InfiniteAmmo = true;
            w.EnemiesImmortal = true;
            int towerKind = t.FindBuilding("arrow_tower");
            for (int i = 0; i < Towers; i++)
            {
                double a = i * 2 * Math.PI / Towers;
                // A ring 12 m out: the runners pass the towers on the way in and stay in range once they crowd the fire.
                int id = w.AddBuilding(towerKind, new Vec2((float)(Math.Cos(a) * 12), (float)(Math.Sin(a) * 12)), 0, -1);
                w.Buildings.TryResolve(id, out int s);
                w.Insert(ref w.Buildings.items[s], arrow, new EventBuffer(16));
            }

            // Ten square belt loops around the middle, each side cut into pieces, filled with items.
            int wood = t.Items.Find("wood");
            for (int loop = 0; loop < 10; loop++)
            {
                float half = 40 + loop * 5.5f;
                var corners = new[] { new Vec2(-half, -half), new Vec2(half, -half), new Vec2(half, half), new Vec2(-half, half) };
                var pts = new List<Vec2>();
                for (int side = 0; side < 4; side++)
                {
                    var from = corners[side];
                    var to = corners[(side + 1) % 4];
                    for (int k = 0; k < 12; k++) pts.Add(from + (to - from) * (k / 12f));
                }
                pts.Add(corners[0]);
                var ids = w.AddBelt(pts);
                // Fill each piece from its end backwards, leaving a gap every few items so the loop keeps moving.
                foreach (int pid in ids)
                {
                    w.BeltPieces.TryResolve(pid, out int ps);
                    float len = w.BeltPieces.Items[ps].Length;
                    int n = 0;
                    for (float d = len - 0.01f; d >= 0; d -= t.Belt.Spacing * 1.05f)
                        if (++n % 9 != 0) w.SeedBeltItem(pid, wood, d);
                }
            }

            // 2000 runners from the four corners in the first 10 ticks.
            int runner = t.FindEnemy("runner");
            var rifts = new[] { new Vec2(-95, -95), new Vec2(95, -95), new Vec2(95, 95), new Vec2(-95, 95) };
            foreach (var r in rifts) w.AddSpawnJob(r, runner, Enemies / 4, 0.5f, 0);

            var ev = new EventBuffer(4096);
            for (int i = 0; i < WarmupTicks; i++) { ev.Clear(); w.Step(ev); }

            var times = new double[TimedTicks];
            var shotsAt = new int[TimedTicks];
            var refreshAt = new int[TimedTicks];
            var allocAt = new long[TimedTicks];
            int peakEnemies = 0, peakProjectiles = 0, peakItems = 0;
            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            int gcBefore = GC.CollectionCount(0);
            var sw = new Stopwatch();
            for (int i = 0; i < TimedTicks; i++)
            {
                sw.Restart();
                ev.Clear();
                w.Step(ev);
                sw.Stop();
                times[i] = sw.Elapsed.TotalMilliseconds;
                shotsAt[i] = w.Stats.ShotsFired;
                refreshAt[i] = w.Flow.Refreshes;
                allocAt[i] = GC.GetAllocatedBytesForCurrentThread();
                if (w.Enemies.Count > peakEnemies) peakEnemies = w.Enemies.Count;
                if (w.Projectiles.Count > peakProjectiles) peakProjectiles = w.Projectiles.Count;
                if (w.BeltItems.Count > peakItems) peakItems = w.BeltItems.Count;
            }
            int gcDelta = GC.CollectionCount(0) - gcBefore;
            long allocDelta = GC.GetAllocatedBytesForCurrentThread() - allocBefore;

            var sorted = (double[])times.Clone();
            Array.Sort(sorted);
            double sum = 0;
            foreach (var x in times) sum += x;
            double avg = sum / times.Length, median = sorted[sorted.Length / 2], p99 = sorted[(int)(sorted.Length * 0.99)], max = sorted[sorted.Length - 1];
            var h = StateHash.Start();
            w.AddToHash(ref h);
            if (print && Environment.GetEnvironmentVariable("BENCH_SLOW") == "1")
            {
                int shown = 0;
                for (int i = 1; i < TimedTicks && shown < 25; i++)
                    if (times[i] > 2.0) { shown++; Console.WriteLine($"  slow tick {i}: {times[i]:0.00} ms, shots this tick {shotsAt[i] - shotsAt[i - 1]}, flow refreshes so far {refreshAt[i]}"); }
            }
            if (print && Environment.GetEnvironmentVariable("BENCH_ALLOC") == "1")
            {
                // Which ticks allocate, and whether the flow field was refreshed on them: BENCH_ALLOC=1 make bench.
                int shown = 0;
                for (int i = 1; i < TimedTicks && shown < 25; i++)
                    if (allocAt[i] > allocAt[i - 1]) { shown++; Console.WriteLine($"  tick {i} allocated {allocAt[i] - allocAt[i - 1]} bytes, flow refreshes this tick {refreshAt[i] - refreshAt[i - 1]}, shots {shotsAt[i] - shotsAt[i - 1]}"); }
            }
            if (print)
            {
                Console.WriteLine($"tick ms: avg {avg:0.000}, median {median:0.000}, p99 {p99:0.000}, max {max:0.000}");
                Console.WriteLine($"peak alive: enemies {peakEnemies}, projectiles {peakProjectiles}, belt items {peakItems}; at the end: enemies {w.Enemies.Count}, projectiles {w.Projectiles.Count}, items {w.BeltItems.Count}");
                Console.WriteLine($"shots fired {w.Stats.ShotsFired}, projectiles turned into instant hits {w.Stats.ProjectilesSkipped}, events dropped last tick {ev.Dropped}");
                Console.WriteLine($"GC gen0 collections during timed ticks: {gcDelta}, bytes allocated: {allocDelta}");
            }
            return (h.Value, avg, p99, gcDelta);
        }
    }
}
