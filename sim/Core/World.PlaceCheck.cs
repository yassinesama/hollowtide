using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // May a building stand here, and why not: the checks before placing or moving one, and the ground it may stand on. They run when a command arrives, not every tick.
    public sealed partial class World
    {
        // ----- buildings -----

        /// <summary>Null when the building can go there, otherwise the short reason. nodeSlot is the node an extractor sits on.</summary>
        /// <summary>A building other than a junction on a belt only cell (the valley floor, 10 Nov).</summary>
        public const string BeltOnlyReason = "belt_only";

        /// <summary>Is any cell under this footprint belt only.</summary>
        bool OnBeltOnly(Vec2 min, Vec2 max)
        {
            int a = Grid.CellOf(new Vec2(min.x + 0.01f, min.y + 0.01f)), b = Grid.CellOf(new Vec2(max.x - 0.01f, max.y - 0.01f));
            if (a < 0 || b < 0) return false;
            int w = Grid.Width;
            for (int y = a / w; y <= b / w; y++)
                for (int x = a % w; x <= b % w; x++)
                    if (Grid.beltOnly[y * w + x]) return true;
            return false;
        }

        /// <summary>
        /// 12 Nov: the nodes an extractor working a circle would have in reach here, whatever else stands in its way (CheckBuilding stops at the
        /// first refusal, before it counts: a camp on a blocked spot among trees must still say how many trees). 0 for other kinds.
        /// </summary>
        /// <summary>12 Nov: what the last CheckBuilding found "blocked" by (the building, node, wall or belt tile in the way), null otherwise or when it is the map's edge.</summary>
        public Vec2? BlockedAt { get; private set; }

        public int InReachAt(int kind, Vec2 pos, int rotation = 0)
        {
            var k = Tables.Buildings[kind];
            if (k.Role != BuildingRole.Extractor || k.WorkRadius <= 0) return 0;
            CircleNode(pos, FootRadius(kind, rotation), k.WorkRadius, -1, out int circleKind, out int inReach, k);
            return circleKind >= 0 ? NodesStanding(pos, FootRadius(kind, rotation), k.WorkRadius, circleKind) : inReach;   // 29 Nov: advice counts every standing tree, bare and growing back too (World.TreesStanding.cs); the refusals still ask for one with wood
        }

        public string CheckBuilding(int kind, Vec2 pos, out int nodeSlot, int rotation = 0)
        {
            nodeSlot = -1;
            lastInReach = 0;
            BlockedAt = null;
            LockedItem = null;
            var k = Tables.Buildings[kind];
            var foot = FootHalf(kind, rotation);
            float half = FootRadius(kind, rotation);
            var min = new Vec2(pos.x - foot.x, pos.y - foot.y);
            var max = new Vec2(pos.x + foot.x, pos.y + foot.y);
            if (!Grid.InMap(min) || !Grid.InMap(max)) return "blocked";
            if (k.Role != BuildingRole.Merge && OnBeltOnly(min, max)) return BeltOnlyReason;
            if (BuildingInTheWay(min, max)) return "blocked";
            if (!NodeUnder(k, pos, ref nodeSlot)) return "blocked"; if (OnNodeNow(k) && OnNodeWhy(k, pos, foot, ref nodeSlot) is string onNode) return onNode;   // FTT-371
            int x0 = Grid.CellX(min.x + 0.01f), x1 = Grid.CellX(max.x - 0.01f), y0 = Grid.CellY(min.y + 0.01f), y1 = Grid.CellY(max.y - 0.01f);
            if (NodeInTheWay(nodeSlot, x0, x1, y0, y1)) return "blocked";
            string why = (OnNodeNow(k) ? null : ExtractorNodeWhy(k, pos, half, ref nodeSlot)) ?? FootprintGroundWhy(k, x0, x1, y0, y1);
            if (why != null) return why;
            if (FootprintHeld(x0, x1, y0, y1)) return "blocked";
            if (k.Role == BuildingRole.Unloader && !TouchesStore(x0, x1, y0, y1)) return "no_store";
            return null;
        }

        /// <summary>CheckBuilding: a building stands on the footprint (BlockedAt says which). One being moved does not stand in its own way.</summary>
        bool BuildingInTheWay(Vec2 min, Vec2 max)
        {
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (Lifted(b.Id)) continue; // the building being moved (or a moved group) does not stand in its own way
                if (RectsOverlap(min, max, FootMin(b), FootMax(b))) { BlockedAt = b.Pos; return true; }
            }
            return false;
        }

        /// <summary>CheckBuilding: the node an extractor placed on it would work (nodeSlot). False when another building already works it.</summary>
        bool NodeUnder(BuildingKind k, Vec2 pos, ref int nodeSlot)
        {
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                if (k.Role == BuildingRole.Extractor && k.Works(n.Kind) && InNodeCircle(n.Pos, n.Radius, pos))
                {
                    if (n.OccupiedBy != 0 && !Lifted(n.OccupiedBy)) { BlockedAt = n.Pos; return false; }
                    nodeSlot = s;
                }
            }
            return true;
        }

        /// <summary>CheckBuilding: a tree, rock or ore (other than the one worked, and its kind) holds a tile of the footprint.</summary>
        bool NodeInTheWay(int nodeSlot, int fx0, int fx1, int fy0, int fy1)
        {
            if (onBeltTile >= 0) return false;                                                   // 13 Nov evening ("I can't build the router"): a junction dropped on a belt tile stands where the belt already lies, deposit or not
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s) || s == nodeSlot) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                // A camp in a dense grove may stand on the trees of its own kind: that is how a cluster is cut down.
                if (nodeSlot >= 0 && n.Kind == Nodes.items[nodeSlot].Kind) continue;
                if (Blocks(n.Kind) && n.Remaining < 1f) continue; // a bare tree is free ground; it waits while something stands on it
                // A tree, rock or ore holds the tiles under it (NodeHolds) and no other: the tile beside them is free.
                NodeBox(n.Pos, n.Radius, out int nx0, out int ny0, out int nx1, out int ny1);
                bool hit = false;
                for (int y = Math.Max(ny0, fy0); y <= Math.Min(ny1, fy1) && !hit; y++)
                    for (int x = Math.Max(nx0, fx0); x <= Math.Min(nx1, fx1) && !hit; x++)
                        hit = NodeHolds(n.Pos, n.Radius, y * Grid.Width + x);
                if (hit) { BlockedAt = n.Pos; return true; }
            }
            return false;
        }

        /// <summary>CheckBuilding, an extractor: why it has nothing to work there, or null (nodeSlot is then the node it works).</summary>
        string ExtractorNodeWhy(BuildingKind k, Vec2 pos, float half, ref int nodeSlot)
        {
            if (k.Role != BuildingRole.Extractor) return null;
            if (k.WorkRadius <= 0) return nodeSlot < 0 ? "not_a_node" : null;
            // Working a circle: the nearest node to its centre fixes the kind; it needs one of that kind with something left in reach.
            nodeSlot = CircleNode(pos, half, k.WorkRadius, -1, out int circleKind, out lastInReach, k);
            if (lastInReach == 0) return LockedInReach(pos, k, out LockedItem) is int level ? "locked_" + level : "no_node"; // 11 Nov: an ore in reach not open yet says its level, not "nothing in reach"
            // 14 Nov (Yassine): at most Tables.MinesPerDeposit on one deposit; the nearest other in reach with room, else deposit_full.
            if (nodeSlot >= 0 && Tables.MinesPerDeposit > 0 && !OldDeposits && IsDeposit(Nodes.items[nodeSlot].Kind) && MinesOn(nodeSlot) >= Tables.MinesPerDeposit)
            {
                nodeSlot = DepositWithRoom(pos, half, k.WorkRadius, Nodes.items[nodeSlot].Kind);
                if (nodeSlot < 0) return "deposit_full";
            }
            return null;
        }

        /// <summary>CheckBuilding: why the ground under the footprint takes no building (water, unbuildable, astride a cliff, a pier not on the shore), or null.</summary>
        string FootprintGroundWhy(BuildingKind k, int x0, int x1, int y0, int y1)
        {
            int footLevel = Grid.level[y0 * Grid.Width + x0], top = footLevel;
            bool slope = Rules >= RulesRampBuild;
            int land = 0, wet = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (k.ShorePlacement && OpenWater(c)) { wet++; continue; } // a pier stands half in the water
                    if (!Buildable(c)) return Unbuildable(c);
                    if (SlopeRefuses(k, c)) return SlopeReason; else land++;   // rules 127 to 129 only (World.Slope.cs); from 130 a slope is paid for
                    if (slope) top = Math.Max(top, Grid.level[c]);
                    else if (Grid.level[c] != footLevel) return "cliff"; // astride a cliff edge
                }
            if (slope && Astride(x0, x1, y0, y1, top)) return "cliff";
            if (k.ShorePlacement && (land == 0 || wet == 0)) return "not_shore"; // the harpoon pier: some of it on land, some on water
            return null;
        }

        /// <summary>CheckBuilding: a wall crosses the footprint, or a belt or fork holds one of its tiles (BlockedAt says where).</summary>
        bool FootprintHeld(int x0, int x1, int y0, int y1)
        {
            // A wall across the footprint (an edge between two of its tiles) stands in the way; one along its rim does not.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if ((x < x1 && Grid.WallBetween(c, c + 1) != 0) || (y < y1 && Grid.WallBetween(c, c + Grid.Width) != 0)) { BlockedAt = Grid.CellCentre(c); return true; }
                }
            // Belts and forks hold their tiles.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (forkAt[c] > 0 || (beltAt[c] > 0 && c != onBeltTile && !beltsGiveWay && !LiftedBelt(c))) { BlockedAt = Grid.CellCentre(c); return true; }
                }
            return false;
        }

        /// <summary>A tile edge of this footprint touches a working building that holds the pile (a storehouse or the core). A corner does not count.</summary>
        bool TouchesStore(int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    for (int side = 0; side < 4; side++)
                    {
                        int n = Neighbour(y * Grid.Width + x, side);
                        if (n >= 0 && buildingAt[n] > 0 && Working(buildingAt[n] - 1) && Tables.Buildings[Buildings.items[buildingAt[n] - 1].Kind].Role == BuildingRole.Storehouse) return true;
                    }
            return false;
        }

        /// <summary>
        /// For an extractor working a circle at pos: the nearest node with at least one left, of the given kind (or, with kind -1, of the
        /// kind of the node nearest the centre), within radius of the centre and not under the footprint (that one is cleared away).
        /// Returns its slot or -1; kind and the number of such nodes come out.
        /// </summary>
        /// <summary>The lowest unlock level among the nodes this extractor works that are in its reach but whose item is not open yet; null if none.</summary>
        /// <summary>12 Nov: the item of the ore that made the last CheckBuilding say locked_N (coal), null otherwise.</summary>
        public string LockedItem;

        int? LockedInReach(Vec2 pos, BuildingKind k, out string item)
        {
            int? best = null;
            item = null;
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind) || n.Remaining < 1f || ItemOpen(n.Item) || n.Item >= Tables.ItemLevel.Length) continue;
                float reach = k.WorkRadius + n.Radius;
                if (Vec2.DistSq(n.Pos, pos) > reach * reach) continue;
                int level = Tables.ItemLevel[n.Item];
                if (best == null || level < best) { best = level; item = Tables.Items[n.Item]; }
            }
            return best;
        }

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
                    if (Nodes.items[s].Remaining < 1f || !ItemOpen(Nodes.items[s].Item)) continue;
                    float d = Vec2.DistSq(Nodes.items[s].Pos, pos);
                    float reach = radius + Nodes.items[s].Radius;
                    if (d <= reach * reach && d < bd) { bd = d; nodeKind = Nodes.items[s].Kind; }
                }
                if (nodeKind < 0) return -1;
            }
            int best = -1;
            float bestD = float.MaxValue;
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (!LeftAndOpen(n, nodeKind)) continue;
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
        /// Can this building stand at pos instead (turned to its new rotation)? The same check as placing it (CheckSpot, FTT-288: over belts too),
        /// with its own old footprint counted free. not_movable for the base, wrecked for a ruin, no_target for an unknown id. Read only.
        /// </summary>
        public string CheckMove(int id, Vec2 pos, out SpotPlan plan, int rotation = 0)
        {
            plan = new SpotPlan { NodeSlot = -1, NotTaken = -1, MergeRotation = rotation };
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            ref readonly Building b = ref Buildings.items[s];
            if (b.Protected) return "not_movable";
            if (b.Wrecked) return "wrecked";
            return CheckSpot(b.Kind, pos, rotation, id, out plan);
        }

        /// <summary>Ground, or a lake while it is frozen: while it holds, the ice is ground and what is built on it stays.</summary>
        bool Buildable(int cell) => Grid.terrain[cell] == Grid.Ground || (Grid.terrain[cell] == Grid.FreezingWater && lakesFrozen);

        /// <summary>Where a plain belt may stand: buildable ground (no water since 8 Nov evening: water takes the water belt).</summary>
        bool BeltGround(int cell) => Buildable(cell);

        /// <summary>Why a belt tile cannot stand on this cell for its kind: a plain belt never on water ("water"), a water belt only on water, the shore tile at either end of its line excepted ("not_water"). Null when it may.</summary>
        string BeltWaterWhy(int cell, bool water, bool end)
        {
            bool wet = OpenWater(cell);
            if (!water) return wet ? "water" : null;
            if (wet) return null;
            return end && Buildable(cell) ? null : "not_water";
        }

        /// <summary>Water a shore building may stand half in: lake or river, not a ford.</summary>
        bool OpenWater(int cell) => (Grid.terrain[cell] == Grid.Water || Grid.terrain[cell] == Grid.FreezingWater) && !Grid.walkway[cell];

        /// <summary>Why a cell cannot be built on, in the player's words: rock, forest, or blocked (water).</summary>
        string Unbuildable(int cell) => Grid.terrain[cell] == Grid.Mountain ? "rock" : Grid.terrain[cell] == Grid.Forest ? "forest" : "blocked";
    }
}
