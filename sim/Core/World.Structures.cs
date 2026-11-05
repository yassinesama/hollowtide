using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Placing, removing and connecting buildings, belts, splitters and walls.
    // These run when a command arrives, not every tick, so they may allocate and may be slow-ish.
    public sealed partial class World
    {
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

            // Belts and forks hold their tiles.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (forkAt[c] > 0 || (beltAt[c] > 0 && c != onBeltTile)) return "blocked";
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
                RateScale = 1f, OutWays = new OutWay[8], InPieces = new int[4], NodeSlot = nodeSlot, InFrom = new int[4], InForks = new int[4],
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
                        if (Nodes.IsAlive(s) && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - pos.x) <= h && Math.Abs(Nodes.items[s].Pos.y - pos.y) <= h) Nodes.slots.Free(s);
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
                if (Blocks(n.Kind) && Math.Abs(n.Pos.x - pos.x) <= half && Math.Abs(n.Pos.y - pos.y) <= half) continue;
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
                        var mid = BeltPieces.items[s].Pos;
                        if (refund) RefundTiles(1, id, mid);
                        FreeBeltTile(s, refund, id, mid);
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
                        FreeForkTile(s);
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

        /// <summary>Goes up by one every time a building, belt, splitter or wall is added, removed, wrecked or rebuilt.</summary>
        public int LayoutVersion { get; private set; }

        void LinksChanged() { linksDirty = true; LayoutVersion++; }

        void FreeForkTile(int slot)
        {
            forkAt[Splitters.items[slot].Cell] = 0;
            Splitters.slots.Free(slot);
            LinksChanged();
        }

        void StructureChanged()
        {
            LayoutVersion++;
            StampBuildingTiles();
            Grid.ClearBlockers();
            StampTrees();
            const float perHp = 1f; // the grid holds hit points; each field turns them into time
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue; // a ruin is rubble: walked over, not a blocker
                ref readonly Building b = ref Buildings.items[s];
                if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge) continue; // like a belt or a fork: walked over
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

        /// <summary>Goes up every time the belt links are worked out again (after a layout change, at the next tick).</summary>
        public int LinkVersion { get; private set; }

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

        public static float DistPointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return Vec2.Dist(p, a);
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return Vec2.Dist(p, new Vec2(a.x + ab.x * t, a.y + ab.y * t));
        }

    }
}
