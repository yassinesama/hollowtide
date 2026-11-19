using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The height of the ground at any map point: 0 on the plain, PlateauHeight on a plateau's top,
    // and a slope on each ramp from the plateau's edge down to the plain. A grid of 0.5 m cells,
    // built once per map, read by WorldKit.ToWorld so everything (units, buildings, belts, effects)
    // stands on the ground it is on.
    public static class Ground
    {
        // 11 Nov canyon (design, "The valley as a canyon"): 6 m, not the asked 8, since the half-size valley's floors are
        // about 20 m wide and an 8 m wall hid half the floor from the rim camera; ramps 9 m long (about 34 degrees).
        public const float DefaultHeight = 6f, RampLength = 9f, Cell = 0.5f;
        // 17 Nov (content 2914a4a, Yassine: "lower and gentler"): each plateau's height from its map ("height", RealSim.PlateauHeights,
        // set before Build; 6 m when absent). PlateauHeight is the tallest, for what needs one bound (the ground pick's top).
        public static List<float> PlateauHeights;
        public static float HeightOf(int plateau) => PlateauHeights != null && plateau >= 0 && plateau < PlateauHeights.Count && PlateauHeights[plateau] > 0f ? PlateauHeights[plateau] : DefaultHeight;
        public static float PlateauHeight { get { float m = 0f; if (PlateauHeights != null) foreach (var h in PlateauHeights) m = Mathf.Max(m, h > 0f ? h : DefaultHeight); return m > 0f ? m : DefaultHeight; } }
        // Each plateau's drawn rim (CliffShape), made here once per map and drawn by WorldGame.BuildPlateaus.
        public static readonly List<CliffShape.Rim> Rims = new List<CliffShape.Rim>();
        static float[] heights;
        static int w, h;
        static float ox, oy;

        public static float At(float x, float y)
        {
            if (simMap != null) return SimHeight(simMap, x, y);   // exact and smooth on ramps, no 0.5 m steps
            if (heights == null) return 0f;
            int cx = (int)((x - ox) / Cell), cy = (int)((y - oy) / Cell);
            if (cx < 0 || cy < 0 || cx >= w || cy >= h) return 0f;
            return heights[cy * w + cx];
        }

        // 19 Nov (Yassine: "the ghost on a slope ... shows inside the floor"): a footprint stands on the highest ground under it, so on a
        // ramp or a plateau's edge no corner is buried. The placed building and the placing ghost both use it (Ghost.FootAt).
        public static float Footprint(float x, float y, float half)
        {
            float m = At(x, y);
            if (half <= 0f) return m;
            float r = half * 0.95f;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) m = Mathf.Max(m, At(x + i * r, y + j * r));
            return m;
        }

        public static void Clear() { heights = null; simMap = null; }
        static MapView simMap;
        // 16 Nov, sim 1e69c97: each plateau's slope length (RealSim.PlateauRuns, set before Build; null: the map's one GridRampRun),
        // and per sim cell the run of the ramp it lies on, found once in Build from the nearest ramp edge.
        public static List<float> PlateauRuns;
        static float[] cellRun;
        static int[] cellPlat;   // per ramp cell, its plateau (the one whose ramp edge is nearest)

        public static void Build(MapView map)
        {
            heights = null; simMap = null; cellRun = null; cellPlat = null;
            Rims.Clear();
            if (map.Plateaus.Count == 0) return;
            ox = -map.Width / 2f - 10f; oy = -map.Height / 2f - 10f;
            w = Mathf.CeilToInt((map.Width + 20f) / Cell); h = Mathf.CeilToInt((map.Height + 20f) / Cell);
            var grid = new float[w * h];
            // One truth (design, 11 Nov night "height, one rule set"): a spot's floor is the sim's cell floor, the cell its
            // point falls in; the drawn rim sits on those cell borders (CliffShape.FromCells), its bumps only decoration.
            bool simGrid = map.GridCell > 0f && map.GridLevel != null && map.GridLevel.Length == map.GridWidth * map.GridHeight;
            if (simGrid && PlateauRuns != null && PlateauRuns.Count == map.Plateaus.Count && map.GridRamp.Length == map.GridLevel.Length)
            {
                cellRun = new float[map.GridLevel.Length];
                cellPlat = new int[map.GridLevel.Length];
                for (int c = 0; c < cellRun.Length; c++)
                {
                    if (!map.GridRamp[c] || map.GridLevel[c] > 0) continue;
                    float x = map.GridOriginX + (c % map.GridWidth + 0.5f) * map.GridCell, y = map.GridOriginY + (c / map.GridWidth + 0.5f) * map.GridCell;
                    float best = float.MaxValue; int bp = -1;
                    for (int pi = 0; pi < map.Plateaus.Count; pi++)
                        foreach (var (ax, ay, bx, by) in map.Plateaus[pi].ramps)
                        {
                            var A = new Vector2(ax, ay); var d = new Vector2(bx, by) - A;
                            float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, y) - A, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                            float dist = Vector2.Distance(A + d * t, new Vector2(x, y));
                            if (dist < best) { best = dist; bp = pi; }
                        }
                    cellRun[c] = bp >= 0 ? PlateauRuns[bp] : map.GridRampRun;
                    cellPlat[c] = bp;
                }
            }
            if (simGrid)
            {
                for (int cy = 0; cy < h; cy++)
                    for (int cx = 0; cx < w; cx++)
                        grid[cy * w + cx] = SimHeight(map, ox + (cx + 0.5f) * Cell, oy + (cy + 0.5f) * Cell);
                for (int pi = 0; pi < map.Plateaus.Count; pi++)
                    foreach (var rim in CliffShape.FromCells(map.GridLevel, map.GridRamp, map.GridWidth, map.GridHeight, map.GridOriginX, map.GridOriginY, map.GridCell, (byte)(pi + 1)))
                    {
                        rim.Plateau = pi;
                        Rims.Add(rim);
                    }
            }
            foreach (var (poly, ramps) in map.Plateaus)
            {
                if (simGrid) continue;   // the sim's ramp cells already gave the slope (SimHeight)
                {
                    // No sim grid (a test map with none): content's polygon decides, its rim the old wandering one.
                    var rim = CliffShape.Of(poly, ramps);
                    rim.Plateau = Rims.Count;
                    Rims.Add(rim);
                    Bounds(poly, out float minX, out float minY, out float maxX, out float maxY);
                    for (int cy = Mathf.Max(0, (int)((minY - oy) / Cell)); cy < h && oy + cy * Cell <= maxY; cy++)
                        for (int cx = Mathf.Max(0, (int)((minX - ox) / Cell)); cx < w && ox + cx * Cell <= maxX; cx++)
                            if (MapView.Inside(poly, ox + (cx + 0.5f) * Cell, oy + (cy + 0.5f) * Cell)) grid[cy * w + cx] = DefaultHeight;
                }
                // The ramps: from the edge segment outward, down to the plain over RampLength (the sim's ramp covers the same
                // footprint, sim 11 Nov night; its per-cell RampRise replaces this once it lands).
                foreach (var (ax, ay, bx, by) in ramps)
                {
                    var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                    var mid = (a + b) / 2f;
                    var along = (b - a).normalized;
                    var outward = new Vector2(-along.y, along.x);
                    if (MapView.Inside(poly, mid.x + outward.x * 0.5f, mid.y + outward.y * 0.5f)) outward = -outward;
                    float len = Vector2.Distance(a, b);
                    for (float s = 0; s <= len; s += Cell * 0.5f)
                        for (float d = 0; d <= RampLength; d += Cell * 0.5f)
                        {
                            var p = a + along * s + outward * d;
                            int cx = (int)((p.x - ox) / Cell), cy = (int)((p.y - oy) / Cell);
                            if (cx < 0 || cy < 0 || cx >= w || cy >= h) continue;
                            float hh = DefaultHeight * (1f - d / RampLength);
                            if (hh > grid[cy * w + cx]) grid[cy * w + cx] = hh;
                        }
                }
            }
            heights = grid;
            if (simGrid) simMap = map;
        }

        // The drawn height the rules give a map point: its cell's floor, and on a low ramp cell the slope (sim 2eea63b): the
        // cell's rise at its centre plus how far the point is uphill of it, over the ramp's run, so the slope is smooth
        // across cells, 0 at the foot and the plateau's height at the edge.
        public static float SimHeight(MapView map, float x, float y)
        {
            int cx = (int)System.Math.Floor((x - map.GridOriginX) / map.GridCell), cy = (int)System.Math.Floor((y - map.GridOriginY) / map.GridCell);
            if (cx < 0 || cy < 0 || cx >= map.GridWidth || cy >= map.GridHeight) return 0f;
            int c = cy * map.GridWidth + cx;
            if (map.GridLevel[c] > 0) return HeightOf(map.GridLevel[c] - 1);   // a plateau's cells carry its number plus one
            if (map.GridRamp.Length != map.GridLevel.Length || !map.GridRamp[c] || map.GridRampRise.Length != map.GridLevel.Length) return 0f;
            float mx = map.GridOriginX + (cx + 0.5f) * map.GridCell, my = map.GridOriginY + (cy + 0.5f) * map.GridCell;
            float up = (x - mx) * map.GridRampUpX[c] + (y - my) * map.GridRampUpY[c];
            float run = cellRun != null && c < cellRun.Length && cellRun[c] > 0f ? cellRun[c] : map.GridRampRun;
            float top = HeightOf(cellPlat != null && c < cellPlat.Length ? cellPlat[c] : 0);
            return top * Mathf.Clamp01(map.GridRampRise[c] + up / Mathf.Max(0.01f, run));
        }

        // The sim's floor number at a map point (0 the low ground), from its cell.
        public static int SimLevel(MapView map, float x, float y)
        {
            int cx = (int)System.Math.Floor((x - map.GridOriginX) / map.GridCell), cy = (int)System.Math.Floor((y - map.GridOriginY) / map.GridCell);
            if (cx < 0 || cy < 0 || cx >= map.GridWidth || cy >= map.GridHeight) return 0;
            return map.GridLevel[cy * map.GridWidth + cx];
        }

        static float EdgeDistance(List<(float x, float y)> poly, float x, float y)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, y);
            for (int i = 0; i < poly.Count; i++)
            {
                var a = new Vector2(poly[i].x, poly[i].y); var b = new Vector2(poly[(i + 1) % poly.Count].x, poly[(i + 1) % poly.Count].y);
                var d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(a + d * t, p));
            }
            return best;
        }

        public static void Bounds(List<(float x, float y)> poly, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
            foreach (var (x, y) in poly) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        }
    }
}
