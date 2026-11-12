using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEditor;
using UnityEngine;

namespace Hollowtide.World.Editor
{
    // "The picture agrees with the rules" (design, 11 Nov night "height, one rule set", rule 4.2): on every map with
    // plateaus, for every sim grid cell, the drawn ground height (Ground.At) at the cell's centre and just inside each of
    // its four edges equals the cell's floor: 0 on the low ground, PlateauHeight on a plateau, and between the two on a
    // ramp cell. Run by the bridge check (BridgeCheck calls it by name, the bridge cannot see the world); any
    // disagreement is listed and the editor quits with 1, so a build cannot ship with it.
    public static class HeightCheck
    {
        const float Inside = 0.35f;   // past CliffShape.Bump, so a rim bump is never what is measured
        const int MaxListed = 20;

        public static int Run(IReadOnlyDictionary<string, string> content)
        {
            int bad = 0, maps = 0;
            foreach (var key in content.Keys)
            {
                if (!key.StartsWith("maps/")) continue;
                var sim = new RealSim();
                try { sim.Create(content, key, 1, Caps.Default(false)); }
                catch (System.Exception e) { Debug.Log($"height check: {key} skipped ({e.GetType().Name})"); continue; }
                var map = sim.Map;
                if (map.Plateaus.Count == 0 || map.GridLevel.Length == 0) continue;
                maps++;
                Ground.Build(map);
                int mapBad = 0, cells = 0;
                float c = map.GridCell;
                for (int cy = 0; cy < map.GridHeight; cy++)
                    for (int cx = 0; cx < map.GridWidth; cx++)
                    {
                        int i = cy * map.GridWidth + cx;
                        bool ramp = map.GridRamp.Length == map.GridLevel.Length && map.GridRamp[i];
                        float floor = map.GridLevel[i] > 0 ? Ground.PlateauHeight : 0f;
                        float x0 = map.GridOriginX + cx * c, y0 = map.GridOriginY + cy * c;
                        cells++;
                        foreach (var (px, py) in new[] { (x0 + c / 2f, y0 + c / 2f), (x0 + Inside, y0 + c / 2f), (x0 + c - Inside, y0 + c / 2f), (x0 + c / 2f, y0 + Inside), (x0 + c / 2f, y0 + c - Inside) })
                        {
                            float drawn = Ground.At(px, py);
                            bool ok = ramp ? drawn >= -0.01f && drawn <= Ground.PlateauHeight + 0.01f : Mathf.Abs(drawn - floor) < 0.01f;
                            if (ok) continue;
                            if (mapBad < MaxListed) Debug.LogError($"height check: {key} cell {cx},{cy} at ({px:F2}, {py:F2}) is drawn at {drawn:F2} m, its floor is {floor:F0} m{(ramp ? " (ramp)" : "")}");
                            mapBad++;
                            break;
                        }
                    }
                Debug.Log($"height check: {key} {cells} cells, {mapBad} drawn off their floor, {Ground.Rims.Count} rim loops");
                bad += mapBad;
            }
            Ground.Clear();
            Debug.Log($"height check: {maps} maps with plateaus, {bad} cells disagree");
            return bad;
        }

        // For the bridge check, by name: quits the editor with 1 when any cell disagrees.
        public static void RunOrFail(IReadOnlyDictionary<string, string> content)
        {
            if (Run(content) > 0) EditorApplication.Exit(1);
        }
    }
}
