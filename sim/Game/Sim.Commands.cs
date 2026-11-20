using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Apply and Check share one path: Check runs every rule and stops before changing anything.
    public sealed partial class Sim
    {
        /// <summary>Does the command now. The answer says ok or the short reason it was refused.</summary>
        public Result Apply(Command command)
        {
            Recorder?.Invoke(TickCount, command);
            StopWalkToBuild(command);
            playedLines.Add(CommandLog.Line(TickCount, command));
            Result r;
            try { r = Run(command, apply: true); }
            catch (Exception e) { r = Failed(command, e); }   // 17 Nov (his game froze on one order): a command that throws is refused, the game ticks on
            if (r.Ok && tutorial != null) TutorialSaw(command);   // 16 Nov: the hero tutorial's steps see what the player did
            if (r.Ok && command is HeroMove || r.Ok && command is HeroGather || r.Ok && command is HeroLoad || r.Ok && command is HeroUnload || r.Ok && command is HeroSteer) heroIdle = HeroIdle.None; // a new order: the last stop's reason is over
            return r;
        }

        /// <summary>Told every command Apply receives, with the tick, in the order they came (a test that writes a replay file).</summary>
        public Action<int, Command> Recorder;

        /// <summary>The answer Apply would give, without changing anything (for the placement ghost).</summary>
        public Result Check(Command command)
        {
            try { return Run(command, apply: false); }
            catch (Exception e) { return Failed(command, e); }
        }

        /// <summary>17 Nov: what threw inside the last command that threw (null none), for the run's error file; the command itself is refused internal_error.</summary>
        public string LastCommandError => lastCommandError;
        [NotSaved] string lastCommandError;

        Result Failed(Command command, Exception e)
        {
            lastCommandError = $"{command.GetType().Name} at tick {TickCount}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}";
            events.Add((int)EventType.CommandFailed, 0, 0, 0, 0, heroPos);
            return Result.Fail(Reasons.InternalError);
        }

        /// <summary>
        /// Separate ground roads from each rift to the Hearthfire for an ordinary walker (no climbing): two roads are separate when no
        /// single 16 m plug blocks both, so 1 means one pass. 0 means the rift's walkers cannot reach the fire at all. For map checks.
        /// </summary>
        public int[] GroundRoutesPerRift(float plugMetres = 16f)
        {
            var r = new int[rifts.Count];
            for (int i = 0; i < rifts.Count; i++) r[i] = World.CountGroundRoutes(rifts[i].Pos, false, plugMetres);
            return r;
        }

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
            public string Reason;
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
                known = path == null ? new BeltRoute { Ok = false, Reason = reason } : new BeltRoute { Ok = true, Points = path.ToArray(), Reversed = World.LastRouteReversed };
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
        BeltRoute OutputTaken(int fromId, int toId)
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
                        var at = SnapBuilding(b.Pos, Content.Tables.Buildings[k].Size);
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
                        return m with { Pos = SnapBuilding(m.Pos, Content.Tables.Buildings[World.Buildings.items[ms].Kind].Size) };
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

        /// <summary>A belt ending on an empty tile beside a free taking side or a fork, not aimed at it: its last tile turns to feed it.</summary>
        void TurnEndIntoTaker(List<Vec2> pts)
        {
            if (pts.Count < 2) return;
            int last = World.Grid.CellOf(pts[pts.Count - 1]), before = World.Grid.CellOf(pts[pts.Count - 2]);
            if (last == before || !World.TileEmpty(last)) return;
            var d = pts[pts.Count - 1] - pts[pts.Count - 2];
            int travel = BeltShapes.SideOf(d);
            if (World.TileHasNext(last, travel)) return;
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
            if (pts.Count < 2) return;
            int last = World.Grid.CellOf(pts[pts.Count - 1]), before = World.Grid.CellOf(pts[pts.Count - 2]);
            if (last == before || !World.TileEmpty(last)) return;
            int travel = BeltShapes.SideOf(pts[pts.Count - 1] - pts[pts.Count - 2]);
            for (int k = 0; k < 4; k++)
            {
                int s = (travel + k) % 4;
                if (s == World.Opposite(travel)) continue;
                int n = World.Neighbour(last, s);
                if (n >= 0 && World.TakesAsItStands(n, World.Opposite(s))) { pts.Add(World.Grid.CellCentre(n)); return; }
            }
        }

        Result Run(Command command, bool apply)
        {
            var guided = GuidedRefuses(command);                                                // 12 Nov: the guided start takes only its step's command
            if (guided != null) return outcome == Outcome.Running ? RunCommand(command, false).Refused(guided) : Result.Fail(guided);   // the ghost still gets its fields
            var beltWalk = BeltWalkInstead(command, apply);                                     // 17 Nov, rules 27: a belt not all in range is walked along
            if (beltWalk != null) return beltWalk;
            var r = WalkInstead(command, apply, RunCommand(command, apply));   // 17 Nov, rules 25: out of range, he walks to it
            // 14 Nov (his hero hidden inside a building moved onto him): whoever of ours stands where a building just went steps out of it.
            if (apply && r.Ok && r.Reason != Reasons.WalkToBuild && (command is PlaceBuilding || command is MoveBuilding || command is MoveGroup) && World.Rules >= World.RulesRunOnIntoBelt) World.StepUnitsOut();
            return r;
        }

        Result RunCommand(Command command, bool apply)
        {
            command = Snap(command);
            // Any other hero command takes over from the stick.
            bool otherHeroCommand = command is HeroMove || command is HeroGather || command is HeroLoad || command is HeroUnload;
            if (apply && otherHeroCommand) steer = Vec2.Zero;
            if (apply && (otherHeroCommand || command is HeroSteer) && HeroSlot(out int heroOrdered)) World.OrderUnit(heroOrdered, 0, null); // his own order replaces an attack
            if (outcome != Outcome.Running) return Result.Fail(Reasons.RunOver);
            // By what the order is about: the things he builds, then the hero, the units and the game itself, then the admin orders.
            return RunBuildCommand(command, apply) ?? RunPlayCommand(command, apply) ?? RunAdmin(command, apply);
        }

        /// <summary>The orders about what he builds: place, remove, repair, upgrade, move, set up. Null: not one of them.</summary>
        Result RunBuildCommand(Command command, bool apply)
        {
            switch (command)
            {
                case PlaceBuilding c: return DoPlaceBuildingCommand(c, apply);
                case PlaceBelt c: return DoPlaceBelt(c, apply);
                case PlaceBeltPiece c: return DoPlaceBeltPiece(c, apply);
                case PlaceSplitter c: return DoPlaceSplitterCommand(c, apply);
                case PlaceWall c: return DoPlaceWall(c, apply);
                case PlaceTrap c: return DoPlaceTrap(c, apply);
                case PullLever c: return DoPullLever(c, apply);
                case LinkLever c: return DoLinkLever(c, apply);
                case UnlinkLever c: return DoUnlinkLever(c, apply);
                case FlipGate c: return DoFlipGate(c, apply);
                case SetFilter c: return DoSetFilter(c, apply);
                case Remove c: return DoRemove(c, apply);
                case UndoWallUpgrade c: return DoUndoWallUpgrade(c, apply);
                case CancelTakeDown c: return DoCancelTakeDown(c, apply);
                case RepairWall c: return DoRepairWall(c, apply);
                case RestoreWall c: return DoRestoreWall(c, apply);
                case MakeGate c: return DoMakeGate(c, apply);
                case GateToWall c: return DoGateToWall(c, apply);
                case RepairBuilding c: return DoRepairBuilding(c, apply);
                case RemoveBeltRun c: return DoRemoveBeltRun(c, apply);
                case SetTargetRule c: return DoSetTargetRule(c, apply);
                case SetPaused c: return DoSetPaused(c, apply);
                case SetUnloaderItem c: return DoSetUnloaderItem(c, apply);
                case SetRally c: return DoSetRally(c, apply);
                case UpgradeBuilding c: return DoUpgradeBuilding(c, apply);
                case UpgradeTower c: return DoUpgradeTower(c, apply);
                case ResetTowerCounters c: return DoResetTowerCounters(c, apply);
                case SetTowerAmmo c: return DoSetTowerAmmo(c, apply);
                case MoveBuilding c: return DoMoveBuilding(c, apply);
                case MoveGroup c: return DoMoveGroup(c, apply);
                case Rebuild c: return DoRebuild(c, apply);
                case RebuildAll c: return DoRebuildAll(c, apply);
                default: return null;
            }
        }

        /// <summary>The orders to the hero and the units, and about the game itself (research, the fire, the tutorial, the speed, the rules level). Null: not one of them.</summary>
        Result RunPlayCommand(Command command, bool apply)
        {
            switch (command)
            {
                case RulesUp _: return DoRulesUp(apply);
                case BeltRuleTwo _: return DoBeltRuleTwo(apply);
                case HeroMove c: return DoHeroMove(c, apply);
                case HeroGather c: return DoHeroGather(c, apply);
                case HeroLoad c: return DoHeroLoad(c, apply);
                case HeroUnload c: return DoHeroUnload(c, apply);
                case HeroSteer c: return DoSteer(c, apply);
                case HeroToggleWeapon _: return DoToggleWeapon(apply);
                case HeroCallUnits c: return DoCallUnits(c, apply);
                case CallUnits c: return DoGroupOrder(c.Ids, null, apply);
                case Research c: return DoResearch(c, apply);
                case MoveUnits c: return DoGroupOrder(c.Ids, c.Pos, apply);
                case AttackMove c: return DoGroupOrder(c.Ids, c.Pos, apply, attackMove: true);
                case AttackTarget c: return DoAttackTarget(c, apply);
                case TutorialButton c: return DoTutorialButton(c, apply);
                case SelectBuilding c: return DoSelectBuilding(c, apply);
                case SkipTutorial _:
                case StartRealGame _: return DoStartRealGame(apply);
                case GrowHearthfire _: return DoGrowHearthfire(apply);
                case RecallHero _: return DoRecallHero(apply);
                case SetFocus c: return DoSetFocus(c, apply);
                case DismissUnit c: return DoDismissUnit(c, apply);
                case HeroReleaseUnits _: return DoReleaseUnits(apply);
                case SetSpeed c: return DoSetSpeed(c, apply);
                default: return null;
            }
        }

        /// <summary>The PlaceBuilding order: checked when apply is false, done when it is true.</summary>
        Result DoPlaceBuildingCommand(PlaceBuilding c, bool apply)
        {
            int pk = Content.Tables.FindBuilding(c.Kind);
            bool merge = pk >= 0 && Content.Tables.Buildings[pk].Role == BuildingRole.Merge;
            var links = pk < 0 ? null : new List<PieceLink>(BeltLinksAt(pk, c.Pos, Rotation(c.Rotation), c.ByPlayer == true)); // worked out before it is laid, at the rotation asked, with the loose ends a player junction takes in
            int onBeltRotation = merge && World.CheckMergeOnBelt(pk, c.Pos, Rotation(c.Rotation), out int fits) == null ? fits : -1;
            var r = DoPlaceBuilding(c, apply);
            if (merge) { var m = r.Copy(); m.Links = links; m.Rotation = onBeltRotation; m.Turned = onBeltRotation >= 0 && onBeltRotation != Rotation(c.Rotation); m.Spliced = onBeltRotation >= 0; return m; }
            if (pk < 0) return r;
            if (apply && r.Ok) TutorialHeardBuilt(r.Id);
            int inReach = World.InReachAt(pk, c.Pos), needed = NodesNeeded(pk);   // counted whatever refused it (a blocked camp among trees still says its trees)
            Vec2 blockedBy = default;
            string warning = r.Warning ?? (!r.Ok ? null : Content.Tables.Buildings[pk].WorkRadius > 0 && !World.HasWayOut(pk, c.Pos) ? Reasons.BoxedIn
                : World.OutputBlocked(pk, c.Pos, Rotation(c.Rotation), out blockedBy) ? Reasons.OutputBlocked   // 13 Nov: its front flush against a building
                : needed > 0 && inReach < needed ? Reasons.FewTrees : null);
            var placed = r.Copy();                                                  // every field DoPlaceBuilding set (Missing, Pays, Replaced...) kept
            placed.Links = links; placed.Warning = warning; placed.InReach = inReach; placed.Needed = needed;   // the ghost's "7 trees in reach / 4 needed"
            if (!r.Ok && r.Reason == "blocked") placed.RefusedAt = World.BlockedAt;           // what stands in the way
            if (warning == Reasons.OutputBlocked) placed.RefusedAt = blockedBy;               // what its output faces
            if (!r.Ok && r.Reason.StartsWith("locked_")) placed.LockedItem = World.LockedItem;
            placed.Spliced = r.Replaced > 0;
            return placed;
        }

        /// <summary>The PlaceSplitter order: checked when apply is false, done when it is true.</summary>
        Result DoPlaceSplitterCommand(PlaceSplitter c, bool apply)
        {
            var links = new List<PieceLink>(ForkLinks(c.Pos)); // worked out before it is laid
            var r = DoPlaceSplitter(c, apply).Copy();
            r.Links = links;
            return r;
        }

        /// <summary>The RulesUp order: checked when apply is false, done when it is true.</summary>
        Result DoRulesUp(bool apply)
        {
            if (World.Rules >= World.RulesNow) return Result.Fail(Reasons.Already);
            if (apply)
            {
                bool toOneWood = World.Rules < World.RulesOneWood;
                World.Rules = World.RulesNow;
                World.MarkFlowDirty();   // 18 Nov: rules 46 changes the shooters' road
                if (toOneWood) ToOneWood();
            }
            return Result.Success;
        }

        /// <summary>The BeltRuleTwo order: checked when apply is false, done when it is true.</summary>
        Result DoBeltRuleTwo(bool apply)
        {
            if (!World.LegacyBeltJoins) return Result.Fail(Reasons.Already);
            if (apply) World.FreezeBeltJoins();
            return Result.Success;
        }

        /// <summary>The CancelTakeDown order: checked when apply is false, done when it is true.</summary>
        Result DoCancelTakeDown(CancelTakeDown c, bool apply)
        {
            if (!World.ComingDown(c.Id)) return Result.Fail(Reasons.NotComingDown);
            if (apply) World.CancelTakeDown(c.Id, events);
            return Result.Success;
        }

        /// <summary>The HeroSteer order: checked when apply is false, done when it is true.</summary>
        Result DoSteer(HeroSteer c, bool apply)
        {
            if (!HeroAlive) return Result.Success; // a no-op while he is dead
            if (!apply) return Result.Success;
            steer = c.Direction.LengthSq < 1e-4f ? Vec2.Zero : c.Direction.Normalized;
            if (steer.LengthSq > 0) task = HeroTask.None; // stops gathering, loading, unloading
            else StopWalking();
            return Result.Success;
        }

        /// <summary>The HeroToggleWeapon order: checked when apply is false, done when it is true.</summary>
        Result DoToggleWeapon(bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (apply) { weapon = weapon == Weapon.Bow ? Weapon.Sword : Weapon.Bow; ApplyWeapon(); }
            return Result.Success;
        }

        /// <summary>The StartRealGame order: checked when apply is false, done when it is true.</summary>
        Result DoStartRealGame(bool apply)
        {
            return DoTutorialEnd(apply);
        }

        /// <summary>The RecallHero order: checked when apply is false, done when it is true.</summary>
        Result DoRecallHero(bool apply)
        {
            if (heroRecallTicks > 0) return Result.Fail(Reasons.AlreadyRecalling);
            if (!apply) return Result.Success;
            if (heroRespawnTicks > 0) heroRespawnTicks = 1;                                   // dead: he respawns at the Hearthfire on the next tick
            else heroRecallTicks = 3 * SimTime.TicksPerSecond;
            return Result.Success;
        }

        /// <summary>The DismissUnit order: checked when apply is false, done when it is true.</summary>
        Result DoDismissUnit(DismissUnit c, bool apply)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>();
            int gone = 0;
            foreach (int id in c.Ids ?? new List<int>())
            {
                string why = !u.TryResolve(id, out int us) || u.hp[us] <= 0 || u.special[us] ? Reasons.NoTarget : null;
                answers.Add(new UnitAnswer { Id = id, Reason = why });
                if (why != null) continue;
                gone++;
                if (!apply) continue;
                events.Add((int)EventType.UnitDismissed, id, u.kind[us], 0, 0, new Vec2(u.x[us], u.y[us]));
                u.slots.Free(us);
            }
            var r = gone > 0 ? new Result(true, null) : Result.Fail(Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }

        /// <summary>The HeroReleaseUnits order: checked when apply is false, done when it is true.</summary>
        Result DoReleaseUnits(bool apply)
        {
            if (apply)
            {
                var u = World.Units;
                for (int s = 0; s < u.High; s++)
                    if (u.IsAlive(s) && u.following[s]) { u.following[s] = false; u.orderX[s] = u.x[s]; u.orderY[s] = u.y[s]; }
            }
            return Result.Success;
        }

        /// <summary>The SetSpeed order: checked when apply is false, done when it is true.</summary>
        Result DoSetSpeed(SetSpeed c, bool apply)
        {
            if (c.Speed < 0 || c.Speed > 3) return Result.Fail(Reasons.BadShape);
            if (apply) speed = c.Speed;
            return Result.Success;
        }

        /// <summary>
        /// 18 Nov (Yassine: one chain of walls, each an upgrade of the last): UpgradeBuilding on a wall or gate piece makes it the next kind of
        /// its chain (the row's "upgradeTo": palisade, plank, stone, reinforced; gate, gate_plank, gate_stone...), for that kind's
        /// "upgradeCostPerTile" (a gate's "upgradeCost"), else its build price, at the same share of health. Refused: top_level, locked_N, busy,
        /// too_far, not_enough_*.
        /// </summary>
        Result DoUpgradeWall(int id, bool apply)
        {
            World.Walls.TryResolve(id, out int ws);
            ref Wall w = ref World.Walls.items[ws];
            var t = Content.Tables;
            int next = t.Walls[w.Kind].UpgradeTo;
            if (next < 0) return Result.Fail(Reasons.TopLevel);
            if (!LevelReached(t.Walls[next].Level)) return Result.Fail(Reasons.LockedAt(t.Walls[next].Level));
            if (World.OnSite(id)) return Result.Fail(Reasons.Busy);
            var mid = (w.From + w.To) * 0.5f;
            if (!InBuildCircle(mid)) return Result.Fail(FarWhy(mid));
            var price = t.Walls[next].UpgradeCost ?? World.WallCost(next, w.From, w.To, out _);
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price), Pays = PaysFor(price) };
            int oldKind = w.Kind;
            World.Pay(price, 1f, id, mid);
            int wid = World.SwapWall(id, next);
            if (World.Walls.TryResolve(wid, out int made)) World.Walls.items[made].UpgradedFrom = oldKind;
            return Result.Made(wid);
        }

        /// <summary>
        /// 18 Nov, rules 40: builds a ruin up again as a whole piece of its kind where it lies, for the kind's ruin price ("ruinCostPerTile", a
        /// gate's "ruinCost"; else its build price). Refused: no_target, blocked (a wall stands on that edge), too_far, not_enough_*.
        /// </summary>
        Result DoRestoreWall(RestoreWall c, bool apply)
        {
            var r = World.RuinOf(c.Id);
            if (r == null) return Result.Fail(Reasons.NoTarget);
            var mid = (r.From + r.To) * 0.5f;
            string why = World.CheckRestore(r);
            if (why != null) return Result.Fail(why);
            if (!InBuildCircle(mid)) return Result.Fail(FarWhy(mid));
            var price = World.RuinCost(r.Kind);
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price), Pays = PaysFor(price) };
            int kind = r.Kind, ruinId = r.Id;
            int wid = World.RestoreRuin(r);
            World.Pay(price, 1f, wid, mid);
            events.Add(CoreEvents.RuinRestored, wid, kind, ruinId, 0, mid);
            return Result.Made(wid);
        }

        Result DoUpgradeBuilding(UpgradeBuilding c, bool apply)
        {
            if (World.Walls.TryResolve(c.Id, out _)) return DoUpgradeWall(c.Id, apply);
            if (!World.Buildings.TryResolve(c.Id, out int us)) return Result.Fail("no_target");
            ref Building ub = ref World.Buildings.items[us];
            var uk = Content.Tables.Buildings[ub.Kind];
            if (ub.Kind == Content.HearthfireKind || uk.UpgradeCost == null) return Result.Fail(Reasons.UnknownKind);
            if (ub.Wrecked) return Result.Fail("wrecked");
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            int needs = ub.Material >= 1 ? Content.IronUpgradeLevel : Content.ReinforceLevel;   // 18 Nov: stone and iron unlock apart
            if (!LevelReached(needs)) return Result.Fail(Reasons.LockedAt(needs));
            // 17 Nov: level 2 is stone (stoneUpgradeCost), level 3 iron (ironUpgradeCost); a kind with no level 3 row stops at stone.
            var price = ub.Material == 0 ? uk.UpgradeCost : ub.Material == 1 ? uk.IronUpgradeCost : null;
            if (price == null) return Result.Fail(ub.Material == 1 ? "already_stone" : Reasons.TopLevel);
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack == "not_enough_stone" ? "no_stone" : lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price), Pays = PaysFor(price) };
            World.Pay(price, 1f, ub.Id, ub.Pos);
            float before = ub.MaxHp;
            ub.MaxHp = before * (ub.Material == 0 ? Content.StoneHpScale : Content.IronHpScale);
            ub.Hp += ub.MaxHp - before;
            ub.Material++;
            ub.BurnLeft = 0; ub.BurnDps = 0; // stone does not burn: a fire on the wood goes out
            events.Add((int)EventType.BuildingUpgraded, ub.Id, ub.Kind, ub.Material, 0, ub.Pos);
            return Result.Made(ub.Id);
        }

        /// <summary>
        /// 19 Nov night (his order: "an upgrade with plank first ... fire faster and a bit harder"): the tower's next tier from its row's "tiers",
        /// paid from the pile; it keeps its place, turn, ammo, focus and belts. Its rate and damage multipliers apply from the next shot; its full
        /// health becomes the tier's (the health it lacks stays lacking).
        /// </summary>
        Result DoUpgradeTower(UpgradeTower c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int bs)) return Result.Fail(Reasons.NoTarget);
            ref Building b = ref World.Buildings.items[bs];
            var k = Content.Tables.Buildings[b.Kind];
            if (k.Role != BuildingRole.Tower || k.Tiers == null || k.Tiers.Length == 0) return Result.Fail(Reasons.NotATower);
            int tierNow = World.TierCount(b.Id);
            if (tierNow >= k.Tiers.Length) return Result.Fail(Reasons.TopTier);
            if (b.Wrecked) return Result.Fail("wrecked");
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (World.Rules >= World.RulesWalkToBuild && !InBuildCircle(b.Pos)) return Result.Fail(FarWhy(b.Pos));   // as a wall's repair: building is the hero's
            var tier = k.Tiers[tierNow];
            var price = tier.Cost;
            if (price != null)
            {
                string lack = World.MissingReason(price);
                if (lack != null) return new Result(false, lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            }
            if (!apply) return new Result(true, null) { Cost = price != null ? PriceOf(price) : null, Pays = price != null ? PaysFor(price) : null };
            if (price != null) World.Pay(price, 1f, b.Id, b.Pos);
            World.SetTier(b.Id, tierNow + 1);
            if (tier.Hp > 0) { float lacking = b.MaxHp - b.Hp; b.MaxHp = tier.Hp; b.Hp = Math.Max(1f, b.MaxHp - lacking); }
            events.Add((int)EventType.TowerUpgraded, b.Id, b.Kind, tierNow + 1, 0, b.Pos);
            return Result.Made(b.Id);
        }

        Result DoMoveBuilding(MoveBuilding c, bool apply)
        {
            string why = World.CheckMove(c.Id, c.Pos, out int moveNode);
            if (why != null) return Result.Fail(why);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            if (!apply) return Result.Success;
            int rot = Rotation(c.Rotation);
            World.MoveBuilding(c.Id, c.Pos, rot, moveNode);
            World.Buildings.TryResolve(c.Id, out int mvs);
            events.Add((int)EventType.BuildingMoved, c.Id, World.Buildings.items[mvs].Kind, rot, 0, c.Pos);
            UpdateSight();
            return Result.Made(c.Id);
        }



        Result DoMoveGroup(MoveGroup c, bool apply)
        {
            var groupBuildings = new List<World.GroupPlace>(); var groupBelts = new List<World.GroupPlace>();   // locals: a field would be saved state
            string why = World.CheckMoveGroup(c.BuildingIds, c.BeltIds, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH, groupBuildings, groupBelts);
            if (why != null) return Result.Fail(why);
            foreach (var g in groupBuildings)
            {
                if (World.OnSite(World.Buildings.items[g.Slot].Id)) return Result.Fail(Reasons.Busy);
                if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            }
            foreach (var g in groupBelts) if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            if (!apply) return Result.Success;
            World.MoveGroup(groupBuildings, groupBelts, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH);
            foreach (var g in groupBuildings)
            {
                ref readonly var b = ref World.Buildings.items[g.Slot];
                events.Add((int)EventType.BuildingMoved, b.Id, b.Kind, b.Rotation, 0, b.Pos);
            }
            UpdateSight();
            return Result.Success;
        }

        Result DoRebuild(Rebuild c, bool apply)
        {
            string why = World.CheckRebuild(c.Id);
            if (why != null) return Result.Fail(why);
            World.Buildings.TryResolve(c.Id, out int rs);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (Content.Tables.Buildings[World.Buildings.items[rs].Kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: a sawmill ruin is only taken down
            // Rebuilding a ruin on the spot costs half the building's price (rounded up). Every answer from here carries the price, too_far included.
            var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
            var price = PriceOf(cost, 0.5f);
            if (!InBuildCircle(World.Buildings.items[rs].Pos)) return new Result(false, FarWhy(World.Buildings.items[rs].Pos)) { Cost = price, Pays = PaysFor(cost, 0.5f) };
            why = World.MissingReason(cost, 0.5f);
            if (why != null) return new Result(false, why) { Cost = price, Missing = World.MissingOf(cost, 0.5f) };
            if (!apply) return new Result(true, null) { Cost = price, Pays = PaysFor(cost, 0.5f) };
            World.Pay(cost, 0.5f, c.Id, World.Buildings.items[rs].Pos);
            World.Rebuild(c.Id);
            events.Add((int)EventType.BuildingPlaced, c.Id, World.Buildings.items[rs].Kind, 1, 0, World.Buildings.items[rs].Pos);
            return Result.Made(c.Id);
        }

        /// <summary>
        /// Rebuilds every ruin of the selection in turn (9 Nov). Each answers as Rebuild would: null when rebuilt, else not_a_ruin, under_attack (an
        /// enemy on it), busy, too_far or not_enough_<item>. A check adds up the prices, so a ruin the pile could not pay after the ones before it says so.
        /// </summary>
        Result DoRebuildAll(RebuildAll c, bool apply)
        {
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            int done = 0;
            var owed = new int[Content.Tables.Items.Count];
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    var r = DoRebuild(new Rebuild(id), apply);
                    string why = r.Ok ? null : r.Reason;
                    if (why == null && !apply)
                    {
                        // Not applied: add this one's price to the ones before it and see whether the pile still covers them all.
                        World.Buildings.TryResolve(id, out int rs);
                        var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
                        why = World.MissingReasonAfter(cost, 0.5f, owed);
                    }
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why == null) done++;
                }
            var result = done > 0 ? new Result(true, null) : Result.Fail(answers.Count > 0 ? answers[0].Reason : Reasons.NoTarget);
            result.PerUnit = answers;
            return result;
        }

        Result DoGrowHearthfire(bool apply)
        {
            if (CoreHasBills) return GrowByBill(apply);
            int need = WoodToNextLevel;
            if (need <= 0) return Result.Fail(Reasons.MaxLevel);
            if (Content.Wood < 0 || !World.WoodCovers(need)) return Result.Fail("not_enough_wood"); // planks stand in for wood
            if (!apply) return Result.Success;
            World.PayWood(need, hearthfireId, Map.Hearthfire);
            hearthfireLevel++;
            ApplyHearthfireLevel(silent: false);
            State.Refresh();
            return Result.Success;
        }

        /// <summary>
        /// 12 Nov (Yassine: "how many we need to have them repop"): nodes in reach that keep this extractor working for ever, its cut rate over one
        /// node's regrowth now (season and tech in World.RegrowMultiplier): a camp takes 1 wood every 2 s, a tree grows 0.125 a second, so 4. 0 when
        /// it works no circle or nothing it cuts grows back now.
        /// </summary>
        int NodesNeeded(int kind)
        {
            var k = Content.Tables.Buildings[kind];
            if (k.WorkRadius <= 0 || k.NodeKinds == null) return 0;
            int best = 0;
            foreach (int nk in k.NodeKinds)
            {
                string name = Content.Tables.NodeKinds[nk];
                if (!Content.NodeRegrow.TryGetValue(name, out var rg) || rg.perSecond <= 0) continue;
                float grow = rg.perSecond * World.RegrowMultiplier;
                if (grow <= 0) continue;
                float seconds = Content.NodeSeconds.TryGetValue(name, out float sec) && sec > 0 ? sec : k.SecondsPerItem;
                best = Math.Max(best, (int)Math.Ceiling(1f / Math.Max(0.01f, seconds) / grow - 0.001f));
            }
            return best;
        }

        /// <summary>17 Nov: the new price, less what the old one gives back, is in the pile.</summary>
        bool SwapAffordable(Cost oldCost, Cost newCost, out string lack)
        {
            lack = null;
            for (int i = 0; i < newCost.Items.Length; i++)
            {
                int item = newCost.Items[i];
                float back = 0;
                for (int j = 0; j < oldCost.Items.Length; j++) if (oldCost.Items[j] == item) back += oldCost.Counts[j];
                if (World.PileOf(item) + back < newCost.Counts[i]) { lack = "not_enough_" + Content.Tables.Items[item]; return false; }
            }
            return true;
        }

        Result DoPlaceBuilding(PlaceBuilding c, bool apply)
        {
            var t = Content.Tables;
            int kind = t.FindBuilding(c.Kind);
            if (kind < 0 || kind == Content.HearthfireKind) return Result.Fail(Reasons.UnknownKind);
            if (t.Buildings[kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: the sawmill is gone (one wood)
            var k = t.Buildings[kind];
            if (!LevelReached(k.Level)) return Result.Fail(Reasons.LockedAt(k.Level));
            if (k.MaxPerMap > 0 && CountOf(kind) >= k.MaxPerMap) return Result.Fail(Reasons.AtLimit);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            // 17 Nov, rules 26: one junction kind on another swaps it in place.
            int swap = World.Rules >= World.RulesSwapPieces ? World.MergeToSwap(kind, c.Pos) : 0;
            if (swap != 0 && World.Buildings.TryResolve(swap, out int ss))
            {
                var oldK = t.Buildings[World.Buildings.items[ss].Kind];
                if (!SwapAffordable(oldK.Cost, k.Cost, out string lackSwap)) return Result.Fail(lackSwap);
                if (!apply) return new Result(true, null) { Pays = PaysFor(k.Cost) };
                int oldKind = World.Buildings.items[ss].Kind;
                int rot = k.Overflow ? Rotation(c.Rotation) : World.Buildings.items[ss].Rotation;   // an overflow takes the way he turned it; a junction keeps the old turn
                World.SwapMerge(swap, kind, rot);
                events.Add((int)EventType.BuildingSwapped, swap, kind, oldKind, 0, World.Buildings.items[ss].Pos);
                return Result.Made(swap);
            }
            // A junction dropped on a belt tile takes that tile's place: the belt in feeds it, the belt on takes from it.
            if (k.Role == BuildingRole.Merge)
            {
                string onBelt = World.CheckMergeOnBelt(kind, c.Pos, Rotation(c.Rotation), out int mergeRot);
                if (onBelt != "not_on_belt")
                {
                    if (onBelt != null) return Result.Fail(onBelt);
                    string lack = World.MissingReason(k.Cost);
                    if (lack != null) return Result.Fail(lack);
                    if (!apply) return Result.Success;
                    int mid = World.AddMergeOnBelt(kind, c.Pos, k.Overflow ? Rotation(c.Rotation) : mergeRot); // an overflow junction keeps the way it was turned
                    if (c.ByPlayer == true) World.JoinLooseEndsAround(mid);                        // 13 Nov evening: the loose ends touching it join it
                    if (c.ByPlayer == true && World.Rules >= World.RulesLineBegins) World.MarkPlayerBuilt(mid);   // 16 Nov (his overflow on the abbey): dropped on a belt it is his too, so a line he draws beside it is fed
                    World.Pay(k.Cost, 1f, mid, c.Pos);
                    events.Add((int)EventType.BuildingPlaced, mid, kind, 0, 0, c.Pos);
                    World.StartFrame(mid, events);
                    UpdateSight();
                    return Result.Made(mid);
                }
            }
            // A building never sits on a belt (9 Nov, his 09:27 game: a sawmill dropped on the stone belt cut it): any belt tile under the
            // footprint refuses it, belt_in_the_way; the player takes the belt down first. Walls, trees and the rest keep their own reasons first.
            string why = World.CheckBuildingOverBelts(kind, c.Pos, out int nodeSlot, out int replaced);
            if (why != null) return Result.Fail(why);
            // On a belt line it splices in (Yassine, 9 Nov, overturning the morning's belt_in_the_way): only along its in and out sides; a belt
            // crossing it sideways refuses with belt_crosses_<kind>. An item on the line it does not take is a warning, not a refusal.
            int notTaken = -1;
            if (replaced > 0)
            {
                string splice = World.SpliceWhy(kind, c.Pos, Rotation(c.Rotation), out notTaken);
                if (splice != null) return Result.Fail(splice);
            }
            string warning = notTaken >= 0 ? "belt_item_not_taken_" + t.Items[notTaken] : null;
            // A drill on a node whose item belongs to a later ring is refused, naming the item (resource_locked_iron_ore): it is not open on this map yet.
            if (nodeSlot >= 0 && Content.ItemAllowed != null && !Content.ItemAllowed[World.Nodes.items[nodeSlot].Item]) return Result.Fail("resource_locked_" + Content.Tables.Items[World.Nodes.items[nodeSlot].Item]);
            why = World.MissingReason(k.Cost);
            if (why != null) return new Result(false, why) { Missing = World.MissingOf(k.Cost), Pays = PaysFor(k.Cost) };   // how many it lacks, for the ghost
            if (!apply)
            {
                if (replaced == 0) return new Result(true, null) { Pays = PaysFor(k.Cost) };
                var back = new int[Content.Tables.Items.Count]; // the ghost's "M wood back"
                World.BeltsUnderRefund(kind, c.Pos, back);
                var preview = new Dictionary<string, int>();
                for (int i = 0; i < back.Length; i++) if (back[i] > 0) preview[Content.Tables.Items[i]] = back[i];
                return new Result(true, null, preview) { Replaced = replaced, Pays = PaysFor(k.Cost), Warning = warning };
            }
            Dictionary<string, int> refund = null;
            if (replaced > 0)
            {
                var before = World.Pile.ToArray();
                World.ClearBeltsUnder(kind, c.Pos, events);
                refund = new Dictionary<string, int>();
                var after = World.Pile;
                for (int i = 0; i < after.Length; i++)
                    if (after[i] != before[i]) refund[Content.Tables.Items[i]] = after[i] - before[i];
            }
            int id = World.AddBuilding(kind, c.Pos, Rotation(c.Rotation), nodeSlot);
            if (c.ByPlayer == true) World.MarkPlayerBuilt(id);                                        // 14 Nov: a hand drawn belt leaving it is fed
            if (c.ByPlayer == true && k.Role == BuildingRole.Merge) World.JoinLooseEndsAround(id);  // 13 Nov evening: the loose ends touching it join it
            World.Pay(k.Cost, 1f, id, c.Pos);
            events.Add((int)EventType.BuildingPlaced, id, kind, 0, 0, c.Pos);
            World.StartFrame(id, events);
            UpdateSight();
            return new Result(true, null, refund, id) { Replaced = replaced, Warning = warning };
        }

        static List<Vec2> Backwards(IReadOnlyList<Vec2> points) { var r = new List<Vec2>(points); r.Reverse(); return r; }

        Result DoPlaceBelt(PlaceBelt c, bool apply)
        {
            if (!Content.BeltAllowed) return Result.Fail(Reasons.UnknownKind);
            bool water = c.Kind == Reasons.WaterBelt;
            if (c.Kind != null && !water) return Result.Fail(Reasons.UnknownKind);
            if (water && !Content.Tables.Belt.WaterAllowed) return Result.Fail(Reasons.UnknownKind);
            if (water && !LevelReached(Content.Tables.Belt.WaterLevel)) return Result.Fail(Reasons.LockedAt(Content.Tables.Belt.WaterLevel));
            var points = InsideCircle(c.Points, out bool cut);
            if (points == null) return Result.Fail(FarWhy(c.Points[0]));
            bool drawnByHand = c.PressedOn.HasValue && c.ReleasedOn.HasValue;   // 13 Nov evening: a line drawn with the mouse gets belt over belt and is laid up to a blocked tile
            string why = World.CheckBelt(points, out float tiles, water, drawnByHand);
            // 14 Nov (his belt lab: a leg drawn again refused bad_shape, the whole line again belt_crossing): a line drawn by hand over a belt
            // already running exactly that way is accepted and lays nothing. A line differing anywhere is checked as before.
            if (why != null && drawnByHand && !water && (World.AlreadyLaid(points) || (c.Reversed && World.AlreadyLaid(Backwards(points)))))   // as he drew it, before Snap turned it round
                return new Result(true, null, null, World.BeltPieces.items[World.BeltOn(World.Grid.CellOf(points[0]))].Id) { Points = points, Reversed = c.Reversed, CutAtCircle = cut };
            // 13 Nov evening (his red line: one tree at the end refused the whole drag): every tile's own answer, and a line refused on a tile is
            // laid up to the tile before it when that leaves two tiles or more. The rest of the line still shows what each tile would be.
            var cells = new List<int>();
            World.BeltCells(points, cells);
            int stop = why != null && World.RefusedCell >= 0 && why != "no_input" && why != "no_output" && why != "belt_crossing" ? cells.IndexOf(World.RefusedCell) : -1;   // a wrong side or head on refuses the line
            string stopWhy = why;
            // 14 Nov (his sawmill to combiner line laid up to a tree and stopped): a line drawn by hand and let go on a building that takes keeps
            // his path up to the refused tile, then goes round by the router into a free side of that building, off the tiles already drawn.
            if (stop >= 1 && drawnByHand && !water && World.Rules >= World.RulesRunOnIntoBelt && !World.LegacyBeltJoins)
            {
                int target = World.BuildingOn(cells[cells.Count - 1]);
                if (target >= 0 && (c.Reversed ? c.PressedOn : c.ReleasedOn) == World.Buildings.items[target].Id)
                {
                    var round = World.RouteOnInto(cells.GetRange(0, stop), World.Buildings.items[target].Id);
                    if (round != null)
                    {
                        var whole = new List<Vec2>(stop + round.Count);
                        for (int i = 0; i < stop - 1; i++) whole.Add(World.Grid.CellCentre(cells[i]));
                        whole.AddRange(round);
                        if (World.CheckBelt(whole, out float wholeTiles, water, drawnByHand) == null)
                        {
                            points = whole; tiles = wholeTiles; why = null; stop = -1;
                            World.BeltCells(points, cells);
                        }
                    }
                }
            }
            Vec2? laidUpTo = null;
            if (stop >= 2 && drawnByHand)
            {
                var prefix = new List<Vec2>(stop);
                for (int i = 0; i < stop; i++) prefix.Add(World.Grid.CellCentre(cells[i]));
                string prefixWhy = World.CheckBelt(prefix, out float prefixTiles, water, drawnByHand);
                if (prefixWhy == null) { points = prefix; tiles = prefixTiles; why = null; laidUpTo = prefix[prefix.Count - 1]; }
            }
            var lineTiles = LineStatuses(cells, stop, stopWhy, water);
            var bridges = BridgeTiles(out var bridgeCost);
            if (why != null)
            {
                var refused = new Result(false, why) { Bridges = bridges, BridgeCost = bridgeCost, Points = points, Reversed = c.Reversed, CutAtCircle = cut, LineTiles = lineTiles };   // the ghost still draws the line
                if (World.CrossRefused >= 0) refused.CrossAt = World.Grid.CellCentre(World.CrossRefused);
                if (World.RefusedCell >= 0) refused.RefusedAt = World.Grid.CellCentre(World.RefusedCell);
                return refused;
            }
            why = water ? World.MissingReason(Content.Tables.Belt.WaterCost, (float)Math.Ceiling(tiles - 1e-4f)) : World.MissingForTiles(tiles, bridges.Count);
            if (why != null) return new Result(false, why) { Bridges = bridges, BridgeCost = bridgeCost, Points = points, Reversed = c.Reversed, CutAtCircle = cut, LineTiles = lineTiles };
            // Ruined junctions on the way come back with the line, each at its rebuild price (9 Nov).
            var ruins = new List<int>();
            foreach (int cell in World.RuinCells) ruins.Add(World.BuildingIdAt(cell));
            foreach (int ruin in ruins)
            {
                var rebuilt = DoRebuild(new Rebuild(ruin), false);
                if (!rebuilt.Ok) return Result.Fail(rebuilt.Reason);
            }
            bool beside = World.BeltEndsBesideBelt(points);
            if (!apply) return new Result(true, null) { Points = points, Reversed = c.Reversed, EndsBesideBelt = beside, CutAtCircle = cut, Bridges = bridges, BridgeCost = bridgeCost, LineTiles = lineTiles, LaidUpTo = laidUpTo };
            foreach (int ruin in ruins) DoRebuild(new Rebuild(ruin), true);
            World.LayingWater = water;
            var ids = World.AddBelt(points, c.Reversed ? c.ReleasedOn == 0 : c.PressedOn == 0, drawnByHand);   // the end the line starts from was open ground
            World.LayingWater = false;
            // Nothing new when an open end only turned into what it was drawn to.
            int firstBelt = World.BeltOn(World.Grid.CellOf(points[0])), lastBelt = World.BeltOn(World.Grid.CellOf(points[points.Count - 1]));
            // 17 Nov (his abbey run 211245, the game froze): a line from one building to another over a belt already lying between them lays
            // nothing and neither end is a belt: the belt it runs over, else none (it read slot -1 and threw).
            int onLine = firstBelt >= 0 ? firstBelt : lastBelt;
            if (onLine < 0) foreach (int cell in cells) if ((onLine = World.BeltOn(cell)) >= 0) break;
            int id = ids.Length > 0 ? ids[0] : onLine >= 0 ? World.BeltPieces.items[onLine].Id : 0;   // a side join lays nothing: the belt it joined
            if (ids.Length > 0)
            {
                if (water) { int laid = 0; foreach (int tile in ids) if (!World.IsBridge(tile)) laid++; World.Pay(Content.Tables.Belt.WaterCost, laid, id, points[0]); }
                else World.PayTiles(tiles, id, points[0]);
            }
            foreach (int tile in ids)
            {
                if (World.IsBridge(tile) && World.PlaceOf(tile, out var over)) World.Pay(Content.Tables.Belt.BridgeCost, 1f, tile, over);
                World.StartFrame(tile, events);
            }
            return new Result(true, null, null, id) { Points = points, Reversed = c.Reversed, EndsBesideBelt = beside, CutAtCircle = cut, Bridges = bridges, BridgeCost = bridgeCost, LineTiles = lineTiles, LaidUpTo = laidUpTo };
        }

        /// <summary>
        /// Each tile of a drawn line, read after the last CheckBelt: before the refused tile (stop), "new", "replace" (a belt there takes the
        /// line's way), "bridge" or "join" (the last tile, onto a belt or a building); the refused tile its reason; after it, each tile's own
        /// answer ("new", "replace" or what refuses it alone). stop -1: none refused.
        /// </summary>
        List<LineTile> LineStatuses(List<int> cells, int stop, string stopWhy, bool water)
        {
            var list = new List<LineTile>(cells.Count);
            var bridgeSet = new HashSet<int>(World.BridgeCells);
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                bool belt = World.TileOut(c) >= 0, building = World.BuildingOn(c) >= 0;
                string status;
                if (stop >= 0 && i == stop) status = stopWhy;
                else if (stop >= 0 && i > stop) status = building ? "blocked" : belt ? "replace" : World.CheckBeltTile(c, water) ?? "new";
                else if (bridgeSet.Contains(c)) status = "bridge";
                else if ((i == cells.Count - 1 || i == 0) && building) status = "join";
                else if (i == cells.Count - 1 && belt) status = World.Rules >= World.RulesTakeOver ? "replace" : "join";   // 16 Nov, rules 18: the last tile is taken over, never joined
                else status = belt ? "replace" : "new";
                list.Add(new LineTile { Pos = World.Grid.CellCentre(c), Status = status });
            }
            return list;
        }

        /// <summary>The last CheckBelt's bridge tiles as tile centres, and their price together (null for none).</summary>
        IReadOnlyList<Vec2> BridgeTiles(out IReadOnlyDictionary<string, int> cost)
        {
            cost = null;
            var cells = World.BridgeCells;
            if (cells.Count == 0) return new Vec2[0];
            var tiles = new Vec2[cells.Count];
            for (int i = 0; i < tiles.Length; i++) tiles[i] = World.Grid.CellCentre(cells[i]);
            var price = Content.Tables.Belt.BridgeCost;
            var total = new Dictionary<string, int>();
            for (int i = 0; i < price.Items.Length; i++) total[Content.Tables.Items[price.Items[i]]] = Cost.Charge(price.Counts[i], tiles.Length);
            cost = total;
            return tiles;
        }

        Result DoPlaceSplitter(PlaceSplitter c, bool apply)
        {
            if (!Content.SplitterAllowed) return Result.Fail(Reasons.UnknownKind);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            string why = World.CheckSplitter(c.Pos);
            if (why != null) return Result.Fail(why);
            why = World.MissingReason(Content.Tables.Belt.SplitterCost);
            if (why != null) return Result.Fail(why);
            if (!apply) return Result.Success;
            int sid = World.AddSplitter(c.Pos, Rotation(c.Rotation));
            World.Pay(Content.Tables.Belt.SplitterCost, 1f, sid, c.Pos);
            World.StartFrame(sid, events);
            return Result.Made(sid);
        }

        readonly List<WallPiece> wallPlan = new List<WallPiece>();
        readonly List<WallPiece> legPlan = new List<WallPiece>();

        Result DoPlaceWall(PlaceWall c, bool apply)
        {
            int kind = Content.Tables.FindWall(c.Kind);
            if (kind < 0 || (Content.Tables.Walls[kind].Retired && World.Rules >= World.RulesOneWood)) return Result.Fail(Reasons.UnknownKind); // 15 Nov: plank walls are gone
            if (!LevelReached(Content.Tables.Walls[kind].Level)) return Result.Fail(Reasons.LockedAt(Content.Tables.Walls[kind].Level));
            // 19 Nov night, rules 62 (Yassine: gates are not placed; a wall part is made a gate): a gate kind is not drawn, MakeGate makes one.
            // A wall line over a belt still lays its gate there.
            if (World.Rules >= World.RulesNoPlacedGates && Content.Tables.Walls[kind].BeltsCross) return Result.Fail("make_gate_instead");
            // The line skips buildings (they close it) and lays a gate over each belt it crosses.
            int gateKind = -1;
            for (int i = 0; i < Content.Tables.Walls.Count; i++) if (Content.Tables.Walls[i].BeltsCross) { gateKind = i; break; }
            // One leg for the two point form; a polyline is planned leg by leg into one plan, and paid and laid as one.
            var drawn = c.Points ?? new[] { c.From, c.To };
            if (drawn.Count < 2) return Result.Fail(Reasons.BadShape);
            var pts = new List<Vec2>(drawn.Count);
            foreach (var p in drawn) pts.Add(World.Grid.SnapCorner(p)); // the ends sit where tile corners meet
            var pieces = wallPlan;
            pieces.Clear();
            string why = null;
            bool badShape = false;
            for (int leg = 0; leg + 1 < pts.Count; leg++)
            {
                string w = World.PlanWall(kind, pts[leg], pts[leg + 1], gateKind, legPlan);
                why = why ?? w;
                badShape |= w == Reasons.BadShape;
                foreach (var piece in legPlan) { var q = piece; q.Leg = leg; pieces.Add(q); }
            }
            // The price of the whole line as if the hero stood in reach (15 Nov: a refusal for too_far still says what it would cost).
            var totals = new int[Content.Tables.Items.Count];
            World.PlanCost(pieces, totals);
            var cost = new Dictionary<string, int>();
            for (int i = 0; i < totals.Length; i++) if (totals[i] > 0) cost[Content.Tables.Items[i]] = totals[i];
            // Drawn across the edge of the build circle: the pieces outside are marked and skipped, like any blocked piece.
            for (int k = 0; k < pieces.Count; k++)
            {
                var piece = pieces[k];
                if (!WallPieces.Lays(piece.Status) || InBuildCircle((piece.From + piece.To) * 0.5f)) continue;
                piece.Status = WallPieceStatus.Blocked;
                piece.Reason = FarWhy((piece.From + piece.To) * 0.5f);
                pieces[k] = piece;
                why = piece.Reason;
            }
            if (badShape) return new Result(false, Reasons.BadShape) { Plan = pieces, Cost = cost };
            // Short of something: the pieces the pile still covers, in order, stay Ok; from the first it does not, each is marked and skipped.
            string shortOf = null;
            var running = new int[totals.Length];
            for (int k = 0; k < pieces.Count; k++)
            {
                var piece = pieces[k];
                if (!WallPieces.Lays(piece.Status)) continue;
                World.AddPieceCost(piece, running);
                for (int i = 0; i < running.Length; i++)
                    if (World.ShortOf(running, i))
                    {
                        shortOf = shortOf ?? "not_enough_" + Content.Tables.Items[i];
                        piece.Status = WallPieceStatus.Blocked;
                        piece.Reason = "not_enough_" + Content.Tables.Items[i];
                        pieces[k] = piece;
                        break;
                    }
            }
            // 18 Nov, rules 47 (his gate into Ironbound came out one piece and a wall): a gate drawn on its own is laid whole or not at all.
            if (World.Rules >= World.RulesWholeGate && Content.Tables.Walls[kind].FixedLength > 0)
            {
                string gateWhy = null;
                foreach (var p in pieces) if (p.Status == WallPieceStatus.Blocked) { gateWhy = p.Reason; break; }
                if (gateWhy != null)
                    for (int k = 0; k < pieces.Count; k++)
                    {
                        var piece = pieces[k];
                        if (!WallPieces.Lays(piece.Status)) continue;
                        piece.Status = WallPieceStatus.Blocked;
                        piece.Reason = gateWhy;
                        pieces[k] = piece;
                    }
            }
            int toLay = 0;
            int upgraded = 0;
            foreach (var p in pieces) { if (WallPieces.Lays(p.Status)) toLay++; if (p.Status == WallPieceStatus.Upgrade) upgraded++; }
            if (toLay == 0) return new Result(false, shortOf ?? why ?? Reasons.Blocked) { Plan = pieces, Cost = cost, Pays = shortOf == null && cost.Count > 0 ? PaysForTotals(totals) : null };
            // The line lays what it can: the price is the pieces laid.
            World.PlanCost(pieces, totals);
            cost = new Dictionary<string, int>();
            for (int i = 0; i < totals.Length; i++) if (totals[i] > 0) cost[Content.Tables.Items[i]] = totals[i];
            var pays = PaysForTotals(totals);
            if (!apply) return new Result(true, null) { Plan = pieces, Cost = cost, Upgraded = upgraded, Pays = pays };
            int first = 0;
            foreach (var p in pieces)
            {
                if (!WallPieces.Lays(p.Status)) continue; // skipped buildings and walls lay nothing
                int wid = p.ReplacesWall != 0 ? ReplaceWallEdge(p) : LayWall(p);
                World.StartFrame(wid, events);
                if (first == 0) first = wid;
            }
            return new Result(true, null, null, first) { Plan = pieces, Cost = cost, Upgraded = upgraded, Pays = pays };
        }

        /// <summary>
        /// What a sum of items (by item index) takes from the pile now: Cost stays the price, Pays splits its wood into the wood the pile has and the
        /// planks standing in for the rest (8 Nov evening), so a panel reads "20 wood (8 from planks)" from the sim.
        /// </summary>
        Dictionary<string, int> PaysForTotals(int[] totals)
        {
            var d = new Dictionary<string, int>();
            var add = new int[totals.Length];
            for (int i = 0; i < totals.Length; i++)
            {
                int refined = World.RefinedOf(i);
                if (refined < 0 || totals[i] <= 0) continue;
                int missing = totals[i] - Math.Min(totals[i], World.PileOf(i));
                int stand = Math.Max(0, Math.Min((missing + World.StandInRate - 1) / World.StandInRate, World.PileOf(refined) - totals[refined]));
                if (stand <= 0) continue;
                add[i] -= totals[i] - Math.Min(totals[i], World.PileOf(i));
                add[refined] += stand;
            }
            for (int i = 0; i < totals.Length; i++)
            {
                int n = totals[i] + add[i];
                if (n > 0) d[Content.Tables.Items[i]] = n;
            }
            return d;
        }

        int LayWall(WallPiece p)
        {
            int wid = World.AddWall(p.Kind, p.From, p.To);
            var pc = World.WallCost(p.Kind, p.From, p.To, out float scale);
            World.Pay(pc, scale, wid, (p.From + p.To) * 0.5f);
            return wid;
        }

        /// <summary>A gate takes the wall's place at the price less the wall's, whole; stronger wall on a weaker one: the full price, the health share kept, and the old kind remembered.</summary>
        int ReplaceWallEdge(WallPiece p)
        {
            var price = new int[Content.Tables.Items.Count];
            World.AddPieceCost(p, price);
            World.Walls.TryResolve(p.ReplacesWall, out int old);
            int oldKind = World.Walls.items[old].Kind;
            int wid;
            if (p.Gate && p.Status != WallPieceStatus.Upgrade) { World.Remove(p.ReplacesWall, false, events); wid = World.AddWall(p.Kind, p.From, p.To); }
            else
            {
                wid = World.SwapWall(p.ReplacesWall, p.Kind);
                World.Walls.TryResolve(wid, out int made);
                World.Walls.items[made].UpgradedFrom = oldKind;
            }
            for (int i = 0; i < price.Length; i++)
                if (price[i] > 0 && i != Content.Wood) World.AddToPile(i, -price[i], wid, (p.From + p.To) * 0.5f);
            if (Content.Wood >= 0 && price[Content.Wood] > 0) World.PayWood(price[Content.Wood], wid, (p.From + p.To) * 0.5f);
            return wid;
        }

        Result DoUndoWallUpgrade(UndoWallUpgrade c, bool apply)
        {
            if (!World.Walls.TryResolve(c.Id, out int s) || World.Walls.items[s].UpgradedFrom < 0) return Result.Fail(Reasons.NoTarget);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (!apply) return Result.Success;
            ref readonly Wall w = ref World.Walls.items[s];
            var paid = World.WallCost(w.Kind, w.From, w.To, out float scale);
            var at = (w.From + w.To) * 0.5f;
            var before = World.Pile.ToArray();
            int id = World.SwapWall(c.Id, w.UpgradedFrom);
            World.Refund(paid, scale, id, at);
            var refund = new Dictionary<string, int>();
            var after = World.Pile;
            for (int i = 0; i < after.Length; i++)
                if (after[i] != before[i]) refund[Content.Tables.Items[i]] = after[i] - before[i];
            return new Result(true, null, refund, id);
        }

        Result DoRemoveBeltRun(RemoveBeltRun c, bool apply)
        {
            if (Ids.Kind(c.Id) != Ids.KindBelt || !World.BeltPieces.TryResolve(c.Id, out int first)) return Result.Fail(Reasons.NoTarget);
            if (!InBuildCircle(World.BeltPieces.items[first].Pos)) return Result.Fail(FarWhy(World.BeltPieces.items[first].Pos));
            if (!apply) return Result.Success;
            // Walk both ways along tiles that hand on to each other. A fork, a building or a side join ends the run. 14 Nov (design: "nor any belt
            // on another line"): by the pieces' own ways in and out (World.BeltRun), so a belt joining on the side stays; the walk was by links before
            // and took a side joiner with it.
            var run = new List<int>();
            World.BeltRun(c.Id, run);
            var before = World.Pile.ToArray();
            var ids = new List<int>();
            bool allComingDown = true;
            foreach (int tile in run)
            {
                if (!World.BeltPieces.TryResolve(tile, out int slot)) continue;
                if (!InBuildCircle(World.BeltPieces.items[slot].Pos)) continue; // the run goes on past the circle: that part stays
                ids.Add(tile);
                allComingDown &= World.ComingDown(tile);
            }
            // 12 Nov: a run already all coming down is refused (already_coming_down); on a run partly coming down it takes the rest too.
            if (ids.Count > 0 && allComingDown) return Result.Fail(Reasons.AlreadyComingDown);
            foreach (int id in ids) if (!World.ComingDown(id)) TakeDown(id);
            var refund = new Dictionary<string, int>();
            var after = World.Pile;
            for (int i = 0; i < after.Length; i++)
                if (after[i] != before[i]) refund[Content.Tables.Items[i]] = after[i] - before[i];
            return new Result(true, null, refund);
        }

        Result DoRemove(Remove c, bool apply)
        {
            c = c with { Id = World.TopPiece(c.Id) }; // on a crossed tile the bridge goes first, the belt below on the next call
            int kind = Ids.Kind(c.Id);
            // 12 Nov (Yassine clicked Remove five times on a junction: start, cancel, start, cancel, start): a second Remove is refused, it never
            // cancels; the screen shows the thing coming down (State.TakeDownProgress), and Undo sends CancelTakeDown.
            if (World.ComingDown(c.Id)) return Result.Fail(Reasons.AlreadyComingDown);
            if (World.RuinOf(c.Id) is WallRuin ruin)   // 18 Nov, rules 40: a ruin is taken away, nothing back
            {
                var rm = (ruin.From + ruin.To) * 0.5f;
                if (!InBuildCircle(rm)) return Result.Fail(FarWhy(rm));
                if (apply) World.RemoveRuin(ruin.Id, events);
                return Result.Success;
            }
            if (kind == Ids.KindStatic)
            {
                if (!World.Nodes.TryResolve(c.Id, out int ns) || World.Nodes.items[ns].Kind < 0) return Result.Fail(Reasons.NoTarget);
                if (!World.Blocks(World.Nodes.items[ns].Kind)) return Result.Fail(Reasons.NotRemovable);
                if (!InBuildCircle(World.Nodes.items[ns].Pos)) return Result.Fail(FarWhy(World.Nodes.items[ns].Pos));
                if (apply)
                {
                    Content.NodeCutSeconds.TryGetValue(Content.Tables.NodeKinds[World.Nodes.items[ns].Kind], out float cut);
                    if (cut > 0) World.StartTakeDown(c.Id, cut, events);
                    else World.TakeDownNode(ns, events);
                }
                return new Result(true, null, new Dictionary<string, int>());
            }
            bool exists = kind switch
            {
                Ids.KindBuilding => World.Buildings.TryResolve(c.Id, out _),
                Ids.KindBelt => World.BeltPieces.TryResolve(c.Id, out _),
                Ids.KindSplitter => World.Splitters.TryResolve(c.Id, out _),
                Ids.KindWall => World.Walls.TryResolve(c.Id, out _),
                _ => false,
            };
            if (!exists) return Result.Fail(kind == Ids.KindEnemy || kind == Ids.KindUnit ? Reasons.NotRemovable : Reasons.NoTarget);
            if (kind == Ids.KindBuilding && World.Buildings.TryResolve(c.Id, out int bs))
            {
                ref readonly Building rb = ref World.Buildings.items[bs];
                if (rb.Protected) return Result.Fail(Reasons.NotRemovable);
                if (rb.LastHitTick > 0 && World.Tick - rb.LastHitTick < 3 * SimTime.TicksPerSecond) return Result.Fail(Reasons.UnderAttack);
            }
            if (World.PlaceOf(c.Id, out var at) && !InBuildCircle(at)) return Result.Fail(FarWhy(at));
            if (!apply) return Result.Success;
            var before = World.Pile.ToArray();
            TakeDown(c.Id);
            var refund = new Dictionary<string, int>();
            var after = World.Pile;
            for (int i = 0; i < after.Length; i++)
                if (after[i] != before[i]) refund[Content.Tables.Items[i]] = after[i] - before[i];
            return new Result(true, null, refund);
        }

        Result DoSetPaused(SetPaused c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.BuildingId, out int bs)) return Result.Fail(Reasons.NoTarget);
            ref var b = ref World.Buildings.items[bs];
            var role = Content.Tables.Buildings[b.Kind].Role;
            if (role != BuildingRole.Extractor && role != BuildingRole.Refiner && role != BuildingRole.Barracks && role != BuildingRole.Unloader) return Result.Fail(Reasons.CannotPause);
            if (b.Wrecked) return Result.Fail(Reasons.NoTarget);
            if (apply) b.Paused = c.Paused;
            return Result.Success;
        }

        Result DoSetTargetRule(SetTargetRule c, bool apply)
        {
            if ((byte)c.Rule > (byte)TargetRule.Nearest) return Result.Fail(Reasons.UnknownKind);
            var rule = (Hollowtide.Core.TargetRule)(byte)c.Rule;
            if (World.Buildings.TryResolve(c.Id, out int bs))
            {
                if (Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Tower) return Result.Fail(Reasons.NoTarget);
                if (apply) World.Buildings.items[bs].Rule = rule;
                return Result.Success;
            }
            if (World.Units.TryResolve(c.Id, out int us))
            {
                if (apply) World.Units.rule[us] = (byte)rule;
                return Result.Success;
            }
            return Result.Fail(Reasons.NoTarget);
        }

        Result DoRepairWall(RepairWall c, bool apply)
        {
            if (!World.Walls.TryResolve(c.Id, out int ws)) return Result.Fail(Reasons.NoTarget);
            ref Wall w = ref World.Walls.items[ws];
            var kind = Content.Tables.Walls[w.Kind];
            if (kind.RepairItem < 0) return Result.Fail(Reasons.NoTarget);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            float missingHp = w.MaxHp - w.Hp;
            if (missingHp <= 0) return Result.Fail(Reasons.NotDamaged);
            if (World.Rules >= World.RulesWalkToBuild && !InBuildCircle((w.From + w.To) * 0.5f)) return Result.Fail(FarWhy((w.From + w.To) * 0.5f));   // 17 Nov: a repair is building
            int need = (int)Math.Ceiling(missingHp / Math.Max(1f, kind.RepairPerItem));
            string item = Content.Tables.Items[kind.RepairItem];
            var cost = new Dictionary<string, int> { [item] = need };
            bool wood = kind.RepairItem == Content.Wood;
            int have = wood ? World.PileOf(kind.RepairItem) + (plankItem >= 0 ? World.PileOf(plankItem) * World.StandInRate : 0) : World.PileOf(kind.RepairItem);
            int lacks = need - have;
            if (lacks > 0) return new Result(false, "not_enough_" + item) { Missing = new Dictionary<string, int> { [item] = lacks }, Cost = cost };
            var repairTotals = new int[Content.Tables.Items.Count];
            repairTotals[kind.RepairItem] = need;
            var repairPays = PaysForTotals(repairTotals);
            if (!apply) return new Result(true, null) { Cost = cost, Pays = repairPays };
            var mid = (w.From + w.To) * 0.5f;
            if (wood) World.PayWood(need, w.Id, mid); else World.AddToPile(kind.RepairItem, -need, w.Id, mid);
            w.Hp = w.MaxHp;
            events.Add((int)EventType.WallRepaired, w.Id, w.Kind, 0, missingHp, mid);
            return new Result(true, null) { Cost = cost, Pays = repairPays };
        }

        Result DoSetUnloaderItem(SetUnloaderItem c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int bs) || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Unloader) return Result.Fail(Reasons.NoTarget);
            if (c.Item < -1 || c.Item >= Content.Tables.Items.Count || (c.Item >= 0 && c.Item == Content.Tables.RetiredItem && World.Rules >= World.RulesOneWood)) return Result.Fail(Reasons.WrongItem);
            if (apply) World.Buildings.items[bs].UnloaderItem = c.Item;
            return Result.Success;
        }

        Result DoSetRally(SetRally c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.BarracksId, out int bs) || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Barracks)
                return Result.Fail(Reasons.NoTarget);
            if (!World.Grid.InMap(c.Pos)) return Result.Fail(Reasons.Blocked);
            if (apply) World.Buildings.items[bs].Rally = c.Pos;
            return Result.Success;
        }

        Result DoHeroMove(HeroMove c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!apply) return Result.Success;
            // Into the fog, onto rock, water or a wall, or behind a mountain: he walks to the closest point he can reach and stops there.
            var g = World.Grid;
            var want = new Vec2(Math.Max(g.Origin.x + 0.01f, Math.Min(g.Origin.x + g.WorldWidth - 0.01f, c.Pos.x)), Math.Max(g.Origin.y + 0.01f, Math.Min(g.Origin.y + g.WorldHeight - 0.01f, c.Pos.y)));
            task = HeroTask.Move;
            taskPos = World.ClosestReachable(heroPos, want);
            Order(taskPos);
            State?.Refresh(); // the click marker can read MoveTarget at once
            return Result.Success;
        }

        Result DoHeroGather(HeroGather c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!World.Nodes.TryResolve(c.NodeId, out int ns) || World.Nodes.items[ns].Kind < 0) return Result.Fail(Reasons.NotANode);
            ref readonly Node n = ref World.Nodes.Get(ns);
            if (!World.ItemOpen(n.Item)) return Result.Fail(Reasons.LockedAt(Content.Tables.ItemLevel[n.Item]));
            if (n.OccupiedBy != 0 && World.Buildings.TryResolve(n.OccupiedBy, out _)) return Result.Fail(Reasons.Occupied);
            int gs = SlotFor(n.Item);
            if (gs < 0 || slotCount[gs] >= HeroStackMax) return Result.Fail(Reasons.StackFull);
            if (n.Remaining < 1f) return Result.Fail(Reasons.NothingLeft);
            if (!apply) return Result.Success;
            task = HeroTask.Gather;
            taskTarget = ns;
            taskTimer = 0;
            taskPos = World.ClosestReachable(heroPos, Approach(n.Pos, n.Radius)); // beside the tree, not inside its blocked cell
            Order(taskPos);
            return Result.Success;
        }

        Result DoHeroLoad(HeroLoad c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!World.Buildings.TryResolve(c.StorehouseId, out int bs) || World.Buildings.items[bs].Wrecked || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Storehouse)
                return Result.Fail(Reasons.NotAStorehouse);
            if (World.Buildings.items[bs].Rising) return Result.Fail(Reasons.Busy);
            int item = Content.Tables.Items.Find(c.Item);
            if (item < 0 || (item == Content.Tables.RetiredItem && World.Rules >= World.RulesOneWood)) return Result.Fail(Reasons.UnknownKind);
            if (!World.ItemOpen(item)) return Result.Fail(Reasons.LockedAt(Content.Tables.ItemLevel[item]));
            int ls = SlotFor(item);
            if (ls < 0 || slotCount[ls] >= HeroStackMax) return Result.Fail(Reasons.StackFull);
            if (World.PileOf(item) <= 0) return Result.Fail("not_enough_" + c.Item);
            if (!apply) return Result.Success;
            ref readonly Building b = ref World.Buildings.Get(bs);
            task = HeroTask.Load;
            taskTarget = b.Id;
            taskItem = item;
            taskTimer = 0;
            taskPos = Approach(b.Pos, b.Half);
            Order(taskPos);
            return Result.Success;
        }

        Result DoHeroUnload(HeroUnload c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (World.Walls.TryResolve(c.TargetId, out int wsl))
            {
                // Mending a wall by hand: only its own material, and only while it is damaged.
                if (Carried <= 0) return Result.Fail(Reasons.StackEmpty);
                ref readonly Wall w = ref World.Walls.Get(wsl);
                if (w.Rising) return Result.Fail(Reasons.Busy);
                if (SlotHolding(Content.Tables.Walls[w.Kind].RepairItem) < 0) return Result.Fail(Reasons.WrongItem);
                if (w.Hp >= w.MaxHp) return Result.Fail(Reasons.NotDamaged);
                if (!apply) return Result.Success;
                task = HeroTask.Unload;
                taskTarget = w.Id;
                taskTimer = 0;
                var mid = (w.From + w.To) * 0.5f;
                taskPos = Approach(mid, 0.5f);
                Order(taskPos);
                return Result.Success;
            }
            if (!World.Buildings.TryResolve(c.TargetId, out int bs)) return Result.Fail(Reasons.NoTarget);
            if (Carried <= 0) return Result.Fail(Reasons.StackEmpty);
            ref readonly Building b = ref World.Buildings.Get(bs);
            if (b.Rising) return Result.Fail(Reasons.Busy);
            var role = Content.Tables.Buildings[b.Kind].Role;
            bool takesKind = false, room = false;
            int needsLevel = 0;
            for (int si = 0; si < 2; si++)
            {
                if (slotCount[si] <= 0) continue;
                int it = slotItem[si];
                bool kindTakes = role switch
                {
                    BuildingRole.Tower => Content.Tables.Buildings[b.Kind].FeedByItem[it] != null,
                    BuildingRole.Refiner or BuildingRole.Barracks => RecipesUse(b.Kind, it),
                    BuildingRole.Storehouse => true,
                    BuildingRole.Sink => World.Accepts(b, it),
                    _ => false,
                };
                if (!kindTakes) continue;
                int level = LevelToTake(b, it);
                if (level > 0) { needsLevel = needsLevel == 0 ? level : Math.Min(needsLevel, level); continue; }
                takesKind = true;
                room |= World.Accepts(b, it);
            }
            if (!takesKind) return Result.Fail(needsLevel > 0 ? Reasons.LockedAt(needsLevel) : Reasons.WrongItem);
            if (!room) return Result.Fail(Reasons.TargetFull);
            if (!apply) return Result.Success;
            task = HeroTask.Unload;
            taskTarget = b.Id;
            taskTimer = 0;
            taskPos = Approach(b.Pos, b.Half);
            Order(taskPos);
            return Result.Success;
        }

        /// <summary>Levelling is a choice: the whole bill leaves the pile at once, or nothing does and Missing says what lacks.</summary>
        Result GrowByBill(bool apply)
        {
            if (hearthfireLevel >= Content.HearthfireLevels.Count) return Result.Fail(Reasons.MaxLevel);
            Dictionary<string, int> missing = null;
            string first = null;
            int billPlanks = 0;
            foreach (var (item, count) in CoreBill) if (item == plankItem) billPlanks += count;
            foreach (var (item, count) in CoreBill)
            {
                int have = item == Content.Wood && plankItem >= 0 ? World.PileOf(item) + Math.Max(0, World.PileOf(plankItem) - billPlanks) * World.StandInRate : item < 0 ? 0 : World.PileOf(item);
                int lacks = item < 0 ? 0 : count - have;
                if (lacks <= 0) continue;
                missing = missing ?? new Dictionary<string, int>();
                missing[Content.Tables.Items[item]] = lacks;
                first = first ?? "not_enough_" + Content.Tables.Items[item];
            }
            if (missing != null) return new Result(false, first) { Missing = missing };
            if (!apply) return Result.Success;
            foreach (var (item, count) in CoreBill)
                if (item >= 0 && item != Content.Wood) World.AddToPile(item, -count, hearthfireId, Map.Hearthfire);
            foreach (var (item, count) in CoreBill)
                if (item >= 0 && item == Content.Wood) World.PayWood(count, hearthfireId, Map.Hearthfire);
            hearthfireLevel++;
            ApplyHearthfireLevel(silent: false);
            State.Refresh();
            return Result.Success;
        }

        /// <summary>The core level this building needs to take this item, 0 when it can now.</summary>
        int LevelToTake(in Building b, int item)
        {
            var k = Content.Tables.Buildings[b.Kind];
            if (k.Role == BuildingRole.Storehouse) return 0;
            int level = Content.Tables.ItemLevel[item];
            if (k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks)
            {
                level = int.MaxValue;
                foreach (var r in k.Recipes)
                {
                    if (!r.Uses(item)) continue;
                    int needs = 0;
                    foreach (int made in r.Out) needs = Math.Max(needs, Content.Tables.ItemLevel[made]);
                    level = Math.Min(level, needs);
                }
            }
            return LevelReached(level) ? 0 : level;
        }

        bool RecipesUse(int kind, int item)
        {
            foreach (var r in Content.Tables.Buildings[kind].Recipes) if (r.Uses(item)) return true;
            return false;
        }

        Result DoCallUnits(HeroCallUnits c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!apply) return Result.Success;
            var u = World.Units;
            float r2 = c.Radius * c.Radius;
            for (int s = 0; s < u.High; s++)
                if (u.IsAlive(s) && !u.special[s] && Vec2.DistSq(new Vec2(u.x[s], u.y[s]), heroPos) <= r2 && World.Joined(heroPos, new Vec2(u.x[s], u.y[s]))) u.following[s] = true; // 11 Nov night: his own floor only
            return Result.Success;
        }

        /// <summary>
        /// CallUnits (to == null) and MoveUnits. Each id answers for itself: no_target for an id that is no living unit or is the hero. Called: hero_dead
        /// for every unit while he is down. Moved: the place must be in the map and open ground (blocked), and each unit takes a spot of a small square
        /// round it, a metre apart in the order asked, falling back to the place itself where that spot is rock, water or woods.
        /// </summary>
        Result DoAttackTarget(AttackTarget c, bool apply)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            bool enemy = World.Enemies.TryResolve(c.EnemyId, out int es) && World.Enemies.hp[es] > 0;
            bool flies = enemy && Content.Tables.Enemies[World.Enemies.kind[es]].Flies;
            int taken = 0;
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    string why = enemy ? null : Reasons.NoTarget;
                    int us = -1, bs = -1;
                    bool hero = id == heroUnitId && id != 0;
                    if (why == null && hero && !HeroAlive) why = Reasons.HeroDead;
                    else if (why == null && u.TryResolve(id, out us) && u.hp[us] > 0 && (!u.special[us] || hero)) { if (flies && !u.hitsAir[us]) why = CannotHitAir; }
                    else if (why == null && World.Buildings.TryResolve(id, out bs) && Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role == BuildingRole.Tower && !World.Buildings.items[bs].Wrecked)
                    {
                        var tk = Content.Tables.Buildings[World.Buildings.items[bs].Kind];
                        if (flies ? !tk.HitsAir : !tk.HitsGround) why = CannotHitAir;
                    }
                    else if (why == null) why = Reasons.NoTarget;
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why != null) continue;
                    taken++;
                    if (!apply) continue;
                    if (bs >= 0) { World.Buildings.items[bs].Focus = c.EnemyId; continue; }
                    if (hero) { task = HeroTask.None; steer = Vec2.Zero; }
                    World.OrderUnit(us, c.EnemyId, null);
                }
            var r = taken > 0 ? new Result(true, null) : Result.Fail(enemy ? (answers.Count > 0 ? answers[0].Reason : Reasons.NoTarget) : Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }

        /// <summary>AttackTarget: a flyer asked of a unit or tower that only hits the ground.</summary>
        public const string CannotHitAir = "cannot_hit_air";

        Result DoGroupOrder(List<int> ids, Vec2? to, bool apply, bool attackMove = false)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>(ids == null ? 0 : ids.Count);
            string all = null;
            if (to == null && !HeroAlive) all = Reasons.HeroDead;
            // 14 Nov evening (Yassine: "Units can't walk on the lake" in winter): the target was checked as if lakes never froze, so a spot on the
            // ice was refused "blocked". From level 9 the ice is ground for this check too, as for every walk.
            bool ice = World.Rules >= World.RulesRouterFlow && World.LakesFrozen;
            if (to != null && (!World.Grid.InMap(to.Value) || World.Grid.Solid(World.Grid.CellOf(to.Value), ice))) all = Reasons.Blocked;
            int taken = 0;
            int side = ids == null ? 1 : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(ids.Count)));
            if (ids != null)
                for (int i = 0; i < ids.Count; i++)
                {
                    int id = ids[i];
                    string why = all;
                    // The hero walks with a moved group (10 Nov); he never follows himself.
                    bool hero = to != null && id == heroUnitId && id != 0;
                    if (hero) { if (why == null && !HeroAlive) why = Reasons.HeroDead; }
                    else if (!u.TryResolve(id, out int ss) || u.hp[ss] <= 0 || u.special[ss]) why = Reasons.NoTarget;
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why != null) continue;
                    taken++;
                    if (!apply) continue;
                    u.TryResolve(id, out int s);
                    if (to == null) { World.OrderUnit(s, 0, null); u.following[s] = true; continue; }
                    int k = taken - 1;
                    var spot = new Vec2(to.Value.x + (k % side - (side - 1) * 0.5f), to.Value.y + (k / side - (side - 1) * 0.5f));
                    if (!World.Grid.InMap(spot) || World.Grid.Solid(World.Grid.CellOf(spot), ice)) spot = to.Value;
                    if (hero)
                    {
                        steer = Vec2.Zero;
                        DoHeroMove(new HeroMove(spot), true);
                        if (attackMove) { task = HeroTask.None; World.OrderUnit(s, 0, taskPos); }
                        else World.OrderUnit(s, 0, null);
                        continue;
                    }
                    World.OrderUnit(s, 0, attackMove ? spot : (Vec2?)null);
                    u.orderX[s] = spot.x; u.orderY[s] = spot.y;
                }
            var r = taken > 0 ? new Result(true, null) : Result.Fail(all ?? Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }

        /// <summary>12 Nov (ui's ghost ring): a tower kind's reach now, its own range plus the ember tree's; 0 for an unknown kind or one that does not shoot.</summary>
        public float GhostRange(string kind)
        {
            int k = Content.Tables.FindBuilding(kind);
            return k < 0 || Content.Tables.Buildings[k].Role != BuildingRole.Tower ? 0 : Content.Tables.Buildings[k].Range + World.TowerRangeAdd;
        }

        /// <summary>12 Nov (ui's build bar): what a building kind costs now, whether the pile pays it and what it lacks. Null for an unknown kind.</summary>
        public BuildBill Bill(string kind)
        {
            int k = Content.Tables.FindBuilding(kind);
            if (k < 0) return null;
            var cost = Content.Tables.Buildings[k].Cost;
            return new BuildBill { Short = World.MissingReason(cost), Pays = PaysFor(cost), Missing = World.MissingOf(cost) };
        }

        /// <summary>
        /// 12 Nov (ui's rows and stamps): for buildings placed one after another, which the pile still pays, in order: null where it pays, the
        /// short reason where it runs out (the later ones are judged on what is left). Only the pile: each spot is still for Check.
        /// </summary>
        public List<string> PaysInOrder(IReadOnlyList<string> kinds)
        {
            var owed = new int[Content.Tables.Items.Count];
            var answers = new List<string>();
            foreach (var kind in kinds)
            {
                int k = Content.Tables.FindBuilding(kind);
                answers.Add(k < 0 ? Reasons.UnknownKind : World.MissingReasonAfter(Content.Tables.Buildings[k].Cost, 1f, owed));
            }
            return answers;
        }

        /// <summary>The price itself, item name to count, whatever the pile holds and wherever the hero stands (15 Nov: a too_far answer still carries it).</summary>
        Dictionary<string, int> PriceOf(Cost c, float scale = 1f)
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < c.Items.Length; i++)
            {
                int n = Cost.Charge(c.Counts[i], scale);
                if (n <= 0) continue;
                string name = Content.Tables.Items[c.Items[i]];
                d[name] = (d.TryGetValue(name, out int had) ? had : 0) + n;
            }
            return d;
        }

        /// <summary>What a cost takes from the pile now, item name to count: a raw line (wood, stone) split into the raw the pile has and the refined that stands in for the rest (11 Nov: one refined pays two raw).</summary>
        Dictionary<string, int> PaysFor(Cost c, float scale = 1f)
        {
            var d = new Dictionary<string, int>();
            void Add(int item, int n) { if (n <= 0) return; string name = Content.Tables.Items[item]; d[name] = (d.TryGetValue(name, out int had) ? had : 0) + n; }
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i], n = Cost.Charge(c.Counts[i], scale);
                int refined = World.RefinedOf(item), stand = refined >= 0 ? World.StandInFor(c, item, scale) : 0;
                if (stand > 0) { Add(item, Math.Min(n, World.PileOf(item))); Add(refined, stand); }
                else Add(item, n);
            }
            return d;
        }

        /// <summary>Buildings of this kind on the map: standing, rising or a ruin.</summary>
        int CountOf(int kind)
        {
            int n = 0;
            for (int s = 0; s < World.Buildings.High; s++) if (World.Buildings.IsAlive(s) && World.Buildings.items[s].Kind == kind) n++;
            return n;
        }

        static int Rotation(int r) => ((r % 360) + 360) % 360 / 90 * 90;
    }
}
