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
        public const float PlateauHeight = 2f, RampLength = 4f, Cell = 0.5f;
        static float[] heights;
        static int w, h;
        static float ox, oy;

        public static float At(float x, float y)
        {
            if (heights == null) return 0f;
            int cx = (int)((x - ox) / Cell), cy = (int)((y - oy) / Cell);
            if (cx < 0 || cy < 0 || cx >= w || cy >= h) return 0f;
            return heights[cy * w + cx];
        }

        public static void Clear() { heights = null; }

        public static void Build(MapView map)
        {
            heights = null;
            if (map.Plateaus.Count == 0) return;
            ox = -map.Width / 2f - 10f; oy = -map.Height / 2f - 10f;
            w = Mathf.CeilToInt((map.Width + 20f) / Cell); h = Mathf.CeilToInt((map.Height + 20f) / Cell);
            var grid = new float[w * h];
            foreach (var (poly, ramps) in map.Plateaus)
            {
                Bounds(poly, out float minX, out float minY, out float maxX, out float maxY);
                // The top.
                for (int cy = Mathf.Max(0, (int)((minY - oy) / Cell)); cy < h && oy + cy * Cell <= maxY; cy++)
                    for (int cx = Mathf.Max(0, (int)((minX - ox) / Cell)); cx < w && ox + cx * Cell <= maxX; cx++)
                        if (Inside(poly, ox + (cx + 0.5f) * Cell, oy + (cy + 0.5f) * Cell)) grid[cy * w + cx] = PlateauHeight;
                // The ramps: from the edge segment outward, down to the plain over RampLength.
                foreach (var (ax, ay, bx, by) in ramps)
                {
                    var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                    var mid = (a + b) / 2f;
                    var along = (b - a).normalized;
                    var outward = new Vector2(-along.y, along.x);
                    if (Inside(poly, mid.x + outward.x * 0.5f, mid.y + outward.y * 0.5f)) outward = -outward;
                    float len = Vector2.Distance(a, b);
                    for (float s = 0; s <= len; s += Cell * 0.5f)
                        for (float d = 0; d <= RampLength; d += Cell * 0.5f)
                        {
                            var p = a + along * s + outward * d;
                            int cx = (int)((p.x - ox) / Cell), cy = (int)((p.y - oy) / Cell);
                            if (cx < 0 || cy < 0 || cx >= w || cy >= h) continue;
                            float hh = PlateauHeight * (1f - d / RampLength);
                            if (hh > grid[cy * w + cx]) grid[cy * w + cx] = hh;
                        }
                }
            }
            heights = grid;
        }

        public static void Bounds(List<(float x, float y)> poly, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
            foreach (var (x, y) in poly) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        }

        public static bool Inside(List<(float x, float y)> poly, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > py) != (poly[j].y > py) && px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }
    }
}
