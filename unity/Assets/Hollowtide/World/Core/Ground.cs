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
        // The height of the ground is the RULES' number (MapView.HeightAt, HeightUnder, PlateauHeight, since 20 Nov): the same function
        // the rules place and move things with. Nothing here works a height out any more; these only pass the question on to the
        // map the world was built for. PlateauHeight is the tallest, for what needs one bound (the ground pick's top).
        static MapView built;
        public static float HeightOf(int plateau) => built != null ? built.PlateauHeight(plateau) : DefaultHeight;
        public static float PlateauHeight { get { float m = 0f; if (built != null) for (int i = 0; i < built.Plateaus.Count; i++) m = Mathf.Max(m, built.PlateauHeight(i)); return m > 0f ? m : DefaultHeight; } }
        // Each plateau's drawn rim (CliffShape), made here once per map and drawn by WorldGame.BuildPlateaus.
        public static readonly List<CliffShape.Rim> Rims = new List<CliffShape.Rim>();
        static float[] heights;
        static int w, h;
        static float ox, oy;

        public static float At(float x, float y)
        {
            if (simMap != null) return simMap.HeightAt(x, y);   // exact and smooth on ramps, no 0.5 m steps
            if (heights == null) return 0f;
            int cx = (int)((x - ox) / Cell), cy = (int)((y - oy) / Cell);
            if (cx < 0 || cy < 0 || cx >= w || cy >= h) return 0f;
            return heights[cy * w + cx];
        }

        // 19 Nov (Yassine: "the ghost on a slope ... shows inside the floor"): a footprint stands on the highest ground under it, so on a
        // ramp or a plateau's edge no corner is buried. The placed building and the placing ghost both use it (Ghost.FootAt).
        public static float Footprint(float x, float y, float half)
        {
            if (simMap != null) return simMap.HeightUnder(x, y, half);
            float m = At(x, y);
            if (half <= 0f) return m;
            float r = half * 0.95f;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) m = Mathf.Max(m, At(x + i * r, y + j * r));
            return m;
        }

        public static void Clear() { heights = null; simMap = null; built = null; }
        static MapView simMap;

        public static void Build(MapView map)
        {
            heights = null; simMap = null; built = map;
            Rims.Clear();
            if (map.Plateaus.Count == 0) return;
            ox = -map.Width / 2f - 10f; oy = -map.Height / 2f - 10f;
            w = Mathf.CeilToInt((map.Width + 20f) / Cell); h = Mathf.CeilToInt((map.Height + 20f) / Cell);
            var grid = new float[w * h];
            // One truth (design, 11 Nov night "height, one rule set"): a spot's floor is the sim's cell floor, the cell its
            // point falls in; the drawn rim sits on those cell borders (CliffShape.FromCells), its bumps only decoration.
            bool simGrid = map.GridCell > 0f && map.GridLevel != null && map.GridLevel.Length == map.GridWidth * map.GridHeight;
            if (simGrid)
            {
                for (int cy = 0; cy < h; cy++)
                    for (int cx = 0; cx < w; cx++)
                        grid[cy * w + cx] = map.HeightAt(ox + (cx + 0.5f) * Cell, oy + (cy + 0.5f) * Cell);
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

        // The height the rules give a map point (kept under this name for the terrain builders): MapView.HeightAt.
        public static float SimHeight(MapView map, float x, float y) => map.HeightAt(x, y);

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
