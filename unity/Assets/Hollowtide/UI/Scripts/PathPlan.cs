using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A belt follows the mouse (13 Nov, Yassine: "the build of the belt should follow as close to what I do with the mouse,
    // if that's impossible then only propose a different route"). The drag records the tiles the pointer crossed, in tile
    // steps from the press (x right, y up); the belt is that path, bending where he bent. Only the stretches the game
    // refuses are rerouted, each between the good tiles on either side of it. No Unity here, so make ui-check counts it.
    public static class PathPlan
    {
        // The pointer is over this tile now. A jump of several tiles in one frame is filled in, across first, then up or
        // down, so the path stays one tile step at a time. Moving back onto the path cuts it there (moving back shortens).
        public static void Cross(List<(int x, int y)> cells, int x, int y)
        {
            if (cells.Count == 0) { cells.Add((x, y)); return; }
            var last = cells[cells.Count - 1];
            if (last.x == x && last.y == y) return;
            int cx = last.x, cy = last.y;
            while (cx != x || cy != y)
            {
                if (cx != x) cx += x > cx ? 1 : -1; else cy += y > cy ? 1 : -1;
                Step(cells, cx, cy);
            }
        }

        static void Step(List<(int x, int y)> cells, int x, int y)
        {
            int at = cells.IndexOf((x, y));
            if (at >= 0) { cells.RemoveRange(at + 1, cells.Count - at - 1); return; }
            cells.Add((x, y));
        }

        // The first tile, every tile where the path turns, and the last: the points of a PlaceBelt.
        public static List<(int x, int y)> Corners(IList<(int x, int y)> cells)
        {
            var c = new List<(int x, int y)>();
            if (cells == null || cells.Count == 0) return c;
            c.Add(cells[0]);
            for (int i = 1; i < cells.Count - 1; i++)
            {
                int ax = cells[i].x - cells[i - 1].x, ay = cells[i].y - cells[i - 1].y;
                int bx = cells[i + 1].x - cells[i].x, by = cells[i + 1].y - cells[i].y;
                if (ax != bx || ay != by) c.Add(cells[i]);
            }
            if (cells.Count > 1) c.Add(cells[cells.Count - 1]);
            return c;
        }

        // A straight press and release with no bend (a flick): there is no path to follow, the game routes it.
        public static bool IsFlick(IList<(int x, int y)> cells) => Corners(cells).Count <= 2;

        public struct Leg
        {
            public bool reroute;                 // true: the game finds a road from cells[0] to cells[1]
            public List<(int x, int y)> cells;   // follow: the tiles as he drew them
        }

        // The path cut into legs: the stretches he drew are followed; each run of blocked tiles becomes one reroute from
        // the good tile before it to the good tile after it. A blocked first or last tile is rerouted from or to the end.
        public static List<Leg> Legs(IList<(int x, int y)> cells, System.Func<int, int, bool> blocked)
        {
            var legs = new List<Leg>();
            if (cells == null || cells.Count == 0) return legs;
            var run = new List<(int x, int y)>();
            int i = 0;
            while (i < cells.Count)
            {
                if (!blocked(cells[i].x, cells[i].y)) { run.Add(cells[i]); i++; continue; }
                int j = i;
                while (j < cells.Count && blocked(cells[j].x, cells[j].y)) j++;
                var from = run.Count > 0 ? run[run.Count - 1] : cells[0];
                var to = j < cells.Count ? cells[j] : cells[cells.Count - 1];
                if (run.Count > 1) legs.Add(new Leg { cells = new List<(int x, int y)>(run) });
                legs.Add(new Leg { reroute = true, cells = new List<(int x, int y)> { from, to } });
                run.Clear();
                if (j < cells.Count) run.Add(cells[j]);
                i = j + 1;
            }
            if (run.Count > 1) legs.Add(new Leg { cells = new List<(int x, int y)>(run) });
            return legs;
        }
    }
}
