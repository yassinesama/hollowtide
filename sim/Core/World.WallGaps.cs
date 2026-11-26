#nullable enable
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, FTT-293 (his words: "there was a hole in my wall I could not see with my eyes"): the holes in the wall lines, for the picture to
    /// mark. Walls stand on tile edges and meet at tile corners. A hole is two wall ends one step apart on the corner grid (side by side, or
    /// across one tile's corner), with no wall between them, each wall running away from the other, and open ground under the gap: the
    /// tiles either side of a one edge gap, or the tile a corner gap crosses (a building or a tree there fills it). Walking monsters go through
    /// exactly such a gap, since a step is blocked only by a wall on one of the edges it touches (Grid.WallBetween). Also (the lead's call, his
    /// wall against the mountain) a wall end one edge short, straight on, of rock, water, thick wood or a cliff. Read only, no effect on play.
    /// Worked out again only when a wall or building (structureVersion) or the ground (Grid.TerrainVersion) changes.
    /// </summary>
    public sealed partial class World
    {
        [NotSaved] readonly List<Vec2> wallGaps = new List<Vec2>();
        [NotSaved] int wallGapsVersion = -1, wallGapsTerrain = -1;

        /// <summary>How many times the gaps were worked out (tests check it moves only when the walls do).</summary>
        [NotSaved] public int WallGapSearches;

        /// <summary>The middle of each hole in a wall line, in world metres, in a fixed order (corner rows from the south, then west to east).</summary>
        public IReadOnlyList<Vec2> WallGaps()
        {
            if (wallGapsVersion == structureVersion && wallGapsTerrain == Grid.TerrainVersion) return wallGaps;
            wallGapsVersion = structureVersion; wallGapsTerrain = Grid.TerrainVersion;
            WallGapSearches++;
            wallGaps.Clear();
            int w = Grid.Width, h = Grid.Height;
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++)
                {
                    if (!WallEnd(i, j, out int dx, out int dy)) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int ox = k == 1 ? 0 : 1, oy = k == 0 ? 0 : k == 3 ? -1 : 1;   // east, north, north east, south east: each pair once
                        int qi = i + ox, qj = j + oy;
                        if (!WallEnd(qi, qj, out int qx, out int qy)) continue;
                        if (dx * ox + dy * oy >= 0 || qx * ox + qy * oy <= 0) continue;   // each wall runs away from the other
                        if (!GapOpen(i, j, ox, oy)) continue;
                        wallGaps.Add(Grid.Origin + new Vec2((i + ox * 0.5f) * Grid.CellSize, (j + oy * 0.5f) * Grid.CellSize));
                    }
                    // The lead's call (26 Nov, his wall against the mountain): one edge on, straight past the end, rock, water or a cliff closes the line.
                    int fi = i - dx, fj = j - dy;
                    if (!TouchesWall(fi, fj) && HardCorner(fi, fj) && GapOpen(System.Math.Min(i, fi), System.Math.Min(j, fj), dx != 0 ? 1 : 0, dy != 0 ? 1 : 0))
                        wallGaps.Add(Grid.Origin + new Vec2((i + fi) * 0.5f * Grid.CellSize, (j + fj) * 0.5f * Grid.CellSize));
                }
            return wallGaps;
        }

        bool TouchesWall(int i, int j) => EastEdgeWall(i, j) != 0 || EastEdgeWall(i - 1, j) != 0 || NorthEdgeWall(i, j) != 0 || NorthEdgeWall(i, j - 1) != 0;

        /// <summary>Corner (i, j) is on ground nobody walks past: one of the four tiles round it is rock, water or thick wood, or a cliff edge meets it.</summary>
        bool HardCorner(int i, int j)
        {
            if (i < 0 || j < 0 || i > Grid.Width || j > Grid.Height) return false;
            for (int k = 0; k < 4; k++)
            {
                int x = i - 1 + (k & 1), y = j - 1 + (k >> 1);
                if (x >= 0 && y >= 0 && x < Grid.Width && y < Grid.Height && Grid.SolidGround(y * Grid.Width + x, LakesFrozen)) return true;
            }
            return Cliff(i, j - 1, i, j) || Cliff(i - 1, j - 1, i - 1, j) || Cliff(i - 1, j, i, j) || Cliff(i - 1, j - 1, i, j - 1);
        }

        bool Cliff(int ax, int ay, int bx, int by) =>
            ax >= 0 && ay >= 0 && bx >= 0 && by >= 0 && ax < Grid.Width && bx < Grid.Width && ay < Grid.Height && by < Grid.Height
            && Grid.CliffBetween(ay * Grid.Width + ax, by * Grid.Width + bx);

        /// <summary>The wall on the edge from corner (i, j) one step east, 0 when none or off the map.</summary>
        int EastEdgeWall(int i, int j) => i >= 0 && i < Grid.Width && j >= 1 && j <= Grid.Height ? Grid.edgeNorth[(j - 1) * Grid.Width + i] : 0;

        /// <summary>The wall on the edge from corner (i, j) one step north, 0 when none or off the map.</summary>
        int NorthEdgeWall(int i, int j) => i >= 1 && i <= Grid.Width && j >= 0 && j < Grid.Height ? Grid.edgeEast[j * Grid.Width + i - 1] : 0;

        /// <summary>Corner (i, j) ends a wall line: exactly one wall edge touches it; (dx, dy) the way that wall runs from it.</summary>
        bool WallEnd(int i, int j, out int dx, out int dy)
        {
            dx = 0; dy = 0;
            if (i < 0 || j < 0 || i > Grid.Width || j > Grid.Height) return false;
            int n = 0;
            if (EastEdgeWall(i, j) != 0) { n++; dx = 1; }
            if (EastEdgeWall(i - 1, j) != 0) { n++; dx = -1; }
            if (NorthEdgeWall(i, j) != 0) { n++; dy = 1; }
            if (NorthEdgeWall(i, j - 1) != 0) { n++; dy = -1; }
            return n == 1;
        }

        /// <summary>Open ground under the gap from corner (i, j) to (i + ox, j + oy): both tiles beside a one edge gap, with no cliff between, or the tile a corner gap crosses.</summary>
        bool GapOpen(int i, int j, int ox, int oy)
        {
            if (ox == 1 && oy == 0) return TwoOpen(i, j - 1, i, j);
            if (ox == 0) return TwoOpen(i - 1, j, i, j);
            return OpenTile(i, oy == 1 ? j : j - 1);
        }

        bool TwoOpen(int ax, int ay, int bx, int by)
        {
            if (!OpenTile(ax, ay) || !OpenTile(bx, by)) return false;
            return !Grid.CliffBetween(ay * Grid.Width + ax, by * Grid.Width + bx);
        }

        bool OpenTile(int x, int y) => x >= 0 && y >= 0 && x < Grid.Width && y < Grid.Height && !Grid.Solid(y * Grid.Width + x, LakesFrozen) && Grid.blocker[y * Grid.Width + x] == 0;
    }
}
