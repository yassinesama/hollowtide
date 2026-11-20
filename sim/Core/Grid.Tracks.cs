#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov (his words: "enemies can walk a little more towards the center too instead of the shortest road so it looks a little more tower
    // defense"): the tiles of the map's tracks, where a walker's step costs less, so the roads monsters take follow the dirt roads drawn.
    public sealed partial class Grid
    {
        /// <summary>Per cell, on a track (its centre within half a track's width of the track's line). Null: the map has no tracks.</summary>
        [SaveAdded(27)] bool[]? track;   // saved with the grid: a game loaded back walks the same roads

        /// <summary>
        /// What a walker's step onto a track tile costs, in percent of a step elsewhere (limits.json "trackStepPct"); 100, the default, leaves the
        /// roads as they were. The walkers' fields (FlowField.Spread) read it; units' fields and swimmers' do not.
        /// </summary>
        [SaveAdded(27)] public int TrackStepPct = 100;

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
                        if (World.DistPointSegment(c, a, b) <= half) track[y * Width + x] = true;
                    }
            }
        }

        /// <summary>The cell is on a track.</summary>
        public bool OnTrack(int cell) => track != null && track[cell];

        /// <summary>
        /// A walker's step onto this cell takes the road's price (TrackStepPct): a track tile, or (20 Nov, shift-game-design: the shortcut over
        /// a frozen lake must stay a threat while it is frozen) a frozen lake tile while the lakes are frozen.
        /// </summary>
        public bool RoadStep(int cell, bool lakesFrozen) => OnTrack(cell) || (lakesFrozen && terrain[cell] == FreezingWater);
    }
}
