#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Sockets and the belt router (read only, for the build preview), and how a drawn belt is snapped before it is checked.
    public sealed partial class Sim
    {
        // ----- sockets and the belt router (read only, for the build preview) -----

        readonly List<Socket> socketList = new List<Socket>();

        /// <summary>
        /// The building's sockets: where a belt may end (In) or start (not In), on which side (Sides.Names[Side]), and whether it is still free.
        /// Empty for an unknown id. The list is reused: copy it to keep it.
        /// </summary>
        public IReadOnlyList<Socket> Sockets(int buildingId)
        {
            socketList.Clear();
            if (World.Buildings.TryResolve(buildingId, out int slot)) World.SocketsOf(slot, socketList);
            return socketList;
        }

        /// <summary>A belt route: the points to pass to PlaceBelt, or Ok false and a reason (no_output, no_input, no_route, not_found).</summary>
        public sealed class BeltRoute
        {
            /// <summary>The ends made it run against the way it was asked: Points goes from the second point or id to the first.</summary>
            public bool Reversed;
            public bool Ok;
            public string? Reason;
            public IReadOnlyList<Vec2> Points = new Vec2[0];
            /// <summary>
            /// 12 Nov (ui's bot): no_output because the maker's output already runs somewhere: the belt piece it gives into (0 none) and where,
            /// so the screen can say "its output is taken: put a junction on its belt".
            /// </summary>
            public int OutputTo;
            public Vec2 OutputAt;
            /// <summary>
            /// 13 Nov: OutputTo is a junction already standing on the maker's belts with a free side toward the target: draw from it (RouteBelt
            /// from its id), no new junction. False: OutputAt is a belt tile where a new junction has a way to the target.
            /// </summary>
            public bool FromJunction;
            /// <summary>23 Nov: refused, what stands on the straight line between the two buildings (Sim.BeltBlockers' list). Empty otherwise.</summary>
            public IReadOnlyList<Blocker> Blockers = new Blocker[0];
        }

        readonly Dictionary<(int, int), BeltRoute> routeCache = new Dictionary<(int, int), BeltRoute>();
        (int layout, bool frozen, int fog) routeCacheKey = (-1, false, -1);

        /// <summary>
        /// The shortest belt from the nearest free output socket of one building (or a splitter) to the nearest free input socket of another,
        /// on whole metres, round buildings, walls, water (unless frozen) and other belts. Read only, like Check; answers are kept per pair
        /// until something is built, removed or destroyed, the lakes freeze or thaw, or the fog moves.
        /// </summary>
        public BeltRoute RouteBelt(int fromId, int toId)
        {
            var key = (World.LayoutVersion, World.LakesFrozen, World.Options.PlaceOnlyInRevealed ? World.Fog.Version : 0);
            if (key != routeCacheKey) { routeCache.Clear(); pointRouteCache.Clear(); routeCacheKey = key; }
            if (!routeCache.TryGetValue((fromId, toId), out var known))
            {
                var path = World.RouteBelt(fromId, toId, out string reason);
                known = path == null ? new BeltRoute { Ok = false, Reason = reason, Blockers = RouteBlockers(fromId, toId) } : new BeltRoute { Ok = true, Points = path.ToArray(), Reversed = World.LastRouteReversed };
                routeCache[(fromId, toId)] = known;
            }
            return Laid(known, fromId, toId);
        }

        /// <summary>
        /// 13 Nov (yassine's columns: other belts crossed the spots planned for its towers and drills, which then moved off the trunk): the
        /// same, keeping off these cells when a way round exists; else the route RouteBelt gives. Not cached. Read only.
        /// </summary>
        public BeltRoute RouteBelt(int fromId, int toId, HashSet<int> avoid)
        {
            if (avoid == null || avoid.Count == 0) return RouteBelt(fromId, toId);
            var path = World.RouteBelt(fromId, toId, out _, avoid);
            if (path == null) return RouteBelt(fromId, toId);
            var round = Laid(new BeltRoute { Ok = true, Points = path.ToArray(), Reversed = World.LastRouteReversed }, fromId, toId);
            return round.Ok ? round : RouteBelt(fromId, toId);
        }

        /// <summary>
        /// 13 Nov evening (his gesture; ui's TryRouteOut): the shortest belt from a building that gives to the tile at "to", a free tile or a belt
        /// tile it then joins. Ok only for a route PlaceBelt takes, judged as RouteBelt judges (snap, pile, round the belts when a bridge cannot
        /// be paid). Read only.
        /// </summary>
        /// <summary>14 Nov (the entry nearest his cursor): a building's inputs, in a fixed order; a port number below is an index into it. Read only.</summary>
        public List<World.BeltPort> Inputs(int buildingId) => World.Ports(buildingId, true);
        /// <summary>14 Nov (ui's turn rule for a drawn belt): anything built or in the way within this many metres (World.Near). Read only.</summary>
        public bool Near(Vec2 at, float metres) => World.Near(at, metres);

        /// <summary>The same for its outputs.</summary>
        public List<World.BeltPort> Outputs(int buildingId) => World.Ports(buildingId, false);

        /// <summary>RouteIn into one named input (Inputs index); -1: any free one, as RouteIn. Read only.</summary>
        public BeltRoute RouteIn(Vec2 from, int toId, int port)
        {
            if (port < 0) return RouteIn(from, toId);
            if (!World.Grid.InMap(from)) return new BeltRoute { Ok = false, Reason = "blocked" };
            var path = World.RouteIntoPort(new[] { World.Grid.CellOf(from) }, 15, toId, port);
            return path == null ? new BeltRoute { Ok = false, Reason = "no_route" } : Laid(new BeltRoute { Ok = true, Points = path.ToArray() }, 0, toId);
        }

        /// <summary>RouteOut from one named output (Outputs index); -1: any, as RouteOut. Read only.</summary>
        public BeltRoute RouteOut(int fromId, Vec2 to, int port)
        {
            if (port < 0) return RouteOut(fromId, to);
            if (!World.Grid.InMap(to)) return new BeltRoute { Ok = false, Reason = "blocked" };
            var starts = new List<int>();
            if (!World.OutPort(fromId, port, starts, out int sides)) return new BeltRoute { Ok = false, Reason = "no_output" };
            var path = World.RouteTiles(starts, new[] { World.Grid.CellOf(to) }, sides);
            return path == null ? new BeltRoute { Ok = false, Reason = "no_route" } : Laid(new BeltRoute { Ok = true, Points = path.ToArray() }, fromId, 0);
        }

        /// <summary>RouteBelt from one named output to one named input (-1: any for either). Read only.</summary>
        public BeltRoute RouteBelt(int fromId, int toId, int outPort, int inPort)
        {
            if (outPort < 0 && inPort < 0) return RouteBelt(fromId, toId);
            var starts = new List<int>();
            int sides = 15;
            if (outPort >= 0) { if (!World.OutPort(fromId, outPort, starts, out sides)) return new BeltRoute { Ok = false, Reason = "no_output" }; }
            else if (!World.TilesOfThing(fromId, starts)) return new BeltRoute { Ok = false, Reason = "not_found" };
            List<Vec2> path;
            if (inPort >= 0) path = World.RouteIntoPort(starts, sides, toId, inPort);
            else { var goals = new List<int>(); if (!World.TilesOfThing(toId, goals)) return new BeltRoute { Ok = false, Reason = "not_found" }; path = World.RouteTiles(starts, goals, sides); }
            return path == null ? new BeltRoute { Ok = false, Reason = "no_route" } : Laid(new BeltRoute { Ok = true, Points = path.ToArray() }, fromId, toId);
        }

        public BeltRoute RouteOut(int fromId, Vec2 to)
        {
            if (!World.Grid.InMap(to)) return new BeltRoute { Ok = false, Reason = "blocked" };
            var path = World.RouteBeltOut(fromId, World.Grid.CellOf(to), out string why);
            if (path == null) return why == "no_route" ? OutputTaken(fromId, 0) ?? new BeltRoute { Ok = false, Reason = why } : new BeltRoute { Ok = false, Reason = why };
            return Laid(new BeltRoute { Ok = true, Points = path.ToArray() }, fromId, 0);
        }

        /// <summary>
        /// The same into a building (ui's TryRouteIn): from a free tile or a belt tile at "from" to a building that takes, by the best route.
        /// Ok only for a route PlaceBelt takes. Read only.
        /// </summary>
        public BeltRoute RouteIn(Vec2 from, int toId)
        {
            if (!World.Grid.InMap(from)) return new BeltRoute { Ok = false, Reason = "blocked" };
            var path = World.RouteBeltIn(World.Grid.CellOf(from), toId, out string why);
            if (path == null) return new BeltRoute { Ok = false, Reason = why };
            return Laid(new BeltRoute { Ok = true, Points = path.ToArray() }, 0, toId);
        }

        /// <summary>
        /// 12 Nov (ui's newcomer: a route PlaceBelt refused 87 times): a proposed route is only Ok when PlaceBelt of its points is. Two pieces
        /// already joined say already_linked; a route whose bridge the pile cannot pay is routed again round the belts, else says the pile's
        /// reason. Judged on every ask: the pile is not part of the cache.
        /// </summary>
        BeltRoute Laid(BeltRoute route, int fromId, int toId)
        {
            if (!route.Ok && route.Reason == "no_route") return OutputTaken(fromId, toId) ?? route;
            if (!route.Ok) return route;
            var check = DoPlaceBelt((PlaceBelt)Snap(new PlaceBelt(new List<Vec2>(route.Points))), false);   // judged as PlaceBelt will judge it, snap included
            if (check.Ok) return route;
            if (check.Reason == Reasons.BadShape)                                               // a route the router made is square: nothing new to lay
            {
                bool feeds = false;
                foreach (var l in BuildingLinks(fromId)) if (l.Out) feeds = true;
                return new BeltRoute { Ok = false, Reason = feeds && route.Points.Count > 2 ? Reasons.AlreadyLinked : Reasons.NoRoom };   // touching, no tile between: no room
            }
            if (check.Reason != null && check.Reason.StartsWith("not_enough") && check.Bridges.Count > 0)
            {
                World.RouteWithoutBridges = true;
                List<Vec2> round;
                try { round = World.RouteBelt(fromId, toId, out _); }
                finally { World.RouteWithoutBridges = false; }
                if (round != null && DoPlaceBelt((PlaceBelt)Snap(new PlaceBelt(round)), false).Ok) return new BeltRoute { Ok = true, Points = round.ToArray(), Reversed = World.LastRouteReversed };
            }
            return new BeltRoute { Ok = false, Reason = check.Reason, Points = route.Points, Reversed = route.Reversed };
        }

        bool seekingBranch;

        /// <summary>
        /// No way out because every side the maker gives on is already taken by a belt: no_output, and where to branch off for this target.
        /// 13 Nov (ui's guided-stone seed 7, a third tower: the first belt tile was walled in by the other belts and the first junction, so
        /// the junction put there had no free side): the advice is always one that works. Nearest first along the maker's belts, a junction
        /// standing on them that routes to the target (FromJunction, OutputTo its id), else a belt tile where a new junction has a free side
        /// with a way to the target (OutputTo the belt piece, OutputAt the tile). Neither: no_branch. Null when the output is not taken.
        /// </summary>
        BeltRoute? OutputTaken(int fromId, int toId)
        {
            bool taken = false;
            foreach (var l in BuildingLinks(fromId)) if (l.Out) { taken = true; break; }
            if (!taken) return null;
            if (seekingBranch) return new BeltRoute { Ok = false, Reason = "no_output" };       // asked from inside the search below
            var junctions = new List<int>(); var cells = new List<int>();
            World.PureOutputNetwork(fromId, junctions, cells);   // 17 Nov: only what this maker alone feeds (no junction where another belt joins)
            seekingBranch = true;
            try
            {
                foreach (int j in junctions)
                    if (j != toId && RouteBelt(j, toId).Ok && World.Buildings.TryResolve(j, out int js))
                        return new BeltRoute { Ok = false, Reason = "no_output", OutputTo = j, OutputAt = World.Buildings.Items[js].Pos, FromJunction = true };
            }
            finally { seekingBranch = false; }
            int junctionKind = Content.Tables.FindBuilding(CommandLog.Junction);
            foreach (int cell in cells)
            {
                if (World.TouchesJunction(cell)) continue;                                      // two junctions touching do not link
                var at = World.Grid.CellCentre(cell);
                if (junctionKind < 0 || !DoPlaceBuilding(new PlaceBuilding(CommandLog.Junction, at, 0), false).Ok) continue;
                if (World.RouteFromBeltTile(cell, toId) == null) continue;
                return new BeltRoute { Ok = false, Reason = "no_output", OutputTo = World.BeltPieces.IdOf(World.BeltOn(cell)), OutputAt = at };
            }
            return new BeltRoute { Ok = false, Reason = Reasons.NoBranch };
        }

        readonly Dictionary<(int, int, int, int), BeltRoute> pointRouteCache = new Dictionary<(int, int, int, int), BeltRoute>();

        /// <summary>
        /// The straightest belt between two points for a drag (north, south, east, west, fewest bends), each end on open ground or snapped
        /// onto a socket or fork within 1 m with the last leg square. Ok false and a reason: bad_shape, out_of_fog, rock, forest, blocked,
        /// cliff, no_input, no_route. Read only; answers are kept per pair of points (to a quarter metre) until the layout, ice or fog changes.
        /// </summary>
        public BeltRoute RouteBeltPoints(Vec2 from, Vec2 to)
        {
            var key = (World.LayoutVersion, World.LakesFrozen, World.Options.PlaceOnlyInRevealed ? World.Fog.Version : 0);
            if (key != routeCacheKey) { routeCache.Clear(); pointRouteCache.Clear(); routeCacheKey = key; }
            var pk = ((int)Math.Round(from.x * 4), (int)Math.Round(from.y * 4), (int)Math.Round(to.x * 4), (int)Math.Round(to.y * 4));
            if (pointRouteCache.TryGetValue(pk, out var known)) return known;
            if (pointRouteCache.Count > 4096) pointRouteCache.Clear();
            var path = World.RouteBeltPoints(from, to, out string reason);
            var answer = path == null ? new BeltRoute { Ok = false, Reason = reason } : new BeltRoute { Ok = true, Points = path.ToArray(), Reversed = World.LastRouteReversed };
            pointRouteCache[pk] = answer;
            return answer;
        }

        /// <summary>The middle of the tile holding p: where everything one tile wide stands.</summary>
        public Vec2 SnapTile(Vec2 p) => World.Grid.CellCentre(World.Grid.CellOf(p));

        /// <summary>
        /// Where a building dropped at p stands: on the tile under p, or for a 2 by 2 one on the tile corner nearest p, so its footprint is
        /// whole tiles. Check and Apply snap the same way, and so does the UI's ghost.
        /// </summary>
        public Vec2 SnapBuilding(Vec2 p, float size)
        {
            var g = World.Grid;
            int tiles = (int)Math.Round(size / g.CellSize);
            if (tiles % 2 == 1) return SnapTile(p);
            return new Vec2(g.Origin.x + (float)Math.Round((p.x - g.Origin.x) / g.CellSize) * g.CellSize, g.Origin.y + (float)Math.Round((p.y - g.Origin.y) / g.CellSize) * g.CellSize);
        }

        /// <summary>26 Nov (refiner-footprint-2x1): a kind turned so snapped on each axis by its own tile count there (a 2 by 1 sits on a tile centre one way, a grid line the other).</summary>
        public Vec2 SnapBuilding(Vec2 p, int kind, int rotation)
        {
            var h = World.FootHalf(kind, rotation);
            if (h.x == h.y) return SnapBuilding(p, h.x * 2f);
            var x = SnapBuilding(p, h.x * 2f); var y = SnapBuilding(p, h.y * 2f);
            return new Vec2(x.x, y.y);
        }

        /// <summary>The belt as it will really be laid (points on the grid, ends on their socket or fork), for callers that remember it.</summary>
        internal PlaceBelt SnappedBelt(PlaceBelt c) => (PlaceBelt)Snap(c);

        Command Snap(Command c)
        {
            switch (c)
            {
                case PlaceBuilding b:
                    {
                        int k = Content.Tables.FindBuilding(b.Kind);
                        if (k < 0) return c;
                        var at = SnapBuilding(b.Pos, k, Rotation(b.Rotation));
                        return b with { Pos = at };
                    }
                case PlaceBelt b:
                    {
                        if (b.Points == null) return c;
                        var pts = new List<Vec2>(b.Points.Count);
                        foreach (var p in b.Points)
                        {
                            var t = SnapTile(p);
                            if (pts.Count == 0 || World.Grid.CellOf(pts[pts.Count - 1]) != World.Grid.CellOf(t)) pts.Add(t);
                        }
                        var dragged = pts.Count >= 2 ? pts[pts.Count - 1] - pts[0] : Vec2.Zero;
                        TrimInsideEnds(pts);
                        // One tile: its way comes from what stands beside it (World.OneTileWay), the way it was dragged first; the second point stays
                        // on the same tile, a hair that way, to carry the drag. Nothing beside it that gives and takes: bad_shape.
                        if (pts.Count == 1) pts.Add(pts[0] + (dragged.LengthSq > 1e-6f ? dragged.Normalized * 0.01f : Vec2.Zero));
                        // It flows from what gives to what takes, whichever way it was drawn: Result.Reversed tells the screen.
                        // 13 Nov evening: where the drag really began and ended (PressedOn, ReleasedOn; 0 open ground): an end on open ground speaks
                        // only for its own tile and is not bent into a taker beside it. Null: the rules before.
                        bool pressedOpen = b.PressedOn == 0, releasedOpen = b.ReleasedOn == 0;
                        bool reversed = b.PressedOn.HasValue && b.ReleasedOn.HasValue && World.Rules >= World.RulesRunOnIntoBelt && !World.LegacyBeltJoins
                            ? DrawnAgainstItsEnds(b.PressedOn.Value, b.ReleasedOn.Value)
                            : World.BeltDrawnBackwards(World.Grid.CellOf(pts[0]), World.Grid.CellOf(pts[pts.Count - 1]), pressedOpen, releasedOpen);
                        if (reversed) pts.Reverse();
                        if (!(reversed ? pressedOpen : releasedOpen)) TurnEndIntoTaker(pts);
                        // 14 Nov (his camp's stub): a line pressed on a building and let go on open ground right beside a belt's way in runs on into it.
                        else if (!reversed && b.PressedOn > 0 && World.Rules >= World.RulesRunOnIntoBelt && !World.LegacyBeltJoins) RunOnIntoBelt(pts);
                        return new PlaceBelt(pts) { Reversed = reversed, Kind = b.Kind, PressedOn = b.PressedOn, ReleasedOn = b.ReleasedOn };
                    }
                case PlaceSplitter sp:
                    return sp with { Pos = SnapTile(sp.Pos) };
                case MoveBuilding m:
                    {
                        if (!World.Buildings.TryResolve(m.Id, out int ms)) return c;
                        return m with { Pos = SnapBuilding(m.Pos, World.Buildings.items[ms].Kind, Rotation(m.Rotation)) };
                    }
                default: return c;
            }
        }

        /// <summary>
        /// A drag that starts or ends deep inside a building bigger than a tile (its centre, say) starts or ends on that building's edge tile
        /// along the line instead, so the belt leaves or reaches it there and never runs across it.
        /// </summary>
        void TrimInsideEnds(List<Vec2> pts)
        {
            var g = World.Grid;
            for (int end = 0; end < 2; end++)
            {
                if (end == 1) pts.Reverse();
                while (pts.Count >= 2)
                {
                    int c = g.CellOf(pts[0]), b = World.BuildingOn(c);
                    var d = pts[1] - pts[0];
                    if (b < 0 || d.LengthSq < 1e-4f) break;
                    var next = pts[0] + BeltShapes.Step(BeltShapes.SideOf(d)) * g.CellSize;
                    int nc = g.CellOf(next);
                    if (World.BuildingOn(nc) != b) break;
                    if (g.CellOf(pts[1]) == nc) pts.RemoveAt(0);
                    else pts[0] = g.CellCentre(nc);
                }
                if (end == 1) pts.Reverse();
            }
        }

        /// <summary>The line's last tile is a tile of its own (not the one before) and empty; travel is the way its last leg runs.</summary>
        bool EndsOnOpenTile(List<Vec2> pts, out int last, out int travel)
        {
            last = -1; travel = 0;
            if (pts.Count < 2) return false;
            last = World.Grid.CellOf(pts[pts.Count - 1]);
            int before = World.Grid.CellOf(pts[pts.Count - 2]);
            if (last == before || !World.TileEmpty(last)) return false;
            travel = BeltShapes.SideOf(pts[pts.Count - 1] - pts[pts.Count - 2]);
            return true;
        }

        /// <summary>A belt ending on an empty tile beside a free taking side or a fork, not aimed at it: its last tile turns to feed it.</summary>
        void TurnEndIntoTaker(List<Vec2> pts)
        {
            if (!EndsOnOpenTile(pts, out int last, out int travel) || World.TileHasNext(last, travel)) return;
            for (int s = 0; s < 4; s++)
            {
                int n = World.Neighbour(last, s);
                if (s == World.Opposite(travel) || n < 0) continue;
                if (World.ForkOn(n) >= 0 || (World.BuildingOn(n) >= 0 && World.TakesOn(World.BuildingOn(n), World.Opposite(s))))
                {
                    pts.Add(World.Grid.CellCentre(n));
                    return;
                }
            }
        }

        /// <summary>
        /// 14 Nov, Yassine (his one tile belt between routers flowed the other way than drawn): "The priority is always how i set things up". A line
        /// drawn by hand flows from where he pressed to where he let go; a router, a belt or open ground beside either end never turns it. Only a
        /// line pressed on a building that cannot give, or let go on one that cannot take (from a tower to a camp), runs the other way.
        /// </summary>
        bool DrawnAgainstItsEnds(int pressedOn, int releasedOn)
        {
            bool pressTakesOnly = pressedOn > 0 && World.Buildings.TryResolve(pressedOn, out int ps) && !World.GivesOutput(World.Buildings.items[ps].Kind) && World.TakesInput(World.Buildings.items[ps].Kind);
            bool releaseGivesOnly = releasedOn > 0 && World.Buildings.TryResolve(releasedOn, out int rs) && !World.TakesInput(World.Buildings.items[rs].Kind) && World.GivesOutput(World.Buildings.items[rs].Kind);
            return pressTakesOnly || releaseGivesOnly;
        }

        /// <summary>
        /// The line's last tile is open ground beside a belt tile whose way in faces it (World.TakesAsItStands): the line runs on onto that tile, straight
        /// ahead first, and joins it there. The belt it joins keeps its way in and out.
        /// </summary>
        void RunOnIntoBelt(List<Vec2> pts)
        {
            if (!EndsOnOpenTile(pts, out int last, out int travel)) return;
            for (int k = 0; k < 4; k++)
            {
                int s = (travel + k) % 4;
                if (s == World.Opposite(travel)) continue;
                int n = World.Neighbour(last, s);
                if (n >= 0 && World.TakesAsItStands(n, World.Opposite(s))) { pts.Add(World.Grid.CellCentre(n)); return; }
            }
        }
    }
}
