using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Routing: the belt runs, ports and output networks, and where a belt may go when the player drags one.
    public sealed partial class World
    {
        // ----- routing -----

        readonly List<int> routeFrom = new List<int>(), routeTo = new List<int>();

        /// <summary>The last RouteBelt or RouteBeltPoints answer runs from its second argument to its first (see BeltDrawnBackwards).</summary>
        public bool LastRouteReversed { get; private set; }

        /// <summary>How many search steps one route may take (about 40 by 40 tiles of open ground, four ways each).</summary>
        public const int RouteSearchLimit = 60000;

        /// <summary>The tiles of a building or fork, or false for an id that is neither.</summary>
        public bool TilesOfThing(int id, List<int> into) => TilesOf(id, into);

        bool TilesOf(int id, List<int> into)
        {
            into.Clear();
            if (Ids.Kind(id) == Ids.KindSplitter)
            {
                if (!Splitters.TryResolve(id, out int f)) return false;
                into.Add(Splitters.items[f].Cell);
                return true;
            }
            if (!Buildings.TryResolve(id, out int s)) return false;
            ref readonly Building b = ref Buildings.items[s];
            int x0 = Grid.CellX(b.Pos.x - b.Half + 0.01f), x1 = Grid.CellX(b.Pos.x + b.Half - 0.01f), y0 = Grid.CellY(b.Pos.y - b.Half + 0.01f), y1 = Grid.CellY(b.Pos.y + b.Half - 0.01f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) into.Add(y * Grid.Width + x);
            return true;
        }

        bool IdGives(int id) => Ids.Kind(id) == Ids.KindSplitter || (Buildings.TryResolve(id, out int s) && GivesOutput(Buildings.items[s].Kind));
        bool IdTakes(int id) => Ids.Kind(id) == Ids.KindSplitter || (Buildings.TryResolve(id, out int s) && TakesInput(Buildings.items[s].Kind));

        /// <summary>
        /// The belt with the fewest tiles and turns from a building or fork to another, as tile centres from a tile of the first to a tile
        /// of the second (which PlaceBelt does not lay over). Null and a reason when there is none: no_output, no_input, no_route, or
        /// not_found for an id that is neither. Named the wrong way round, it runs the other way. Read only.
        /// </summary>
        /// <param name="avoid">13 Nov (yassine's columns: other belts laid over the spots planned for its towers and drills): cells the walk
        /// keeps off, unless one is an end. Null: none.</param>
        public List<Vec2> RouteBelt(int fromId, int toId, out string reason, HashSet<int> avoid = null)
        {
            LastRouteReversed = false;
            if (!TilesOf(fromId, routeFrom) || !TilesOf(toId, routeTo)) { reason = "not_found"; return null; }
            if ((!IdGives(fromId) || !IdTakes(toId)) && IdGives(toId) && IdTakes(fromId))
            {
                int swap = fromId; fromId = toId; toId = swap;
                LastRouteReversed = true;
                TilesOf(fromId, routeFrom); TilesOf(toId, routeTo);
            }
            if (!IdGives(fromId)) { reason = "no_output"; return null; }
            if (!IdTakes(toId)) { reason = "no_input"; return null; }
            var path = RouteTiles(routeFrom, routeTo, 15, avoid);
            reason = path == null ? "no_route" : null;
            return path;
        }

        /// <summary>
        /// 13 Nov evening (Yassine's gesture, "what holds for the input holds for the output"): the belt from a building that gives to one tile,
        /// a free tile (the belt ends there) or a belt tile (it ends on that belt and joins it). Reasons as RouteBelt, and the tile's own refusal
        /// (forest, rock, out_of_fog...). Read only.
        /// </summary>
        public List<Vec2> RouteBeltOut(int fromId, int toCell, out string reason)
        {
            LastRouteReversed = false;
            if (!TilesOf(fromId, routeFrom)) { reason = "not_found"; return null; }
            if (!IdGives(fromId)) { reason = "no_output"; return null; }
            if (routeFrom.Contains(toCell)) { reason = "bad_shape"; return null; }
            if (beltAt[toCell] == 0) { var end = new List<int>(); reason = RouteEnd(toCell, end); if (reason != null) return null; }
            else if (buildingAt[toCell] > 0) { reason = "no_input"; return null; }
            routeTo.Clear(); routeTo.Add(toCell);
            var path = RouteTiles(routeFrom, routeTo);
            reason = path == null ? "no_route" : null;
            return path;
        }

        /// <summary>The same the other way: from a free tile or a belt tile into a building that takes, by the best route. Read only.</summary>
        public List<Vec2> RouteBeltIn(int fromCell, int toId, out string reason)
        {
            LastRouteReversed = false;
            if (!TilesOf(toId, routeTo)) { reason = "not_found"; return null; }
            if (!IdTakes(toId)) { reason = "no_input"; return null; }
            if (routeTo.Contains(fromCell)) { reason = "bad_shape"; return null; }
            if (beltAt[fromCell] == 0) { var start = new List<int>(); reason = RouteEnd(fromCell, start); if (reason != null) return null; if (buildingAt[fromCell] > 0) { reason = "no_output"; return null; } }
            routeFrom.Clear(); routeFrom.Add(fromCell);
            var path = RouteTiles(routeFrom, routeTo);
            reason = path == null ? "no_route" : null;
            return path;
        }

        /// <summary>
        /// 14 Nov (Yassine removed 22 belt tiles one by one): the ids of every belt piece on the same line as this one, this one first, followed both
        /// ways: on through the piece its items go into, back through the piece that gives into it. A line ends at a building, a router, a fork or
        /// an open end; a belt joining it on its side is another line. Read only.
        /// </summary>
        public void BeltRun(int pieceId, List<int> ids)
        {
            ids.Clear();
            if (!BeltPieces.TryResolve(pieceId, out int first)) return;
            var seen = new HashSet<int> { first };
            var todo = new Queue<int>();
            todo.Enqueue(first);
            while (todo.Count > 0)
            {
                int p = todo.Dequeue();
                ref readonly BeltPiece t = ref BeltPieces.items[p];
                ids.Add(t.Id);
                int ahead = Neighbour(t.Cell, t.Out);
                if (ahead >= 0 && !BeltBars(t.Cell, ahead))
                {
                    int q = PieceTouching(ahead, Opposite(t.Out));
                    if (q >= 0 && BeltPieces.items[q].In == Opposite(t.Out) && seen.Add(q)) todo.Enqueue(q);
                }
                int behind = Neighbour(t.Cell, t.In);
                if (behind >= 0 && !BeltBars(t.Cell, behind))
                {
                    int q = PieceTouching(behind, Opposite(t.In));
                    if (q >= 0 && BeltPieces.items[q].Out == Opposite(t.In) && seen.Add(q)) todo.Enqueue(q);
                }
            }
        }

        /// <summary>14 Nov (Yassine: the entry nearest the cursor): one side of one tile of a building where a belt can come in or go out.</summary>
        public struct BeltPort
        {
            /// <summary>The tile just outside the building on that side, where the belt's end lies.</summary>
            public Vec2 Tile;
            /// <summary>The building's side it is on, 0 north to 3 west.</summary>
            public int Side;
            /// <summary>The building's own tile there.</summary>
            public int Cell;
            /// <summary>A belt or a building already gives into it (an input) or takes from it (an output).</summary>
            public bool Taken;
        }

        /// <summary>The building's inputs (or outputs): one per outer side of each of its tiles that takes (gives), in a fixed order (rows from the south, then N E S W). Read only.</summary>
        public List<BeltPort> Ports(int buildingId, bool inputs)
        {
            var list = new List<BeltPort>();
            if (!Buildings.TryResolve(buildingId, out int slot) || !TilesOf(buildingId, portCells)) return list;
            foreach (int c in portCells)
                for (int s = 0; s < 4; s++)
                {
                    int n = Neighbour(c, s);
                    if (n < 0 || buildingAt[n] - 1 == slot) continue;
                    if (inputs ? !TakesOn(slot, s) || !DoorAt(slot, c, s) : !GivesOn(slot, s)) continue;
                    bool taken = inputs
                        ? (beltAt[n] > 0 && OutOn(n, Opposite(s)) == Opposite(s)) || (buildingAt[n] > 0 && GivesOn(buildingAt[n] - 1, Opposite(s)))
                        : (beltAt[n] > 0 && OutOn(n, Opposite(s)) >= 0 && OutOn(n, Opposite(s)) != Opposite(s) && BeltTakesFrom(n, Opposite(s))) || (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, Opposite(s)));
                    list.Add(new BeltPort { Tile = Grid.CellCentre(n), Side = s, Cell = c, Taken = taken });
                }
            return list;
        }
        readonly List<int> portCells = new List<int>();

        /// <summary>
        /// 14 Nov (his zigzag beside the towers: the drawn line turns after one tile near things, two in the open): anything built or in the way
        /// within this many metres of a point: a building, belt, fork or wall, a standing tree, ground nothing can be built on (rock, water), or a
        /// cliff edge. Read only.
        /// </summary>
        public bool Near(Vec2 at, float metres)
        {
            int r = (int)Math.Ceiling(metres / Grid.CellSize);
            int cx = Grid.CellX(at.x), cy = Grid.CellY(at.y);
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                    int c = y * Grid.Width + x;
                    if (Vec2.Dist(Grid.CellCentre(c), at) > metres + Grid.CellSize * 0.5f) continue;
                    if (buildingAt[c] > 0 || beltAt[c] > 0 || forkAt[c] > 0 || Grid.tree[c] || !Buildable(c)) return true;
                    for (int s = 0; s < 4; s++)
                    {
                        int n = Neighbour(c, s);
                        if (n >= 0 && (Grid.CliffBetween(c, n) || Grid.EdgeWall(c, n) != 0)) return true;
                    }
                }
            return false;
        }

        /// <summary>RouteTiles' goal held to one tile and side (a named input), -1 for any.</summary>
        int routeGoalCell = -1, routeGoalSide = -1;

        /// <summary>
        /// The best route ending in one named input of a building (Ports, inputs), from these start cells leaving by these sides, or null. Read only.
        /// </summary>
        public List<Vec2> RouteIntoPort(IReadOnlyList<int> starts, int startSides, int toId, int port)
        {
            var ports = Ports(toId, true);
            if (port < 0 || port >= ports.Count || !TilesOf(toId, routeTo)) return null;
            routeGoalCell = ports[port].Cell; routeGoalSide = ports[port].Side;
            try { return RouteTiles(starts, routeTo, startSides); }
            finally { routeGoalCell = routeGoalSide = -1; }
        }

        /// <summary>A named output's tile and the side bit to leave by, as RouteIntoPort's starts. False for no such output.</summary>
        public bool OutPort(int fromId, int port, List<int> starts, out int sides)
        {
            sides = 0; starts.Clear();
            var ports = Ports(fromId, false);
            if (port < 0 || port >= ports.Count) return false;
            starts.Add(ports[port].Cell); sides = 1 << ports[port].Side;
            return true;
        }

        /// <summary>
        /// 14 Nov (his line to the combiner stopped at a tree): from the last of these drawn tiles into a building that takes, by the best route,
        /// keeping off the drawn tiles. Tile centres from that last tile on, or null. Read only.
        /// </summary>
        public List<Vec2> RouteOnInto(List<int> drawn, int toId)
        {
            if (drawn.Count == 0 || !IdTakes(toId) || !TilesOf(toId, routeTo)) return null;
            int from = drawn[drawn.Count - 1];
            if (routeTo.Contains(from)) return null;
            routeFrom.Clear(); routeFrom.Add(from);
            return RouteTiles(routeFrom, routeTo, 15, new HashSet<int>(drawn));
        }

        /// <summary>
        /// The straightest belt between two tiles for a drag, as tile centres, flowing from what gives to what takes. Either end may be empty
        /// ground, or hold a building, fork or belt, which the belt then leaves or arrives at. Null and a reason when there is none:
        /// bad_shape (the same tile), out_of_fog, rock, forest, blocked, cliff, no_input, no_route. Read only.
        /// </summary>
        public List<Vec2> RouteBeltPoints(Vec2 from, Vec2 to, out string reason)
        {
            int a = Grid.CellOf(from), b = Grid.CellOf(to);
            LastRouteReversed = BeltDrawnBackwards(a, b);
            if (LastRouteReversed) { int swap = a; a = b; b = swap; }
            reason = RouteEnd(a, routeFrom) ?? RouteEnd(b, routeTo);
            if (reason != null) return null;
            if (a == b || routeTo.Contains(a)) { reason = "bad_shape"; return null; }
            if (buildingAt[b] > 0 && !TakesInput(Buildings.items[buildingAt[b] - 1].Kind)) { reason = "no_input"; return null; }
            var path = RouteTiles(routeFrom, routeTo);
            if (path == null) reason = "no_route";
            return path;
        }

        string RouteEnd(int cell, List<int> into)
        {
            into.Clear();
            var p = Grid.CellCentre(cell);
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(p)) return "out_of_fog";
            if (buildingAt[cell] > 0) { TilesOf(Buildings.items[buildingAt[cell] - 1].Id, into); return null; }
            if (!Buildable(cell)) return Unbuildable(cell);
            if (Grid.tree[cell] && TileEmpty(cell)) return "forest";
            into.Add(cell);
            return null;
        }

        bool CanLeave(int cell, int side)
        {
            if (buildingAt[cell] > 0 && GivesOutput(Buildings.items[buildingAt[cell] - 1].Kind)) return GivesOn(buildingAt[cell] - 1, side);
            return true;
        }

        bool CanEnter(int cell, int side)
        {
            if (buildingAt[cell] > 0) return TakesOn(buildingAt[cell] - 1, Opposite(side));
            int o = OutOn(cell, Opposite(side));
            return o < 0 || o != Opposite(side);
        }

        /// <summary>
        /// The router underneath: the cheapest walk over free tiles (a turn costs like four tiles) from any start cell to any goal cell, both
        /// ends included, as tile centres at its ends and corners. It rides over a belt straight across at BridgeRouteSteps, at most
        /// MaxBridgesInRow in a row. Null when there is no way.
        /// </summary>
        /// <summary>12 Nov: the router goes round other belts instead of bridging them (the pile cannot pay a bridge).</summary>
        public bool RouteWithoutBridges;

        public List<Vec2> RouteTiles(IReadOnlyList<int> starts, IReadOnlyList<int> goals) => RouteTiles(starts, goals, 15);

        /// <param name="startSides">The sides the walk may leave the start cells by, one bit each (15: all).</param>
        public List<Vec2> RouteTiles(IReadOnlyList<int> starts, IReadOnlyList<int> goals, int startSides, HashSet<int> avoid = null)
        {
            if (starts.Count == 0 || goals.Count == 0) return null;
            var isGoal = new HashSet<int>(goals);
            var isStart = new HashSet<int>(starts);
            var cost = new int[Grid.CellCount * 4];
            for (int i = 0; i < cost.Length; i++) cost[i] = int.MaxValue;
            var prev = new int[cost.Length];
            var open = new SortedSet<(int c, int state)>();
            foreach (int cell in starts)
                for (int d = 0; d < 4; d++)
                {
                    if ((startSides & (1 << d)) == 0 || !CanLeave(cell, d)) continue;
                    cost[cell * 4 + d] = 0; prev[cell * 4 + d] = -1;
                    open.Add((0, cell * 4 + d));
                }
            int searched = 0;
            while (open.Count > 0)
            {
                // Bounded: the screen asks while the player drags, so a search gives up after RouteSearchLimit steps (no_route).
                if (++searched > RouteSearchLimit) return null;
                var top = open.Min;
                open.Remove(top);
                int state = top.state, c = top.c;
                if (c != cost[state]) continue;
                int cell = state / 4, dir = state % 4;
                int n = Neighbour(cell, dir);
                if (n < 0 || isStart.Contains(n) || !StepFree(cell, n)) continue;
                if (isGoal.Contains(n))
                {
                    if (!CanEnter(n, dir)) continue;
                    if (buildingAt[n] > 0 && !DoorAt(buildingAt[n] - 1, n, Opposite(dir))) continue;   // 18 Nov, rules 36: the base's doors only
                    if (routeGoalCell >= 0 && (n != routeGoalCell || Opposite(dir) != routeGoalSide)) continue;   // a named input: that tile, that side
                    var cells = new List<int> { n };
                    for (int s = state; s >= 0; s = prev[s]) cells.Add(s / 4);
                    cells.Reverse();
                    var clean = new List<Vec2> { Grid.CellCentre(cells[0]) };
                    for (int k = 1; k + 1 < cells.Count; k++)
                        if (cells[k] - cells[k - 1] != cells[k + 1] - cells[k]) clean.Add(Grid.CellCentre(cells[k]));
                    clean.Add(Grid.CellCentre(cells[cells.Count - 1]));
                    return clean;
                }
                if (avoid != null && avoid.Contains(n)) continue;
                bool ruin = RuinedJunction(n); // a ruined junction is a free tile: the line rebuilds it (9 Nov)
                bool under = !ruin && GoesUnder(n, dir), bridge = !ruin && !under && !TileEmpty(n);
                if (bridge && RouteWithoutBridges) continue;                                    // 12 Nov: the pile has no planks for a bridge
                if (bridge ? !CanRouteOver(n, dir, state, prev) : !under && !ruin && (!BeltGround(n) || Grid.tree[n])) continue;
                if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(Grid.CellCentre(n))) continue;
                for (int nd = 0; nd < 4; nd++)
                {
                    if (nd == Opposite(dir) || ((bridge || under) && nd != dir)) continue;
                    int nstate = n * 4 + nd;
                    int ncost = c + (bridge ? BridgeRouteSteps : 1) + (nd == dir ? 0 : 4);
                    if (ncost < cost[nstate]) { cost[nstate] = ncost; prev[nstate] = state; open.Add((ncost, nstate)); }
                }
            }
            return null;
        }

        /// <summary>
        /// 13 Nov (ui's guided-stone seed 7, a third tower): what a maker's output runs into, nearest first: the junctions standing on its
        /// belts (building ids) and its belt tiles (cells), followed belt by belt and through every junction. Read only.
        /// </summary>
        public void OutputNetwork(int makerId, List<int> junctionIds, List<int> beltCells) => OutputNetwork(makerId, junctionIds, beltCells, null);

        /// <summary>
        /// 17 Nov (ui's guided-stone seed 8: the route offered a junction where the wood trunk joins what the combiner gives, so a tower fed from
        /// it got wood): only what this maker alone feeds. A junction that also takes from a belt or building outside the network is left out,
        /// with all that lies only past it.
        /// </summary>
        public void PureOutputNetwork(int makerId, List<int> junctionIds, List<int> beltCells)
        {
            var blocked = new HashSet<int>();
            for (int round = 0; round < 8; round++)
            {
                OutputNetwork(makerId, junctionIds, beltCells, blocked);
                var inNet = new HashSet<int>(beltCells);
                if (!Buildings.TryResolve(makerId, out int m)) return;
                bool more = false;
                foreach (int jid in junctionIds)
                {
                    if (!Buildings.TryResolve(jid, out int js)) continue;
                    int cell = Grid.CellOf(Buildings.items[js].Pos);
                    for (int side = 0; side < 4 && !blocked.Contains(cell); side++)
                    {
                        int n = Neighbour(cell, side);
                        if (n < 0) continue;
                        bool feeds;
                        if (beltAt[n] > 0) { int pc = PieceTouching(n, Opposite(side)); feeds = BeltPieces.items[pc].Out == Opposite(side) && !inNet.Contains(n); }
                        else { int bo = buildingAt[n] - 1; feeds = bo >= 0 && bo != m && !IsJunction(bo) && GivesOn(bo, Opposite(side)); }
                        if (feeds) { blocked.Add(cell); more = true; }
                    }
                }
                if (!more) return;
            }
        }

        void OutputNetwork(int makerId, List<int> junctionIds, List<int> beltCells, HashSet<int> blockedJunctionCells)
        {
            junctionIds.Clear(); beltCells.Clear();
            if (!Buildings.TryResolve(makerId, out int m)) return;
            var seen = new HashSet<int>();
            var queue = new Queue<(int cell, int piece)>();
            void Reach(int n, int back)
            {
                if (n < 0 || seen.Contains(n)) return;
                if (buildingAt[n] > 0)
                {
                    if (buildingAt[n] - 1 == m || !IsJunction(buildingAt[n] - 1) || (blockedJunctionCells != null && blockedJunctionCells.Contains(n))) return;
                    seen.Add(n); queue.Enqueue((n, -1));
                    return;
                }
                if (beltAt[n] == 0) return;
                int p = PieceTouching(n, back);
                ref readonly BeltPiece t = ref BeltPieces.items[p];
                if (t.Out == back || (t.In != back && !BeltJoins(n, back))) return;      // runs into this side, or only passes by
                seen.Add(n); queue.Enqueue((n, p));
            }
            TilesOf(makerId, routeFrom);
            foreach (int c in routeFrom)
                for (int side = 0; side < 4; side++)
                    if (GivesOn(m, side)) Reach(Neighbour(c, side), Opposite(side));
            while (queue.Count > 0 && seen.Count < 4000)
            {
                var (cell, piece) = queue.Dequeue();
                if (piece < 0)
                {
                    junctionIds.Add(Buildings.items[buildingAt[cell] - 1].Id);
                    for (int side = 0; side < 4; side++) Reach(Neighbour(cell, side), Opposite(side));
                    continue;
                }
                beltCells.Add(cell);
                int o = BeltPieces.items[piece].Out;
                Reach(Neighbour(cell, o), Opposite(o));
            }
        }

        /// <summary>
        /// A belt to any tile of a building or fork from a junction that would stand on this belt tile, leaving by its free sides only (not
        /// back into the belt that feeds it nor along the one it gives into). Null when there is none. Read only.
        /// </summary>
        public List<Vec2> RouteFromBeltTile(int cell, int toId)
        {
            if (beltAt[cell] == 0 || bridgeAt[cell] > 0 || BeltPieces.items[beltAt[cell] - 1].Bridge || !TilesOf(toId, routeTo)) return null;
            int p = beltAt[cell] - 1;
            ref readonly BeltPiece t = ref BeltPieces.items[p];
            int sides = 15 & ~(1 << t.In) & ~(1 << t.Out);
            routeFrom.Clear(); routeFrom.Add(cell);
            return RouteTiles(routeFrom, routeTo, sides);
        }

        /// <summary>A junction building stands on a tile touching this one.</summary>
        public bool TouchesJunction(int cell)
        {
            for (int side = 0; side < 4; side++)
            {
                int n = Neighbour(cell, side);
                if (n >= 0 && buildingAt[n] > 0 && IsJunction(buildingAt[n] - 1)) return true;
            }
            return false;
        }

        /// <summary>The walk can ride straight over the belt on this tile. The tiles it comes from count: a run of bridges has its limit.</summary>
        bool CanRouteOver(int cell, int dir, int state, int[] prev)
        {
            if (beltAt[cell] == 0 || forkAt[cell] > 0 || buildingAt[cell] > 0 || CrossWhy(cell, dir, dir) != null) return false;
            int row = 1;
            for (int s = state; prev[s] >= 0 && beltAt[s / 4] > 0; s = prev[s]) row++;
            return row <= MaxBridgesInRow;
        }

        /// <summary>Can a belt step from this tile to the touching one? No cliff, no wall that belts cannot cross.</summary>
        bool StepFree(int a, int b) => !Grid.CliffBetween(a, b) && !BeltBars(a, b);
    }
}
