using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public enum WallPieceStatus : byte
    {
        /// <summary>It will be laid.</summary>
        Ok = 0,
        /// <summary>It cannot be laid: Reason says why (blocked, out_of_fog, not_enough_wood). It is skipped, the rest of the line is laid.</summary>
        Blocked = 1,
        /// <summary>A building stands here: the line stops at its edges and the building closes the gap. Nothing is laid, BuildingId says which.</summary>
        SkippedBuilding = 2,
        /// <summary>A weaker wall (or gate) stands on this edge: it becomes this kind in place, at this kind's price; ReplacesWall says which (DESIGN.md, 8 Nov).</summary>
        Upgrade = 3,
        /// <summary>A wall as strong or stronger already stands here: nothing is laid, Reason same_or_better.</summary>
        Skipped = 4,
    }

    public static class WallPieces
    {
        /// <summary>True for a piece that will be laid or upgraded and paid for.</summary>
        public static bool Lays(WallPieceStatus s) => s == WallPieceStatus.Ok || s == WallPieceStatus.Upgrade;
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
        /// <summary>The wall now on this edge, which this piece takes the place of (a gate over a wall, stone over wood), 0 for a bare edge. Status Ok: it is paid for.</summary>
        public int ReplacesWall;
    }

    // Walls run along the edges between tiles: a drawn line is one piece per tile edge. Over a belt going across the line it lays a gate
    // so the belt keeps running. Inside a 2 by 2 building there is nothing to lay.
    public sealed partial class World
    {
        /// <summary>How thick a wall is drawn, in world units.</summary>
        public const float WallThickness = 0.5f;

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

        /// <summary>
        /// The pieces a wall drawn from "from" to "to" becomes, one per tile edge, or the reason it cannot. Both ends sit on tile corners and
        /// the line runs north, south, east or west (bad_shape otherwise). gateKind is the gate to lay over belts (-1: none at this ring, a
        /// crossing belt then says needs_gate). An edge that already has a wall is skipped, unless this piece takes its place (ReplacesEdge). A fixed size
        /// kind (a gate drawn on its own) is FixedLength pieces (tiles) along the line from "from", or centred on "from" when it is a click.
        /// A gate laid over a belt in a wall line is as long too, centred on the belt, as far as the line goes.
        /// </summary>
        public string PlanWall(int kind, Vec2 from, Vec2 to, int gateKind, List<WallPiece> into)
        {
            into.Clear();
            var k = Tables.Walls[kind];
            float size = Grid.CellSize, len = Vec2.Dist(from, to);
            bool axis = Math.Abs(from.x - to.x) < 0.01f || Math.Abs(from.y - to.y) < 0.01f;
            bool oneGate = k.FixedLength > 0;
            int gateEdges = oneGate ? Math.Max(1, (int)Math.Round(k.FixedLength)) : 1;
            if (oneGate && len < 0.01f) { from -= new Vec2(size * (gateEdges / 2), 0); to = from + new Vec2(size, 0); len = size; }
            if (len < 0.5f || !axis)
            {
                into.Add(new WallPiece { From = from, To = to, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "bad_shape" });
                return "bad_shape";
            }
            var dir = (to - from) * (1f / len);
            // A gate laid on a gate (Reinforce) covers just the edges asked, not a gate's width from there.
            int edges = !oneGate ? (int)Math.Round(len / size) : GateOnEdge(from, from + dir * size) ? Math.Max(1, (int)Math.Round(len / size)) : gateEdges;
            // Where a belt crosses the line, and how far either side its gate reaches.
            int spread = gateKind >= 0 && !k.BeltsCross ? (Math.Max(1, (int)Math.Round(Tables.Walls[gateKind].FixedLength)) - 1) / 2 : 0;
            bool[] crossing = null;
            if (!k.BeltsCross)
            {
                for (int i = 0; i < edges; i++)
                {
                    Vec2 a = from + dir * (i * size), b = a + dir * size;
                    if (!Grid.EdgeAt(a, b, out int cell, out bool north)) continue;
                    int other = Neighbour(cell, north ? 0 : 1);
                    if (Grid.EdgeWall(cell, other) == 0 && BeltCrosses(cell, other)) (crossing = crossing ?? new bool[edges])[i] = true;
                }
            }
            string first = null;
            int laid = 0;
            for (int i = 0; i < edges; i++)
            {
                bool nearCrossing = false;
                if (crossing != null) for (int j = Math.Max(0, i - spread); j <= Math.Min(edges - 1, i + spread); j++) nearCrossing |= crossing[j];
                Vec2 a = from + dir * (i * size), b = a + dir * size;
                var piece = new WallPiece { From = a, To = b, Kind = kind, Gate = k.BeltsCross };
                if (Grid.EdgeAt(a, b, out int cell, out bool north))
                {
                    int other = Neighbour(cell, north ? 0 : 1);
                    if (buildingAt[cell] > 0 && buildingAt[cell] == buildingAt[other])
                    {
                        piece.Kind = -1; piece.Status = WallPieceStatus.SkippedBuilding; piece.BuildingId = Buildings.items[buildingAt[cell] - 1].Id;
                        into.Add(piece);
                        continue;
                    }
                    int onEdge = Grid.EdgeWall(cell, other);
                    if (onEdge != 0)
                    {
                        int becomes = OnWallBecomes(kind, onEdge);
                        if (becomes == NotOneStep)
                        {
                            piece.Kind = -1; piece.Status = WallPieceStatus.Blocked; piece.Reason = OneStepReason;   // rules 41: one level at a time (World.OneStep.cs, walls and belts)
                            first = first ?? piece.Reason;
                            into.Add(piece);
                            continue;
                        }
                        if (becomes < 0)
                        {
                            piece.Kind = -1; piece.Status = WallPieceStatus.Skipped; piece.Reason = SameOrBetterReason;
                            into.Add(piece);
                            continue;
                        }
                        piece.Kind = becomes;
                        piece.Gate = Tables.Walls[becomes].BeltsCross;
                        // A stronger wall (or its gate) over a weaker one is an upgrade, and so is a gate over a gate; a gate dropped into a wall takes its place.
                        if (!k.BeltsCross || Walls.TryResolve(onEdge, out int ts) && Tables.Walls[Walls.items[ts].Kind].BeltsCross) piece.Status = WallPieceStatus.Upgrade;
                    }
                    piece.ReplacesWall = onEdge;
                    if (onEdge == 0 && nearCrossing)
                    {
                        int gk = k.GateKind >= 0 ? k.GateKind : gateKind; // a plank or stone line gets its own material's gate
                        if (gk >= 0) { piece.Kind = gk; piece.Gate = true; }
                        else if (crossing[i]) { piece.Status = WallPieceStatus.Blocked; piece.Reason = "needs_gate"; }
                    }
                }
                if (piece.Status == WallPieceStatus.Upgrade && OnSite(piece.ReplacesWall)) { piece.Status = WallPieceStatus.Blocked; piece.Reason = "busy"; }
                if (WallPieces.Lays(piece.Status))
                {
                    laid++;
                    string why = piece.ReplacesWall != 0 ? null : CheckWall(piece.Kind, a, b);
                    if (why != null) { piece.Status = WallPieceStatus.Blocked; piece.Reason = why; }
                }
                if (piece.Status == WallPieceStatus.Blocked) first = first ?? piece.Reason;
                into.Add(piece);
            }
            if (laid == 0) return first ?? "blocked";
            return first;
        }

        /// <summary>
        /// What a piece of this kind becomes on an edge where a wall already stands, or -1 (skipped, same_or_better). A gate takes a wall's
        /// place as that wall's material's gate (never another gate's). A wall takes a weaker wall's place; over a gate it upgrades the gate
        /// to its own material's gate when that is stronger (DESIGN.md, 8 Nov, "Walls upgrade in place").
        /// </summary>
        /// <summary>Gates reinforce like walls (8 Nov night): a gate kind steps up along its "upgradeTo" chain (wooden, plank, stone).</summary>
        bool GateStepsUpTo(int from, int to)
        {
            for (int k = Tables.Walls[from].UpgradeTo, n = 0; k >= 0 && n < Tables.Walls.Count; k = Tables.Walls[k].UpgradeTo, n++)
                if (k == to) return true;
            return false;
        }

        bool GateOnEdge(Vec2 a, Vec2 b)
        {
            if (!Grid.EdgeAt(a, b, out int cell, out bool north)) return false;
            int id = Grid.EdgeWall(cell, Neighbour(cell, north ? 0 : 1));
            return id != 0 && Walls.TryResolve(id, out int s) && Tables.Walls[Walls.items[s].Kind].BeltsCross;
        }

        /// <summary>OnWallBecomes: a stronger kind, but more than one step of the chain above the piece there (rules 41).</summary>
        const int NotOneStep = -2;

        int OnWallBecomes(int kind, int wallId)
        {
            if (!Walls.TryResolve(wallId, out int s)) return -1;
            var k = Tables.Walls[kind];
            var there = Tables.Walls[Walls.items[s].Kind];
            if (Rules >= RulesOneStep && there.UpgradeTo >= 0)   // a kind with no chain in content: by hp, as before
            {
                // 18 Nov (Yassine: "no skipping levels"): a wall or gate over one of its chain becomes only the next level up.
                int mine = k.BeltsCross == there.BeltsCross ? kind : !k.BeltsCross && there.BeltsCross ? k.GateKind : -1;
                if (mine < 0) return k.BeltsCross ? (there.GateKind >= 0 ? there.GateKind : kind) : -1;   // a gate dropped into a wall: as before
                return StepVerdict(mine, there.UpgradeTo, Tables.Walls[mine].Hp > there.Hp);   // the rule belts share (World.OneStep.cs)

            }
            if (k.BeltsCross) return there.BeltsCross ? (GateStepsUpTo(Walls.items[s].Kind, kind) ? kind : -1) : (there.GateKind >= 0 ? there.GateKind : kind);
            if (!there.BeltsCross) return k.Hp > there.Hp ? kind : -1;
            return k.GateKind >= 0 && Tables.Walls[k.GateKind].Hp > there.Hp ? k.GateKind : -1;
        }

        /// <summary>Adds what one piece costs to totals (by item). A skipped building costs nothing. A gate over a wall counts that wall's price off its own, item by item, down to 0.</summary>
        public void AddPieceCost(WallPiece p, int[] totals)
        {
            if (p.Status == WallPieceStatus.SkippedBuilding || p.Status == WallPieceStatus.Skipped || p.Kind < 0) return;
            var c = WallCost(p.Kind, p.From, p.To, out float scale);
            if (Rules >= RulesOneStep && p.Status == WallPieceStatus.Upgrade && Tables.Walls[p.Kind].UpgradeCost != null) c = Tables.Walls[p.Kind].UpgradeCost;   // rules 41: one step's price
            // A gate dropped into a wall counts the wall's price off; an upgrade (a gate's too) pays its own price in full.
            bool countOff = Tables.Walls[p.Kind].BeltsCross && p.Status != WallPieceStatus.Upgrade && p.ReplacesWall != 0 && Walls.TryResolve(p.ReplacesWall, out _);
            for (int i = 0; i < c.Items.Length; i++)
            {
                int need = Need(c.Counts[i], scale);
                if (countOff)
                {
                    Walls.TryResolve(p.ReplacesWall, out int s);
                    var paid = WallCost(Walls.items[s].Kind, p.From, p.To, out float paidScale);
                    for (int j = 0; j < paid.Items.Length; j++) if (paid.Items[j] == c.Items[i]) need = Math.Max(0, need - Need(paid.Counts[j], paidScale));
                }
                totals[c.Items[i]] += need;
            }
        }

        /// <summary>What the pieces to lay cost together, into totals indexed by item.</summary>
        public void PlanCost(List<WallPiece> pieces, int[] totals)
        {
            Array.Clear(totals, 0, totals.Length);
            foreach (var p in pieces)
            {
                if (WallPieces.Lays(p.Status)) AddPieceCost(p, totals);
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
            var field = FieldAt(enemyKind, Grid.CellOf(from));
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
