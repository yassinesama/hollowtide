using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public enum WallPieceStatus : byte
    {
        /// <summary>It will be laid.</summary>
        Ok = 0,
        /// <summary>It cannot be laid: Reason says why (blocked, out_of_fog, bad_shape). One blocked piece refuses the whole line.</summary>
        Blocked = 1,
        /// <summary>A building stands here: the line stops at its edges and the building closes the gap. Nothing is laid, BuildingId says which.</summary>
        SkippedBuilding = 2,
    }

    /// <summary>One stretch of a drawn wall line, in order from its start: a wall piece, a gate over a belt, or a building it skips.</summary>
    public struct WallPiece
    {
        public Vec2 From, To;
        /// <summary>The wall kind laid here (Tables.Walls index), the gate kind for a gate; -1 for a skipped building.</summary>
        public int Kind;
        public bool Gate;
        public WallPieceStatus Status;
        public string Reason;
        public int BuildingId;
        /// <summary>Which leg of a polyline wall it belongs to (0 for a two point wall). Where legs meet, one ends and the next starts: the corner post.</summary>
        public int Leg;
    }

    // A drawn wall line may cross buildings and belts: across a building it stops at both edges (the building closes the gap),
    // across a belt it lays a gate so the belt keeps running.
    public sealed partial class World
    {
        /// <summary>
        /// The part of the segment a to b inside the rectangle, as distances from a (Liang and Barsky clipping). False when it misses.
        /// </summary>
        public static bool ClipSegment(Vec2 a, Vec2 b, Vec2 min, Vec2 max, out float t0, out float t1)
        {
            float len = Vec2.Dist(a, b);
            t0 = 0; t1 = 1;
            float dx = b.x - a.x, dy = b.y - a.y;
            float[] p = { -dx, dx, -dy, dy };
            float[] q = { a.x - min.x, max.x - a.x, a.y - min.y, max.y - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-6f) { if (q[i] < 0) return false; continue; }
                float r = q[i] / p[i];
                if (p[i] < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
            }
            t0 *= len; t1 *= len;
            return t1 > t0;
        }

        /// <summary>How thick a wall is, for collision and drawing alike: half the 1 m snap grid.</summary>
        public const float WallThickness = 0.5f;

        /// <summary>The unit vector square to the wall line (zero for a wall of no length).</summary>
        static Vec2 WallSide(Vec2 a, Vec2 b)
        {
            var d = b - a;
            float len = d.Length;
            return len < 1e-5f ? Vec2.Zero : new Vec2(-d.y / len, d.x / len);
        }

        /// <summary>
        /// True when the wall line goes through the inside of the square. Touching an edge is fine: a wall may run along a building's side
        /// (its band then lies over the building's edge, both block) or end on it (the building closes the line).
        /// </summary>
        static bool WallCutsBuilding(Vec2 a, Vec2 b, in Building bd)
            => ClipSegment(a, b, new Vec2(bd.Pos.x - bd.Half + 0.05f, bd.Pos.y - bd.Half + 0.05f), new Vec2(bd.Pos.x + bd.Half - 0.05f, bd.Pos.y + bd.Half - 0.05f), out _, out _);

        readonly List<(float a, float b, int id)> wallSkips = new List<(float, float, int)>();
        readonly List<(float a, float b)> wallGates = new List<(float, float)>();

        /// <summary>
        /// The pieces a wall drawn from "from" to "to" becomes, or the reason it cannot. gateKind is the gate to lay over belts (-1: none
        /// at this ring, a crossing belt is then blocked). A fixed size kind (a gate drawn on its own) is one piece, as before.
        /// </summary>
        public string PlanWall(int kind, Vec2 from, Vec2 to, int gateKind, List<WallPiece> into)
        {
            into.Clear();
            var k = Tables.Walls[kind];
            if (k.FixedLength > 0)
            {
                string one = CheckWall(kind, from, to);
                WallShape(kind, from, to, out var ga, out var gb);
                into.Add(new WallPiece { From = ga, To = gb, Kind = kind, Gate = k.BeltsCross, Status = one == null ? WallPieceStatus.Ok : WallPieceStatus.Blocked, Reason = one });
                return one;
            }
            float len = Vec2.Dist(from, to);
            if (len < 0.5f) { into.Add(new WallPiece { From = from, To = to, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "bad_shape" }); return "bad_shape"; }
            var dir = (to - from) * (1f / len);
            wallSkips.Clear(); wallGates.Clear();

            // Buildings: skip their footprint.
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building bd = ref Buildings.items[s];
                if (ClipSegment(from, to, bd.Min, bd.Max, out float t0, out float t1) && t1 - t0 > 0.05f) wallSkips.Add((t0, t1, bd.Id));
            }

            // Belts: a gate where one crosses (not where it ends inside a skipped building), refused when it runs along the line.
            float gateLen = gateKind >= 0 ? Math.Max(0.5f, Tables.Walls[gateKind].FixedLength) : 3f;
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (!Crossing(from, to, q.From, q.To, out float t, out bool along)) continue;
                if (along)
                {
                    // A belt lying on the line: the whole line is refused, shown as one blocked stretch.
                    into.Add(new WallPiece { From = from, To = to, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "blocked" });
                    return "blocked";
                }
                bool inSkip = false;
                foreach (var sk in wallSkips) if (t >= sk.a - 0.05f && t <= sk.b + 0.05f) inSkip = true;
                if (inSkip) continue;
                bool covered = false;
                foreach (var g in wallGates) if (t >= g.a && t <= g.b) covered = true;
                if (covered) continue;
                float g0 = t - gateLen * 0.5f, g1 = t + gateLen * 0.5f;
                // Keep the gate off the buildings and the other gates, still over the belt.
                foreach (var sk in wallSkips)
                {
                    if (g0 < sk.b && g1 > sk.a) { if (t >= sk.b) { g0 = sk.b; g1 = g0 + gateLen; } else { g1 = sk.a; g0 = g1 - gateLen; } }
                }
                foreach (var g in wallGates)
                {
                    if (g0 < g.b && g1 > g.a) { if (t >= g.b) { g0 = g.b; g1 = g0 + gateLen; } else { g1 = g.a; g0 = g1 - gateLen; } }
                }
                if (t < g0 - 0.01f || t > g1 + 0.01f) { g0 = t - gateLen * 0.5f; g1 = t + gateLen * 0.5f; } // no room: shown blocked below
                wallGates.Add((g0, g1));
            }

            // Everything else is plain wall, in order along the line; scraps under half a metre are left out.
            var cuts = new List<(float a, float b, bool gate, int id)>();
            foreach (var sk in wallSkips) cuts.Add((sk.a, sk.b, false, sk.id));
            foreach (var g in wallGates) cuts.Add((g.a, g.b, true, 0));
            cuts.Sort((x, y) => x.a.CompareTo(y.a));
            float at = 0;
            foreach (var c in cuts)
            {
                if (c.a - at >= 0.5f) into.Add(new WallPiece { From = from + dir * at, To = from + dir * c.a, Kind = kind });
                if (c.gate && gateKind < 0)
                    into.Add(new WallPiece { From = from + dir * c.a, To = from + dir * c.b, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "needs_gate" });
                else if (c.gate) into.Add(new WallPiece { From = from + dir * c.a, To = from + dir * c.b, Kind = gateKind, Gate = true });
                else into.Add(new WallPiece { From = from + dir * Math.Max(at, c.a), To = from + dir * c.b, Kind = -1, Status = WallPieceStatus.SkippedBuilding, BuildingId = c.id });
                at = Math.Max(at, c.b);
            }
            if (len - at >= 0.5f) into.Add(new WallPiece { From = from + dir * at, To = to, Kind = kind });

            // Every piece is checked on its own, so the ghost can paint just the bad one red; the first reason refuses the line.
            string first = null;
            int laid = 0;
            for (int i = 0; i < into.Count; i++)
            {
                var piece = into[i];
                if (piece.Status == WallPieceStatus.SkippedBuilding) continue;
                if (piece.Status == WallPieceStatus.Blocked) { first = first ?? piece.Reason; continue; }
                laid++;
                string why = CheckWall(piece.Kind, piece.From, piece.To);
                if (why == null) continue;
                piece.Status = WallPieceStatus.Blocked;
                piece.Reason = why;
                into[i] = piece;
                first = first ?? why;
            }
            if (laid == 0) return first ?? "bad_shape";
            return first;
        }

        /// <summary>Where the wall line a to b crosses the belt c to d, as a distance from a. along: they lie on one line and overlap.</summary>
        static bool Crossing(Vec2 a, Vec2 b, Vec2 c, Vec2 d, out float t, out bool along)
        {
            t = 0; along = false;
            float rx = b.x - a.x, ry = b.y - a.y, sx = d.x - c.x, sy = d.y - c.y;
            float den = rx * sy - ry * sx;
            float len = (float)Math.Sqrt(rx * rx + ry * ry);
            if (Math.Abs(den) < 1e-6f)
            {
                // Parallel: a problem only when the belt lies on the wall line.
                if (DistPointSegment(c, a, b) < 0.4f || DistPointSegment(d, a, b) < 0.4f || DistPointSegment(a, c, d) < 0.4f) { along = true; return true; }
                return false;
            }
            float u = ((c.x - a.x) * sy - (c.y - a.y) * sx) / den;  // along the wall, 0 to 1
            float v = ((c.x - a.x) * ry - (c.y - a.y) * rx) / den;  // along the belt, 0 to 1
            const float slack = 0.15f;
            if (u < -slack / len || u > 1 + slack / len) return false;
            float blen = (float)Math.Sqrt(sx * sx + sy * sy);
            if (v < -0.4f / blen || v > 1 + 0.4f / blen) return false;
            t = Math.Max(0, Math.Min(len, u * len));
            return true;
        }

        /// <summary>Adds what one piece costs to totals (by item). A skipped building costs nothing.</summary>
        public void AddPieceCost(WallPiece p, int[] totals)
        {
            if (p.Status == WallPieceStatus.SkippedBuilding) return;
            var c = WallCost(p.Kind, p.From, p.To, out float scale);
            for (int i = 0; i < c.Items.Length; i++) totals[c.Items[i]] += Need(c.Counts[i], scale);
        }

        /// <summary>What the pieces cost together, into totals indexed by item.</summary>
        public void PlanCost(List<WallPiece> pieces, int[] totals)
        {
            Array.Clear(totals, 0, totals.Length);
            foreach (var p in pieces)
            {
                if (p.Status == WallPieceStatus.SkippedBuilding) continue;
                var c = WallCost(p.Kind, p.From, p.To, out float scale);
                for (int i = 0; i < c.Items.Length; i++) totals[c.Items[i]] += Need(c.Counts[i], scale);
            }
        }
    }
}

