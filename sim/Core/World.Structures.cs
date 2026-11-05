using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Placing, removing and connecting buildings, belts, splitters and walls.
    // These run when a command arrives, not every tick, so they may allocate and may be slow-ish.
    public sealed partial class World
    {
        /// <summary>How close a belt end must be to a building edge, a splitter or another belt start to connect.</summary>
        public const float LinkTolerance = 0.55f;
        /// <summary>How far a belt end may be from a socket or a fork's point and still link: one grid step, so a belt drawn on the grid lands.</summary>
        public const float SnapTolerance = 1.0f; // belts sit on whole metres; this reaches an edge on a half metre (a map building not on the grid)

        // ----- buildings -----

        /// <summary>Null when the building can go there, otherwise the short reason. nodeSlot is the node an extractor sits on.</summary>
        public string CheckBuilding(int kind, Vec2 pos, out int nodeSlot)
        {
            nodeSlot = -1;
            lastInReach = 0;
            var k = Tables.Buildings[kind];
            float half = k.Size * 0.5f;
            var min = new Vec2(pos.x - half, pos.y - half);
            var max = new Vec2(pos.x + half, pos.y + half);
            if (!Grid.InMap(min) || !Grid.InMap(max)) return "blocked";
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(pos)) return "out_of_fog";

            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (b.Id == moveIgnore) continue; // the building being moved does not stand in its own way
                if (RectsOverlap(min, max, b.Min, b.Max)) return "blocked";
            }

            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                if (k.Role == BuildingRole.Extractor && k.Works(n.Kind) && Vec2.DistSq(pos, n.Pos) <= n.Radius * n.Radius)
                {
                    if (n.OccupiedBy != 0 && n.OccupiedBy != moveIgnore) return "blocked";
                    nodeSlot = s;
                }
            }
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s) || s == nodeSlot) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                // A camp in a dense grove may overlap the neighbouring trees of its own kind: that is how a cluster is cut down.
                if (nodeSlot >= 0 && n.Kind == Nodes.items[nodeSlot].Kind) continue;
                if (CircleRectOverlap(n.Pos, n.Radius, min, max)) return "blocked";
            }
            if (k.Role == BuildingRole.Extractor && k.WorkRadius > 0)
            {
                // Working a circle: the nearest node to its centre fixes the kind; it needs one of that kind with something left in reach.
                nodeSlot = CircleNode(pos, half, k.WorkRadius, -1, out int circleKind, out lastInReach, k);
                if (lastInReach == 0) return "no_node";
            }
            else if (k.Role == BuildingRole.Extractor && nodeSlot < 0) return "not_a_node";

            // Water and walls under the footprint.
            int x0 = Grid.CellX(min.x + 0.01f), x1 = Grid.CellX(max.x - 0.01f), y0 = Grid.CellY(min.y + 0.01f), y1 = Grid.CellY(max.y - 0.01f);
            int footLevel = Grid.level[y0 * Grid.Width + x0];
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (!Buildable(c)) return Unbuildable(c);
                    if (Grid.level[c] != footLevel) return "cliff"; // astride a cliff edge
                }
            // Walls: only one that runs through the inside blocks; a building may touch a wall or sit in the gap a wall left for it.
            var innerA = new Vec2(min.x + 0.05f, min.y + 0.05f);
            var innerB = new Vec2(max.x - 0.05f, max.y - 0.05f);
            for (int s = 0; s < Walls.High; s++)
                if (Walls.IsAlive(s) && ClipSegment(Walls.items[s].From, Walls.items[s].To, innerA, innerB, out _, out _)) return "blocked";

            // Belts may touch the edge but not run through the inside.
            var innerMin = new Vec2(min.x + 0.05f, min.y + 0.05f);
            var innerMax = new Vec2(max.x - 0.05f, max.y - 0.05f);
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece p = ref BeltPieces.items[s];
                if (onBeltAt.HasValue && DistPointSegment(onBeltAt.Value, p.From, p.To) < 0.05f) continue; // the belt a merge is dropped on
                if (SegmentHitsRect(p.From, p.To, innerMin, innerMax)) return "blocked";
            }
            return null;
        }

        /// <summary>Puts a building on the map without checks or payment (use CheckBuilding and Pay first). Returns its id.</summary>
        public int AddBuilding(int kind, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many buildings");
            var k = Tables.Buildings[kind];
            int items = Tables.Items.Count;
            Buildings.items[slot] = new Building
            {
                Id = id, Kind = kind, Pos = pos, Rotation = rotation,
                Hp = k.Hp, MaxHp = k.Hp, Half = k.Size * 0.5f,
                Stock = new int[items], Out = new int[items], Shots = new int[items],
                Ammo = -1, LastShotItem = -1, Recipe = -1, Rule = TargetRule.ClosestToGoal, Rally = pos,
                RateScale = 1f, OutPieces = new int[4], InPieces = new int[4], NodeSlot = nodeSlot, OutSplitter = -1, OutInto = -1, InFrom = new int[4], InForks = new int[4],
                FedDelivered = new float[FedBuckets], FedPossible = new float[FedBuckets],
                Protected = !k.Removable,
            };
            Buildings.items[slot].NodeKind = -1;
            if (k.Role == BuildingRole.Extractor && k.WorkRadius > 0 && nodeSlot >= 0)
            {
                // A camp put down in a grove: the trees under it are cleared away; it works the others in its circle.
                int nk = Nodes.items[nodeSlot].Kind;
                Buildings.items[slot].NodeKind = nk;
                float h = k.Size * 0.5f;
                if (Blocks(nk))
                    for (int s = 0; s < Nodes.High; s++)
                        if (Nodes.IsAlive(s) && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - pos.x) < h && Math.Abs(Nodes.items[s].Pos.y - pos.y) < h) Nodes.slots.Free(s);
            }
            else if (nodeSlot >= 0) Nodes.items[nodeSlot].OccupiedBy = id;
            StructureChanged();
            return id;
        }

        /// <summary>The nodes in reach found by the last CheckBuilding of an extractor working a circle (0 otherwise).</summary>
        public int lastInReach;

        /// <summary>
        /// For an extractor working a circle at pos: the nearest node with at least one left, of the given kind (or, with kind -1, of the
        /// kind of the node nearest the centre), within radius of the centre and not under the footprint (that one is cleared away).
        /// Returns its slot or -1; kind and the number of such nodes come out.
        /// </summary>
        int CircleNode(Vec2 pos, float half, float radius, int kind, out int nodeKind, out int inReach, BuildingKind works = null)
        {
            nodeKind = kind; inReach = 0;
            if (nodeKind < 0)
            {
                float bd = float.MaxValue;
                for (int s = 0; s < Nodes.High; s++)
                {
                    if (!Nodes.IsAlive(s) || Nodes.items[s].Kind < 0) continue;
                    if (works != null && !works.Works(Nodes.items[s].Kind)) continue; // a lumber camp only fixes on trees, a mine on rock
                    if (Nodes.items[s].Remaining < 1f) continue;
                    float d = Vec2.DistSq(Nodes.items[s].Pos, pos);
                    float reach = radius + Nodes.items[s].Radius;
                    if (d <= reach * reach && d < bd) { bd = d; nodeKind = Nodes.items[s].Kind; }
                }
                if (nodeKind < 0) return -1;
            }
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != nodeKind || n.Remaining < 1f) continue;
                // A tree under the footprint is cleared when the camp goes down; a rock seam under a drill is what it works.
                if (Blocks(n.Kind) && Math.Abs(n.Pos.x - pos.x) < half && Math.Abs(n.Pos.y - pos.y) < half) continue;
                // In reach when the circle touches the node's own edge, as drawn: a big rock counts once any of it is inside the ring.
                float d = Vec2.DistSq(n.Pos, pos);
                float reach = radius + n.Radius;
                if (d > reach * reach) continue;
                inReach++;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        /// <summary>While CheckMove runs: the building that counts as not there.</summary>
        int moveIgnore;

        /// <summary>
        /// Can this building stand at pos instead (turned to its new rotation)? The same checks as placing it, with its own old footprint
        /// counted free. not_movable for the base, wrecked for a ruin, no_target for an unknown id. Read only.
        /// </summary>
        public string CheckMove(int id, Vec2 pos, out int nodeSlot)
        {
            nodeSlot = -1;
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            ref readonly Building b = ref Buildings.items[s];
            if (b.Protected) return "not_movable";
            if (b.Wrecked) return "wrecked";
            moveIgnore = id;
            try { return CheckBuilding(b.Kind, pos, out nodeSlot); }
            finally { moveIgnore = 0; }
        }

        /// <summary>
        /// Moves a building (checked first): new place and rotation, everything inside it kept. Belts that touched its old sockets are
        /// cut there (they become open ends); an extractor leaves its old node for the new one.
        /// </summary>
        public void MoveBuilding(int id, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) && Nodes.items[b.NodeSlot].OccupiedBy == id) Nodes.items[b.NodeSlot].OccupiedBy = 0;
            b.Pos = pos;
            b.Rotation = rotation;
            b.Rally = pos;
            b.NodeSlot = nodeSlot;
            if (nodeSlot >= 0) Nodes.items[nodeSlot].OccupiedBy = id;
            StructureChanged();
        }

        // ----- belts -----

        /// <summary>Null when the polyline can be laid, otherwise the reason. Every segment must run straight east, west, north or south.</summary>
        public string CheckBelt(IReadOnlyList<Vec2> points, out float totalLength)
        {
            totalLength = 0;
            if (points == null || points.Count < 2) return "bad_shape";
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vec2 a = points[i], b = points[i + 1];
                float dx = Math.Abs(b.x - a.x), dy = Math.Abs(b.y - a.y);
                if (dx > 0.01f && dy > 0.01f) return "bad_shape";
                if (dx + dy < 0.1f) return "bad_shape";
                totalLength += dx + dy;
            }
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vec2 a = points[i], b = points[i + 1];
                bool firstEndFree = i == 0, lastEndFree = i + 2 == points.Count;
                string r = CheckBeltSegment(a, b, firstEndFree, lastEndFree);
                if (r != null) return r;
            }
            // A belt may start anywhere: pressed against a side with no free output it is simply not linked and sits idle (4 Nov, second
            // batch). An end pressed into a building must be at a free input socket, or the items would have nowhere to go.
            string crossing = CheckBeltContacts(points);
            if (crossing != null) return crossing;
            // An end that joins another belt (end to end, or into its side) or a fork is linked to that, whatever building stands near.
            Vec2 first = points[0], last = points[points.Count - 1];
            // Pressed into a building: an end touching its footprint (ends near a free socket were already moved onto it). A wider pad
            // refused every belt ending near a small building such as a merge.
            int endAt = JoinsBelt(last, true) || NearestSplitter(last) >= 0 ? -1 : BuildingAt(last, SocketTaken);
            // Near buildings, the end must be at a free input of one of them (the nearest): a drill's output beside a tower's corner counts.
            if (endAt >= 0 && !NearestSocket(last, true, true, out _, out _, out _)) return "no_input";
            return null;
        }

        /// <summary>A belt end at p joins an existing belt: at the end, a piece starts there or p lies on a piece's side; at the start, a piece ends there.</summary>
        bool JoinsBelt(Vec2 p, bool atEnd)
        {
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (atEnd ? Vec2.DistSq(q.From, p) <= 0.0025f || (DistPointSegment(p, q.From, q.To) <= 0.05f && Vec2.DistSq(q.To, p) > 0.0025f)
                          : Vec2.DistSq(q.To, p) <= 0.0025f) return true;
            }
            return false;
        }

        /// <summary>The slot of the building whose footprint (grown by pad) holds the point, or -1.</summary>
        public int BuildingAt(Vec2 p, float pad)
        {
            for (int s = 0; s < Buildings.High; s++)
                if (Buildings.IsAlive(s) && InExpandedRect(p, Buildings.items[s], pad)) return s;
            return -1;
        }

        string CheckBeltSegment(Vec2 a, Vec2 b, bool startMayTouch, bool endMayTouch)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(2, (int)Math.Ceiling(len / 0.25f));
            int prevCell = -1;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                var p = new Vec2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                if (!Grid.InMap(p)) return "blocked";
                if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(p)) return "out_of_fog";
                int c = Grid.CellOf(p);
                if (!Buildable(c)) return Unbuildable(c);
                if (prevCell >= 0 && c != prevCell && Grid.CliffBetween(prevCell, c)) return "cliff"; // a belt crosses a cliff only at a ramp
                prevCell = c;
                int bl = Grid.blocker[c];
                if (bl != 0 && Ids.Kind(bl) == Ids.KindWall && Walls.TryResolve(bl, out int ws) && !Tables.Walls[Walls.items[ws].Kind].BeltsCross)
                {
                    // The cell is coarse: only block when the belt really comes close to the wall line.
                    ref readonly Wall w = ref Walls.items[ws];
                    if (DistPointSegment(p, w.From, w.To) < 0.5f) return "blocked";
                }
                bool atEnd = (i == 0 && startMayTouch) || (i == steps && endMayTouch);
                if (!atEnd)
                {
                    for (int s = 0; s < Buildings.High; s++)
                    {
                        if (!Buildings.IsAlive(s)) continue;
                        ref readonly Building bd = ref Buildings.items[s];
                        if (p.x > bd.Pos.x - bd.Half + 0.05f && p.x < bd.Pos.x + bd.Half - 0.05f && p.y > bd.Pos.y - bd.Half + 0.05f && p.y < bd.Pos.y + bd.Half - 0.05f)
                            return "blocked";
                    }
                }
            }
            // Crossing another belt is not allowed; touching end to end is, and so is ending into the side of one (a merge) or having one end into ours.
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (!AxisSegmentsClash(a, b, q.From, q.To)) continue;
                bool mergeIn = endMayTouch && TouchesOnlyAt(a, b, q.From, q.To, b);
                bool mergedInto = TouchesOnlyAt(a, b, q.From, q.To, q.To);
                if (!mergeIn && !mergedInto) return "belt_crossing";
            }
            return null;
        }

        /// <summary>
        /// Where the new belt's points meet existing belts. A belt never crosses another: its start may only carry on from an open end,
        /// a corner of it may touch no belt, its end may join one anywhere (a side join, or into a belt's start). A fork is always fine.
        /// </summary>
        string CheckBeltContacts(IReadOnlyList<Vec2> points)
        {
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (SplitterAt(p) >= 0) continue;
                int ins = 0, outs = 0, side = 0;
                for (int s = 0; s < BeltPieces.High; s++)
                {
                    if (!BeltPieces.IsAlive(s)) continue;
                    ref readonly BeltPiece q = ref BeltPieces.items[s];
                    if (Vec2.DistSq(q.To, p) < 0.0025f) ins++;
                    else if (Vec2.DistSq(q.From, p) < 0.0025f) outs++;
                    else if (DistPointSegment(p, q.From, q.To) < 0.05f) side++;
                }
                if (ins + outs + side == 0) continue;
                bool start = i == 0, end = i == points.Count - 1;
                if (end) continue;                                         // joining a belt: into its side, a joint or its start
                if (start && ins > 0 && outs == 0 && side == 0) continue;  // carrying on from an open end
                return "belt_crossing";
            }
            return null;
        }

        /// <summary>Lays the polyline as straight pieces without checks or payment. Returns the piece ids in order.</summary>
        public int[] AddBelt(IReadOnlyList<Vec2> points)
        {
            var ids = new int[points.Count - 1];
            for (int i = 0; i + 1 < points.Count; i++)
            {
                if (!BeltPieces.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many belt pieces");
                BeltPieces.items[slot] = new BeltPiece
                {
                    Id = id, From = points[i], To = points[i + 1], Length = Vec2.Dist(points[i], points[i + 1]),
                    Speed = Tables.Belt.Speed, Head = -1, Tail = -1, ItemCount = 0, NextType = BeltNext.None, NextSlot = -1,
                    Hp = Tables.Belt.PieceHp, MaxHp = Tables.Belt.PieceHp, MergeWant = -1, SideTurn = true,
                };
                ids[i] = id;
                // A piece laid over a gap fills it.
                for (int g = beltGaps.Count - 1; g >= 0; g--)
                    if (DistPointSegment(beltGaps[g].From, points[i], points[i + 1]) < 0.05f && DistPointSegment(beltGaps[g].To, points[i], points[i + 1]) < 0.05f)
                        beltGaps.RemoveAt(g);
            }
            // Laid over forks already standing: the same cut as a fork dropped on a belt, or the items would ride straight past them.
            for (int s = 0; s < Splitters.High; s++) if (Splitters.IsAlive(s)) CutBeltAt(Splitters.items[s].Pos);
            LinksChanged();
            return ids;
        }

        public string CheckSplitter(Vec2 pos)
        {
            if (!Grid.InMap(pos)) return "blocked";
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(pos)) return "out_of_fog";
            if (!Buildable(Grid.CellOf(pos))) return Unbuildable(Grid.CellOf(pos));
            for (int s = 0; s < Splitters.High; s++)
                if (Splitters.IsAlive(s) && Vec2.DistSq(Splitters.items[s].Pos, pos) < 0.5f) return "blocked";
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (pos.x > b.Pos.x - b.Half && pos.x < b.Pos.x + b.Half && pos.y > b.Pos.y - b.Half && pos.y < b.Pos.y + b.Half) return "blocked";
            }
            return null;
        }

        public int AddSplitter(Vec2 pos, int rotation)
        {
            if (!Splitters.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many splitters");
            Splitters.items[slot] = new Splitter { Id = id, Pos = pos, Rotation = rotation, Held = -1, Outs = new int[4], Hp = Tables.Belt.SplitterHp, MaxHp = Tables.Belt.SplitterHp, IntoBuilding = -1,
                Next = new int[4], Up = -1, Credit = new int[12], Weight = 1 };
            CutBeltAt(pos);
            LinksChanged();
            return id;
        }

        /// <summary>A fork on the middle of a belt piece: cuts the piece there, so the belt runs into the fork and on out of it.</summary>
        void CutBeltAt(Vec2 pos)
        {
            for (int q = 0; q < BeltPieces.High; q++)
            {
                if (!BeltPieces.IsAlive(q)) continue;
                ref readonly BeltPiece bp = ref BeltPieces.items[q];
                if (DistPointSegment(pos, bp.From, bp.To) > 0.05f || Vec2.DistSq(pos, bp.From) < 0.01f || Vec2.DistSq(pos, bp.To) < 0.01f) continue;
                SplitPiece(q, pos);
                break;
            }
        }

        /// <summary>Cuts a piece in two at a point on it. Items keep their place: those past the point ride on the second piece.</summary>
        void SplitPiece(int q, Vec2 at)
        {
            if (!BeltPieces.slots.TryAlloc(out int q2, out int id2)) return;
            ref BeltPiece first = ref BeltPieces.items[q];
            float cut = Vec2.Dist(first.From, at);
            BeltPieces.items[q2] = new BeltPiece
            {
                Id = id2, From = at, To = first.To, Length = first.Length - cut, Speed = first.Speed,
                Head = -1, Tail = -1, ItemCount = 0, NextType = BeltNext.None, NextSlot = -1,
                Hp = first.Hp, MaxHp = first.MaxHp, BurnLeft = first.BurnLeft, MergeWant = -1, SideTurn = true,
            };
            first.To = at;
            first.Length = cut;
            // The list runs front (head, furthest along) to back. The front items past the cut move to the second piece.
            ref BeltPiece second = ref BeltPieces.items[q2];
            int it = first.Head, last = -1;
            while (it != -1 && BeltItems.dist[it] > cut)
            {
                BeltItems.piece[it] = q2;
                BeltItems.dist[it] -= cut;
                second.ItemCount++;
                first.ItemCount--;
                last = it;
                it = BeltItems.next[it];
            }
            if (last != -1)
            {
                second.Head = first.Head;
                second.Tail = last;
                BeltItems.next[last] = -1;
                first.Head = it;
                if (it == -1) first.Tail = -1;
            }
        }

        // ----- walls -----

        /// <summary>The real end points of a wall: a fixed size piece (a gate) is cut to its length from the first point.</summary>
        public void WallShape(int kind, Vec2 from, Vec2 to, out Vec2 a, out Vec2 b)
        {
            var k = Tables.Walls[kind];
            a = from; b = to;
            if (k.FixedLength > 0)
            {
                var d = (to - from).Normalized;
                if (d.LengthSq < 0.5f) d = new Vec2(1, 0);
                b = from + d * k.FixedLength;
            }
        }

        public string CheckWall(int kind, Vec2 from, Vec2 to)
        {
            WallShape(kind, from, to, out var a, out var b);
            float len = Vec2.Dist(a, b);
            if (len < 0.5f) return "bad_shape";
            bool gate = Tables.Walls[kind].BeltsCross;
            // A wall may run up to a building's edge (the building closes the line) but not through its inside.
            for (int s = 0; s < Buildings.High; s++)
                if (Buildings.IsAlive(s) && WallCutsBuilding(a, b, Buildings.items[s])) return "blocked";
            int steps = Math.Max(2, (int)Math.Ceiling(len / 0.25f));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                var p = new Vec2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                if (!Grid.InMap(p)) return "blocked";
                if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(p)) return "out_of_fog";
                if (!Buildable(Grid.CellOf(p))) return Unbuildable(Grid.CellOf(p));
                if (!gate)
                {
                    for (int s = 0; s < BeltPieces.High; s++)
                    {
                        if (!BeltPieces.IsAlive(s)) continue;
                        ref readonly BeltPiece q = ref BeltPieces.items[s];
                        if (DistPointSegment(p, q.From, q.To) < 0.4f) return "blocked";
                    }
                }
            }
            return null;
        }

        public Cost WallCost(int kind, Vec2 from, Vec2 to, out float scale)
        {
            WallShape(kind, from, to, out var a, out var b);
            var k = Tables.Walls[kind];
            if (!k.FixedCost.IsFree) { scale = 1f; return k.FixedCost; }
            scale = Vec2.Dist(a, b);
            return k.CostPerMetre;
        }

        /// <summary>Hand repair: one item onto a damaged wall. Returns the hit points mended, 0 when it does not take it (wrong item, already whole).</summary>
        public float RepairWall(int wallId, int item)
        {
            if (!Walls.TryResolve(wallId, out int s)) return 0;
            ref Wall w = ref Walls.items[s];
            var k = Tables.Walls[w.Kind];
            if (item != k.RepairItem || w.Hp >= w.MaxHp) return 0;
            float before = w.Hp;
            w.Hp = Math.Min(w.MaxHp, w.Hp + k.RepairPerItem);
            return w.Hp - before;
        }

        public int AddWall(int kind, Vec2 from, Vec2 to)
        {
            WallShape(kind, from, to, out var a, out var b);
            if (!Walls.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many walls");
            float hp = Tables.Walls[kind].Hp;
            Walls.items[slot] = new Wall { Id = id, Kind = kind, From = a, To = b, Hp = hp, MaxHp = hp };
            StructureChanged();
            return id;
        }

        // ----- removing -----

        /// <summary>
        /// Takes a thing off the map. When refund is true (the player dismantles it), the full cost and anything inside go back to the pile.
        /// Returns null on success or the reason.
        /// </summary>
        public string Remove(int id, bool refund, EventBuffer events)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding:
                    {
                        if (!Buildings.TryResolve(id, out int s)) return "no_target";
                        ref Building b = ref Buildings.items[s];
                        if (b.Protected) return "not_removable";
                        if (refund)
                        {
                            // An intact building gives everything back; clearing a ruin gives back half its cost (rounded up).
                            Refund(Tables.Buildings[b.Kind].Cost, b.Wrecked ? 0.5f : 1f, b.Id, b.Pos);
                            for (int i = 0; i < b.Stock.Length; i++) AddToPile(i, b.Stock[i] + b.Out[i], b.Id, b.Pos);
                        }
                        if (b.Wrecked) wrecks.Remove(b.Id);
                        DestroyBuilding(s, events, false);
                        return null;
                    }
                case Ids.KindBelt:
                    {
                        if (!BeltPieces.TryResolve(id, out int s)) return "no_target";
                        ref BeltPiece p = ref BeltPieces.items[s];
                        var mid = (p.From + p.To) * 0.5f;
                        if (refund) Refund(Tables.Belt.CostPerMetre, p.Length, id, mid);
                        for (int it = p.Head; it != -1;)
                        {
                            int nx = BeltItems.next[it];
                            if (refund) AddToPile(BeltItems.item[it], 1, id, mid);
                            BeltItems.slots.Free(it);
                            it = nx;
                        }
                        BeltPieces.slots.Free(s);
                        LinksChanged();
                        return null;
                    }
                case Ids.KindSplitter:
                    {
                        if (!Splitters.TryResolve(id, out int s)) return "no_target";
                        if (refund)
                        {
                            Refund(Tables.Belt.SplitterCost, 1f, id, Splitters.items[s].Pos);
                            if (Splitters.items[s].Held >= 0) AddToPile(Splitters.items[s].Held, 1, id, Splitters.items[s].Pos);
                        }
                        Splitters.slots.Free(s);
                        LinksChanged();
                        return null;
                    }
                case Ids.KindWall:
                    {
                        if (!Walls.TryResolve(id, out int s)) return "no_target";
                        ref Wall w = ref Walls.items[s];
                        if (refund)
                        {
                            var c = WallCost(w.Kind, w.From, w.To, out float scale);
                            Refund(c, scale, id, (w.From + w.To) * 0.5f);
                        }
                        Walls.slots.Free(s);
                        StructureChanged();
                        return null;
                    }
                default:
                    return "not_removable";
            }
        }

        /// <summary>Enemies destroyed it: it stays as a ruin on the spot (same id, kind, place, rotation) with nothing inside.</summary>
        void WreckBuilding(int slot, EventBuffer events)
        {
            ref Building b = ref Buildings.items[slot];
            b.Wrecked = true;
            b.Hp = 0;
            Array.Clear(b.Stock, 0, b.Stock.Length);
            Array.Clear(b.Shots, 0, b.Shots.Length);
            Array.Clear(b.Out, 0, b.Out.Length);
            b.StockTotal = 0; b.OutTotal = 0; b.Ammo = -1; b.Recipe = -1; b.Progress = 0; b.Cooldown = 0; b.FrozenLeft = 0; b.TargetId = 0;
            b.PendingDamage = 0; b.ExtractCarry = 0; b.FedPercent = 0;
            Stats.BuildingsLost++;
            if (Tables.Buildings[b.Kind].Role == BuildingRole.Tower) Stats.TowersLost++;
            wrecks.Add(b.Id);
            events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, 0, 0, b.Pos);
            StructureChanged();
        }

        /// <summary>Null when the ruin can be rebuilt (the caller pays the normal cost), otherwise the reason.</summary>
        public string CheckRebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            if (!Buildings.items[s].Wrecked) return "not_a_ruin";
            return null;
        }

        /// <summary>Puts a ruin back up at full hit points, empty, with its old settings.</summary>
        public void Rebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (!b.Wrecked) return;
            b.Wrecked = false;
            b.Hp = b.MaxHp;
            Array.Clear(b.FedDelivered, 0, b.FedDelivered.Length);
            Array.Clear(b.FedPossible, 0, b.FedPossible.Length);
            wrecks.Remove(id);
            Stats.WrecksRebuilt++;
            StructureChanged();
        }

        void DestroyBuilding(int slot, EventBuffer events, bool byDamage)
        {
            ref Building b = ref Buildings.items[slot];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot)) Nodes.items[b.NodeSlot].OccupiedBy = 0;
            if (byDamage)
            {
                Stats.BuildingsLost++;
                events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, 0, 0, b.Pos);
            }
            Buildings.slots.Free(slot);
            StructureChanged();
        }

        /// <summary>A wall or building appeared or went away: redo the grid blockers, the belt links and the flow field.</summary>
        /// <summary>Goes up by one every time a building, belt, splitter or wall is added, removed, wrecked or rebuilt.</summary>
        public int LayoutVersion { get; private set; }

        void LinksChanged() { linksDirty = true; LayoutVersion++; }

        void StructureChanged()
        {
            LayoutVersion++;
            Grid.ClearBlockers();
            StampTrees();
            const float perHp = 1f; // the grid holds hit points; each field turns them into time
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue; // a ruin is rubble: walked over, not a blocker
                ref readonly Building b = ref Buildings.items[s];
                Grid.StampRect(b.Min, b.Max, b.Id, (int)(b.MaxHp * perHp));
            }
            // Walls are a band WallThickness wide: every cell the band touches is blocked. Gates last, so a gate in a line stays open.
            for (int pass = 0; pass < 2; pass++)
                for (int s = 0; s < Walls.High; s++)
                {
                    if (!Walls.IsAlive(s)) continue;
                    ref readonly Wall w = ref Walls.items[s];
                    bool gate = Tables.Walls[w.Kind].BeltsCross;
                    if (gate != (pass == 1)) continue;
                    int cost = (int)(w.MaxHp * perHp);
                    var n = WallSide(w.From, w.To) * (WallThickness * 0.5f - 0.01f);
                    Grid.StampSegment(w.From, w.To, w.Id, cost, gate);
                    Grid.StampSegment(w.From + n, w.To + n, w.Id, cost, gate);
                    Grid.StampSegment(w.From - n, w.To - n, w.Id, cost, gate);
                }
            // Blocking units standing still (a knight holding a gap) are obstacles too, worth their hit points.
            for (int i = 0; i < blockingCount; i++)
            {
                int c = blockingCells[i];
                if (Grid.blocker[c] == 0) { Grid.blocker[c] = blockingIds[i]; Grid.blockerCost[c] = blockingHp[i]; }
            }
            flowDirty = true;
            LinksChanged();
            structureVersion++;
        }

        // The blocking units as they stood at the last check, sorted by unit slot.
        int[] blockingCells, blockingIds, blockingHp, scratchCells;
        int blockingCount;

        /// <summary>Once a second: if a blocking unit has stopped, moved or died since the last check, the obstacles are stamped again.</summary>
        void CheckBlockingUnits()
        {
            if (blockingCells == null)
            {
                int cap = Units.Capacity;
                blockingCells = new int[cap]; blockingIds = new int[cap]; blockingHp = new int[cap]; scratchCells = new int[cap];
            }
            int n = 0;
            bool changed = false;
            for (int s = 0; s < Units.High; s++)
            {
                if (!Units.IsAlive(s) || Units.special[s] || !Tables.Units[Units.kind[s]].Blocks) continue;
                if (Units.state[s] == (byte)UnitState.Walking) continue;
                int c = Grid.CellOf(Units.x[s], Units.y[s]);
                if (n >= blockingCount || blockingCells[n] != c || blockingIds[n] != Units.IdOf(s)) changed = true;
                scratchCells[n] = c;
                blockingIds[n] = Units.IdOf(s);
                blockingHp[n] = (int)Units.hp[s];
                n++;
            }
            if (n != blockingCount) changed = true;
            if (!changed) return;
            Array.Copy(scratchCells, blockingCells, n);
            blockingCount = n;
            StructureChanged();
        }

        readonly List<Socket> linkSockets = new List<Socket>();

        /// <summary>Works out what every belt end feeds into and which belts leave each building and splitter.</summary>
        /// <summary>Goes up every time the belt links are worked out again (after a layout change, at the next tick).</summary>
        public int LinkVersion { get; private set; }

        void Relink()
        {
            linksDirty = false;
            LinkVersion++;
            for (int s = 0; s < Buildings.High; s++) if (Buildings.IsAlive(s)) { Buildings.items[s].OutPieceCount = 0; Buildings.items[s].InPieceCount = 0; Buildings.items[s].OutSplitter = -1; Buildings.items[s].OutInto = -1; Buildings.items[s].InFromCount = 0; Buildings.items[s].InForkCount = 0; }
            // Two buildings pressed together, a giving side on a taking side: the one feeds the other with no belt between.
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s) || !GivesOutput(Buildings.items[s].Kind)) continue;
                SocketsOf(s, linkSockets);
                foreach (var so in linkSockets)
                {
                    if (so.In) continue;
                    if (!NearestSocket(so.Pos, true, false, out int into, out _, out Vec2 inPos) || into == s || Vec2.DistSq(inPos, so.Pos) > SocketTaken * SocketTaken) continue;
                    Buildings.items[s].OutInto = into;
                    ref Building t = ref Buildings.items[into];
                    if (Tables.Buildings[t.Kind].Role == BuildingRole.Merge && t.InFromCount < t.InFrom.Length) t.InFrom[t.InFromCount++] = s;
                    break;
                }
            }
            for (int s = 0; s < Splitters.High; s++)
            {
                if (!Splitters.IsAlive(s)) continue;
                ref Splitter sp = ref Splitters.items[s];
                sp.OutCount = 0;
                sp.IntoBuilding = -1;
                // A fork dropped right on a socket: the building gives into it, or it gives into the building.
                if (NearestSocket(sp.Pos, true, false, out int intoSlot, out _, out Vec2 inPos) && Vec2.DistSq(inPos, sp.Pos) < ForkReach * ForkReach) sp.IntoBuilding = intoSlot;
                if (NearestSocket(sp.Pos, false, false, out int fromSlot, out _, out Vec2 outPos) && Vec2.DistSq(outPos, sp.Pos) < ForkReach * ForkReach) Buildings.items[fromSlot].OutSplitter = s;
            }

            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                piece.NextType = BeltNext.None;
                piece.NextSlot = -1;
                Vec2 end = piece.To, start = piece.From;

                // A fork exactly at this end (placing a belt already snaps its ends onto a fork within 1 m; a looser reach here made the
                // fork also grab the belt's other end one metre away, and loop).
                int endFork = SplitterAt(end);
                if (endFork >= 0) { piece.NextType = BeltNext.Splitter; piece.NextSlot = endFork; }
                // A corner (the next piece starts right here) stays a corner, even beside a building's socket. When two pieces start here
                // (an old crossing laid before belts could not cross), the one carrying straight on wins: each belt keeps one road.
                if (piece.NextType == BeltNext.None)
                {
                    var dir = piece.To - piece.From;
                    int straight = -1, any = -1;
                    for (int q = 0; q < BeltPieces.High; q++)
                    {
                        if (q == p || !BeltPieces.IsAlive(q)) continue;
                        if (Vec2.DistSq(BeltPieces.items[q].From, end) > 0.05f * 0.05f) continue;
                        if (any < 0) any = q;
                        var d2 = BeltPieces.items[q].To - BeltPieces.items[q].From;
                        if (straight < 0 && dir.x * d2.x + dir.y * d2.y > 0) straight = q;
                    }
                    int next = straight >= 0 ? straight : any;
                    if (next >= 0) { piece.NextType = BeltNext.Piece; piece.NextSlot = next; }
                }
                // The building whose input socket is nearest the end.
                if (piece.NextType == BeltNext.None && NearestSocket(end, true, false, out int intoSlot, out _, out _))
                {
                    piece.NextType = BeltNext.Building; piece.NextSlot = intoSlot;
                    ref Building into = ref Buildings.items[intoSlot];
                    if (Tables.Buildings[into.Kind].Role == BuildingRole.Merge && into.InPieceCount < into.InPieces.Length) into.InPieces[into.InPieceCount++] = p;
                }
                // Ending into the side of another piece: a merge, its items join that belt where they touch.
                for (int q = 0; q < BeltPieces.High && piece.NextType == BeltNext.None; q++)
                {
                    if (q == p || !BeltPieces.IsAlive(q)) continue;
                    ref readonly BeltPiece other = ref BeltPieces.items[q];
                    if (DistPointSegment(end, other.From, other.To) > 0.05f || Vec2.DistSq(other.To, end) <= 0.05f * 0.05f) continue;
                    piece.NextType = BeltNext.Merge; piece.NextSlot = q; piece.MergeDist = Vec2.Dist(other.From, end);
                }

                // Which building or splitter does this piece start from?
                bool startTaken = false;
                int startFork = SplitterAt(start);
                if (startFork >= 0)
                {
                    ref Splitter sp = ref Splitters.items[startFork];
                    if (sp.OutCount < sp.Outs.Length) sp.Outs[sp.OutCount++] = p;
                    startTaken = true;
                }
                // A corner (a piece ends right here) is not an output either.
                for (int q = 0; q < BeltPieces.High && !startTaken; q++)
                    if (q != p && BeltPieces.IsAlive(q) && Vec2.DistSq(BeltPieces.items[q].To, start) <= 0.05f * 0.05f) startTaken = true;
                if (!startTaken && NearestSocket(start, false, false, out int fromSlot, out _, out _))
                {
                    ref Building b = ref Buildings.items[fromSlot];
                    if (b.OutPieceCount < b.OutPieces.Length) b.OutPieces[b.OutPieceCount++] = p;
                }
            }
            LinkForkChains();
        }

        /// <summary>
        /// Marks the path cells under every standing tree (a blocking node kind with at least one item left and no camp on it): the cell
        /// holding its centre and any cell whose centre lies within its radius. A camp on it is a building, a blocker of its own.
        /// </summary>
        void StampTrees()
        {
            Array.Clear(Grid.tree, 0, Grid.tree.Length);
            treeCount = 0;
            if (Tables.BlockingNodeKinds.Length == 0) return;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (!TreeStands(n)) continue;
                treeCount++;
                Grid.tree[Grid.CellOf(n.Pos)] = true;
                int x0 = Grid.CellX(n.Pos.x - n.Radius), x1 = Grid.CellX(n.Pos.x + n.Radius), y0 = Grid.CellY(n.Pos.y - n.Radius), y1 = Grid.CellY(n.Pos.y + n.Radius);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int c = y * Grid.Width + x;
                        if (Vec2.DistSq(Grid.CellCentre(c), n.Pos) <= n.Radius * n.Radius) Grid.tree[c] = true;
                    }
            }
        }

        int treeCount;

        /// <summary>A node kind that stands in the way (a tree).</summary>
        bool Blocks(int nodeKind) => Array.IndexOf(Tables.BlockingNodeKinds, nodeKind) >= 0;

        bool TreeStands(in Node n)
        {
            if (n.Kind < 0 || n.Remaining < 1f || n.OccupiedBy != 0) return false;
            return Array.IndexOf(Tables.BlockingNodeKinds, n.Kind) >= 0;
        }

        /// <summary>Scale on every node's regrowth (the game sets it per period; 0: nothing grows).</summary>
        public float RegrowMultiplier = 1f;

        /// <summary>Once a second: nodes that regrow gain their second's worth, up to their most; a bare one that has one again says so.</summary>
        void StepRegrow(EventBuffer events)
        {
            if (RegrowMultiplier <= 0) return;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref Node n = ref Nodes.items[s];
                if (n.RegrowPerSecond <= 0 || n.Remaining >= n.MaxAmount) continue;
                bool wasBare = n.Remaining < 1f;
                n.Remaining = Math.Min(n.MaxAmount, n.Remaining + n.RegrowPerSecond * RegrowMultiplier);
                if (wasBare && n.Remaining >= 1f) events.Add(CoreEvents.NodeRegrown, n.Id, n.Item, 0, 0, n.Pos);
            }
        }

        /// <summary>Once a second: a tree cut down to nothing frees its ground (the flow fields are redone).</summary>
        void CheckTreesFelled()
        {
            if (Tables.BlockingNodeKinds.Length == 0 || Tick % SimTime.TicksPerSecond != 0) return;
            int standing = 0;
            for (int s = 0; s < Nodes.High; s++) if (Nodes.IsAlive(s) && TreeStands(Nodes.items[s])) standing++;
            if (standing != treeCount) StructureChanged();
        }

        /// <summary>Ground, or a lake while it is frozen: in winter the ice is ground and what is built on it stays.</summary>
        bool Buildable(int cell) => Grid.terrain[cell] == Grid.Ground || (Grid.terrain[cell] == Grid.FreezingWater && lakesFrozen);

        /// <summary>Why a cell cannot be built on, in the player's words: rock, forest, or blocked (water).</summary>
        string Unbuildable(int cell) => Grid.terrain[cell] == Grid.Mountain ? "rock" : Grid.terrain[cell] == Grid.Forest ? "forest" : "blocked";

        bool TakesInput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Tower || r == BuildingRole.Refiner || r == BuildingRole.Storehouse || r == BuildingRole.Barracks || r == BuildingRole.Sink || r == BuildingRole.Merge;
        }

        bool GivesOutput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Extractor || r == BuildingRole.Refiner || r == BuildingRole.Merge;
        }

        // ----- small geometry helpers -----

        static bool InExpandedRect(Vec2 p, in Building b, float pad)
            => p.x >= b.Pos.x - b.Half - pad && p.x <= b.Pos.x + b.Half + pad && p.y >= b.Pos.y - b.Half - pad && p.y <= b.Pos.y + b.Half + pad;

        static bool RectsOverlap(Vec2 aMin, Vec2 aMax, Vec2 bMin, Vec2 bMax)
            => aMin.x < bMax.x && aMax.x > bMin.x && aMin.y < bMax.y && aMax.y > bMin.y;

        static bool CircleRectOverlap(Vec2 c, float r, Vec2 min, Vec2 max)
        {
            float x = Math.Max(min.x, Math.Min(c.x, max.x)), y = Math.Max(min.y, Math.Min(c.y, max.y));
            float dx = c.x - x, dy = c.y - y;
            return dx * dx + dy * dy < r * r;
        }

        /// <summary>True when two belt segments meet in one single point and that point is p.</summary>
        static bool TouchesOnlyAt(Vec2 a, Vec2 b, Vec2 c, Vec2 d, Vec2 p)
        {
            if (DistPointSegment(p, a, b) > 0.05f || DistPointSegment(p, c, d) > 0.05f) return false;
            // Not along a stretch: the two are not on the same line, or only their ends meet.
            bool firstHorizontal = Math.Abs(a.y - b.y) < 0.01f, secondHorizontal = Math.Abs(c.y - d.y) < 0.01f;
            if (firstHorizontal != secondHorizontal) return true;
            return !AxisSegmentsClash(a, b, c, d) || (Vec2.DistSq(p, a) < 0.01f || Vec2.DistSq(p, b) < 0.01f) && (Vec2.DistSq(p, c) < 0.01f || Vec2.DistSq(p, d) < 0.01f);
        }

        public static float DistPointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return Vec2.Dist(p, a);
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return Vec2.Dist(p, new Vec2(a.x + ab.x * t, a.y + ab.y * t));
        }

        static bool SegmentHitsRect(Vec2 a, Vec2 b, Vec2 min, Vec2 max)
        {
            // Belts are axis aligned, so their bounding box is the segment itself (thin).
            float sx0 = Math.Min(a.x, b.x), sx1 = Math.Max(a.x, b.x), sy0 = Math.Min(a.y, b.y), sy1 = Math.Max(a.y, b.y);
            return sx0 < max.x && sx1 > min.x && sy0 < max.y && sy1 > min.y;
        }

        /// <summary>
        /// True when two axis aligned segments cross or overlap anywhere except where an end of one meets an end of the other.
        /// </summary>
        static bool AxisSegmentsClash(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            const float e = 0.05f;
            float ax0 = Math.Min(a.x, b.x), ax1 = Math.Max(a.x, b.x), ay0 = Math.Min(a.y, b.y), ay1 = Math.Max(a.y, b.y);
            float cx0 = Math.Min(c.x, d.x), cx1 = Math.Max(c.x, d.x), cy0 = Math.Min(c.y, d.y), cy1 = Math.Max(c.y, d.y);
            // Overlap box of the two (thin) boxes, with a small tolerance.
            float ox0 = Math.Max(ax0, cx0), ox1 = Math.Min(ax1, cx1), oy0 = Math.Max(ay0, cy0), oy1 = Math.Min(ay1, cy1);
            if (ox0 > ox1 + e || oy0 > oy1 + e) return false;
            // They touch. Allowed only when the touching spot is a single point that is an end of both.
            if (ox1 - ox0 > e || oy1 - oy0 > e) return true; // overlap along a stretch
            var pt = new Vec2((ox0 + ox1) * 0.5f, (oy0 + oy1) * 0.5f);
            bool endOfFirst = Vec2.DistSq(pt, a) < e * e * 4 || Vec2.DistSq(pt, b) < e * e * 4;
            bool endOfSecond = Vec2.DistSq(pt, c) < e * e * 4 || Vec2.DistSq(pt, d) < e * e * 4;
            return !(endOfFirst && endOfSecond);
        }
    }
}
