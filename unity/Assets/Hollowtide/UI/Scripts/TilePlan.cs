namespace Hollowtide.UI
{
    // What one belt click lays, worked out with no Unity in it so a plain dotnet test can check it
    // against the real sim (make ui-check). Sides are the sim's: 0 north, 1 east, 2 south, 3 west.
    public struct TileAround
    {
        public int openEndOut;   // a belt's open end stands here: the side it gives by; -1 otherwise
        public bool openStart;   // a belt's first tile stands here, nothing feeds it yet
        public bool gives;       // a building here gives on the side that touches this tile
        public bool takes;       // a building here takes on the side that touches this tile

        public static TileAround Empty => new TileAround { openEndOut = -1 };
    }

    public static class TilePlan
    {
        public static int Opposite(int side) => (side + 2) % 4;

        // A bar of this length along its line, with a cap of half its width at each end, cut into pieces no longer than a tile
        // (20 Nov, world: a long highlight side floated over a ramp's foot because one straight piece sat on the ground under its
        // middle only). Each piece is (from, to) in metres along the bar, end to end, the first from -width/2, the last to
        // length + width/2. A bar of a tile or less stays one piece.
        // With the ground's height along the bar given (metres along, from a), a piece that does not lie straight on it (checked at
        // its quarters, within Bend) is cut in two until it does or is Shortest long: no piece spans the foot or the top of a ramp
        // (20 Nov, ghostslope: a tile-long piece across a ramp's foot had its middle 25 cm off the ground).
        public const float Bend = 0.01f, Shortest = 0.1f;

        // A ghost piece whose ground at its two ends (h0, h1, apart metres apart) rises more than StepRise and steeper than any ramp
        // (the rules' steepest grade, handed in: Ghost.SteepestGrade, from MapView.SteepestGrade) spans a step: it cannot lie on the ground, so it is not drawn (22 Nov, ghostground: a
        // range ring's or an arrow's piece cut to a sliver at a cliff's edge was stood up as a 3 m sheet, or laid flat with one
        // corner under the raised ground). A ramp, its foot and its top stay drawn.
        public const float StepRise = 0.25f;
        public static bool SpansStep(float h0, float h1, float apart, float steepestGrade)
        {
            float rise = System.Math.Abs(h1 - h0);
            return rise > StepRise && rise > System.Math.Max(apart, 1e-4f) * steepestGrade;
        }
        // FTT-374 (his shot of 27 Nov, a tower at a cliff edge: the selection's outer corner fell down the canyon): the four sides of a selection
        // square, each lying FLAT at the building's base height (the highest ground under its footprint, Ghost.FootHeight), never on the ground
        // under each corner. A side is as long as the square plus its own width, so the corners close. Each piece: its middle (x, height, z in
        // metres, z being the sim's y), its yaw in degrees and its length.
        public static System.Collections.Generic.List<(float x, float y, float z, float yaw, float length)> LevelSquare(float cx, float cy, float side, float width, float baseHeight)
        {
            var list = new System.Collections.Generic.List<(float, float, float, float, float)>();
            float h = side / 2f, len = side + width;
            list.Add((cx, baseHeight, cy - h, 0f, len));   // the south and north sides run along x, the west and east ones along z
            list.Add((cx, baseHeight, cy + h, 0f, len));
            list.Add((cx - h, baseHeight, cy, 90f, len));
            list.Add((cx + h, baseHeight, cy, 90f, len));
            return list;
        }

        public static System.Collections.Generic.List<(float from, float to)> BarPieces(float length, float width, float tile, System.Func<float, float> groundAlong = null)
        {
            var list = new System.Collections.Generic.List<(float, float)>();
            int n = System.Math.Max(1, (int)System.Math.Ceiling(length / tile - 1e-4));
            float step = length / n, cap = width / 2f;
            for (int i = 0; i < n; i++)
            {
                float from = i == 0 ? -cap : i * step, to = i == n - 1 ? length + cap : (i + 1) * step;
                if (groundAlong == null) list.Add((from, to)); else CutAtBends(list, from, to, groundAlong);
            }
            return list;
        }

        static void CutAtBends(System.Collections.Generic.List<(float, float)> list, float from, float to, System.Func<float, float> ground)
        {
            float a = ground(from), b = ground(to);
            bool straight = to - from <= Shortest;
            if (!straight)
            {
                straight = true;
                for (int q = 1; q <= 3 && straight; q++)
                {
                    float t = from + (to - from) * q / 4f;
                    if (System.Math.Abs(ground(t) - (a + (b - a) * q / 4f)) > Bend) straight = false;
                }
            }
            if (straight) { list.Add((from, to)); return; }
            float mid = (from + to) / 2f;
            CutAtBends(list, from, mid, ground);
            CutAtBends(list, mid, to, ground);
        }

        // The middle of the tile holding v, and the tile corner nearest v, on one axis. Only the ghost's
        // stand-in for when the bridge has not set the sim's own rule yet.
        public static float Centre(float v, float tile) => (float)System.Math.Floor(v / tile) * tile + tile / 2f;
        public static float Corner(float v, float tile) => (float)System.Math.Round(v / tile) * tile;

        // The sim's TrimInsideEnds: a drag that starts or ends deep inside a building bigger than a tile
        // starts or ends on its edge tile along the line, so the belt never runs across it. points are
        // the line's tile centres (ends and corners); buildingAt gives the building on a spot, -1 none.
        public static void TrimInside(System.Collections.Generic.List<(float x, float y)> points, System.Func<float, float, int> buildingAt, float tile)
        {
            for (int end = 0; end < 2; end++)
            {
                if (end == 1) points.Reverse();
                while (points.Count >= 2)
                {
                    var p = points[0]; var q = points[1];
                    int b = buildingAt(p.x, p.y);
                    float dx = q.x - p.x, dy = q.y - p.y;
                    if (b < 0 || dx * dx + dy * dy < 1e-4f) break;
                    var next = System.Math.Abs(dx) >= System.Math.Abs(dy) ? (p.x + System.Math.Sign(dx) * tile, p.y) : (p.x, p.y + System.Math.Sign(dy) * tile);
                    if (buildingAt(next.Item1, next.Item2) != b) break;
                    if (System.Math.Abs(q.x - next.Item1) < tile / 2f && System.Math.Abs(q.y - next.Item2) < tile / 2f) points.RemoveAt(0);
                    else points[0] = next;
                }
                if (end == 1) points.Reverse();
            }
        }

        // The middle tile between two tile centres on one axis, for a line with two corners.
        public static float Elbow(float a, float b, float tile) => Centre((a + b) / 2f, tile);

        // Every tile centre along a line of straight runs, each tile once.
        public static System.Collections.Generic.List<(float x, float y)> Walk(System.Collections.Generic.IList<(float x, float y)> points, float tile)
        {
            var tiles = new System.Collections.Generic.List<(float x, float y)>();
            for (int s = 1; s < points.Count; s++)
            {
                var (ax, ay) = points[s - 1];
                float dx = points[s].x - ax, dy = points[s].y - ay;
                int n = (int)System.Math.Round((System.Math.Abs(dx) + System.Math.Abs(dy)) / tile);
                if (s == 1) tiles.Add((ax, ay));
                for (int i = 1; i <= n; i++) tiles.Add((ax + dx * i / n, ay + dy * i / n));
            }
            return tiles;
        }

        // Which tile a refused belt crosses at, -1 when none shows. A belt in the middle of the line is
        // always the crossing; at the two ends a belt may be fine (joining an open end), so those count
        // only when the middle is clear.
        public static int Crossing(int tiles, System.Func<int, bool> beltAt)
        {
            for (int i = 1; i < tiles - 1; i++) if (beltAt(i)) return i;
            if (tiles > 1 && beltAt(tiles - 1)) return tiles - 1;
            return tiles > 0 && beltAt(0) ? 0 : -1;
        }

        // The same belt piece again this soon is one click that came through twice (a quick double
        // click or a trackpad bounce), not a choice: the second one would only be refused.
        public const float RepeatSeconds = 0.4f;
        public static bool SameClick(float lastX, float lastY, int lastSide, float lastAt, float x, float y, int side, float now)
            => now - lastAt < RepeatSeconds && side == lastSide && System.Math.Abs(x - lastX) < 0.01f && System.Math.Abs(y - lastY) < 0.01f;

        // The wall edge a gate would go on: the nearest one within reach of the cursor, -1 when none.
        public static int EdgeUnder(float x, float y, System.Collections.Generic.IReadOnlyList<(float ax, float ay, float bx, float by)> edges, float reach)
        {
            int best = -1; float bestD = reach;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i];
                float dx = e.bx - e.ax, dy = e.by - e.ay, len = dx * dx + dy * dy;
                float t = len < 1e-6f ? 0f : System.Math.Max(0f, System.Math.Min(1f, ((x - e.ax) * dx + (y - e.ay) * dy) / len));
                float px = e.ax + dx * t - x, py = e.ay + dy * t - y;
                float d = (float)System.Math.Sqrt(px * px + py * py);
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // Start, optional corner, end, from two snapped ends. The longer side goes first unless flip.
        public static System.Collections.Generic.List<(float x, float y)> Line(float ax, float ay, float bx, float by, bool flip, float step)
        {
            var line = new System.Collections.Generic.List<(float x, float y)> { (ax, ay) };
            float dx = bx - ax, dy = by - ay;
            if (System.Math.Abs(dy) < step * 0.5f) { line.Add((bx, ay)); return line; }
            if (System.Math.Abs(dx) < step * 0.5f) { line.Add((ax, by)); return line; }
            bool xFirst = System.Math.Abs(dx) >= System.Math.Abs(dy);
            if (flip) xFirst = !xFirst;
            line.Add(xFirst ? (bx, ay) : (ax, by));
            line.Add((bx, by));
            return line;
        }

        // The side the items of a new belt tile leave by. around holds what stands on each of the four
        // touching tiles. In order: carry on from an open end aimed at this tile, leave a building that
        // gives here, feed a belt's first tile, feed a building that takes here, carry on away from an
        // open end beside it. With none of those it runs the way R turned it (facing).
        public static int PieceSide(TileAround[] around, int facing) => PieceSide(around, facing, out _);

        // endToTurn: the side of an open end beside the tile that must turn to reach it, -1 when none.
        public static int PieceSide(TileAround[] around, int facing, out int endToTurn)
        {
            endToTurn = -1;
            for (int s = 0; s < 4; s++) if (around[s].openEndOut == Opposite(s)) return Opposite(s);
            for (int s = 0; s < 4; s++) if (around[s].gives) return Opposite(s);
            for (int s = 0; s < 4; s++) if (around[s].openStart) return s;
            for (int s = 0; s < 4; s++) if (around[s].takes) return s;
            for (int s = 0; s < 4; s++) if (around[s].openEndOut >= 0) { endToTurn = s; return Opposite(s); }
            return facing;
        }

        // How many new tiles a drag lays: every tile it walks, both ends included, except an end that
        // already holds something (the belt leaves or arrives there). length is in tiles.
        public static int NewTiles(float length, bool firstTaken, bool lastTaken)
        {
            int walked = (int)System.Math.Round(length) + 1;
            return System.Math.Max(0, walked - (firstTaken ? 1 : 0) - (lastTaken ? 1 : 0));
        }
    }
}