namespace Hollowtide.Core
{
    // How many separate ground roads lead from a point to the goal, for map checks (not used while playing).
    public sealed partial class World
    {
        /// <summary>
        /// Separate ground roads from "from" to the goal, for a walker that does (or does not) climb cliffs, ignoring walls and buildings
        /// (they can be broken) but not water, rock, woods or cliffs. Two roads are separate when no single round plug of plugMetres across
        /// blocks both: the answer is how many plugs it takes to cut "from" off, placed greedily where each one makes the way round longest.
        /// 0 means no road at all. Stops counting at cap.
        /// </summary>
        public int CountGroundRoutes(Vec2 from, bool climbs, float plugMetres = 16f, int cap = 8)
        {
            int n = Grid.CellCount;
            var plugged = new bool[n];
            var dist = new int[n];
            var prev = new int[n];
            var queue = new int[n];
            int start = Grid.CellOf(from);
            float keepClear = plugMetres * 0.5f + 2f; // plugs sit away from both ends, or they would just bury the start or the goal
            int routes = 0;
            while (routes < cap)
            {
                int end = RouteSearch(start, climbs, plugged, dist, prev, queue);
                if (end < 0) break;
                routes++;
                // Walk the road back and try a plug on each of its cells; keep the one that cuts it off, or makes the way round longest.
                // Candidate plug centres: every cell within a plug's radius of the road (the narrowest spot may sit beside it).
                var onRoad = new bool[n];
                for (int c = end; c >= 0; c = prev[c]) onRoad[c] = true;
                float r = plugMetres * 0.5f;
                var candidates = new System.Collections.Generic.List<int>();
                for (int c = 0; c < n; c++)
                {
                    if (plugged[c] || Grid.SolidTerrain(Grid.terrain[c], false)) continue;
                    var p = Grid.CellCentre(c);
                    if (Vec2.Dist(p, from) < keepClear || Vec2.Dist(p, GoalPos) < keepClear + goalHalf) continue;
                    bool near = false;
                    int cx = c % Grid.Width, cy = c / Grid.Width, reach = (int)Math.Ceiling(r / Grid.CellSize);
                    for (int dy = -reach; dy <= reach && !near; dy++)
                        for (int dx = -reach; dx <= reach && !near; dx++)
                        {
                            int x = cx + dx, y = cy + dy;
                            if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                            int q = y * Grid.Width + x;
                            if (onRoad[q] && Vec2.Dist(Grid.CellCentre(q), p) <= r) near = true;
                        }
                    if (near) candidates.Add(c);
                }
                int bestCell = -1, bestScore = -1;
                var tryPlug = new bool[n];
                foreach (int c in candidates)
                {
                    Array.Copy(plugged, tryPlug, n);
                    Plug(tryPlug, Grid.CellCentre(c), r);
                    int e2 = RouteSearch(start, climbs, tryPlug, dist, prev, queue);
                    int score = e2 < 0 ? int.MaxValue : dist[e2];
                    if (score > bestScore) { bestScore = score; bestCell = c; }
                    if (e2 < 0) break;
                }
                if (bestCell < 0) { routes = cap; break; } // the road is too short to plug: call it wide open
                Plug(plugged, Grid.CellCentre(bestCell), plugMetres * 0.5f);
            }
            return routes;
        }

