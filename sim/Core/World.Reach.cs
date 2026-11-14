using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Where a walk order really ends: the point itself when a unit can get there, otherwise the closest point it can reach.
    public sealed partial class World
    {
        int[] reachQueue, reachSeen;
        int reachStamp;

        /// <summary>
        /// The point a unit of ours standing at "from" can walk to that is closest to "to": "to" itself when its cell can be reached on
        /// foot, otherwise the middle of the reachable cell nearest to it (round water, rock, forest, walls, buildings and cliffs; gates
        /// are open). Searches the whole map once, allocates nothing after the first call.
        /// </summary>
        public Vec2 ClosestReachable(Vec2 from, Vec2 to)
        {
            int n = Grid.CellCount;
            if (reachQueue == null || reachQueue.Length != n) { reachQueue = new int[n]; reachSeen = new int[n]; reachStamp = 0; }
            if (++reachStamp == int.MaxValue) { Array.Clear(reachSeen, 0, n); reachStamp = 1; }
            int w = Grid.Width, h = Grid.Height;
            int start = Grid.CellOf(from), goal = Grid.CellOf(to);
            int head = 0, tail = 0;
            reachQueue[tail++] = start;
            reachSeen[start] = reachStamp;
            int best = start;
            float bestD = Vec2.DistSq(Grid.CellCentre(start), to);
            while (head < tail)
            {
                int c = reachQueue[head++];
                if (c == goal) return to;
                float d = Vec2.DistSq(Grid.CellCentre(c), to);
                if (d < bestD) { bestD = d; best = c; }
                int cx = c % w, cy = c / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + FlowField.DX[k], ny = cy + FlowField.DY[k];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int nc = ny * w + nx;
                    if (reachSeen[nc] == reachStamp || !WalkStep(c, nc)) continue;
                    if ((k & 1) == 1)
                    {
                        // No cutting corners between two blocked cells.
                        int s1 = cy * w + nx, s2 = ny * w + cx;
                        if (!WalkStep(c, s1) || !WalkStep(c, s2)) continue;
                    }
                    reachSeen[nc] = reachStamp;
                    reachQueue[tail++] = nc;
                }
            }
            return best == start ? from : Grid.CellCentre(best);
        }

        /// <summary>
        /// 14 Nov (Yassine's own leader hidden inside a building he moved onto it: "He should stop being stuck by building, he should move away"):
        /// every unit of ours standing on a tile it cannot stand on (a building's footprint) steps to the nearest tile it can, on the same level.
        /// Its walk order goes with it, so it does not walk back in. Returns how many moved.
        /// </summary>
        public int StepUnitsOut()
        {
            int moved = 0;
            for (int s = 0; s < Units.High; s++)
            {
                if (!Units.IsAlive(s)) continue;
                int start = Grid.CellOf(new Vec2(Units.x[s], Units.y[s]));
                if (Grid.OpenForUnits(start, lakesFrozen, 0)) continue;
                int free = NearestOpenCell(start);
                if (free < 0) continue;
                var p = Grid.CellCentre(free);
                Units.x[s] = p.x; Units.y[s] = p.y;
                Units.orderX[s] = p.x; Units.orderY[s] = p.y;
                moved++;
            }
            return moved;
        }

        /// <summary>The nearest cell a unit can stand on, walking out over any cells but never across a cliff; -1 for none.</summary>
        int NearestOpenCell(int start)
        {
            int n = Grid.CellCount;
            if (reachQueue == null || reachQueue.Length != n) { reachQueue = new int[n]; reachSeen = new int[n]; reachStamp = 0; }
            if (++reachStamp == int.MaxValue) { Array.Clear(reachSeen, 0, n); reachStamp = 1; }
            int head = 0, tail = 0;
            reachQueue[tail++] = start;
            reachSeen[start] = reachStamp;
            while (head < tail)
            {
                int c = reachQueue[head++];
                if (c != start && Grid.OpenForUnits(c, lakesFrozen, 0)) return c;
                for (int d = 0; d < 4; d++)
                {
                    int nc = Neighbour(c, d);
                    if (nc < 0 || reachSeen[nc] == reachStamp || Grid.CliffBetween(c, nc)) continue;
                    reachSeen[nc] = reachStamp;
                    reachQueue[tail++] = nc;
                }
            }
            return -1;
        }

        bool WalkStep(int a, int b) => Grid.OpenForUnits(b, lakesFrozen, 0) && !Grid.CliffBetween(a, b) && !Grid.WallStopsUnits(a, b);

        /// <summary>Where the enemies start their walk to the goal, while each is open. The game layer keeps this list.</summary>
        public readonly List<Vec2> RoadEnds = new List<Vec2>();

        /// <summary>
        /// One bit per road end the goal can be walked from, with this cell shut too (-1 none): what the enemies walk on, ground and ice
        /// without trees, round cliffs. What they break, walls and buildings, does not stop them. An end counts from any tile touching it.
        /// </summary>
        public ulong RoadsReached(int shut)
        {
            shutX0 = 1; shutX1 = 0;
            return Reached(shut);
        }

        /// <summary>RoadsReached with every cell of the box x0..x1 by y0..y1 shut (a tree that holds several tiles).</summary>
        public ulong RoadsReached(int x0, int y0, int x1, int y1)
        {
            shutX0 = x0; shutY0 = y0; shutX1 = x1; shutY1 = y1;
            ulong r = Reached(-1);
            shutX0 = 1; shutX1 = 0;
            return r;
        }

        int shutX0 = 1, shutY0, shutX1, shutY1;

        ulong Reached(int shut)
        {
            int n = Grid.CellCount, w = Grid.Width, h = Grid.Height;
            if (reachQueue == null || reachQueue.Length != n) { reachQueue = new int[n]; reachSeen = new int[n]; reachStamp = 0; }
            if (++reachStamp == int.MaxValue) { Array.Clear(reachSeen, 0, n); reachStamp = 1; }
            int head = 0, tail = 0, start = Grid.CellOf(GoalPos);
            reachQueue[tail++] = start;
            reachSeen[start] = reachStamp;
            while (head < tail)
            {
                int c = reachQueue[head++], cx = c % w, cy = c / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + FlowField.DX[k], ny = cy + FlowField.DY[k];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int nc = ny * w + nx;
                    if (reachSeen[nc] == reachStamp || !RoadStep(c, nc, shut)) continue;
                    if ((k & 1) == 1 && (!RoadStep(c, cy * w + nx, shut) || !RoadStep(c, ny * w + cx, shut))) continue; // no cutting corners
                    reachSeen[nc] = reachStamp;
                    reachQueue[tail++] = nc;
                }
            }
            ulong reached = 0;
            for (int i = 0; i < RoadEnds.Count && i < 64; i++)
            {
                int e = Grid.CellOf(RoadEnds[i]), ex = e % w, ey = e / w;
                for (int y = Math.Max(0, ey - 1); y <= Math.Min(h - 1, ey + 1); y++)
                    for (int x = Math.Max(0, ex - 1); x <= Math.Min(w - 1, ex + 1); x++)
                        if (reachSeen[y * w + x] == reachStamp) reached |= 1UL << i;
            }
            return reached;
        }

        bool Shut(int cell) { int x = cell % Grid.Width, y = cell / Grid.Width; return x >= shutX0 && x <= shutX1 && y >= shutY0 && y <= shutY1; }

        bool RoadStep(int a, int b, int shut) => b != shut && !Shut(b) && (Grid.terrain[b] == Grid.Ground || (Grid.terrain[b] == Grid.FreezingWater && lakesFrozen)) && !Grid.tree[b] && !Grid.CliffBetween(a, b);

        /// <summary>Shutting this cell costs no road end its way to the goal.</summary>
        bool RoadsHold(int cell)
        {
            if (RoadEnds.Count == 0) return true;
            ulong open = RoadsReached(-1);
            return (open & ~RoadsReached(cell)) == 0;
        }

        /// <summary>Shutting every cell of the box costs no road end its way to the goal.</summary>
        bool RoadsHold(int x0, int y0, int x1, int y1)
        {
            if (RoadEnds.Count == 0) return true;
            ulong open = RoadsReached(-1);
            return (open & ~RoadsReached(x0, y0, x1, y1)) == 0;
        }
    }
}
