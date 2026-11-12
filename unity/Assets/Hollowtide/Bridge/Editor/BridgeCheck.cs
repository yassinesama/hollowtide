using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hollowtide.Bridge.Editor
{
    // A headless proof that the bridge works: loads content, makes the sim (the stub for now), runs
    // two game days tick by tick, fills and swaps snapshots like the runner does, and prints what it
    // saw. Run from the Makefile (make unity-bridge-check) or the menu.
    public static class BridgeCheck
    {
        [MenuItem("Hollowtide/Bridge check")]
        public static void Run()
        {
            ContentCopy.Copy(true);
            var content = new Dictionary<string, string>();
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"));
            foreach (var f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                content[rel.Substring(0, rel.Length - 5)] = File.ReadAllText(f);
            }
            Debug.Log($"bridge check: {content.Count} content files read");

            var caps = Caps.Default(false);
            ISimSource sim = new Stub.StubSim();
            sim.Create(content, "maps/first", 1, caps);
            Debug.Log($"bridge check: map '{sim.Map.Name}' {sim.Map.Width} x {sim.Map.Height}, {sim.Map.Nodes.Count} nodes, {sim.Map.Water.Count} water, {sim.Map.Rifts.Count} rifts; {sim.ItemNames.Count} items, {sim.BuildingNames.Count} building kinds, {sim.EnemyNames.Count} enemy kinds");

            var b = new RenderSnapshot(caps);
            var events = new List<WorldEvent>();
            int shots = 0, deaths = 0, arrivals = 0, peakEnemies = 0, peakProj = 0, peakItems = 0;
            var sw = new Stopwatch();
            long worst = 0;
            int ticks = 20 * 180;   // two game days of the stub (40 + 10 + 40 seconds each)
            for (int t = 0; t < ticks; t++)
            {
                events.Clear();
                long t0 = sw.ElapsedTicks;
                sw.Start();
                sim.Tick(events);
                sim.Fill(b);
                sw.Stop();
                worst = System.Math.Max(worst, sw.ElapsedTicks - t0);
                foreach (var e in events)
                {
                    if (e.Type == EventTypes.ShotFired) shots++;
                    else if (e.Type == EventTypes.Died) deaths++;
                    else if (e.Type == EventTypes.ItemArrived) arrivals++;
                    else if (e.Type == EventTypes.PhaseChanged) Debug.Log($"bridge check: tick {b.Tick}, day {b.Day}, phase {b.Phase}");
                }
                int alive = 0;
                for (int i = 0; i < b.Enemies.High; i++) if (b.Enemies.Alive[i]) alive++;
                peakEnemies = Mathf.Max(peakEnemies, alive);
                peakProj = Mathf.Max(peakProj, b.ProjectileCount);
                peakItems = Mathf.Max(peakItems, b.BeltItemCount);
            }
            double avgMs = sw.Elapsed.TotalMilliseconds / ticks;
            double worstMs = worst * 1000.0 / Stopwatch.Frequency;
            Debug.Log($"bridge check: {ticks} ticks, tick plus fill {avgMs:F3} ms on average, {worstMs:F3} ms worst");
            Debug.Log($"bridge check: belts {b.BeltCount} pieces, peak {peakItems} items; {b.BuildingCount} buildings; peak {peakEnemies} enemies, {peakProj} projectiles; {shots} shots, {deaths} kills, {arrivals} items delivered; fog {b.FogWidth} x {b.FogHeight}");
            BridgeProof.Run(content);
            // The picture agrees with the rules (design, 11 Nov night): the world's own check, called by name since the bridge
            // cannot see the world. It quits with 1 when a drawn height is off its sim floor.
            var height = System.Type.GetType("Hollowtide.World.Editor.HeightCheck, Hollowtide.World.Editor");
            if (height == null) { Debug.LogError("bridge check: no height check found (Hollowtide.World.Editor.HeightCheck)"); EditorApplication.Exit(1); }
            else height.GetMethod("RunOrFail").Invoke(null, new object[] { content });
            Debug.Log("bridge check: done");
        }
    }
}