        /// <summary>
        /// The road walkers of this kind really take from "from": their own flow field followed cell by cell to the goal (cell centres),
        /// or empty when they have none. Builds the fields first if they are out of date. Not for ticks.
        /// </summary>
        public System.Collections.Generic.List<Vec2> WalkerRoad(int enemyKind, Vec2 from)
        {
            if (flowDirty) RefreshFlow();
            var field = FieldFor(enemyKind);
            var road = new System.Collections.Generic.List<Vec2>();
            int c = Grid.CellOf(from);
            for (int guard = 0; guard < Grid.CellCount && c >= 0; guard++)
            {
                road.Add(Grid.CellCentre(c));
                if (field.Distance[c] == 0) break;
                c = field.NextCell(c);
            }
            return road;
        }

        /// <summary>The shortest ground road (cell centres, from "from" to beside the goal) for a walker that does not climb, or empty. Not for ticks.</summary>
        public System.Collections.Generic.List<Vec2> GroundRoad(Vec2 from)
        {
            int n = Grid.CellCount;
            var dist = new int[n]; var prev = new int[n]; var queue = new int[n];
            var road = new System.Collections.Generic.List<Vec2>();
            int end = RouteSearch(Grid.CellOf(from), false, new bool[n], dist, prev, queue);
            for (int c = end; c >= 0; c = prev[c]) road.Add(Grid.CellCentre(c));
            road.Reverse();
            return road;
        }

