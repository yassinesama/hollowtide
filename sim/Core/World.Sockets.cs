using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Sockets: the points on a building's sides where one belt may end (an input) or start (an output), and the belt router.
    public sealed partial class World
    {
        /// <summary>The input sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int InSidesOf(int kind) => InSidesFor(Tables.Buildings[kind]);

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int OutSidesOf(int kind) => OutSidesFor(Tables.Buildings[kind]);

        /// <summary>The input sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row alone.</summary>
        public static int InSidesFor(BuildingKind k)
        {
            if (k.InSides >= 0) return k.InSides;
            switch (k.Role)
            {
                // Front and back in, both flanks out. A recipe of two items (wood and iron) needs two belts, since one mixed belt jams
                // once one hopper is full; two outputs feed two towers without a splitter.
                case BuildingRole.Refiner: return Sides.North | Sides.South;
                case BuildingRole.Extractor: return 0;
                case BuildingRole.Tower: case BuildingRole.Storehouse: case BuildingRole.Barracks: case BuildingRole.Sink: case BuildingRole.Merge:
                    return Sides.All; // any side
                default: return 0;
            }
        }

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row alone.</summary>
        public static int OutSidesFor(BuildingKind k)
        {
            if (k.OutSides >= 0) return k.OutSides;
            if (k.Role == BuildingRole.Refiner) return Sides.East | Sides.West;
            return k.Role == BuildingRole.Extractor ? Sides.South : 0;
        }

        /// <summary>The middle of one side (0 north, 1 east, 2 south, 3 west) of a square of this half size.</summary>
        public static Vec2 SidePoint(Vec2 pos, float half, int side)
        {
            switch (side)
            {
                case 0: return new Vec2(pos.x, pos.y + half);
                case 1: return new Vec2(pos.x + half, pos.y);
                case 2: return new Vec2(pos.x, pos.y - half);
                default: return new Vec2(pos.x - half, pos.y);
            }
        }

        /// <summary>Fills the list with the building's sockets: inputs first, then outputs, each side in order north, east, south, west.</summary>
        public void SocketsOf(int slot, List<Socket> into)
        {
            into.Clear();
            ref readonly Building b = ref Buildings.items[slot];
            int ins = Sides.Rotate(InSidesOf(b.Kind), b.Rotation), outs = Sides.Rotate(OutSidesOf(b.Kind), b.Rotation);
            for (int pass = 0; pass < 2; pass++)
                for (int side = 0; side < 4; side++)
                {
                    bool input = pass == 0;
                    if (((input ? ins : outs) & (1 << side)) == 0) continue;
                    var p = SidePoint(b.Pos, b.Half, side);
                    into.Add(new Socket { Pos = p, Side = side, In = input, Free = !SocketUsed(p, input) });
                }
        }

        /// <summary>How close a belt end must be to a socket to take it.</summary>
        public const float SocketTaken = 0.3f;

        /// <summary>A belt already ends at this input point (or starts at this output point).</summary>
        bool SocketUsed(Vec2 p, bool input)
        {
            // Belt ends sit exactly on their socket (placing snaps them), and a 1 m building's sockets are only 0.7 m apart: a tight reach.
            float r2 = SocketTaken * SocketTaken;
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                var at = input ? q.To : q.From;
                if (Vec2.DistSq(at, p) > r2) continue;
                // A corner of a longer belt passing by does not take the socket: only a real end does.
                bool corner = false;
                for (int o = 0; o < BeltPieces.High && !corner; o++)
                    if (o != s && BeltPieces.IsAlive(o) && Vec2.DistSq(input ? BeltPieces.items[o].From : BeltPieces.items[o].To, at) <= 0.0025f) corner = true;
                if (!corner) return true;
            }
            return false;
        }

        /// <summary>The side of the building's input (or output) socket within reach of p, or -1. With requireFree, a used socket does not count.</summary>
        int SocketAt(int slot, Vec2 p, bool input, bool requireFree)
        {
            ref readonly Building b = ref Buildings.items[slot];
            int bits = Sides.Rotate(input ? InSidesOf(b.Kind) : OutSidesOf(b.Kind), b.Rotation);
            float best = SnapTolerance * SnapTolerance;
            int found = -1;
            for (int side = 0; side < 4; side++)
            {
                if ((bits & (1 << side)) == 0) continue;
                var sp = SidePoint(b.Pos, b.Half, side);
                float d = Vec2.DistSq(sp, p);
                if (d > best) continue;
                if (requireFree && SocketUsed(sp, input)) continue;
                best = d; found = side;
            }
            return found;
        }

        /// <summary>
        /// The socket nearest to p within SnapTolerance, over every building: an input (a belt end) or an output (a belt start).
        /// With requireFree, sockets another belt already uses do not count. False when there is none.
        /// </summary>
        public bool NearestSocket(Vec2 p, bool input, bool requireFree, out int slot, out int side, out Vec2 pos)
        {
            slot = -1; side = -1; pos = p;
            float best = SnapTolerance * SnapTolerance;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (!InExpandedRect(p, b, SnapTolerance)) continue;
                if (input ? !TakesInput(b.Kind) : !GivesOutput(b.Kind)) continue;
                int bits = Sides.Rotate(input ? InSidesOf(b.Kind) : OutSidesOf(b.Kind), b.Rotation);
                for (int sd = 0; sd < 4; sd++)
                {
                    if ((bits & (1 << sd)) == 0) continue;
                    var sp = SidePoint(b.Pos, b.Half, sd);
                    float d = Vec2.DistSq(sp, p);
                    if (d > best) continue;
                    if (requireFree && SocketUsed(sp, input)) continue;
                    best = d; slot = s; side = sd; pos = sp;
                }
            }
            return slot >= 0;
        }

        /// <summary>How close a belt end must be to a fork's point to be linked to it (placing a belt snaps ends exactly onto forks).</summary>
        public const float ForkReach = 0.3f;

        /// <summary>
        /// The belt point nearest to p within reach: each piece's ends and every metre along it from its start (so half metre points
        /// next to a 3 m building count too). False when no belt passes that close.
        /// </summary>
        public bool NearestBeltPoint(Vec2 p, float reach, out Vec2 at)
        {
            at = p;
            float best = reach * reach;
            bool found = false;
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (DistPointSegment(p, q.From, q.To) > reach) continue;
                var d = q.To - q.From;
                float len = Math.Abs(d.x) + Math.Abs(d.y);
                var step = len > 0.001f ? d * (1f / len) : Vec2.Zero;
                for (int k = 0; k <= (int)len + 1; k++)
                {
                    var c = k > len ? q.To : q.From + step * k;
                    float dd = Vec2.DistSq(c, p);
                    if (dd <= best) { best = dd; at = c; found = true; }
                }
            }
            return found;
        }

        readonly List<Socket> pressSockets = new List<Socket>();

        /// <summary>
        /// Where a small building of this kind and rotation (a merge) dropped near p would stand with its giving side pressed on another
        /// building's free taking socket, so it feeds it straight in: that centre, when within reach of p. False when there is none.
        /// </summary>
        public bool PressedAgainstInput(int kind, int rotation, Vec2 p, float reach, out Vec2 centre)
        {
            centre = p;
            int outs = Sides.Rotate(OutSidesOf(kind), rotation);
            float half = Tables.Buildings[kind].Size * 0.5f, best = reach * reach;
            bool found = false;
            for (int side = 0; side < 4; side++)
            {
                if ((outs & (1 << side)) == 0) continue;
                var n = side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
                for (int s = 0; s < Buildings.High; s++)
                {
                    if (!Buildings.IsAlive(s) || !TakesInput(Buildings.items[s].Kind)) continue;
                    SocketsOf(s, pressSockets);
                    foreach (var so in pressSockets)
                    {
                        if (!so.In || !so.Free || so.Side != (side + 2) % 4) continue; // its taking side must face our giving side
                        var c = so.Pos - n * half;
                        float d = Vec2.DistSq(c, p);
                        if (d <= best) { best = d; centre = c; found = true; }
                    }
                }
            }
            return found;
        }

        /// <summary>The fork at this point (within ForkReach), or -1.</summary>
        public int SplitterAt(Vec2 p)
        {
            for (int s = 0; s < Splitters.High; s++)
                if (Splitters.IsAlive(s) && Vec2.DistSq(Splitters.items[s].Pos, p) < ForkReach * ForkReach) return s;
            return -1;
        }

        /// <summary>The splitter nearest to p within SnapTolerance, or -1.</summary>
        public int NearestSplitter(Vec2 p)
        {
            int found = -1;
            float best = SnapTolerance * SnapTolerance;
            for (int s = 0; s < Splitters.High; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                float d = Vec2.DistSq(Splitters.items[s].Pos, p);
                if (d <= best) { best = d; found = s; }
            }
            return found;
        }

        /// <summary>
        /// A belt flows from what gives to what takes, whichever way it was drawn. True when the two ends say first and last are the wrong
        /// way round: more of them speak for the other direction. No word from either end, or a tie, keeps the order drawn.
        /// </summary>
        public bool BeltDrawnBackwards(Vec2 first, Vec2 last)
        {
            EndSays(first, out bool firstGives, out bool firstTakes);
            EndSays(last, out bool lastGives, out bool lastTakes);
            int along = (firstGives ? 1 : 0) + (lastTakes ? 1 : 0), against = (firstTakes ? 1 : 0) + (lastGives ? 1 : 0);
            return against > along;
        }

        /// <summary>
        /// What stands at a belt end, looked for in the order SnapBeltEnds uses. Gives: a fed fork, a belt's open end, a free output in
        /// reach. Takes: a belt's start, a free input in reach. A fork nothing feeds says nothing.
        /// </summary>
        void EndSays(Vec2 p, out bool gives, out bool takes)
        {
            gives = takes = false;
            int fork = SplitterAt(p);
            if (fork >= 0) { gives = ForkFed(fork); return; }
            bool open = false, arrives = false, starts = false, side = false;
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (Vec2.DistSq(q.To, p) <= 0.0025f) { arrives = true; open |= q.NextType == BeltNext.None; }
                else if (Vec2.DistSq(q.From, p) <= 0.0025f) starts = true;
                else if (DistPointSegment(p, q.From, q.To) <= 0.05f) side = true;
            }
            // A belt's side or a joint says nothing: a belt leaving it the other way stays a crossing, not a quiet side join.
            if (side || (starts && arrives)) return;
            if (starts) { takes = true; return; }
            if (arrives) { gives = open && BuildingAt(p, SocketTaken) < 0; return; } // pressed into a building is not open, even before the next tick links it
            fork = NearestSplitter(p);
            if (fork >= 0) { gives = ForkFed(fork); return; }
            gives = NearestSocket(p, false, true, out _, out _, out _);
            takes = NearestSocket(p, true, true, out _, out _, out _);
        }

        /// <summary>
        /// Something really feeds this fork: a building, a belt that does not come out of a dead fork, or the fork before it in a chain.
        /// The chain links alone do not tell: a belt out of a dead fork makes the next fork count as fed, and that one then lists the dead
        /// fork as its follower. Walks back up, also over a belt laid this tick; a loop feeds nothing.
        /// </summary>
        bool ForkFed(int fork, int depth = 0)
        {
            if (depth > 64) return false;
            for (int b = 0; b < Buildings.High; b++) if (Buildings.IsAlive(b) && Buildings.items[b].OutSplitter == fork) return true;
            int up = Splitters.items[fork].Up;
            if (up >= 0 && up != fork && ForkFed(up, depth + 1)) return true;
            var at = Splitters.items[fork].Pos;
            for (int s = 0; s < BeltPieces.High; s++)
                if (BeltPieces.IsAlive(s) && Vec2.DistSq(BeltPieces.items[s].To, at) <= 0.0025f && BeltFed(s, depth + 1)) return true;
            return false;
        }

        /// <summary>A belt piece is fed unless, going back up it, it comes out of a dead fork.</summary>
        bool BeltFed(int piece, int depth)
        {
            if (depth > 64) return false;
            var from = BeltPieces.items[piece].From;
            int fork = SplitterAt(from);
            if (fork >= 0) return ForkFed(fork, depth + 1);
            for (int s = 0; s < BeltPieces.High; s++)
                if (BeltPieces.IsAlive(s) && s != piece && Vec2.DistSq(BeltPieces.items[s].To, from) <= 0.0025f) return BeltFed(s, depth + 1);
            return true;
        }

        /// <summary>
        /// Puts a belt's ends exactly where they link: an end within reach of a fork goes onto the nearest fork, an end within reach of a
        /// free input socket goes onto the nearest one (a start likewise onto the nearest free output), and the last leg is turned to
        /// enter square to that side (one corner added when needed). An end that already joins another belt is left alone.
        /// </summary>
        public void SnapBeltEnds(List<Vec2> pts)
        {
            if (pts == null || pts.Count < 2) return;
            SnapEnd(pts, true);
            SnapEnd(pts, false);
        }

        void SnapEnd(List<Vec2> pts, bool atEnd)
        {
            int i = atEnd ? pts.Count - 1 : 0, j = atEnd ? pts.Count - 2 : 1;
            var p = pts[i];
            // Joining another belt end to end (a corner) or into its side: not a socket question.
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (Vec2.DistSq(atEnd ? q.From : q.To, p) <= 0.0025f || DistPointSegment(p, q.From, q.To) <= 0.05f) return;
            }
            int sp = NearestSplitter(p);
            if (sp >= 0) { pts[i] = Splitters.items[sp].Pos; Dedupe(pts, i, j); return; }
            if (!NearestSocket(p, atEnd, true, out int bs, out int side, out Vec2 sock)) return;
            pts[i] = sock;
            // Enter square to the side: the outward direction of that side.
            var n = side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
            var prev = pts[j];
            var d = prev - sock;
            bool onAxis = Math.Abs(n.x) > 0 ? Math.Abs(d.y) < 0.01f : Math.Abs(d.x) < 0.01f;
            bool alongEdge = Math.Abs(n.x) > 0 ? Math.Abs(d.x) < 0.01f : Math.Abs(d.y) < 0.01f;
            if (!onAxis && !alongEdge)
            {
                float outward = d.x * n.x + d.y * n.y;
                var across = d - n * outward;
                if (outward > 1.01f && across.Length <= 0.51f)
                {
                    // Coming straight at the side but half a metre off (a 3 m building's socket sits on a half metre):
                    // a small jog one metre out, so only the last metre runs on the half metre line.
                    var c2 = sock + n;
                    var c1 = c2 + across;
                    // In walking order: ... c1, c2, socket at the end; socket, c2, c1 ... at the start.
                    if (atEnd) { pts.Insert(i, c2); pts.Insert(i, c1); }
                    else { pts.Insert(1, c1); pts.Insert(1, c2); }
                }
                else
                {
                    // Out in front of the side: a corner on the socket's axis. Beside it: a corner on the edge line.
                    var corner = outward > 0.01f ? sock + n * outward : new Vec2(Math.Abs(n.x) > 0 ? sock.x : prev.x, Math.Abs(n.x) > 0 ? prev.y : sock.y);
                    pts.Insert(atEnd ? i : 1, corner);
                }
                if (!atEnd) { i = 0; j = 1; } else { i = pts.Count - 1; j = pts.Count - 2; }
            }
            Dedupe(pts, i, j);
        }

        /// <summary>Drops the neighbour of an end when the snap put them on the same point (keeping at least two points).</summary>
        static void Dedupe(List<Vec2> pts, int i, int j)
        {
            if (pts.Count > 2 && Vec2.DistSq(pts[i], pts[j]) < 0.0001f) pts.RemoveAt(j);
        }

        /// <summary>Whole metre points within reach of a socket and outside the building: where a belt may end or start for it.</summary>
        public static void LatticeNear(Vec2 socket, Vec2 center, float half, List<Vec2> into)
        {
            for (int x = (int)Math.Floor(socket.x); x <= (int)Math.Ceiling(socket.x); x++)
                for (int y = (int)Math.Floor(socket.y); y <= (int)Math.Ceiling(socket.y); y++)
                {
                    var p = new Vec2(x, y);
                    if (Vec2.DistSq(p, socket) > LinkTolerance * LinkTolerance) continue;
                    if (Math.Abs(x - center.x) < half - 0.05f && Math.Abs(y - center.y) < half - 0.05f) continue;
                    if (!into.Contains(p)) into.Add(p);
                }
        }

        readonly List<Socket> routeSockets = new List<Socket>();
        readonly List<Vec2> routeStarts = new List<Vec2>(), routeGoals = new List<Vec2>();
        readonly HashSet<int> routeIgnore = new HashSet<int>();

        /// <summary>The last RouteBelt or RouteBeltPoints answer runs from its second argument to its first (see BeltDrawnBackwards).</summary>
        public bool LastRouteReversed { get; private set; }

        /// <summary>
        /// The shortest belt from a free output of one building (or a splitter) to a free input of another (or a splitter), on whole metres,
        /// with as few turns as it can, round buildings, walls, water (unless frozen) and other belts. Null and a reason when there is none:
        /// no_output, no_input, no_route, or not_found for an id that is not a building or splitter. Read only.
        /// </summary>
        public List<Vec2> RouteBelt(int fromId, int toId, out string reason)
        {
            // Named the wrong way round: only the other way has an output and an input to link, so the belt runs that way.
            LastRouteReversed = false;
            routeStarts.Clear(); routeGoals.Clear(); routeStartDirs.Clear(); routeGoalDirs.Clear();
            if ((EndsOf(fromId, false, routeStarts, routeStartDirs) != null || EndsOf(toId, true, routeGoals, routeGoalDirs) != null))
            {
                routeStarts.Clear(); routeGoals.Clear(); routeStartDirs.Clear(); routeGoalDirs.Clear();
                if (EndsOf(toId, false, routeStarts, routeStartDirs) == null && EndsOf(fromId, true, routeGoals, routeGoalDirs) == null)
                {
                    int swap = fromId; fromId = toId; toId = swap;
                    LastRouteReversed = true;
                }
            }
            routeStarts.Clear(); routeGoals.Clear(); routeIgnore.Clear(); routeStartDirs.Clear(); routeGoalDirs.Clear();
            reason = EndsOf(fromId, false, routeStarts, routeStartDirs);
            if (reason != null) return null;
            reason = EndsOf(toId, true, routeGoals, routeGoalDirs);
            if (reason != null) return null;
            routeIgnore.Add(fromId); routeIgnore.Add(toId);
            // Out of the output square to its side and into the input square to its side; any way only when that is impossible.
            var path = RouteLattice(routeStarts, routeGoals, routeIgnore, Options.PlaceOnlyInRevealed, default, 0, routeStartDirs, routeGoalDirs)
                    ?? RouteLattice(routeStarts, routeGoals, routeIgnore, Options.PlaceOnlyInRevealed, default, 0);
            if (path == null) reason = "no_route";
            else SnapBeltEnds(path); // the ends sit exactly on the sockets, not a step short
            return path;
        }

        readonly List<Vec2> pointStarts = new List<Vec2>(), pointGoals = new List<Vec2>();
        readonly List<int> routeStartDirs = new List<int>(), routeGoalDirs = new List<int>(), pointStartDirs = new List<int>(), pointGoalDirs = new List<int>();

        /// <summary>The lattice direction (0 east, 1 north, 2 west, 3 south) pointing out of a side (0 north, 1 east, 2 south, 3 west).</summary>
        static int OutDir(int side) => side == 0 ? 1 : side == 1 ? 0 : side == 2 ? 3 : 2;
        readonly HashSet<int> pointIgnore = new HashSet<int>();

        /// <summary>
        /// The straightest belt from one point to another on whole metres (north, south, east, west, fewest bends), for a drag: either end
        /// may be open ground, or within reach of a free socket or a fork, then it ends exactly on it with the last leg square. Null and a
        /// reason when there is none: bad_shape (the same point), out_of_fog, rock, forest, blocked, cliff, no_route. Read only.
        /// </summary>
        public List<Vec2> RouteBeltPoints(Vec2 from, Vec2 to, out string reason)
        {
            LastRouteReversed = BeltDrawnBackwards(from, to);
            if (LastRouteReversed) { var swap = from; from = to; to = swap; }
            pointStarts.Clear(); pointGoals.Clear(); pointIgnore.Clear(); pointStartDirs.Clear(); pointGoalDirs.Clear();
            reason = PointEnd(from, false, pointStarts, pointStartDirs);
            if (reason != null) return null;
            reason = PointEnd(to, true, pointGoals, pointGoalDirs);
            if (reason != null) return null;
            if (pointStarts.Count == 1 && pointGoals.Count == 1 && Vec2.DistSq(pointStarts[0], pointGoals[0]) < 0.01f) { reason = "bad_shape"; return null; }
            var path = RouteLattice(pointStarts, pointGoals, pointIgnore, Options.PlaceOnlyInRevealed, default, 0, pointStartDirs, pointGoalDirs)
                    ?? RouteLattice(pointStarts, pointGoals, pointIgnore, Options.PlaceOnlyInRevealed, default, 0);
            if (path == null) { reason = "no_route"; return null; }
            SnapBeltEnds(path);
            return path;
        }

        /// <summary>The lattice points one end of a dragged belt may use: a fork's point, the points by a free socket, or the point itself.</summary>
        string PointEnd(Vec2 p, bool input, List<Vec2> into, List<int> dirs)
        {
            int sp = NearestSplitter(p);
            if (sp >= 0) { into.Add(Splitters.items[sp].Pos); dirs.Add(-1); pointIgnore.Add(Splitters.items[sp].Id); return null; }
            if (NearestSocket(p, input, true, out int bs, out int side, out Vec2 sock))
            {
                ref readonly Building b = ref Buildings.items[bs];
                LatticeNear(sock, b.Pos, b.Half, into);
                int d = input ? (OutDir(side) + 2) % 4 : OutDir(side);
                while (dirs.Count < into.Count) dirs.Add(d);
                pointIgnore.Add(b.Id);
                if (into.Count > 0) return null;
            }
            var q = new Vec2((float)Math.Floor(p.x + 0.5f), (float)Math.Floor(p.y + 0.5f));
            if (!Grid.InMap(q)) return "blocked";
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(q)) return "out_of_fog";
            int c = Grid.CellOf(q);
            if (!Buildable(c)) return Unbuildable(c);
            if (input && BuildingAt(q, 0.05f) >= 0) return "no_input";
            into.Add(q);
            dirs.Add(-1);
            return null;
        }

        string EndsOf(int id, bool input, List<Vec2> into, List<int> dirs)
        {
            if (Ids.Kind(id) == Ids.KindSplitter)
            {
                if (!Splitters.TryResolve(id, out int ss)) return "not_found";
                into.Add(Splitters.items[ss].Pos);
                dirs.Add(-1);
                return null;
            }
            if (!Buildings.TryResolve(id, out int bs)) return "not_found";
            ref readonly Building b = ref Buildings.items[bs];
            SocketsOf(bs, routeSockets);
            foreach (var so in routeSockets)
                if (so.In == input && so.Free)
                {
                    LatticeNear(so.Pos, b.Pos, b.Half, into);
                    int d = input ? (OutDir(so.Side) + 2) % 4 : OutDir(so.Side);
                    while (dirs.Count < into.Count) dirs.Add(d);
                }
            return into.Count == 0 ? (input ? "no_input" : "no_output") : null;
        }

        /// <summary>How many search steps one route may take (about 40 by 40 metres of open ground, four ways each).</summary>
        public const int RouteSearchLimit = 60000;

        /// <summary>
        /// The router underneath: from any start point to any goal point, both on whole metres. Ignored ids are free ground, except that
        /// a building's inside is never crossed. avoidHalf above 0 also keeps out of a square not built yet. Null when there is no way.
        /// </summary>
        public List<Vec2> RouteLattice(IReadOnlyList<Vec2> starts, IReadOnlyList<Vec2> goals, ICollection<int> ignore, bool revealedOnly, Vec2 avoidCenter, float avoidHalf,
            IReadOnlyList<int> startDirs = null, IReadOnlyList<int> goalDirs = null)
        {
            if (starts.Count == 0 || goals.Count == 0) return null;
            float lox = float.MaxValue, loy = float.MaxValue, hix = float.MinValue, hiy = float.MinValue;
            foreach (var p in starts) { lox = Math.Min(lox, p.x); loy = Math.Min(loy, p.y); hix = Math.Max(hix, p.x); hiy = Math.Max(hiy, p.y); }
            foreach (var p in goals) { lox = Math.Min(lox, p.x); loy = Math.Min(loy, p.y); hix = Math.Max(hix, p.x); hiy = Math.Max(hiy, p.y); }
            int minX = (int)Math.Floor(lox) - 25, maxX = (int)Math.Ceiling(hix) + 25, minY = (int)Math.Floor(loy) - 25, maxY = (int)Math.Ceiling(hiy) + 25;
            int w = maxX - minX + 1, h = maxY - minY + 1;
            // Each goal cell with the direction a belt must arrive moving in (square into a socket), or -1 for any.
            var goalCells = new Dictionary<int, int>();
            for (int gi = 0; gi < goals.Count; gi++)
            {
                var g = goals[gi];
                int gc = ((int)Math.Round(g.y) - minY) * w + ((int)Math.Round(g.x) - minX);
                int need = goalDirs != null && gi < goalDirs.Count ? goalDirs[gi] : -1;
                goalCells[gc] = goalCells.TryGetValue(gc, out int had) && had != need ? -1 : need;
            }
            int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
            var cost = new int[w * h * 4];
            for (int i = 0; i < cost.Length; i++) cost[i] = int.MaxValue;
            var prev = new int[w * h * 4];
            var open = new SortedSet<(int c, int state)>();
            for (int si = 0; si < starts.Count; si++)
            {
                var sp = starts[si];
                int cell = ((int)Math.Round(sp.y) - minY) * w + ((int)Math.Round(sp.x) - minX);
                int only = startDirs != null && si < startDirs.Count ? startDirs[si] : -1;
                for (int d = 0; d < 4; d++)
                {
                    if (only >= 0 && d != only) continue; // leave a socket square to its side
                    int state = cell * 4 + d;
                    if (cost[state] == 0) continue;
                    cost[state] = 0; prev[state] = -1;
                    open.Add((0, state));
                }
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
                int x = cell % w + minX, y = cell / w + minY;
                int nx = x + dx[dir], ny = y + dy[dir];
                if (nx < minX || ny < minY || nx > maxX || ny > maxY) continue;
                var a = new Vec2(x, y);
                var b = new Vec2(nx, ny);
                var mid = (a + b) * 0.5f;
                if (avoidHalf > 0 && Math.Abs(mid.x - avoidCenter.x) < avoidHalf - 0.05f && Math.Abs(mid.y - avoidCenter.y) < avoidHalf - 0.05f) continue;
                int ncell = (ny - minY) * w + (nx - minX);
                bool goal = goalCells.TryGetValue(ncell, out int needDir) && (needDir < 0 || needDir == dir);
                if (!StepFree(a, b, goal, ignore, revealedOnly)) continue;
                if (goal)
                {
                    var pts = new List<Vec2> { b };
                    for (int sidx = state; sidx >= 0; sidx = prev[sidx]) { int sc = sidx / 4; pts.Add(new Vec2(sc % w + minX, sc / w + minY)); }
                    pts.Reverse();
                    var clean = new List<Vec2> { pts[0] };
                    for (int k = 1; k + 1 < pts.Count; k++)
                    {
                        var p0 = clean[clean.Count - 1]; var p1 = pts[k]; var p2 = pts[k + 1];
                        bool straight = (Math.Abs(p0.x - p1.x) < 0.01f && Math.Abs(p1.x - p2.x) < 0.01f) || (Math.Abs(p0.y - p1.y) < 0.01f && Math.Abs(p1.y - p2.y) < 0.01f);
                        if (!straight) clean.Add(p1);
                    }
                    clean.Add(pts[pts.Count - 1]);
                    return clean;
                }
                for (int nd = 0; nd < 4; nd++)
                {
                    if (nd == (dir + 2) % 4) continue;
                    int nstate = ncell * 4 + nd;
                    int ncost = c + 1 + (nd == dir ? 0 : 4); // a turn costs like four metres: fewer corners
                    if (ncost < cost[nstate]) { cost[nstate] = ncost; prev[nstate] = state; open.Add((ncost, nstate)); }
                }
            }
            return null;
        }

        /// <summary>Can a one metre belt step from a to b be laid? At the goal, b may touch another belt (a join or a merge) or a splitter.</summary>
        bool StepFree(Vec2 a, Vec2 b, bool atGoal, ICollection<int> ignore, bool revealedOnly)
        {
            var mid = (a + b) * 0.5f;
            if (!Grid.InMap(a) || !Grid.InMap(b)) return false;
            if (revealedOnly && (!Fog.IsRevealed(mid) || !Fog.IsRevealed(b))) return false;
            if (!Buildable(Grid.CellOf(mid)) || !Buildable(Grid.CellOf(b))) return false;
            int ca = Grid.CellOf(a), cm = Grid.CellOf(mid), cb = Grid.CellOf(b);
            if (Grid.CliffBetween(ca, cm) || Grid.CliffBetween(cm, cb)) return false;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building bd = ref Buildings.items[s];
                float mx = Math.Abs(mid.x - bd.Pos.x), my = Math.Abs(mid.y - bd.Pos.y);
                if (ignore != null && ignore.Contains(bd.Id))
                {
                    if (mx < bd.Half - 0.05f && my < bd.Half - 0.05f) return false; // never through its inside
                    continue;
                }
                if (mx < bd.Half + 0.05f && my < bd.Half + 0.05f) return false;
                // Every point can become a corner, and a belt end within reach of another building's socket would feed it (or take from it).
                if (Math.Abs(b.x - bd.Pos.x) <= bd.Half + LinkTolerance + 0.05f && Math.Abs(b.y - bd.Pos.y) <= bd.Half + LinkTolerance + 0.05f) return false;
            }
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref readonly Wall wl = ref Walls.items[s];
                if (ignore != null && ignore.Contains(wl.Id)) continue;
                if (Tables.Walls[wl.Kind].BeltsCross) continue;
                if (DistPointSegment(mid, wl.From, wl.To) < 0.6f || DistPointSegment(b, wl.From, wl.To) < 0.5f) return false;
            }
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece bp = ref BeltPieces.items[s];
                if (DistPointSegment(mid, bp.From, bp.To) < 0.3f) return false;
                if (!atGoal && DistPointSegment(b, bp.From, bp.To) < 0.3f) return false;
            }
            for (int s = 0; s < Splitters.High; s++)
                if (Splitters.IsAlive(s) && !atGoal && Vec2.Dist(b, Splitters.items[s].Pos) < 0.4f) return false;
            return true;
        }
    }
}
