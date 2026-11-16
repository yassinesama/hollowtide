using System;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The belt bench (16 Nov, belt scaling): a saved game resumed and played on for a while with the fire kept lit, then the step split and the belt
    /// counts: how many tiles, how many carry an item, how many items. For his heavy games (the day 5 save). Usage:
    /// belt-bench state-file content-dir [seconds] (the map is the save's, read from content-dir/maps).
    /// </summary>
    static class BeltBench
    {
        public static int Run(string statePath, string contentDir, int seconds)
        {
            var bytes = File.ReadAllBytes(statePath);
            int at = 0;
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            bytes = bytes.Skip(at).ToArray();
            var head = Snapshot.ReadHeader(bytes);
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", head.Map.EndsWith(".json") ? head.Map : head.Map + ".json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(contentDir), bytes, new SimOptions { CrowdSpacingScale = 1f });
            sim.Apply(new DebugFireImmortal(true));
            sim.TakeStepParts(); sim.TakeRelinks();
            var w = sim.World;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int busyTiles = 0, samples = 0;
            for (int t = 0; t < seconds * 20; t++)
            {
                sim.Tick();
                if (t % 20 == 0)
                {
                    samples++;
                    for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && w.BeltPieces.items[p].ItemCount > 0) busyTiles++;
                }
            }
            clock.Stop();
            int tiles = w.BeltPieces.Count;
            Console.WriteLine($"belt bench: {statePath}, tick {sim.TickCount}, {seconds} s played in {clock.Elapsed.TotalSeconds:0.00} s ({clock.Elapsed.TotalMilliseconds / (seconds * 20):0.000} ms a tick)");
            Console.WriteLine($"belt tiles {tiles}, carrying an item {busyTiles / Math.Max(1, samples)} on average, items on belts {w.BeltItems.Count}, buildings {w.Buildings.Count}, enemies {w.Enemies.Count}");
            StepSplit.Print(sim);
            return 0;
        }
    }
}