        /// <summary>How far from p the nearest ground no one walks on is (rock, woods, water, another level), up to max metres. Not for ticks.</summary>
        public float Clearance(Vec2 p, float max)
        {
            int c0 = Grid.CellOf(p);
            int lv = Grid.level[c0];
            float best = max;
            int reach = (int)Math.Ceiling(max / Grid.CellSize);
            int cx = c0 % Grid.Width, cy = c0 / Grid.Width;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy) * Grid.CellSize;
                    if (d >= best) continue;
                    if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) { best = d; continue; }
                    int c = y * Grid.Width + x;
                    if (Grid.SolidTerrain(Grid.terrain[c], false) || (Grid.level[c] != lv && !Grid.ramp[c])) best = d;
                }
            return best;
        }

        void Plug(bool[] plugged, Vec2 at, float radius)
        {
            for (int c = 0; c < plugged.Length; c++) if (Vec2.Dist(Grid.CellCentre(c), at) <= radius) plugged[c] = true;
        }

        /// <summary>Breadth first over cells (four ways) from start to any cell touching the goal; returns that cell or -1.</summary>
        int RouteSearch(int start, bool climbs, bool[] plugged, int[] dist, int[] prev, int[] queue)
        {
            int w = Grid.Width, h = Grid.Height;
            for (int i = 0; i < dist.Length; i++) { dist[i] = -1; prev[i] = -1; }
            int head = 0, tail = 0;
            dist[start] = 0; queue[tail++] = start;
            var gmin = new Vec2(GoalPos.x - goalHalf - Grid.CellSize, GoalPos.y - goalHalf - Grid.CellSize);
            var gmax = new Vec2(GoalPos.x + goalHalf + Grid.CellSize, GoalPos.y + goalHalf + Grid.CellSize);
            while (head < tail)
            {
                int c = queue[head++];
                var cc = Grid.CellCentre(c);
                if (cc.x >= gmin.x && cc.x <= gmax.x && cc.y >= gmin.y && cc.y <= gmax.y) return c;
                int cx = c % w, cy = c / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = cy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int nc = ny * w + nx;
                    if (dist[nc] >= 0 || plugged[nc] || Grid.SolidTerrain(Grid.terrain[nc], false)) continue;
                    if (!climbs && Grid.CliffBetween(c, nc)) continue;
                    dist[nc] = dist[c] + 1; prev[nc] = c; queue[tail++] = nc;
                }
            }
            return -1;
        }
    }
}
