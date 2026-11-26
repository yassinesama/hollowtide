using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Forks and junctions on belts: splitters, merges dropped on a belt, swapping one, buildings over belts.
    public sealed partial class World
    {
        // ----- forks -----

        public string CheckSplitter(Vec2 pos)
        {
            if (!Grid.InMap(pos)) return "blocked";
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(pos)) return "out_of_fog";
            int c = Grid.CellOf(pos);
            if (!Buildable(c)) return Unbuildable(c);
            if (forkAt[c] > 0 || buildingAt[c] > 0) return "blocked";
            if (Pinned(c)) return "no_cross";
            return Grid.tree[c] && beltAt[c] == 0 ? "forest" : null;
        }

        /// <summary>A fork on a tile; dropped on a belt tile it takes that tile's place, whose items and price go back to the pile.</summary>
        public int AddSplitter(Vec2 pos, int rotation)
        {
            int cell = Grid.CellOf(pos);
            if (beltAt[cell] > 0) ReplaceBeltTile(cell);
            if (!Splitters.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many splitters");
            Splitters.items[slot] = new Splitter { Id = id, Cell = cell, Pos = Grid.CellCentre(cell), Rotation = rotation, Crossing = NewCrossing(), Outs = new int[4], Hp = Tables.Belt.SplitterHp, MaxHp = Tables.Belt.SplitterHp,
                Into = new int[4], Next = new int[4], Up = -1, Credit = new int[12], Weight = 1 };
            forkAt[cell] = slot + 1;
            LinksChanged();
            TurnOpenEndsInto(-1, cell % Grid.Width, cell % Grid.Width, cell / Grid.Width, cell / Grid.Width);
            return id;
        }

        /// <summary>Clears a belt tile for what is being put in its place.</summary>
        void ReplaceBeltTile(int cell)
        {
            int slot = beltAt[cell] - 1;
            int id = BeltPieces.items[slot].Id;
            if (BeltPieces.items[slot].Water) Refund(Tables.Belt.WaterCost, 1f, id, Grid.CellCentre(cell));
            else { RefundTiles(1, id, Grid.CellCentre(cell)); RefundBeltSteps(slot, id, Grid.CellCentre(cell)); }   // rules 131: its steps too
            FreeBeltTile(slot, true, id, Grid.CellCentre(cell));
        }

        /// <summary>
        /// Can this kind (a merge) go on the belt tile at cell? Null and the rotation to use, "not_on_belt" when no belt stands there (place
        /// it as any building), or a refusal: no_fit when the belts there cannot meet its sides, or the usual placement reasons.
        /// </summary>
        public string CheckMergeOnBelt(int kind, Vec2 p, int wantRotation, out int rotation)
        {
            rotation = wantRotation;
            int cell = Grid.CellOf(p);
            if (beltAt[cell] == 0) return "not_on_belt";
            // 14 Nov evening (HisBuilds 20: "Cannot cross here" for a router on a crossing): from level 8 a router goes on a crossing too, taking
            // both belts as they flow; a fork or a piece still cannot.
            bool crossing = Pinned(cell);
            if (crossing && (Rules < RulesCornerJoin || !IsJunctionKind(kind))) return "no_cross";
            int outSide = BeltPieces.items[beltAt[cell] - 1].Out;
            bool leaves = TileHasNext(cell, outSide); // an open end has no road to keep: the player chooses where it gives
            int Fits(int rot)
            {
                int ins = Sides.Rotate(InSidesOf(kind), rot), outs = Sides.Rotate(OutSidesOf(kind), rot);
                if (leaves && (outs & (1 << outSide)) == 0) return -1;
                for (int s = 0; s < 4; s++)
                {
                    int n = Neighbour(cell, s);
                    if (n >= 0 && OutOn(n, Opposite(s)) == Opposite(s) && (ins & (1 << s)) == 0) return -1;
                }
                return rot;
            }
            int chosen = Fits(((wantRotation % 360) + 360) % 360 / 90 * 90);
            for (int r = 0; r < 360 && chosen < 0; r += 90) chosen = Fits(r);
            if (chosen < 0) return "no_fit";
            rotation = chosen;
            onBeltTile = cell;
            try { return CheckBuilding(kind, p, out _); }
            finally { onBeltTile = -1; }
        }

        /// <summary>Puts a merge on a belt tile (checked first with CheckMergeOnBelt), in that tile's place. Returns its id.</summary>
        public int AddMergeOnBelt(int kind, Vec2 p, int rotation)
        {
            int cell = Grid.CellOf(p), o = TileOut(cell);
            byte way = (byte)(o >= 0 && TileHasNext(cell, o) ? 1 << o : 0);                     // the way the tile's items went on, kept by the junction
            if (bridgeAt[cell] > 0)
            {
                // A crossing (level 8): the bridge goes too, its price back, and its way on is kept as well.
                int up = bridgeAt[cell] - 1, upId = BeltPieces.items[up].Id, upOut = BeltPieces.items[up].Out;
                if (TileHasNext(cell, upOut)) way |= (byte)(1 << upOut);
                Refund(Tables.Belt.BridgeCost, 1f, upId, Grid.CellCentre(cell));
                FreeBeltTile(up, true, upId, Grid.CellCentre(cell));
            }
            ReplaceBeltTile(cell);
            int id = AddBuilding(kind, p, rotation, -1);
            if (way != 0) { (junctionWays ??= new Dictionary<int, int>())[id] = way; LinksChanged(); }
            return id;
        }

        bool IsJunctionKind(int kind) => Tables.Buildings[kind].Role == BuildingRole.Merge;

        /// <summary>
        /// 17 Nov, rules 26 (Yassine: "Priority junction can replace junction or vice versa, no need to remove and then add"): the merge
        /// standing at p, when another merge kind would go there: its id, else 0. Same kind or something else there: 0.
        /// </summary>
        public int MergeToSwap(int kind, Vec2 p)
        {
            if (!IsJunctionKind(kind)) return 0;
            int slot = BuildingOn(Grid.CellOf(p));
            if (slot < 0 || !Buildings.IsAlive(slot)) return 0;
            ref readonly Building b = ref Buildings.items[slot];
            if (b.Kind == kind || !IsJunctionKind(b.Kind) || b.Wrecked) return 0;
            return b.Id;
        }

        /// <summary>
        /// The swap itself, in place: the same id, tile and turn, so every line on it stays joined, the items going through stay, its "his" mark
        /// and its way on stay. Hit points keep their share. The old kind's price comes back and the new one is paid.
        /// </summary>
        public void SwapMerge(int id, int kind, int rotation)
        {
            if (!Buildings.TryResolve(id, out int slot)) return;
            ref Building b = ref Buildings.items[slot];
            var oldKind = Tables.Buildings[b.Kind];
            var newKind = Tables.Buildings[kind];
            float share = b.MaxHp > 0 ? b.Hp / b.MaxHp : 1f;
            Refund(oldKind.Cost, 1f, id, b.Pos);
            Pay(newKind.Cost, 1f, id, b.Pos);
            b.Kind = kind;
            b.Rotation = rotation;
            b.MaxHp = newKind.Hp; b.Hp = newKind.Hp * share;
            LinksChanged();
        }

        /// <summary>While checking a merge on a belt: the tile it replaces (its belt does not stand in the way).</summary>
        int onBeltTile = -1;

        /// <summary>While checking a building over belts (DESIGN.md, 8 Nov): belt tiles under its footprint give way.</summary>
        bool beltsGiveWay;

        /// <summary>
        /// A building placed over belts (DESIGN.md, 8 Nov, "A building placed over belts takes their place"): CheckBuilding with the belt tiles
        /// under the footprint giving way (walls, buildings, trees, rocks, forks still block), and how many belt pieces it would replace.
        /// </summary>
        public string CheckBuildingOverBelts(int kind, Vec2 pos, out int nodeSlot, out int replaced)
        {
            beltsGiveWay = true;
            string why;
            try { why = CheckBuilding(kind, pos, out nodeSlot); }
            finally { beltsGiveWay = false; }
            replaced = 0;
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (beltAt[c] > 0) replaced++;
                    if (bridgeAt[c] > 0) replaced++;
                }
            return why;
        }

        /// <summary>
        /// A building dropped on a belt line splices into it (Yassine, 9 Nov): null when every belt under the footprint comes in through one of
        /// its in sides and leaves through its out side (a tower or store, with no out side, only where the line ends in it); otherwise
        /// "belt_crosses_<kind>". A bridge tile under it never splices. notTaken gets the first item on the line the building would not take, or -1.
        /// </summary>
        public string SpliceWhy(int kind, Vec2 pos, int rotation, out int notTaken)
        {
            notTaken = -1;
            var k = Tables.Buildings[kind];
            string crosses = "belt_crosses_" + k.Name;
            int ins = Sides.Rotate(InSidesFor(k, Rules), rotation), outs = Sides.Rotate(OutSidesFor(k), rotation);
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            bool Inside(int cell) { int x = cell % Grid.Width, y = cell / Grid.Width; return x >= x0 && x <= x1 && y >= y0 && y <= y1; }
            bool entered = false;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (bridgeAt[c] > 0) return crosses;
                    if (beltAt[c] == 0) continue;
                    ref readonly BeltPiece p = ref BeltPieces.items[beltAt[c] - 1];
                    for (int it = p.Head; it != -1; it = BeltItems.next[it]) if (notTaken < 0 && !KindTakes(k, BeltItems.item[it])) notTaken = BeltItems.item[it];
                    int from = Neighbour(c, p.In), to = Neighbour(c, p.Out);
                    if (from >= 0 && !Inside(from) && (beltAt[from] > 0 || buildingAt[from] > 0 || forkAt[from] > 0))
                    {
                        if ((ins & (1 << p.In)) == 0) return crosses;     // it comes in where the building does not take
                        entered = true;
                        if (beltAt[from] > 0)
                        {
                            ref readonly BeltPiece up = ref BeltPieces.items[beltAt[from] - 1];
                            for (int it = up.Head; it != -1; it = BeltItems.next[it]) if (notTaken < 0 && !KindTakes(k, BeltItems.item[it])) notTaken = BeltItems.item[it];
                        }
                    }
                    if (to >= 0 && !Inside(to) && (beltAt[to] > 0 || buildingAt[to] > 0 || forkAt[to] > 0) && (outs & (1 << p.Out)) == 0) return crosses; // it would leave where the building gives nothing
                }
            return entered || outs != 0 ? null : crosses;
        }

        /// <summary>Would a building of this kind take this item at all (a maker's open recipes, a tower's feeds, a store anything)?</summary>
        bool KindTakes(BuildingKind k, int item)
        {
            switch (k.Role)
            {
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    foreach (var r in k.Recipes) if (r.Uses(item) && RecipeOpen(r)) return true;
                    return false;
                case BuildingRole.Tower: return k.FeedByItem[item] != null;
                case BuildingRole.Storehouse: return true;
                case BuildingRole.Sink: foreach (int a in k.Accepts) if (a == item) return true; return false;
                default: return false;
            }
        }

        /// <summary>Takes up every belt piece under this footprint at once: full refund, the items on them to the pile, as Remove does. Returns how many.</summary>
        public int ClearBeltsUnder(int kind, Vec2 pos, EventBuffer events)
        {
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (bridgeAt[c] > 0 && Remove(BeltPieces.items[bridgeAt[c] - 1].Id, true, events) == null) n++;
                    if (beltAt[c] > 0 && Remove(BeltPieces.items[beltAt[c] - 1].Id, true, events) == null) n++;
                }
            return n;
        }

        /// <summary>
        /// What ClearBeltsUnder would give back, without doing it: per item, added into the array (its length the item count). The same
        /// sums as Remove: a plain tile's share of the belt price (with the fraction carried), a bridge's price, the items riding on them.
        /// </summary>
        public void BeltsUnderRefund(int kind, Vec2 pos, int[] into)
        {
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            int plain = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    for (int layer = 0; layer < 2; layer++)
                    {
                        int at = layer == 0 ? bridgeAt[c] : beltAt[c];
                        if (at <= 0) continue;
                        ref readonly BeltPiece p = ref BeltPieces.items[at - 1];
                        if (p.Bridge) { var bc = Tables.Belt.BridgeCost; for (int i = 0; i < bc.Items.Length; i++) into[bc.Items[i]] += Need(bc.Counts[i], 1f); }
                        else if (p.Water) { var wc = Tables.Belt.WaterCost; for (int i = 0; i < wc.Items.Length; i++) into[wc.Items[i]] += Need(wc.Counts[i], 1f); }
                        else plain++;
                        for (int it = p.Head; it != -1; it = BeltItems.next[it]) into[BeltItems.item[it]]++;
                    }
                }
            var tc = Tables.Belt.CostPerTile;
            for (int i = 0; i < tc.Items.Length; i++)
                into[tc.Items[i]] += (int)Math.Floor(TilePaidAhead[tc.Items[i]] + tc.Counts[i] * plain + 1e-4f); // as RefundTiles, one tile at a time, sums to this
        }

        void FootprintCells(int kind, Vec2 pos, out int x0, out int y0, out int x1, out int y1)
        {
            float half = Tables.Buildings[kind].Size * 0.5f;
            x0 = Grid.CellX(pos.x - half + 0.01f); x1 = Grid.CellX(pos.x + half - 0.01f);
            y0 = Grid.CellY(pos.y - half + 0.01f); y1 = Grid.CellY(pos.y + half - 0.01f);
        }

        /// <summary>
        /// 12 Nov (a camp among trees whose belt could not leave it): true when a cell beside this footprint can take a belt now (a free tile, or a
        /// belt, fork or building already there to link to). False: placed here, nothing can carry its goods away until a tree beside it is cut.
        /// </summary>
        public bool HasWayOut(int kind, Vec2 pos)
        {
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            bool free(int x, int y)
            {
                if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) return false;
                int c = y * Grid.Width + x;
                return beltAt[c] > 0 || forkAt[c] > 0 || buildingAt[c] > 0 || CheckBeltTile(c) == null;
            }
            for (int x = x0; x <= x1; x++) if (free(x, y0 - 1) || free(x, y1 + 1)) return true;
            for (int y = y0; y <= y1; y++) if (free(x0 - 1, y) || free(x1 + 1, y)) return true;
            return false;
        }

        static Vec2 Step(int side) => side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
    }
}
