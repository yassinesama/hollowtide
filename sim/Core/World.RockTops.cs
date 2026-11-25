#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>One peak of rock: its middle, its width across (a square footprint) and its height over the ground, in metres.</summary>
    public readonly struct RockPeak
    {
        public readonly float X, Y, Wide, Tall;
        public RockPeak(float x, float y, float wide, float tall) { X = x; Y = y; Wide = wide; Tall = tall; }
    }

    // 25 Nov, rules 122 (his words: "We have to know the height of a rock. And depending on if it makes sense that it passes, it passes"):
    // every rock tile's height, worked out from the map and the rock numbers in Tables (limits.json "rocks"); the drawing draws exactly these.
    public sealed partial class World
    {
        [NotSaved] float[]? rockTops;
        [NotSaved] List<RockPeak>? rockPeaks;
        [NotSaved] int rockTopsVersion = -1;
        [NotSaved] Grid? rockTopsGrid;

        /// <summary>How high this rock tile stands over its own ground, in metres (0 for a tile that is not rock).</summary>
        public float RockTop(int cell) { LayRockTops(); return rockTops![cell]; }

        /// <summary>Every peak of rock, worked out from the map's rock tiles and the rows (the drawing draws these).</summary>
        public IReadOnlyList<RockPeak> RockPeaks { get { LayRockTops(); return rockPeaks!; } }

        void LayRockTops()
        {
            if (rockTops != null && rockTopsGrid == Grid && rockTopsVersion == Grid.TerrainVersion) return;
            rockTopsGrid = Grid; rockTopsVersion = Grid.TerrainVersion;
            var r = Tables;
            int w = Grid.Width, h = Grid.Height, n = Grid.CellCount;
            rockTops = new float[n];
            rockPeaks = new List<RockPeak>();
            bool Rock(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && Grid.terrain[y * w + x] == Grid.Mountain;
            for (int c = 0; c < n; c++) if (Grid.terrain[c] == Grid.Mountain) rockTops[c] = r.RockFloorMetres;
            float cell = Grid.CellSize;
            if (r.PeakWideBlocks <= 0f || r.RockBlockMetres <= 0f || cell <= 0f) return;

            var depth = RockDepths(r.RockRidgeMetres);
            int step = Math.Max(1, (int)Math.Round(r.RockBlockMetres / cell));
            float block = cell * step;
            bool WholeBlock(int bx, int by)
            {
                for (int yy = by; yy < by + step; yy++)
                    for (int xx = bx; xx < bx + step; xx++)
                        if (!Rock(xx, yy)) return false;
                return true;
            }
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                    if (WholeBlock(x, y) && PeakOn(r, depth, x, y, step) is RockPeak p) { rockPeaks.Add(p); StampPeak(p); }
        }

        /// <summary>The peak standing on the whole rock block whose lower left tile is (x, y), when the ridge is deep enough there and the staggered grid puts one there.</summary>
        RockPeak? PeakOn(Tables r, int[] depth, int x, int y, int step)
        {
            float cell = Grid.CellSize, block = cell * step;
            int d = depth[y * Grid.Width + x], every = Math.Max(1, r.PeakEveryBlocks);
            int deep = Math.Min(d == int.MaxValue ? r.PeakMaxDepthBlocks : (int)Math.Round(d * cell / r.RockBlockMetres), r.PeakMaxDepthBlocks);
            int gx = x / step, gy = y / step;
            if (deep < r.PeakMinDepthBlocks || (gx + gy / every) % every != 0 || gy % every != 0) return null;
            float wide = block * r.PeakWideBlocks;
            float tall = wide * r.PeakTallPerWide * (r.PeakTall + deep * r.PeakTallPerDepth + r.PeakTallSpread * Share(gx, gy));
            return new RockPeak(Grid.Origin.x + x * cell + block * 0.5f, Grid.Origin.y + y * cell + block * 0.5f, wide, tall);
        }

        /// <summary>Tiles from each rock tile to the nearest open ground (eight ways), up to ridgeMetres; deeper is int.MaxValue, open ground 0.</summary>
        int[] RockDepths(float ridgeMetres)
        {
            int w = Grid.Width, h = Grid.Height, n = Grid.CellCount;
            var depth = new int[n];
            for (int i = 0; i < n; i++) depth[i] = Grid.terrain[i] == Grid.Mountain ? int.MaxValue : 0;
            int rounds = (int)Math.Ceiling(ridgeMetres / Grid.CellSize);
            for (int round = 1; round < rounds; round++)
                for (int c = 0; c < n; c++)
                    if (depth[c] == int.MaxValue && NextToDepth(depth, c % w, c / w, round)) depth[c] = round;
            return depth;
        }

        bool NextToDepth(int[] depth, int x, int y, int below)
        {
            int w = Grid.Width, h = Grid.Height;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && depth[ny * w + nx] < below) return true;
                }
            return false;
        }

        /// <summary>A peak's cone over the rock tiles it covers: its full height over its middle half, half of it at its edge.</summary>
        void StampPeak(RockPeak p)
        {
            int w = Grid.Width, h = Grid.Height; float cell = Grid.CellSize, half = p.Wide * 0.5f;
            int x0 = Math.Max(0, Grid.CellX(p.X - half)), x1 = Math.Min(w - 1, Grid.CellX(p.X + half)), y0 = Math.Max(0, Grid.CellY(p.Y - half)), y1 = Math.Min(h - 1, Grid.CellY(p.Y + half));
            for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int c = cy * w + cx;
                    if (Grid.terrain[c] != Grid.Mountain) continue;
                    float mx = Grid.Origin.x + (cx + 0.5f) * cell, my = Grid.Origin.y + (cy + 0.5f) * cell;
                    float off = Math.Max(Math.Abs(mx - p.X), Math.Abs(my - p.Y)) / Math.Max(0.5f, half);
                    if (off > 1f) continue;
                    float top = p.Tall * (1f - 0.5f * Math.Max(0f, Math.Min(1f, off * 2f - 1f)));
                    if (top > rockTops![c]) rockTops[c] = top;
                }
        }

        /// <summary>A share in [0, 1) fixed by a block's place: the same peak on every run and every machine.</summary>
        static float Share(int gx, int gy)
        {
            uint v = unchecked((uint)gx * 73856093u ^ (uint)gy * 19349663u);
            v ^= v >> 13; v = unchecked(v * 0x5bd1e995u); v ^= v >> 15;
            return (v & 0xFFFFFF) / 16777216f;
        }
    }
}
