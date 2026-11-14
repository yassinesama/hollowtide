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

        // The pointer is on a belt the drawn path stops short of (14 Nov, Yassine: a drag out of a lumber camp onto a belt one
        // tile below the end laid a straight stub, the sketch took the one tile turn for a wobble). The path goes on into that
        // belt tile, carrying on the way it was going first, then turning. Only for a belt within `most` tile steps of the end
        // and not already on the path; false (cells untouched) otherwise.
        public static bool ReachBelt(List<(int x, int y)> cells, (int x, int y) belt, int most = Sketch.Turn)
        {
            if (cells == null || cells.Count == 0 || cells.Contains(belt)) return false;
            var c = cells[cells.Count - 1];
            int dx = belt.x - c.x, dy = belt.y - c.y;
            if (System.Math.Abs(dx) + System.Math.Abs(dy) > most) return false;
            bool acrossFirst = cells.Count >= 2 ? cells[cells.Count - 2].y == c.y : System.Math.Abs(dx) >= System.Math.Abs(dy);
            var add = new List<(int x, int y)>();
            while (c != belt)
            {
                bool goX = c.x != belt.x && (acrossFirst || c.y == belt.y);
                if (goX) c.x += belt.x > c.x ? 1 : -1; else c.y += belt.y > c.y ? 1 : -1;
                if (cells.Contains(c)) return false;   // it would run back over his path
                add.Add(c);
            }
            cells.AddRange(add);
            return true;
        }

        // A straight press and release with no bend (a flick): there is no path to follow, the game routes it.
        public static bool IsFlick(IList<(int x, int y)> cells) => Corners(cells).Count <= 2;

        // ----- the drawn belt as corners and one live leg (13 Nov, Yassine: "keep the last turn as true and then you see what we
        // try to do next"; following every tile overfit, above all going back to erase) -----
        // Committed corners, then a live leg from the last corner to the pointer, always straight (a sideways wobble under
        // Turn tiles is ignored). A turn commits a corner once the pointer is Turn tiles along the new way. Going back
        // shrinks the live leg; back behind the last corner (and near its line) removes that corner and its leg is live
        // again. Landing on an earlier part of the path cuts the path back there. A right click bend point is a hard
        // corner that going back does not remove.
        public sealed class Sketch
        {
            public const int Turn = 2;   // tiles along the new way before a turn counts (one tile sideways is a wobble)

            readonly List<(int x, int y)> corners = new List<(int x, int y)>();
            readonly List<bool> hard = new List<bool>();
            int axis = -1;               // the live leg's way: 0 across (x), 1 up and down (y), -1 not yet
            (int x, int y) end;          // where the live leg ends, on its line

            public Sketch(int x, int y) { corners.Add((x, y)); hard.Add(true); end = (x, y); }

            // Pressed on a building (14 Nov, his unloader: "I can't bend the belt"): the path starts on the building's tile
            // beside where the pointer first left it, and the first tile outside is a kept corner, so a 1 tile step out
            // followed by a turn is a real L. Without it the step out was a wobble and the leg ran along the building.
            public static Sketch OutOf((int x, int y) lastInside, (int x, int y) firstOutside)
            {
                int dx = lastInside.x - firstOutside.x, dy = lastInside.y - firstOutside.y;
                var inside = System.Math.Abs(dx) >= System.Math.Abs(dy)
                    ? (firstOutside.x + System.Math.Sign(dx), firstOutside.y)
                    : (firstOutside.x, firstOutside.y + System.Math.Sign(dy));
                if (dx == 0 && dy == 0) inside = firstOutside;
                var sk = new Sketch(inside.Item1, inside.Item2);
                if (inside != firstOutside) sk.Hard(firstOutside.x, firstOutside.y);
                return sk;
            }

            static int Along((int x, int y) d, int ax) => ax == 0 ? d.x : d.y;
            static int Across((int x, int y) d, int ax) => ax == 0 ? d.y : d.x;
            static (int x, int y) Sub((int x, int y) a, (int x, int y) b) => (a.x - b.x, a.y - b.y);
            static int AxisOf((int x, int y) a, (int x, int y) b) => a.y == b.y ? 0 : 1;
            static (int x, int y) Step((int x, int y) from, int ax, int n) => ax == 0 ? (from.x + n, from.y) : (from.x, from.y + n);

            static bool OnSegment((int x, int y) a, (int x, int y) b, (int x, int y) p)
            {
                if (a.y == b.y) return p.y == a.y && p.x >= System.Math.Min(a.x, b.x) && p.x <= System.Math.Max(a.x, b.x);
                return p.x == a.x && p.y >= System.Math.Min(a.y, b.y) && p.y <= System.Math.Max(a.y, b.y);
            }

            // Once he has made one 1 tile turn in this drag, every turn locks after 1 tile (a zigzag keeps going, 14 Nov).
            public bool Zigzag { get; private set; }
            public (int x, int y) LastCorner => corners[corners.Count - 1];
            // The live leg's way (0 across, 1 up and down) and the corner it starts from; false while it has no way yet.
            public bool LiveAxis(out int ax, out (int x, int y) from) { ax = axis; from = corners[corners.Count - 1]; return axis >= 0; }

            // The pointer is over this tile now. precise (14 Nov, Yassine: "if there is a building nearby, we have to be more
            // precise so we can have the 1 tile bit"): near something built or blocking, or resting on the tile, a turn
            // locks after 1 tile; in open ground after Turn tiles, so a hand wobble stays straight.
            public void Move(int x, int y, bool precise = false)
            {
                int turn = precise || Zigzag ? 1 : Turn;
                var p = (x, y);
                // Back onto an earlier part of the path (before the last committed leg): cut it there.
                for (int i = 0; i + 2 < corners.Count; i++)
                    if (OnSegment(corners[i], corners[i + 1], p))
                    {
                        int ax = AxisOf(corners[i], corners[i + 1]);
                        corners.RemoveRange(i + 1, corners.Count - i - 1); hard.RemoveRange(i + 1, hard.Count - i - 1);
                        axis = ax;
                        break;
                    }
                // Back behind the last corner, near its line: that turn is undone.
                while (corners.Count >= 2 && !hard[hard.Count - 1])
                {
                    var prev = corners[corners.Count - 2]; var last = corners[corners.Count - 1];
                    int ax = AxisOf(prev, last);
                    int dir = System.Math.Sign(Along(Sub(last, prev), ax));
                    var d = Sub(p, last);
                    if (Along(d, ax) * dir < 0 && System.Math.Abs(Across(d, ax)) < turn)
                    {
                        corners.RemoveAt(corners.Count - 1); hard.RemoveAt(hard.Count - 1);
                        axis = ax;
                        continue;
                    }
                    break;
                }
                var l = corners[corners.Count - 1];
                var dl = Sub(p, l);
                if (dl.x == 0 && dl.y == 0) { end = l; return; }
                // The way he is going: picked again while the leg is shorter than a turn and the other way is longer.
                if (axis < 0 || (System.Math.Abs(Along(dl, axis)) < turn && System.Math.Abs(Across(dl, axis)) > System.Math.Abs(Along(dl, axis))))
                    axis = System.Math.Abs(dl.x) >= System.Math.Abs(dl.y) ? 0 : 1;
                int along = Along(dl, axis), across = Across(dl, axis);
                if (System.Math.Abs(across) >= turn && along != 0)
                {
                    if (System.Math.Abs(across) < Turn) Zigzag = true;
                    // A clear turn: the corner is where he turned, the new leg runs to the pointer.
                    var k = Step(l, axis, along);
                    corners.Add(k); hard.Add(false);
                    axis = 1 - axis;
                    end = p;
                    return;
                }
                end = Step(l, axis, along);   // straight, a sideways wobble ignored
            }

            // A right click while drawing: where the leg ends now becomes a corner that going back keeps.
            public void Hard(int x, int y)
            {
                Move(x, y);
                if (end != corners[corners.Count - 1]) { corners.Add(end); hard.Add(true); }
                else hard[hard.Count - 1] = true;
                axis = -1;
            }

            // The belt's points: the corners and the live end, with no point twice and none in the middle of a straight run.
            public List<(int x, int y)> Points() => PathPlan.Corners(Cells());

            // Every tile along it, one step at a time, for the per tile answer and the reroutes.
            public List<(int x, int y)> Cells()
            {
                var stops = new List<(int x, int y)>(corners) { end };
                var cells = new List<(int x, int y)> { stops[0] };
                for (int i = 1; i < stops.Count; i++)
                {
                    var c = cells[cells.Count - 1];
                    while (c != stops[i])
                    {
                        if (c.x != stops[i].x) c.x += stops[i].x > c.x ? 1 : -1; else c.y += stops[i].y > c.y ? 1 : -1;
                        int at = cells.IndexOf(c);
                        if (at >= 0) cells.RemoveRange(at + 1, cells.Count - at - 1); else cells.Add(c);   // a leg back over itself
                    }
                }
                return cells;
            }
        }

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
