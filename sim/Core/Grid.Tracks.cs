#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov (his words: "enemies can walk a little more towards the center too instead of the shortest road so it looks a little more tower
    // defense"): the tiles of the map's tracks, where a walker's step costs less, so the roads monsters take follow the dirt roads drawn.
    public sealed partial class Grid
    {
        /// <summary>Per cell, on a track (its centre within half a track's width of the track's line). Null: the map has no tracks.</summary>
        [NotSaved] bool[]? track;

        /// <summary>
        /// What a walker's step onto a track tile costs, in percent of a step elsewhere (limits.json "trackStepPct"); 100, the default, leaves the
        /// roads as they were. The walkers' fields (FlowField.Spread) read it; units' fields and swimmers' do not.
        /// </summary>
        [NotSaved] public int TrackStepPct = 100;

        /// <summary>Marks the cells whose centre lies within width / 2 of the track's line (its points in order).</summary>
        public void MarkTrack(Vec2[] points, float width)
        {
            track ??= new bool[Width * Height];
            float half = width * 0.5f;
            for (int i = 1; i < points.Length; i++)
            {
                Vec2 a = points[i - 1], b = points[i];
                int x0 = CellX(Math.Min(a.x, b.x) - half), x1 = CellX(Math.Max(a.x, b.x) + half);
                int y0 = CellY(Math.Min(a.y, b.y) - half), y1 = CellY(Math.Max(a.y, b.y) + half);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var c = new Vec2(Origin.x + (x + 0.5f) * CellSize, Origin.y + (y + 0.5f) * CellSize);
                        if (DistToSegment(c, a, b) <= half) track[y * Width + x] = true;
                    }
            }
        }

        /// <summary>The cell is on a track.</summary>
        public bool OnTrack(int cell) => track != null && track[cell];

        static float DistToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2));
            return Vec2.Dist(p, a + ab * t);
        }
    }
}
