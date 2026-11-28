using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "rockcells" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_rockcells = Scene("rockcells", "maps/abbey", "proof", "-", "-", p => p.RockCellsScene());

        IEnumerator RockCellsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/rockcells" : "../../../../Logs/rockcells");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            if (!(runner.Sim is RealSim rs) || rs.Sim == null) { Check("rock cells", false, "SETUP FAILED: no real sim"); yield break; }
            var grid = rs.Sim.World.Grid;
            // Rock only (Mountain, 3): thick woods (Forest, 4) are drawn as trees, not rock, and are compared apart.
            bool Rock(float x, float y) => grid.TerrainAt(new Hollowtide.Core.Vec2(x, y)) == 3;
            bool Woods(float x, float y) => grid.TerrainAt(new Hollowtide.Core.Vec2(x, y)) == 4;
            // The whole map, cell by cell (one metre cells).
            int simOnly = 0, drawnOnly = 0, both = 0, woods = 0;
            var simOnlyAreas = new Dictionary<(int, int), int>(); var drawnOnlyAreas = new Dictionary<(int, int), int>();
            for (int cy = 0; cy < grid.Height; cy++)
                for (int cx = 0; cx < grid.Width; cx++)
                {
                    float x = grid.Origin.x + (cx + 0.5f) * grid.CellSize, y = grid.Origin.y + (cy + 0.5f) * grid.CellSize;
                    bool sim = Rock(x, y);
                    float ground = WorldKit.ToWorld(x, y).y;
                    // The rocks' real shapes (02:41: their boxes overcounted); a low single rock counts from 0.2 m up.
                    bool drawn = WorldGame.Current.RockCoveredExact(x, y, ground + 0.2f);
                    if (!sim && Woods(x, y)) { woods++; continue; }
                    if (sim && drawn) both++;
                    else if (sim) { if (simOnly < 40) { int open = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (!Rock(x + dx, y + dy)) open++; Debug.Log($"parade {scene}: open-looking rock cell ({x:F1}, {y:F1}), {open} open neighbours, box top {WorldGame.RockTopAt(x, y) - ground:F2} m"); }
                        simOnly++; var k = (Mathf.FloorToInt(x / 8f), Mathf.FloorToInt(y / 8f)); simOnlyAreas.TryGetValue(k, out int n); simOnlyAreas[k] = n + 1; }
                    else if (drawn) { drawnOnly++; var k = (Mathf.FloorToInt(x / 8f), Mathf.FloorToInt(y / 8f)); drawnOnlyAreas.TryGetValue(k, out int n); drawnOnlyAreas[k] = n + 1; }
                }
            Debug.Log($"parade {scene}: {grid.Width}x{grid.Height} cells: rock in both {both}, sim rock with no drawn rock {simOnly}, drawn rock where the sim walks {drawnOnly}; {woods} woods cells left out (drawn as trees)");
            foreach (var kv in simOnlyAreas.OrderByDescending(k => k.Value).Take(15)) Debug.Log($"parade {scene}: sim rock, open on screen: {kv.Value} cells around ({kv.Key.Item1 * 8 + 4}, {kv.Key.Item2 * 8 + 4})");
            foreach (var kv in drawnOnlyAreas.OrderByDescending(k => k.Value).Take(15)) Debug.Log($"parade {scene}: drawn rock, walkable in the sim: {kv.Value} cells around ({kv.Key.Item1 * 8 + 4}, {kv.Key.Item2 * 8 + 4})");
            {
                var c = new Hollowtide.Core.Vec2(15f, -32f); var e = new Hollowtide.Core.Vec2(25f, -33f);
                Debug.Log($"parade {scene}: at his palisade: west end (15,-32) terrain {grid.TerrainAt(c)}, east end (25,-33) terrain {grid.TerrainAt(e)}, level west (12,-32) {grid.level[grid.CellOf(12f, -32f)]}, on the road (20,-34) {grid.level[grid.CellOf(20f, -34f)]}");
            }
            // His spot: the sim's rock cells as red dots, the plateau's higher cells as blue ones, held over a few frames per picture.
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var spot = new Vector2(20f, -32f);
            foreach (var (yaw, dist, name) in new[] { (0f, 14f, "1-his-pass-from-above-sim-cells.png"), (0f, 24f, "2-his-pass-wider-sim-cells.png"), (180f, 18f, "3-his-pass-from-the-north.png") })
            {
                if (rig != null) { rig.Locked = false; rig.Yaw = yaw; rig.Jump(WorldKit.ToWorld(spot.x, spot.y), dist); }
                for (int f = 0; f < 12; f++)
                {
                    for (int dy = -9; dy <= 9; dy++)
                        for (int dx = -14; dx <= 14; dx++)
                        {
                            float x = Mathf.Round(spot.x) + dx + 0.5f, y = Mathf.Round(spot.y) + dy + 0.5f;
                            if (Rock(x, y)) WorldGame.Current.MarkCell(WorldKit.ToWorld(x, y, 0.15f), true);
                            else if (grid.level[grid.CellOf(x, y)] > grid.level[grid.CellOf(spot.x, spot.y - 2f)]) WorldGame.Current.MarkCell(WorldKit.ToWorld(x, y, 0.15f), false);
                        }
                    // One-frame marks are drawn only in the frame they are asked for: the picture is taken in that same frame (02:52 run:
                    // taken a frame later, it never had the dots).
                    if (f == 11) Photo(System.IO.Path.Combine(dir, name));
                    yield return null;
                }
                yield return new WaitForEndOfFrame(); yield return null;
            }
            Check("every sim rock cell has drawn rock over it, and no drawn rock stands on walkable cells", simOnly == 0 && drawnOnly == 0,
                  $"{simOnly} sim rock cells look open, {drawnOnly} walkable cells look like rock (both {both}); areas listed in the log");
        }
    }
}
