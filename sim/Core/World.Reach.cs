using System;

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

        bool WalkStep(int a, int b) => Grid.OpenForUnits(b, lakesFrozen, 0) && !Grid.CliffBetween(a, b) && !Grid.WallStopsUnits(a, b);
    }
}
