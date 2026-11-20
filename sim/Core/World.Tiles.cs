using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The tile is the unit: one map cell. Everything built stands on whole tiles. A side of a tile takes or gives, and two touching tiles
    // with a giving side against a taking side feed each other. A belt tile stores only the side its items leave by; the side they come in
    // by follows from who feeds it, so a tile turns by itself when its feeder is beside it.
    public sealed partial class World
    {
        /// <summary>Per cell, the slot plus one of what stands there, 0 for nothing.</summary>
        readonly int[] beltAt, forkAt, buildingAt;

        /// <summary>Per cell, the slot plus one of the bridge riding over the belt on beltAt. A bridge with nothing below stands on beltAt, so this is only ever set over a belt.</summary>
        readonly int[] bridgeAt;

        /// <summary>A line may run over this many touching belts, a bridge tile each. One more refuses it.</summary>
        public const int MaxBridgesInRow = 3;

        /// <summary>
        /// What one bridge tile weighs for the router: four belt tiles, the rule, plus the four turns any way round has to make, because a
        /// turn weighs four tiles (RouteTiles) and the rule compares tiles walked. So a way round two tiles longer wins, one four longer does not.
        /// </summary>
        const int BridgeRouteSteps = 4 + 4 * 4;

        /// <summary>While a Check previews belt tiles: cell to out side, seen as if they were laid.</summary>
        readonly Dictionary<int, int> tilePreview = new Dictionary<int, int>();

        public static int Opposite(int side) => (side + 2) % 4;

        /// <summary>The cell one tile away on this side (0 north, 1 east, 2 south, 3 west), or -1 off the map.</summary>
        public int Neighbour(int cell, int side)
        {
            int x = cell % Grid.Width, y = cell / Grid.Width;
            if (side == 0) y++; else if (side == 1) x++; else if (side == 2) y--; else x--;
            return x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height ? -1 : y * Grid.Width + x;
        }

        /// <summary>The side of cell a that touches cell b, or -1 when they do not touch.</summary>
        public int SideToward(int a, int b)
        {
            for (int s = 0; s < 4; s++) if (Neighbour(a, s) == b) return s;
            return -1;
        }

        public int BeltOn(int cell) => beltAt[cell] - 1;
        public int ForkOn(int cell) => forkAt[cell] - 1;

        /// <summary>The bridge riding over the belt on this cell, -1 for none. A bridge with nothing below is BeltOn.</summary>
        public int BridgeOn(int cell) => bridgeAt[cell] - 1;

        /// <summary>A crossed tile, or a bridge alone: what stands here runs straight and never turns.</summary>
        public bool Pinned(int cell) => bridgeAt[cell] > 0 || (beltAt[cell] > 0 && BeltPieces.items[beltAt[cell] - 1].Bridge);

        /// <summary>The belt piece on this cell that reaches this side, -1 for none. On a crossed tile each side belongs to one of the two pieces.</summary>
        public int PieceTouching(int cell, int side)
        {
            int up = bridgeAt[cell] - 1;
            return up >= 0 && BeltPieces.items[up].Out % 2 == side % 2 ? up : beltAt[cell] - 1;
        }

        /// <summary>TileOut, seen from one side of the cell: on a crossed tile, the side the piece reaching that side gives by.</summary>
        public int OutOn(int cell, int side)
        {
            if (tilePreview.Count > 0 && tilePreview.TryGetValue(cell, out int o)) return o & 15;
            int p = PieceTouching(cell, side);
            return p >= 0 ? BeltPieces.items[p].Out : -1;
        }
        public int BuildingOn(int cell) => buildingAt[cell] - 1;

        /// <summary>Nothing built on this cell: no building, belt or fork.</summary>
        public bool TileEmpty(int cell) => buildingAt[cell] == 0 && forkAt[cell] == 0 && TileOut(cell) < 0;

        /// <summary>The side a belt tile gives by, -1 when no belt stands here (or is previewed here).</summary>
        public int TileOut(int cell)
        {
            if (tilePreview.Count > 0 && tilePreview.TryGetValue(cell, out int o)) return o & 15;
            return beltAt[cell] > 0 ? BeltPieces.items[beltAt[cell] - 1].Out : -1;
        }

        /// <summary>Does this building take on this side (after its rotation)?</summary>
        public bool TakesOn(int slot, int side)
        {
            ref readonly Building b = ref Buildings.items[slot];
            return TakesInput(b.Kind) && (Sides.Rotate(InSidesOf(b.Kind), b.Rotation) & (1 << side)) != 0;
        }

        /// <summary>
        /// 18 Nov: is the tile cell of this building, on its side side (0 north to 3 west), one of its doors? A kind with no DoorTiles: every tile.
        /// Tiles count from 0 clockwise along the side.
        /// </summary>
        public bool DoorAt(int slot, int cell, int side)
        {
            ref readonly Building b = ref Buildings.items[slot];
            var doors = Tables.Buildings[b.Kind].DoorTiles;
            if (doors == null || Rules < RulesDoors) return true;
            return Array.IndexOf(doors, DoorIndex(b, cell, side)) >= 0;
        }

        int DoorIndex(in Building b, int cell, int side)
        {
            float e = 0.01f;
            int x0 = Grid.CellX(b.Pos.x - b.Half + e), x1 = Grid.CellX(b.Pos.x + b.Half - e), y0 = Grid.CellY(b.Pos.y - b.Half + e), y1 = Grid.CellY(b.Pos.y + b.Half - e);
            int x = cell % Grid.Width, y = cell / Grid.Width;
            switch (side)
            {
                case 0: return x - x0;
                case 1: return y1 - y;
                case 2: return x1 - x;
                default: return y - y0;
            }
        }

        /// <summary>18 Nov: the doors of the building in this slot, as tile centres on its edge and the side each opens on (for world and the placing tool).</summary>
        public void Doors(int slot, List<(Vec2 at, int side)> into)
        {
            into.Clear();
            ref readonly Building b = ref Buildings.items[slot];
            var doors = Tables.Buildings[b.Kind].DoorTiles;
            if (doors == null) return;
            float e = 0.01f, h = Grid.CellSize * 0.5f;
            int x0 = Grid.CellX(b.Pos.x - b.Half + e), x1 = Grid.CellX(b.Pos.x + b.Half - e), y0 = Grid.CellY(b.Pos.y - b.Half + e), y1 = Grid.CellY(b.Pos.y + b.Half - e);
            foreach (int i in doors)
            {
                if (i < 0 || i > x1 - x0) continue;
                into.Add((Grid.CellCentre(y1 * Grid.Width + x0 + i) + new Vec2(0, h), 0));
                into.Add((Grid.CellCentre((y1 - i) * Grid.Width + x1) + new Vec2(h, 0), 1));
                into.Add((Grid.CellCentre(y0 * Grid.Width + x1 - i) + new Vec2(0, -h), 2));
                into.Add((Grid.CellCentre((y0 + i) * Grid.Width + x0) + new Vec2(-h, 0), 3));
            }
        }

        /// <summary>Does this building give on this side (after its rotation)?</summary>
        public bool GivesOn(int slot, int side)
        {
            ref readonly Building b = ref Buildings.items[slot];
            return GivesOutput(b.Kind) && (Sides.Rotate(OutSidesOf(b.Kind), b.Rotation) & (1 << side)) != 0;
        }

        /// <summary>A belt or a building on this side of the cell gives into it (a fork is asked apart: it gives only into a belt that comes from it).</summary>
        bool FedFrom(int cell, int side)
        {
            int n = Neighbour(cell, side);
            if (n < 0) return false;
            if (OutOn(n, Opposite(side)) == Opposite(side)) return true;
            // A junction dropped on a running belt feeds on as the tile it replaced did (his 13:27 game, 9 Nov): a belt pointing straight into it
            // from the far side makes it the feeder of the tile straight past it, ahead of a free giver beside that tile (a camp at a corner).
            if (buildingAt[n] > 0 && IsJunction(buildingAt[n] - 1) && JunctionPassesToward(n, Opposite(side))) return true;
            return buildingAt[n] > 0 && !GivesFreely(buildingAt[n] - 1) && GivesOn(buildingAt[n] - 1, Opposite(side));
        }

        /// <summary>
        /// Items run through the junction on this cell toward dir: a belt (or a junction itself fed that way, a row of them) points straight
        /// into it from the opposite side.
        /// </summary>
        bool JunctionPassesToward(int cell, int dir)
        {
            for (int hops = 0; hops < 8; hops++)
            {
                int behind = Neighbour(cell, Opposite(dir));
                if (behind < 0 || BeltBars(behind, cell)) return false;
                if (OutOn(behind, dir) == dir) return true;                                    // a belt running into it that way
                if (buildingAt[behind] == 0 || !IsJunction(buildingAt[behind] - 1)) return false;
                cell = behind;                                                                  // a junction behind it: look past that one too
            }
            return false;
        }

        /// <summary>This building has no fixed giving side: what points away from it decides (a junction gives freely too; a kind with its sides set does not).</summary>
        bool GivesFreely(int slot)
        {
            var k = Tables.Buildings[Buildings.items[slot].Kind];
            return (k.OutSides < 0 || k.Role == BuildingRole.Merge) && GivesOutput(Buildings.items[slot].Kind);
        }

        bool IsJunction(int slot) => Tables.Buildings[Buildings.items[slot].Kind].Role == BuildingRole.Merge;

        /// <summary>Something feeds this junction: a belt pointing in, a building giving into it, a fork (as of the last links).</summary>
        /// <summary>A router other than this one touches the giver.</summary>
        bool TouchesOtherRouter(int giver, int except)
        {
            int cell = Grid.CellOf(Buildings.items[giver].Pos);
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(cell, s);
                if (n >= 0 && buildingAt[n] > 0 && buildingAt[n] - 1 != except && IsJunction(buildingAt[n] - 1)) return true;
            }
            return false;
        }

        /// <summary>Something other than a router gives into this router: a belt pointing in, a fork, a building giving on that side. Read from the tiles.</summary>
        bool FedFromOutside(int slot)
        {
            int cell = Grid.CellOf(Buildings.items[slot].Pos);
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(cell, s);
                if (n < 0 || BeltBars(cell, n)) continue;
                if (OutOn(n, Opposite(s)) == Opposite(s) || forkAt[n] > 0) return true;
                if (buildingAt[n] > 0 && buildingAt[n] - 1 != slot && !IsJunction(buildingAt[n] - 1) && GivesOn(buildingAt[n] - 1, Opposite(s))) return true;
            }
            return false;
        }

        bool JunctionFed(int slot)
        {
            ref readonly Building b = ref Buildings.items[slot];
            return b.InPieceCount + b.InFromCount + b.InForkCount > 0;
        }

        /// <summary>
        /// A junction touching a building with no belt between gives only into a side that takes and does not give (a tower, a store, a maker's back).
        /// Two junctions touching link like a belt tile between them (DESIGN.md, 8 Nov), one way only: the first gives into the second along the way
        /// its items travel (JunctionPush), never back. It takes from a building that gives as any taker does.
        /// </summary>
        bool JunctionBounces(int giver, int taker, int takerSide)
        {
            if (!IsJunction(giver)) return false;
            if (IsJunction(taker))
            {
                int toward = Opposite(takerSide); // the side of the giver the taker stands on
                int gp = giver < junctionPush.Length ? junctionPush[giver] : 0, tp = taker < junctionPush.Length ? junctionPush[taker] : 0;
                // 14 Nov evening (HisBuilds 23, "Why doesn't this router propose the other side as well?": a router put back beside another, no way
                // marked between them, never passed it anything): with no mark either way, a router fed from outside gives into a touching router
                // nothing outside feeds. One way only, so the pair never hands items back and forth.
                if (Rules >= RulesRouterFlow)
                {
                    // 14 Nov evening (router review C5, his yes): a pair of touching routers passes one way only. The ways the belts mark decide
                    // when they agree; else a router fed from outside feeds one nothing outside feeds; else, along a line of routers the belts mark
                    // (neither fed from outside), the one placed first feeds the other. Two fed head on, or two with no belt near, do not link.
                    bool forward = (gp & (1 << toward)) != 0, back = (tp & (1 << takerSide)) != 0;
                    if (forward != back) return !forward;
                    bool giverFed = FedFromOutside(giver), takerFed = FedFromOutside(taker);
                    if (giverFed != takerFed) return !giverFed;
                    if (giverFed) return true;                                                         // both fed: head on, no link
                    // 14 Nov evening (shift-world's column, towers on both sides: the top router got nothing): neither fed from outside, the pair
                    // links when the giver is in a chain (another router touches it, or a belt marks a way); a lone pair with nothing near does not.
                    if ((gp | tp) == 0 && !TouchesOtherRouter(giver, taker)) return true;
                    return Buildings.items[giver].Id > Buildings.items[taker].Id;
                }
                if (Rules >= RulesCornerJoin && (gp & (1 << toward)) == 0 && (tp & (1 << takerSide)) == 0 && (gp & (1 << takerSide)) == 0
                    && FedFromOutside(giver) && !FedFromOutside(taker)) return false;
                return (gp & (1 << toward)) == 0 || (tp & (1 << takerSide)) != 0;
            }
            return GivesOn(taker, takerSide); // a maker with its sides set takes from it on its back, where it does not give
        }

        /// <summary>
        /// Per junction (building slot), the ways its items travel as side bits: a belt in on its west side runs east through it, a belt out on its north
        /// side draws north, a fork giving into it pushes on. A way carries on through touching junctions, forward and back along the line, so in a row
        /// of junctions every one knows the way of the row. Two touching junctions link when the first carries the way toward the second and the
        /// second does not carry it back (head on: no link). Filled by Relink before the buildings link.
        /// </summary>
        int[] junctionPush = new int[0];

        /// <summary>
        /// 13 Nov evening (his stuck arrows: a junction dropped on the bend at the top of a column of junctions forgot the bend went south, and
        /// nothing passed down the column): per junction id put on a belt tile, that tile's way out as a side bit; it spreads along the row like a
        /// belt's. Null until the first one (a save from before it loads with none).
        /// </summary>
        [SaveAdded] Dictionary<int, int> junctionWays;

        void FillJunctionPush()
        {
            if (junctionPush.Length < Buildings.High) junctionPush = new int[Math.Max(Buildings.High, 64)];
            Array.Clear(junctionPush, 0, junctionPush.Length);
            bool any = false;
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[p];
                if (q.NextType == BeltNext.Building && IsJunction(q.NextSlot)) { junctionPush[q.NextSlot] |= 1 << q.Out; any = true; }
            }
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Buildings.IsAlive(b) || !IsJunction(b)) continue;
                int cell = Grid.CellOf(Buildings.items[b].Pos);
                if (junctionWays != null && junctionWays.TryGetValue(Buildings.items[b].Id, out int way))   // the way of the belt tile it replaced
                {
                    // 14 Nov (his towers' routers: "I removed and re-created the router and now it works"): the remembered way stood for good once the
                    // belts round it changed. It counts only toward a router on that side (the column of routers it was kept for); toward a belt,
                    // a building or open ground the router reads what touches it now, as a new one does.
                    if (Rules >= RulesRunOnIntoBelt)
                        for (int s = 0; s < 4; s++)
                        {
                            int ns = Neighbour(cell, s);
                            if ((way & (1 << s)) != 0 && (ns < 0 || buildingAt[ns] == 0 || !IsJunction(buildingAt[ns] - 1))) way &= ~(1 << s);
                        }
                    if (way != 0) { junctionPush[b] |= way; any = true; }
                }
                for (int side = 0; side < 4; side++)
                {
                    int n = Neighbour(cell, side);
                    if (n < 0) continue;
                    if (beltAt[n] > 0)
                    {
                        ref readonly BeltPiece t = ref BeltPieces.items[PieceTouching(n, Opposite(side))];
                        if (t.In == Opposite(side) && t.Out != Opposite(side)) { junctionPush[b] |= 1 << side; any = true; } // a belt leaving it draws that way
                    }
                    else if (forkAt[n] > 0) { junctionPush[b] |= 1 << Opposite(side); any = true; } // a fork beside it pushes in
                }
            }
            if (!any) return;
            // Along each row of touching junctions the ways spread both up and down the line, until nothing changes (each junction holds at most four bits).
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int b = 0; b < Buildings.High; b++)
                {
                    if (!Buildings.IsAlive(b) || !IsJunction(b) || junctionPush[b] == 0) continue;
                    int cell = Grid.CellOf(Buildings.items[b].Pos);
                    for (int side = 0; side < 4; side++)
                    {
                        if ((junctionPush[b] & (1 << side)) == 0) continue;
                        for (int k = 0; k < 2; k++)
                        {
                            int d = k == 0 ? side : Opposite(side);
                            int n = Neighbour(cell, d);
                            if (n < 0 || buildingAt[n] == 0 || BeltBars(cell, n)) continue;
                            int o = buildingAt[n] - 1;
                            if (!IsJunction(o) || (junctionPush[o] & (1 << side)) != 0) continue;
                            junctionPush[o] |= 1 << side;
                            changed = true;
                        }
                    }
                }
            }
        }

        /// <summary>An unloader against the store it empties: what it takes from the pile must not go straight back in.</summary>
        bool UnloadsInto(int giver, int taker)
        {
            var into = Tables.Buildings[Buildings.items[taker].Kind].Role;
            return Tables.Buildings[Buildings.items[giver].Kind].Role == BuildingRole.Unloader && (into == BuildingRole.Storehouse || into == BuildingRole.Sink);
        }

        /// <summary>
        /// On this side of the cell stands a building with no fixed giving side. It gives into a belt's first tile: behind that tile, or
        /// beside it when a line leaves the building and turns on its first tile. A belt that something else feeds runs past it.
        /// </summary>
        bool FreeGiverOn(int cell, int side)
        {
            int n = Neighbour(cell, side);
            return n >= 0 && buildingAt[n] > 0 && GivesFreely(buildingAt[n] - 1);
        }

        /// <summary>
        /// The side a belt tile's items come in by: the one behind it when something feeds it there, else its only feeder on a flank (it
        /// turns), else a fork touching it, else behind it.
        /// </summary>
        public int InSide(int cell, int outSide)
        {
            int back = Opposite(outSide);
            if (Pinned(cell)) return back;
            int drawn = DrawnSide(cell);                                     // 12 Nov: it takes from where it was drawn from, never turning by itself
            if (drawn >= 0) return drawn != outSide ? drawn : back;
            int behind = Neighbour(cell, back);
            if (FedFrom(cell, back) || (behind >= 0 && forkAt[behind] > 0)) return back;
            int feeders = 0, only = -1;
            for (int s = 0; s < 4; s++)
                if (s != outSide && s != back && FedFrom(cell, s)) { feeders++; only = s; }
            if (feeders == 1) return only;
            if (feeders > 1 || FreeGiverOn(cell, back)) return back;
            for (int s = 0; s < 4; s++)
                if (s != outSide && s != back && FreeGiverOn(cell, s)) { feeders++; only = s; }
            if (feeders == 1) return only;
            for (int s = 0; s < 4; s++)
            {
                if (s == outSide || s == back) continue;
                int n = Neighbour(cell, s);
                if (n >= 0 && forkAt[n] > 0) return s;
            }
            return back;
        }

        /// <summary>
        /// A belt tile takes from this side: the side behind it, or a flank when nothing feeds it otherwise and it turns toward that flank. A
        /// belt already running past is no taker: only a merge dropped on it joins two belts.
        /// </summary>
        public bool BeltTakesFrom(int cell, int side)
        {
            int o = OutOn(cell, side);
            if (o < 0 || o == side) return false;
            int back = Opposite(o);
            int drawn = DrawnSide(cell);
            // 12 Nov: only the side it was drawn from. 13 Nov evening (his belt ending on the side of the forge's belt stayed an open end): and a
            // belt's end arriving on its flank, the 9 Nov side join; a building beside it still gives nothing.
            if (drawn >= 0 && !Pinned(cell))
            {
                // 13 Nov evening: a line started (or ended) on open ground beside a building takes nothing from that building (NoBuildingFeed).
                int nb = Neighbour(cell, side);
                if (NoBuildingFeed(cell) && nb >= 0 && buildingAt[nb] > 0) return false;
                return side == (drawn != o ? drawn : back) || BeltEndArrives(cell, side);
            }
            if (side == back) return true;
            if (Pinned(cell)) return false;
            int behind = Neighbour(cell, back);
            if (FedFrom(cell, back) || FreeGiverOn(cell, back) || (behind >= 0 && forkAt[behind] > 0)) return false;
            for (int s = 0; s < 4; s++)
                if (s != o && s != back && s != side && (FedFrom(cell, s) || FreeGiverOn(cell, s))) return false;
            return true;
        }

        /// <summary>The belt tile on this cell was drawn from open ground beside a building and takes nothing from any building (bit 8 of its drawn side).</summary>
        bool NoBuildingFeed(int cell) => beltAt[cell] > 0 && (BeltPieces.items[beltAt[cell] - 1].DrawnInPlus1 & 8) != 0;

        /// <summary>
        /// A building on this side of this belt tile gives into it: the tile takes from that side (it was drawn from there, and not from open
        /// ground beside it), or a line was drawn from that building onto its flank (bits 16 to 128 of its drawn side, one per side: Yassine's mason
        /// joined to the belt in front of it, 13 Nov evening). Never into a tile running toward the building.
        /// </summary>
        public bool BuildingFeeds(int cell, int side)
        {
            if (beltAt[cell] == 0) return false;
            int touched = PieceTouching(cell, side);
            ref readonly BeltPiece t = ref BeltPieces.items[touched];
            if (t.Out == side) return false;
            if (touched == beltAt[cell] - 1 && (t.DrawnInPlus1 & (16 << side)) != 0) return true;
            // 14 Nov (Yassine: "M ----" flows, "M |" does not by itself): a tile drawn by hand that runs straight away from a building the player
            // put there is fed by it, however the line began (open ground beside it included); a belt passing across its front still needs the
            // drag from the building onto it (the flank join above).
            // 15 Nov (HisBuilds 28, "a belt passing near the output ... is considered it"): from rules 13 only a line that begins there, its way in
            // facing the building; a line arriving from elsewhere that turns away in front of it is passing by.
            // 16 Nov (his overflow on the abbey: a line drawn from the tile beside it that turned at once toward the base got nothing): from rules 16
            // a line that begins there, its way in facing the building, is fed whichever way it then runs.
            if (Rules >= RulesFeedBeside && !LegacyBeltJoins && (t.Out == Opposite(side) || (Rules >= RulesLineBegins && t.In == side)) && touched == beltAt[cell] - 1 && !t.Bridge && handDrawn.Contains(t.Id)
                && (Rules < RulesOwnLine || t.In == side))
            {
                int nb = Neighbour(cell, side);
                if (nb >= 0 && buildingAt[nb] > 0 && playerBuilt.Contains(Buildings.items[buildingAt[nb] - 1].Id)) return true;
            }
            return t.In == side && !(touched == beltAt[cell] - 1 && (t.DrawnInPlus1 & 8) != 0);
        }

        /// <summary>
        /// 13 Nov evening (world draws side joins): the sides of this belt tile, other than its own way in, that really feed it, as bits 1 << side:
        /// a building giving into it on that side (a maker joined on its flank) or a belt end arriving there. 0 when only its way in feeds it.
        /// </summary>
        public byte FlankInputs(int cell)
        {
            if (beltAt[cell] == 0) return 0;
            ref readonly BeltPiece t = ref BeltPieces.items[beltAt[cell] - 1];
            int bits = 0;
            for (int side = 0; side < 4; side++)
            {
                if (side == t.In || side == t.Out) continue;
                int n = Neighbour(cell, side);
                if (n < 0) continue;
                bool building = buildingAt[n] > 0 && GivesOn(buildingAt[n] - 1, Opposite(side)) && BuildingFeeds(cell, side);
                if (building || BeltEndArrives(cell, side)) bits |= 1 << side;
            }
            return (byte)bits;
        }

        /// <summary>
        /// 16 Nov, rules 18 (a line laid tile by tile backwards: no side join carries it any more): a piece just laid pointing by outSide into a belt
        /// tile whose own way in has nothing coming (a line's dry first tile, not pinned) becomes that tile's way in, a corner: the same line.
        /// </summary>
        public void TakeInFrom(int cell, int outSide)
        {
            if (Rules < RulesTakeOver || LegacyBeltJoins) return;
            int n = Neighbour(cell, outSide);
            if (n < 0 || beltAt[n] == 0 || buildingAt[n] > 0 || forkAt[n] > 0 || Pinned(n)) return;
            ref BeltPiece t = ref BeltPieces.items[beltAt[n] - 1];
            int from = Opposite(outSide);
            if (t.In == from || t.Out == from || FedFrom(n, t.In)) return;
            t.DrawnInPlus1 = (byte)((t.DrawnInPlus1 & 0xF0 & ~8) | (from + 1));
            t.In = (byte)from;
            SetBeltEnds(ref t);
            LinksChanged();
        }

        /// <summary>The tile on this side of a belt tile is a belt tile (not a bridge, nothing between) whose items leave toward this one.</summary>
        bool BeltEndArrives(int cell, int side)
        {
            int n = Neighbour(cell, side);
            if (n < 0 || beltAt[n] == 0 || BeltBars(n, cell)) return false;
            return BeltPieces.items[beltAt[n] - 1].Out == Opposite(side) && !BeltPieces.items[beltAt[n] - 1].Bridge;
        }

        /// <summary>
        /// The tile on this side of a cell is the open end of a belt that carries something, not aimed at the cell and not leaving from it:
        /// what stands on the cell can take its items, as if the belt had been laid after it.
        /// </summary>
        public bool EndTurnsInto(int cell, int side)
        {
            int n = Neighbour(cell, side), back = Opposite(side);
            if (n < 0 || beltAt[n] == 0 || BeltBars(n, cell) || Pinned(n)) return false;
            if (DrawnSide(n) >= 0) return false;                            // 12 Nov: an end that merely touches a new building does not turn into it
            int o = TileOut(n);
            if (o == back || TileHasNext(n, o) || InSide(n, o) == back) return false;
            for (int s = 0; s < 4; s++) if (s != o && s != back && (FedFrom(n, s) || FreeGiverOn(n, s))) return true;
            return false;
        }

        /// <summary>
        /// 14 Nov (Yassine's stub from a lumber camp stopped one tile short of his line's first tile): the belt tile on this cell takes from this side
        /// as it stands, its way in faces that side and nothing stands between: a line ending on the tile beside it can run on into it and the tile
        /// keeps its way in and out.
        /// </summary>
        public bool TakesAsItStands(int cell, int side)
        {
            int n = Neighbour(cell, side);
            if (n < 0 || beltAt[cell] == 0 || Pinned(cell) || BeltBars(n, cell)) return false;
            int o = TileOut(cell);
            return o >= 0 && o != side && InSide(cell, o) == side && BeltTakesFrom(cell, side);
        }

        /// <summary>Open ends beside what just went up on these tiles turn to feed it, when it takes on that side. A fork takes on all of them.</summary>
        void TurnOpenEndsInto(int building, int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int cell = y * Grid.Width + x;
                    for (int s = 0; s < 4; s++)
                    {
                        if (!EndTurnsInto(cell, s) || (building >= 0 && !TakesOn(building, s))) continue;
                        BeltPieces.items[beltAt[Neighbour(cell, s)] - 1].Out = (byte)Opposite(s);
                        LinksChanged();
                    }
                }
        }

        /// <summary>
        /// Read only, for the ghost and the build alike: how the belt tile on side s of a junction's cell would join it. 0 not at all, 1 a loose
        /// output end (it turns to give into the junction), 2 a loose start (it takes from the junction).
        /// </summary>
        public int LooseEndJoin(int junctionCell, int s)
        {
            int n = Neighbour(junctionCell, s), toward = Opposite(s);
            if (LegacyBeltJoins || n < 0 || beltAt[n] == 0 || buildingAt[n] > 0 || Pinned(n) || BeltBars(n, junctionCell)) return 0;
            ref readonly BeltPiece t = ref BeltPieces.items[beltAt[n] - 1];
            int o = t.Out, drawn = DrawnSide(n);
            if (o == toward) return 0;                                                           // it already runs into the junction
            if (!TileHasNext(n, o) && drawn != toward) return 1;
            int inSide = drawn >= 0 ? drawn : t.In;
            if (Rules >= RulesRunOnIntoBelt)
            {
                // 14 Nov (his towers' column: a router put beside a belt fed by another router took that belt for itself and turned its way in;
                // and a router put on the tile behind a line drawn from open ground did not feed it). A start with a building or router giving on its
                // way in is fed, never taken; a start whose way in faces the new router takes from it (3), by its own way, never turned.
                int behind = Neighbour(n, inSide);
                if (inSide != toward && behind >= 0 && buildingAt[behind] > 0 && GivesOn(buildingAt[behind] - 1, Opposite(inSide))) return 0;
                if (inSide == toward && (t.DrawnInPlus1 & 8) != 0) return 3;
            }
            if (inSide != toward && !FedFrom(n, inSide) && !BeltEndArrives(n, inSide)) return 2;
            return 0;
        }

        /// <summary>
        /// 13 Nov evening (Yassine: "if the belt isn't properly connected to some other things, it could be attached to the router nearby"): the belt
        /// tile on side s of a junction's cell joins it when it is a loose end. An end whose output goes nowhere bends its last tile into the junction;
        /// a start fed by nothing takes from the junction. An end already linked, and a belt passing alongside, are left exactly as they are.
        /// True when it joined.
        /// </summary>
        bool JoinLooseEnd(int junctionCell, int s)
        {
            int mode = LooseEndJoin(junctionCell, s);
            if (mode == 0) return false;
            int n = Neighbour(junctionCell, s), toward = Opposite(s);
            ref BeltPiece t = ref BeltPieces.items[beltAt[n] - 1];
            int drawn = DrawnSide(n);
            if (mode == 3)
            {
                // Its way in faces the router: it takes from it now (the "nothing from a building beside its open start" bit is dropped).
                t.DrawnInPlus1 = (byte)(t.DrawnInPlus1 & ~8);
                LinksChanged();
                return true;
            }
            if (mode == 1)
            {
                // A loose output end: its last tile turns to give into the junction (its drawn side stays: a straight end becomes a bend).
                t.Out = (byte)toward;
                if (drawn < 0) t.In = (byte)Opposite(toward);
                SetBeltEnds(ref t);
                LinksChanged();
                return true;
            }
            // A loose start: it takes from the junction instead of from nothing.
            t.DrawnInPlus1 = (byte)((t.DrawnInPlus1 & 0xF8) | (toward + 1));
            t.In = (byte)toward;
            SetBeltEnds(ref t);
            LinksChanged();
            return true;
        }

        /// <summary>A junction the player just placed takes in the loose belt ends touching it (JoinLooseEnd on each side).</summary>
        public void JoinLooseEndsAround(int junctionId)
        {
            if (LegacyBeltJoins || !Buildings.TryResolve(junctionId, out int b) || !IsJunction(b)) return;
            int cell = Grid.CellOf(Buildings.items[b].Pos);
            for (int s = 0; s < 4; s++) JoinLooseEnd(cell, s);
        }

        /// <summary>After a belt is laid: its first and last tiles join a junction they touch when they are loose ends (JoinLooseEnd).</summary>
        void JoinEndsToJunctions(int cell)
        {
            if (LegacyBeltJoins || beltAt[cell] == 0) return;
            for (int s = 0; s < 4; s++)
            {
                int j = Neighbour(cell, s);
                if (j >= 0 && buildingAt[j] > 0 && IsJunction(buildingAt[j] - 1) && JoinLooseEnd(j, Opposite(s))) return;
            }
        }

        void TurnOpenEndsInto(int building)
        {
            ref readonly Building b = ref Buildings.items[building];
            TurnOpenEndsInto(building, Grid.CellX(b.Pos.x - b.Half + 0.01f), Grid.CellX(b.Pos.x + b.Half - 0.01f), Grid.CellY(b.Pos.y - b.Half + 0.01f), Grid.CellY(b.Pos.y + b.Half - 0.01f));
        }

        /// <summary>A belt laid along these points would end against the flank of a running belt: it stops there until a merge goes on that tile.</summary>
        public bool BeltEndsBesideBelt(IReadOnlyList<Vec2> points) => BeltEndsBesideBelt(points, out _);

        /// <summary>The same, with the tile of the belt it ends against (where a merge would join them), or -1.</summary>
        public bool BeltEndsBesideBelt(IReadOnlyList<Vec2> points, out int flank)
        {
            flank = -1;
            if (!WalkTiles(points, walkCells, walkOuts)) return false;
            int count = walkCells.Count, last = walkCells[count - 1];
            int arriving = walkOuts[count - 1], n = Neighbour(last, arriving);
            if (TileOut(last) >= 0 && count > 1) { arriving = walkOuts[count - 2]; n = last; }
            else if (!TileEmpty(last)) return false;
            if (n < 0) return false;
            flank = n;
            int o = OutOn(n, Opposite(arriving));
            return o >= 0 && o != Opposite(arriving) && !BeltJoins(n, Opposite(arriving));
        }

        /// <summary>
        /// A belt end arriving on this side of a belt tile joins it (Yassine, 9 Nov: side joins work, the 5 Nov rule is withdrawn): from behind, or
        /// onto its side, its items merge in turn with the ones already on it. Not head on, and not onto a bridge tile's side.
        /// </summary>
        public bool BeltJoins(int cell, int side)
        {
            int o = OutOn(cell, side);
            if (o < 0 || o == side) return false;
            return side == Opposite(o) || !Pinned(cell) || BeltTakesFrom(cell, side);
        }

        /// <summary>Something takes what leaves this belt tile by outSide: a fork, a belt that takes from this side, a building taking on that side.</summary>
        public bool TileHasNext(int cell, int outSide)
        {
            int n = Neighbour(cell, outSide);
            if (n < 0 || BeltBars(cell, n)) return false;
            if (forkAt[n] > 0) return true;
            if (OutOn(n, Opposite(outSide)) >= 0) return Rules >= RulesTakeOver && !LegacyBeltJoins ? InSide(n, OutOn(n, Opposite(outSide))) == Opposite(outSide) : BeltJoins(n, Opposite(outSide));
            return buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, Opposite(outSide));
        }

        /// <summary>How a belt tile looks now, worked out fresh from its neighbours (also over a preview).</summary>
        public void TileLook(int cell, int outSide, out int inSide, out bool openEnd)
        {
            inSide = InSide(cell, outSide);
            openEnd = !TileHasNext(cell, outSide);
        }

        /// <summary>Shows one belt tile as if laid, for the look functions, until ClearTilePreview.</summary>
        public void PreviewTile(int cell, int outSide) => tilePreview[cell] = outSide;

        /// <summary>
        /// 13 Nov evening (Yassine's piece beside a lumber camp: the ghost took from the camp on its flank, the built piece ran straight): the
        /// same, with the side it is drawn from, worked out exactly as AddBeltTile stores it (drawnIn -1 or the out side: from behind), so the
        /// look functions read the preview as they will read the piece once laid. Packed in the same value (out side, drawn side + 1 times 16).
        /// </summary>
        public void PreviewTile(int cell, int outSide, int drawnIn)
        {
            int d = LegacyBeltJoins ? -1 : drawnIn >= 0 && drawnIn != outSide ? drawnIn : Opposite(outSide);
            tilePreview[cell] = outSide | ((d + 1) << 4);
        }
        public void ClearTilePreview() => tilePreview.Clear();

        /// <summary>Stamps the building map; a ruin still stands on its tiles.</summary>
        void StampBuildingTiles()
        {
            Array.Clear(buildingAt, 0, buildingAt.Length);
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                int x0 = Grid.CellX(b.Pos.x - b.Half + 0.01f), x1 = Grid.CellX(b.Pos.x + b.Half - 0.01f), y0 = Grid.CellY(b.Pos.y - b.Half + 0.01f), y1 = Grid.CellY(b.Pos.y + b.Half - 0.01f);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++) buildingAt[y * Grid.Width + x] = s + 1;
            }
        }

        /// <summary>The side of this building has a tile free beside it, for one more belt.</summary>
        bool SideFree(int slot, int side)
        {
            ref readonly Building b = ref Buildings.items[slot];
            int x0 = Grid.CellX(b.Pos.x - b.Half + 0.01f), x1 = Grid.CellX(b.Pos.x + b.Half - 0.01f), y0 = Grid.CellY(b.Pos.y - b.Half + 0.01f), y1 = Grid.CellY(b.Pos.y + b.Half - 0.01f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int n = Neighbour(y * Grid.Width + x, side);
                    if (n >= 0 && buildingAt[n] != slot + 1 && TileEmpty(n)) return true;
                }
            return false;
        }

        // ----- which way a belt flows -----

        /// <summary>
        /// A belt flows from what gives to what takes, whichever way it was drawn. True when its two end tiles say first and last are the
        /// wrong way round: more of them speak for the other direction. No word from either end, or a tie, keeps the order drawn.
        /// </summary>
        /// <param name="firstSaysOwn">13 Nov evening (PlaceBelt.PressedOn 0): the first end speaks only for what stands on its own tile, not for the
        /// buildings beside it. lastSaysOwn: the same for the last end (ReleasedOn 0).</param>
        public bool BeltDrawnBackwards(int first, int last, bool firstSaysOwn = false, bool lastSaysOwn = false)
        {
            bool firstGives, firstTakes, lastGives, lastTakes;
            if (firstSaysOwn) TileSays(first, out firstGives, out firstTakes); else EndSays(first, out firstGives, out firstTakes);
            if (lastSaysOwn) TileSays(last, out lastGives, out lastTakes); else EndSays(last, out lastGives, out lastTakes);
            // 12 Nov (the router's sawmill to a fed junction, refused no_input after it was turned round): drawn from a building that gives into
            // a junction with a free side, it runs as drawn; a junction takes on any free side, fed or not.
            if (firstGives && buildingAt[first] > 0 && buildingAt[last] > 0 && IsJunction(buildingAt[last] - 1))
                for (int s = 0; s < 4; s++) if (SideFree(buildingAt[last] - 1, s)) return false;
            int along = (firstGives ? 1 : 0) + (lastTakes ? 1 : 0), against = (firstTakes ? 1 : 0) + (lastGives ? 1 : 0);
            return against > along;
        }

        /// <summary>
        /// What a tile says about a belt ending on it. Gives: a building that gives, a fed fork, a belt's open end. Takes: a building that
        /// takes, the first tile of a belt. A fork nothing feeds, or a belt tile with both a feeder and a way on, says nothing. An empty tile
        /// speaks for what touches it: a building's side, a fed fork.
        /// </summary>
        public void EndSays(int cell, out bool gives, out bool takes)
        {
            gives = takes = false;
            if (TileSays(cell, out gives, out takes)) return;
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(cell, s);
                if (n < 0) continue;
                if (forkAt[n] > 0 && ForkFed(forkAt[n] - 1)) gives = true;
                if (buildingAt[n] == 0) continue;
                int b = buildingAt[n] - 1;
                bool free = SideFree(b, Opposite(s));
                if (IsJunction(b)) { gives |= free; takes |= free && !JunctionFed(b); continue; }
                gives |= GivesOn(b, Opposite(s)) && free;
                takes |= TakesOn(b, Opposite(s)) && free;
            }
        }

        /// <summary>
        /// 12 Nov (world drew belt start caps from its own guess): something feeds this belt tile on its in side (a belt behind or on a flank,
        /// a building or fork giving into it). False: the belt starts here (draw its cap). False off a belt; a bridge tile always true.
        /// </summary>
        public bool BeltFedAt(Vec2 pos)
        {
            if (!Grid.InMap(pos)) return false;
            int c = Grid.CellOf(pos);
            if (beltAt[c] == 0) return false;
            if (bridgeAt[c] > 0) return true;
            TileSays(c, out _, out bool takes);
            return !takes;
        }

        /// <summary>The same, for what stands on the tile itself. False when nothing does.</summary>
        public bool TileSays(int cell, out bool gives, out bool takes)
        {
            gives = takes = false;
            if (buildingAt[cell] > 0)
            {
                int b = buildingAt[cell] - 1, k = Buildings.items[b].Kind;
                gives = GivesOutput(k); takes = TakesInput(k);
                if (IsJunction(b)) takes = !JunctionFed(b); // fed, a belt flows out of it like out of a fed fork; not yet, the way it was drawn
                return true;
            }
            if (forkAt[cell] > 0) { gives = ForkFed(forkAt[cell] - 1); return true; }
            int o = TileOut(cell);
            if (o < 0) return false;
            if (bridgeAt[cell] > 0) return true; // two belts run through it: it says nothing
            bool hasNext = TileHasNext(cell, o), fed = false;
            for (int s = 0; s < 4; s++)
            {
                if (s == o) continue;
                int n = Neighbour(cell, s);
                if (FedFrom(cell, s) || FreeGiverOn(cell, s) || (n >= 0 && forkAt[n] > 0)) fed = true;
            }
            gives = !hasNext;
            takes = !fed;
            return true;
        }

        /// <summary>
        /// Something really feeds this fork: a building, a belt that does not come out of a dead fork, or the fork before it in a chain. The
        /// chain links alone do not tell: a belt out of a dead fork makes the next fork count as fed, and that one then lists the dead fork
        /// as its follower. A loop feeds nothing.
        /// </summary>
        bool ForkFed(int fork, int depth = 0)
        {
            if (depth > 64) return false;
            int c = Splitters.items[fork].Cell;
            for (int s = 0; s < 4; s++)
            {
                int n = Neighbour(c, s);
                if (n < 0) continue;
                if (buildingAt[n] > 0 && GivesOn(buildingAt[n] - 1, Opposite(s))) return true;
                if (OutOn(n, Opposite(s)) == Opposite(s) && BeltFed(n, Opposite(s), depth + 1)) return true;
            }
            int up = Splitters.items[fork].Up;
            return up >= 0 && up != fork && Splitters.IsAlive(up) && ForkFed(up, depth + 1);
        }

        /// <summary>A belt tile is fed unless, walking back up it, it comes out of a dead fork or runs in a loop.</summary>
        bool BeltFed(int cell, int outSide, int depth)
        {
            for (int steps = 0; steps < Grid.CellCount; steps++)
            {
                int side = InSide(cell, outSide);
                int n = Neighbour(cell, side);
                if (n < 0) return true;
                if (forkAt[n] > 0) return ForkFed(forkAt[n] - 1, depth + 1);
                if (OutOn(n, Opposite(side)) != Opposite(side)) return true;
                cell = n;
                outSide = Opposite(side);
            }
            return false;
        }

        // ----- laying belts -----

        /// <summary>The cells a polyline of tile centres walks through, each with the side it leaves by (the last one keeps the last leg's side).</summary>
        bool WalkTiles(IReadOnlyList<Vec2> points, List<int> cells, List<int> outs)
        {
            cells.Clear(); outs.Clear();
            if (points == null || points.Count < 2) return false;
            if (points.Count == 2 && Grid.CellOf(points[0]) == Grid.CellOf(points[1]))
            {
                // A belt one tile long (8 Nov: allowed, so two junctions can stand a tile apart): it runs from what gives beside it to what takes.
                var drag = points[1] - points[0];
                int one = Grid.CellOf(points[0]), way = OneTileWay(one, drag.LengthSq <= 1e-8f ? -1 : Math.Abs(drag.x) >= Math.Abs(drag.y) ? (drag.x > 0 ? 1 : 3) : (drag.y > 0 ? 0 : 2));
                if (way < 0) return false;
                cells.Add(one); outs.Add(way);
                return true;
            }
            for (int i = 0; i + 1 < points.Count; i++)
            {
                int a = Grid.CellOf(points[i]), b = Grid.CellOf(points[i + 1]);
                int ax = a % Grid.Width, ay = a / Grid.Width, bx = b % Grid.Width, by = b / Grid.Width;
                if ((ax != bx && ay != by) || a == b) return false;
                int side = ay != by ? (by > ay ? 0 : 2) : (bx > ax ? 1 : 3);
                for (int c = a; c != b; c = Neighbour(c, side)) { cells.Add(c); outs.Add(side); }
                if (i + 2 == points.Count) { cells.Add(b); outs.Add(side); }
            }
            return true;
        }

        readonly List<int> walkCells = new List<int>(), walkOuts = new List<int>();

        /// <summary>
        /// The way a one tile belt on this cell runs: toward a side where something takes (a building or junction taking on that side, a belt
        /// starting there) with something giving on the opposite side (a building or junction giving that way, a belt ending into it). Between two
        /// junctions the way it was dragged decides (dragged: the side, -1 none), then the way their items travel (JunctionPush), then north,
        /// east, south, west. -1 when no side has both.
        /// </summary>
        int OneTileWay(int cell, int dragged)
        {
            int best = -1, bestScore = -1;
            for (int d = 0; d < 4; d++)
            {
                int to = Neighbour(cell, d), from = Neighbour(cell, Opposite(d));
                if (to < 0 || from < 0) continue;
                bool takes = (buildingAt[to] > 0 && TakesOn(buildingAt[to] - 1, Opposite(d)))
                    || (beltAt[to] > 0 && BeltPieces.items[PieceTouching(to, Opposite(d))].In == Opposite(d));
                bool gives = (buildingAt[from] > 0 && GivesOn(buildingAt[from] - 1, d))
                    || (beltAt[from] > 0 && BeltPieces.items[PieceTouching(from, d)].Out == d);
                if (!takes || !gives) continue;
                int score = d == dragged ? 4 : 0;
                if (buildingAt[from] > 0 && buildingAt[from] - 1 < junctionPush.Length && (junctionPush[buildingAt[from] - 1] & (1 << d)) != 0) score++;
                if (buildingAt[to] > 0 && buildingAt[to] - 1 < junctionPush.Length && (junctionPush[buildingAt[to] - 1] & (1 << d)) != 0) score++;
                if (score > bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        /// <summary>The tiles a belt's points walk through, in order. False for a bad shape.</summary>
        public bool BeltCells(IReadOnlyList<Vec2> points, List<int> cells) => WalkTiles(points, cells, walkOuts);

        /// <summary>
        /// Null when the belt can be laid, otherwise the reason; newTiles is how many tiles it adds. The points are tile centres, legs north,
        /// south, east or west. A first or last tile holding something is not laid over: the belt leaves it or arrives at it. On the way, a
        /// fork is passed through, a building blocks, a belt straight across gets a bridge tile (BridgeCells), any other belt is refused.
        /// The first tile may be a belt's open end, which then carries on; the last may be any belt tile not facing it.
        /// </summary>
        public string CheckBelt(IReadOnlyList<Vec2> points, out float newTiles, bool water = false, bool drawn = false)
        {
            newTiles = 0;
            bridgeCells.Clear();
            ruinCells.Clear();
            CrossRefused = -1;
            RefusedCell = -1;
            if (!WalkTiles(points, walkCells, walkOuts)) return "bad_shape";
            int inRow = 0, replaced = 0;
            for (int i = 0; i < walkCells.Count; i++)
            {
                int c = walkCells[i], row = inRow;
                RefusedCell = c;                                                                // a refusal below is on this tile
                inRow = 0;
                bool first = i == 0, last = i == walkCells.Count - 1;
                string why = BeltGroundWhy(i, water, first || last);
                if (why != null) return why;
                int arriving = i > 0 ? walkOuts[i - 1] : -1;
                if (buildingAt[c] > 0)
                {
                    why = BeltOnBuildingWhy(c, first, last, arriving);
                    if (why != null) return why;
                    continue;
                }
                if (forkAt[c] > 0) continue;
                if (TileOut(c) >= 0)
                {
                    why = BeltOnBeltWhy(i, first, last, arriving, drawn, row, ref newTiles, ref inRow, ref replaced);
                    if (why != null) return why;
                    continue;
                }
                if (Grid.tree[c]) return "forest";
                newTiles++;
            }
            RefusedCell = -1;
            return BeltEndsWhy(newTiles > 0 || bridgeCells.Count > 0 || replaced > 0);
        }

        /// <summary>CheckBelt, the line's tile i: why the ground there takes no belt (off the map, in the fog, wet, unbuildable, up a cliff, barred), or null.</summary>
        string BeltGroundWhy(int i, bool water, bool end)
        {
            int c = walkCells[i];
            var p = Grid.CellCentre(c);
            if (!Grid.InMap(p)) return "blocked";
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(p)) return "out_of_fog";
            string wet = BeltWaterWhy(c, water, end);
            if (wet != null) return wet;
            if (!water && !BeltGround(c)) return Unbuildable(c);
            if (i > 0 && Grid.CliffBetween(walkCells[i - 1], c)) return Rules >= RulesBeltSteps ? "too_steep" : "cliff"; // a belt crosses a cliff only at a ramp
            if (i > 0 && BeltBars(walkCells[i - 1], c)) return "blocked";
            return null;
        }

        /// <summary>CheckBelt, a tile holding a building: null when the line may leave it (first), arrive at it (last) or take a ruined junction back on its way.</summary>
        string BeltOnBuildingWhy(int c, bool first, bool last, int arriving)
        {
            int b = buildingAt[c] - 1;
            if (!first && !last && Buildings.items[b].Wrecked)
            {
                // A ruin on the way (9 Nov, his wrecked forward base): a ruined junction comes back as part of the line; any other ruin is in the way, named.
                if (!IsJunction(b)) return "ruin_in_the_way_" + Tables.Buildings[Buildings.items[b].Kind].Name;
                ruinCells.Add(c);
                return null;
            }
            if (!first && !last)
            {
                if (!Tables.Belt.BridgeAllowed) return "blocked";
                CrossRefused = c;
                return "no_cross";
            }
            if (last && !TakesOn(b, Opposite(arriving)))
                return Rules >= RulesMakerSides && GivesOn(b, Opposite(arriving)) ? "into_out_side" : "no_input";   // rules 78: brought into the side it gives on
            // A maker gives only at its front (8 Nov). One that gives nothing may still start a belt, simply not linked (4 Nov).
            if (first && !last && GivesOutput(Buildings.items[b].Kind) && !GivesOn(b, walkOuts[0]))
                return Rules >= RulesMakerSides && Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Refiner && TakesOn(b, walkOuts[0]) ? "out_of_in_side" : "no_output";   // rules 78 (ui): led out of a side that takes
            return null;
        }

        /// <summary>
        /// CheckBelt, the line's tile i holding a belt: null when the line takes it over, starts or ends on it, goes under it or bridges it
        /// (counted in newTiles, replaced, bridgeCells and the bridges in a row), otherwise why not.
        /// </summary>
        string BeltOnBeltWhy(int i, bool first, bool last, int arriving, bool drawn, int row, ref float newTiles, ref int inRow, ref int replaced)
        {
            int c = walkCells[i];
            if (last && drawn && Rules >= RulesTakeOver && !LegacyBeltJoins && !Pinned(c) && bridgeAt[c] == 0) { replaced++; return null; }   // 18: the last tile is taken over, straight on
            if (last) return OutOn(c, Opposite(arriving)) == Opposite(arriving) ? "belt_crossing" : null;
            if (first)
            {
                // 13 Nov evening (Yassine: "starting on an existing belt is always fine"): from any belt tile, which turns to follow the
                // line; only a tile pinned under or over a bridge keeps its way.
                int leaving = OutOn(c, walkOuts[0]);
                if (!drawn && TileHasNext(c, leaving)) return "belt_crossing";
                if (Pinned(c) && leaving != walkOuts[0]) return "no_cross";
                if (leaving != walkOuts[0]) replaced++;
                return null;
            }
            if (arriving == walkOuts[i] && GoesUnder(c, arriving)) { newTiles++; return null; }
            if (drawn && ReplacesBeltAt(i)) { replaced++; return null; }
            string cross = CrossWhy(c, arriving, walkOuts[i]);
            if (cross == null && row == MaxBridgesInRow) cross = "no_cross";
            if (cross == null) { bridgeCells.Add(c); inRow = row + 1; return null; }
            // 13 Nov evening ("a belt drawn over existing belt tiles always replaces them, direction and bends as newly drawn"): along it
            // or bending on it, the line takes the tile's place. Straight across it rides over (a bridge, above); a bridge tile refuses.
            if (cross == "no_cross") CrossRefused = c;                                    // cut across: a crossing, as before
            return cross;
        }

        /// <summary>CheckBelt, after every tile passed: the line's two ends. laysSomething: it adds, bridges or replaces a tile.</summary>
        string BeltEndsWhy(bool laysSomething)
        {
            bool turnsEnd = walkCells.Count == 2 && TileOut(walkCells[0]) >= 0 && TileOut(walkCells[0]) != walkOuts[0];
            // A cut belt rejoined (9 Nov, his 09:27 game): its open end dragged onto the belt or building right after it lays no tile, it links them.
            int head = walkCells[0], tail = walkCells[walkCells.Count - 1];
            bool rejoins = TileOut(head) >= 0 && !TileHasNext(head, TileOut(head)) && (TileOut(tail) >= 0 || buildingAt[tail] > 0);
            // 18 Nov, rules 36: a line ending on a wall tile of a building with doors (the base) is refused: its doors only.
            if (walkCells.Count >= 2 && buildingAt[tail] > 0 && !DoorAt(buildingAt[tail] - 1, tail, Opposite(walkOuts[walkCells.Count - 2]))) { RefusedCell = tail; return "no_door"; }
            // 18 Nov (world's 19:46 pass): a line whose last tile stops head on against a wall tile of the base, one short of it, too: never a dead belt that looks connected.
            if (walkCells.Count >= 2 && buildingAt[tail] == 0)
            {
                int ahead = Neighbour(tail, walkOuts[walkCells.Count - 2]);
                if (ahead >= 0 && buildingAt[ahead] > 0 && Tables.Buildings[Buildings.items[buildingAt[ahead] - 1].Kind].DoorTiles != null && !DoorAt(buildingAt[ahead] - 1, ahead, Opposite(walkOuts[walkCells.Count - 2]))) { RefusedCell = tail; return "no_door"; }
            }
            if (laysSomething || turnsEnd || rejoins) return null;
            // 13 Nov evening (his mason joined to the belt in front of it, refused bad_shape three times): a building drawn straight onto the
            // flank of a belt touching it joins it there; nothing crosses, nothing is laid.
            if (SideJoin(walkCells, walkOuts)) return null;
            if (walkCells.Count == 2 && buildingAt[head] > 0 && TileOut(tail) >= 0)
                return BuildingFeeds(tail, Opposite(walkOuts[0])) ? "already_linked"
                     : !GivesOn(buildingAt[head] - 1, walkOuts[0]) ? "no_output"                 // the maker gives on another side: turn it, or draw from its front
                     : TileOut(tail) == Opposite(walkOuts[0]) ? "belt_crossing" : "bad_shape";   // the belt runs into the maker there
            return "bad_shape";
        }

        /// <summary>
        /// 14 Nov (his belt lab, the same line drawn twice refused bad_shape, "Lines run north, south, east or west only"): every tile of the
        /// line is already a belt running the line's way into the next one, the last any belt tile. Read only.
        /// </summary>
        public bool AlreadyLaid(IReadOnlyList<Vec2> points)
        {
            if (!WalkTiles(points, walkCells, walkOuts) || walkCells.Count < 2) return false;
            for (int i = 0; i < walkCells.Count; i++)
            {
                int c = walkCells[i];
                if (beltAt[c] == 0 || forkAt[c] > 0 || buildingAt[c] > 0) return false;
                if (i == walkCells.Count - 1) break;
                if (TileOut(c) != walkOuts[i] || Neighbour(c, walkOuts[i]) != walkCells[i + 1] || !TileHasNext(c, walkOuts[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// 13 Nov evening (Yassine: "When I try to overwrite an existing belt I can't"): the line's tile i (not its first or last) runs ALONG the belt
        /// on it and takes its place: that belt lies on the line's axis there (in or out), it is no bridge tile, and the tile before or after it
        /// on the line is a belt tile too, or the line started on a belt. A belt cut once straight across stays a crossing. Reads walkCells/walkOuts.
        /// </summary>
        bool ReplacesBeltAt(int i)
        {
            if (i <= 0 || i >= walkCells.Count - 1) return false;
            int c = walkCells[i];
            if (beltAt[c] == 0 || buildingAt[c] > 0 || forkAt[c] > 0 || Pinned(c)) return false;
            int o = TileOut(c), arriving = walkOuts[i - 1], leaving = walkOuts[i];
            // 14 Nov evening (HisBuilds 20, his two mines: the second line bridged the first line's last tile and its stone ran on into nothing): a line
            // crossing a belt's open end is no crossing; it takes that tile, and the end's items come in from the side (a side join).
            if (Rules >= RulesCornerJoin && !LegacyBeltJoins && o % 2 != arriving % 2 && arriving == leaving && !TileHasNext(c, o) && bridgeAt[c] == 0) return true;
            if (o % 2 != arriving % 2 && o % 2 != leaving % 2) return false;                    // across it
            if (Rules >= RulesTakeOver && !LegacyBeltJoins) return true;                         // 18: along it or bending on it, the new line takes it over
            // 14 Nov evening (HisBuilds 21, "the ghost went over and overwrote an existing belt. that's exactly what I don't want"): a line only
            // takes the place of belt tiles it runs along when it was pressed on that belt (straightening it): every tile from its first to this
            // one is belt. Running onto a belt from open ground, the belt stands in the way (the line stops before it, or goes round).
            if (Rules >= RulesCornerJoin && !LegacyBeltJoins)
            {
                for (int k = 0; k <= i; k++) if (beltAt[walkCells[k]] == 0 || buildingAt[walkCells[k]] > 0) return false;
                return true;
            }
            int prev = walkCells[i - 1], next = walkCells[i + 1];
            bool prevBelt = beltAt[prev] > 0 && buildingAt[prev] == 0, nextBelt = beltAt[next] > 0 && buildingAt[next] == 0;
            return prevBelt || nextBelt;
        }

        /// <summary>A two tile line from a building giving on that side onto the flank of a belt tile (not running toward it, not under or over a bridge, not already fed from there).</summary>
        bool SideJoin(List<int> cells, List<int> outs)
        {
            if (cells.Count != 2 || buildingAt[cells[0]] == 0 || beltAt[cells[1]] == 0 || Pinned(cells[1])) return false;
            int side = outs[0], back = Opposite(side);
            if (!GivesOn(buildingAt[cells[0]] - 1, side)) return false;
            int o = TileOut(cells[1]);
            // On its flank or behind it (13 Nov evening, his two camps at the start of one belt: the one behind its first tile was refused
            // no_output); never head on. A tile can take from several makers this way, no junction needed.
            return o != back && !BuildingFeeds(cells[1], back);
        }

        readonly List<int> bridgeCells = new List<int>(), underCells = new List<int>(), ruinCells = new List<int>();

        /// <summary>The ruined junctions the last CheckBelt runs through: the game rebuilds them with the line (9 Nov). Reused: copy to keep.</summary>
        public IReadOnlyList<int> RuinCells => ruinCells;

        /// <summary>The building id standing on this cell, or 0.</summary>
        public int BuildingIdAt(int cell) => buildingAt[cell] > 0 ? Buildings.items[buildingAt[cell] - 1].Id : 0;

        /// <summary>A ruined junction stands on this cell: a belt line may run through it, rebuilding it.</summary>
        bool RuinedJunction(int cell) => buildingAt[cell] > 0 && Buildings.items[buildingAt[cell] - 1].Wrecked && IsJunction(buildingAt[cell] - 1);

        /// <summary>The tiles of the last CheckBelt that take a bridge, in order along the line. Reused: copy to keep.</summary>
        public IReadOnlyList<int> BridgeCells => bridgeCells;

        /// <summary>The tile the last CheckBelt refused with no_cross, -1 for none.</summary>
        public int CrossRefused { get; private set; } = -1;
        /// <summary>12 Nov: the tile the last CheckBelt refused on (forest, cliff, blocked, a crossing...), -1 when the refusal is the line's shape or none.</summary>
        public int RefusedCell { get; private set; } = -1;

        /// <summary>A belt running this way across this tile goes under the bridge standing on it alone, and is the belt below from then on.</summary>
        public bool GoesUnder(int cell, int side) => beltAt[cell] > 0 && bridgeAt[cell] == 0 && BeltPieces.items[beltAt[cell] - 1].Bridge && BeltPieces.items[beltAt[cell] - 1].Out % 2 != side % 2;

        /// <summary>One belt tile under the bridge alone on this cell, without checks or payment.</summary>
        public int AddBeltUnder(int cell, int outSide)
        {
            int bridge = beltAt[cell];
            beltAt[cell] = 0;
            int id = AddBeltTile(cell, outSide);
            bridgeAt[cell] = bridge;
            return id;
        }

        /// <summary>
        /// Null when a line coming in by arriving and leaving by leaving can ride over the belt on this tile. A line along the belt is
        /// belt_crossing, as it always was; a bend of either one, or a tile that already has a bridge, is no_cross.
        /// </summary>
        string CrossWhy(int cell, int arriving, int leaving)
        {
            int o = TileOut(cell);
            if (!Tables.Belt.BridgeAllowed || o % 2 == arriving % 2) return "belt_crossing";
            if (arriving != leaving || Pinned(cell) || InSide(cell, o) != Opposite(o)) return "no_cross";
            return null;
        }

        /// <summary>Lays the tiles of a checked polyline, without payment. Returns the ids of the new tiles in order.</summary>
        /// <summary>The next tiles AddBelt and AddBeltTile lay are water belt tiles.</summary>
        public bool LayingWater;

        /// <param name="startsOnOpenGround">13 Nov evening (PlaceBelt.PressedOn 0, the drag began on open ground): the first new tile takes from
        /// no building beside it.</param>
        public int[] AddBelt(IReadOnlyList<Vec2> points, bool startsOnOpenGround = false, bool drawn = false)
        {
            if (!WalkTiles(points, walkCells, walkOuts)) return new int[0];
            if (SideJoin(walkCells, walkOuts))
            {
                // The belt tile takes from the building's side as well (its drawn side keeps the rest of the line).
                int joined = walkCells[1], from = Opposite(walkOuts[0]);
                ref BeltPiece jp = ref BeltPieces.items[beltAt[joined] - 1];
                int way = DrawnSide(joined);
                // 14 Nov evening (his stone mine onto the first tile of a line: fed, but drawn straight with an inlet): when nothing comes in by the
                // tile's own way in, the building's side becomes its way in, a corner, drawn as a curve. With something behind it, an inlet as before.
                if (Rules >= RulesCornerJoin && !LegacyBeltJoins && way >= 0 && way != from && !FedFrom(joined, way) && !BeltEndArrives(joined, way))
                {
                    jp.DrawnInPlus1 = (byte)((jp.DrawnInPlus1 & 0xF0 & ~8) | (from + 1));
                    jp.In = (byte)from;
                    SetBeltEnds(ref jp);
                }
                else jp.DrawnInPlus1 |= (byte)(16 << from);
                LinksChanged();
                return new int[0];
            }
            var ids = new List<int>();
            // Which tiles ride over a belt, asked before anything is laid: a tile of this line beside one must not change the answer.
            bridgeCells.Clear();
            underCells.Clear();
            var replaceAt = new HashSet<int>();
            int lastAt = walkCells.Count - 1;
            if (drawn && lastAt > 0 && Rules >= RulesTakeOver && !LegacyBeltJoins && beltAt[walkCells[lastAt]] > 0 && buildingAt[walkCells[lastAt]] == 0 && forkAt[walkCells[lastAt]] == 0 && !Pinned(walkCells[lastAt]) && bridgeAt[walkCells[lastAt]] == 0)
                replaceAt.Add(walkCells[lastAt]);                                            // 18: the line's last tile, taken over, runs on straight
            for (int i = 1; i + 1 < walkCells.Count; i++)
            {
                int c = walkCells[i];
                if (beltAt[c] == 0 || buildingAt[c] > 0 || forkAt[c] > 0) continue;
                if (walkOuts[i - 1] == walkOuts[i] && GoesUnder(c, walkOuts[i])) underCells.Add(c);
                else if (drawn && ReplacesBeltAt(i)) replaceAt.Add(c);                    // in CheckBelt's order: under, along, across
                else if (CrossWhy(c, walkOuts[i - 1], walkOuts[i]) == null) bridgeCells.Add(c);
            }
            for (int i = 0; i < walkCells.Count; i++)
            {
                int c = walkCells[i];
                if (buildingAt[c] > 0 || forkAt[c] > 0) continue;
                if (beltAt[c] > 0)
                {
                    if (bridgeCells.Contains(c)) ids.Add(AddBeltTile(c, walkOuts[i], true, DrawnFrom(i)));
                    else if (underCells.Contains(c)) ids.Add(AddBeltUnder(c, walkOuts[i]));
                    else if (i == 0 && !Pinned(c)) TurnBeltTile(c, walkOuts[0]); // the belt tile it starts from turns to follow
                    else if (replaceAt.Contains(c))
                    {
                        // 13 Nov evening: drawn over, the tile takes the line's way and its drawn side; its items stay on it.
                        TurnBeltTile(c, i < walkOuts.Count ? walkOuts[i] : walkOuts[i - 1]);
                        int d = DrawnFrom(i);
                        ref BeltPiece rp = ref BeltPieces.items[beltAt[c] - 1];
                        if (!LegacyBeltJoins) { rp.DrawnInPlus1 = (byte)(d + 1); rp.In = (byte)d; }
                        SetBeltEnds(ref rp);
                        LinksChanged();
                    }
                    continue;
                }
                ids.Add(AddBeltTile(c, walkOuts[i], false, DrawnFrom(i)));
                if (i == 0 && startsOnOpenGround && !LegacyBeltJoins) BeltPieces.items[beltAt[c] - 1].DrawnInPlus1 |= 8;
            }
            // 13 Nov evening: the line's loose ends join a junction they touch (JoinLooseEnd); only when drawn by hand, so bots and scripts lay as before.
            if (drawn && walkCells.Count > 0) { JoinEndsToJunctions(walkCells[walkCells.Count - 1]); JoinEndsToJunctions(walkCells[0]); }
            if (drawn) foreach (int c in walkCells) if (beltAt[c] > 0) handDrawn.Add(BeltPieces.items[beltAt[c] - 1].Id);   // 14 Nov: drawn by hand
            LinksChanged();
            return ids.ToArray();

            // The side of tile i toward the cell drawn before it (a line started inside a building or a junction takes from it, even turning
            // sideways on its first tile); the first point of the line: behind it.
            int DrawnFrom(int i)
            {
                // 13 Nov evening (his belt by the forge: drawn from the tile the trunk's open end points into, it started dry beside the trunk
                // and made a U): a first tile continues a belt end pointing into it, as a piece laid alone does; else behind it.
                if (i == 0) { int end = EndPointingInto(walkCells[0], walkOuts[0]); return end >= 0 ? end : Opposite(walkOuts[0]); }
                for (int sd = 0; sd < 4; sd++) if (Neighbour(walkCells[i], sd) == walkCells[i - 1]) return sd;
                return Opposite(walkOuts[i]);
            }
        }

        /// <summary>
        /// 12 Nov: lay belts by the old rule (a save from before the build stamp): a tile's In follows its neighbours, a first tile turns toward a
        /// lone feeder on its flank, open ends turn into a building put up beside them. Set by Sim.Resume from the save header.
        /// </summary>
        public bool LegacyBeltJoins;

        /// <summary>14 Nov: belt tiles laid by a line the player drew (PlaceBelt with PressedOn and ReleasedOn), and buildings he placed (ByPlayer).</summary>
        [SaveAdded] readonly HashSet<int> handDrawn = new HashSet<int>();
        [SaveAdded] readonly HashSet<int> playerBuilt = new HashSet<int>();
        /// <summary>14 Nov: this building was placed by the player (PlaceBuilding.ByPlayer).</summary>
        public void MarkPlayerBuilt(int id) { playerBuilt.Add(id); LinksChanged(); }


        // (13 Nov evening: belt over belt is keyed on the drag, CheckBelt's and AddBelt's "drawn": a line the player drew with the mouse,
        // PlaceBelt.PressedOn and ReleasedOn set. Bots, the guided start's scripted routes and old logs keep the 12 Nov rules.)

        /// <summary>
        /// 12 Nov, belt rule 2 from this tick (Sim's BeltRuleTwo, written into an old game's log when it is resumed): every tile laid under the old
        /// rule keeps the join it has now, written down as the side it takes from, so it never turns again when something is placed beside it;
        /// every tile laid from now on follows the new rule.
        /// </summary>
        public void FreezeBeltJoins()
        {
            if (linksDirty) Relink();
            for (int p = 0; p < BeltPieces.High; p++)
                if (BeltPieces.IsAlive(p) && BeltPieces.items[p].DrawnInPlus1 == 0) BeltPieces.items[p].DrawnInPlus1 = (byte)(BeltPieces.items[p].In + 1);
            LegacyBeltJoins = false;
            LinksChanged();
        }

        /// <summary>The side this cell's belt tile was drawn from, or -1 for a tile under the old rule (or no tile).</summary>
        int DrawnSide(int cell)
        {
            if (tilePreview.Count > 0 && tilePreview.TryGetValue(cell, out int pv) && (pv >> 4) != 0) return (pv >> 4) - 1;   // a previewed new tile: the side it is drawn from
            int p = beltAt[cell] - 1;
            return p >= 0 && (BeltPieces.items[p].DrawnInPlus1 & 7) != 0 ? (BeltPieces.items[p].DrawnInPlus1 & 7) - 1 : -1;   // bit 8: it takes from no building (NoBuildingFeed)
        }

        /// <summary>One belt tile, without checks or payment. Its look and links come at the next Relink.</summary>
        public int AddBeltTile(int cell, int outSide) => AddBeltTile(cell, outSide, false);

        /// <summary>One belt tile that takes from this side (drawnIn; -1: from behind).</summary>
        public int AddBeltTile(int cell, int outSide, int drawnIn) => AddBeltTile(cell, outSide, false, drawnIn);

        /// <summary>
        /// 12 Nov, a piece laid on its own: the side it continues a belt from, as if drawn on from that belt's end. Behind it when a belt end there
        /// points into the cell; else the one flank where a belt's open end points into it; else -1 (from behind).
        /// </summary>
        public int EndPointingInto(int cell, int outSide)
        {
            int back = Opposite(outSide), found = -1, count = 0;
            for (int s = 0; s < 4; s++)
            {
                if (s == outSide) continue;
                int n = Neighbour(cell, s);
                if (n < 0 || beltAt[n] == 0 || BeltBars(n, cell) || Pinned(n)) continue;
                if (TileOut(n) != Opposite(s)) continue;                       // not aimed at this cell
                if (s == back) return back;
                found = s; count++;
            }
            return count == 1 ? found : -1;
        }

        /// <summary>The same; bridge, for a tile riding over the belt that stands on the cell. drawnIn: the side it was drawn from (-1: behind it).</summary>
        int AddBeltTile(int cell, int outSide, bool bridge, int drawnIn = -1)
        {
            if (!BeltPieces.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many belt pieces");
            var pos = Grid.CellCentre(cell);
            BeltPieces.items[slot] = new BeltPiece
            {
                Id = id, Cell = cell, Pos = pos, Out = (byte)outSide, In = (byte)Opposite(outSide), Length = Grid.CellSize,
                Speed = Tables.Belt.Speed, Head = -1, Tail = -1, ItemCount = 0, NextType = BeltNext.None, NextSlot = -1,
                Hp = bridge ? Tables.Belt.BridgeHp : Tables.Belt.PieceHp, MaxHp = bridge ? Tables.Belt.BridgeHp : Tables.Belt.PieceHp, Bridge = bridge,
             Water = LayingWater && !bridge, };
            if (!LegacyBeltJoins) { int d = drawnIn >= 0 && drawnIn != outSide ? drawnIn : Opposite(outSide); BeltPieces.items[slot].DrawnInPlus1 = (byte)(d + 1); BeltPieces.items[slot].In = (byte)d; }
            SetBeltEnds(ref BeltPieces.items[slot]);
            if (bridge) bridgeAt[cell] = slot + 1; else beltAt[cell] = slot + 1;
            for (int g = beltGaps.Count - 1; g >= 0; g--) // a tile laid over a gap fills it
                if (Grid.CellOf((beltGaps[g].From + beltGaps[g].To) * 0.5f) == cell) beltGaps.RemoveAt(g);
            LinksChanged();
            return id;
        }

        /// <summary>Per item, what was paid over the price of the tiles laid: half a wood a tile adds up exactly, however they are laid or taken up.</summary>
        float[] tilePaidAhead;

        float[] TilePaidAhead => tilePaidAhead ?? (tilePaidAhead = new float[Tables.Items.Count]);

        /// <summary>The reason these tiles and bridge tiles cannot be paid for, or null.</summary>
        public string MissingForTiles(float tiles, int bridges = 0)
        {
            var c = Tables.Belt.CostPerTile;
            var b = Tables.Belt.BridgeCost;
            for (int i = 0; i < c.Items.Length; i++)
            {
                int at = Array.IndexOf(b.Items, c.Items[i]);
                int onBridges = at < 0 ? 0 : Cost.Charge(b.Counts[at], bridges);
                int have = RefinedOf(c.Items[i]) is int rf && rf >= 0 ? pile[c.Items[i]] + Math.Max(0, pile[rf]) * StandInRate : pile[c.Items[i]];
                if (have < Cost.Charge(Math.Max(0f, c.Counts[i] * tiles - TilePaidAhead[c.Items[i]]), 1f) + onBridges) return "not_enough_" + Tables.Items[c.Items[i]];
            }
            for (int i = 0; i < b.Items.Length; i++)
                if (Array.IndexOf(c.Items, b.Items[i]) < 0 && pile[b.Items[i]] < Cost.Charge(b.Counts[i], bridges)) return "not_enough_" + Tables.Items[b.Items[i]];
            return null;
        }

        public void PayTiles(float tiles, int toId, Vec2 toPos)
        {
            var c = Tables.Belt.CostPerTile;
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i];
                float need = c.Counts[i] * tiles, used = Math.Min(TilePaidAhead[item], need);
                TilePaidAhead[item] -= used;
                need -= used;
                int whole = Cost.Charge(need, 1f);
                TilePaidAhead[item] += whole - need;
                if (whole > 0 && RefinedOf(item) >= 0) PayRaw(item, whole, 0, toPos); // belt tiles keep one shared memory of their planks (id 0)
                else if (whole > 0) AddToPile(item, -whole, toId, toPos);
            }
        }

        public void RefundTiles(float tiles, int fromId, Vec2 fromPos)
        {
            var c = Tables.Belt.CostPerTile;
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i];
                TilePaidAhead[item] += c.Counts[i] * tiles;
                int whole = (int)Math.Floor(TilePaidAhead[item] + 1e-4f);
                TilePaidAhead[item] -= whole;
                if (whole > 0 && RefinedOf(item) >= 0) RefundRaw(item, whole, 0, fromPos);
                else if (whole > 0) AddToPile(item, whole, fromId, fromPos);
            }
        }

        /// <summary>Null when one belt tile can stand here (the same reasons as a belt).</summary>
        public string CheckBeltTile(int cell, bool water = false)
        {
            var p = Grid.CellCentre(cell);
            if (Options.PlaceOnlyInRevealed && !Fog.IsRevealed(p)) return "out_of_fog";
            string wet = BeltWaterWhy(cell, water, true);
            if (wet != null) return wet;
            if (!water && !BeltGround(cell)) return Unbuildable(cell);
            if (buildingAt[cell] > 0 || forkAt[cell] > 0) return "blocked";
            return Grid.tree[cell] && beltAt[cell] == 0 ? "forest" : null;
        }

        /// <summary>
        /// The side a new belt tile should give by: this one, or when nothing is ahead of it and a merge beside it takes on that flank, the flank.
        /// A merge is there to be fed, and laid first it has no open end to turn the way TurnOpenEndsInto does.
        /// </summary>
        public int SideIntoMerge(int cell, int outSide)
        {
            int ahead = Neighbour(cell, outSide);
            if (ahead >= 0 && !TileEmpty(ahead)) return outSide;
            for (int s = 0; s < 4; s++)
            {
                if (s == outSide || s == Opposite(outSide)) continue;
                int n = Neighbour(cell, s);
                if (n < 0 || buildingAt[n] == 0 || BeltBars(cell, n) || Grid.CliffBetween(cell, n)) continue;
                int b = buildingAt[n] - 1;
                if (Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Merge && TakesOn(b, Opposite(s))) return s;
            }
            return outSide;
        }

        /// <summary>Turns an open belt tile to give by another side.</summary>
        public void TurnBeltTile(int cell, int outSide)
        {
            ref var turned = ref BeltPieces.items[beltAt[cell] - 1];
            turned.Out = (byte)outSide;
            if ((turned.DrawnInPlus1 & 7) != 0 && (turned.DrawnInPlus1 & 7) - 1 == outSide) turned.DrawnInPlus1 = (byte)((turned.DrawnInPlus1 & 0xF8) | (Opposite(outSide) + 1)); // turned back on itself: it takes from behind
            LinksChanged();
        }

        void SetBeltEnds(ref BeltPiece q)
        {
            float half = Grid.CellSize * 0.5f;
            q.From = q.Pos + Step(q.In) * half;
            q.To = q.Pos + Step(q.Out) * half;
        }

        /// <summary>Takes a belt tile off the map. Its items go to the pile when kept is true, otherwise they are lost.</summary>
        void FreeBeltTile(int slot, bool keepItems, int id, Vec2 at)
        {
            ref BeltPiece p = ref BeltPieces.items[slot];
            for (int it = p.Head; it != -1;)
            {
                int nx = BeltItems.next[it];
                if (keepItems) AddToPile(BeltItems.item[it], 1, id, at);
                BeltItems.slots.Free(it);
                it = nx;
            }
            // A bridge goes and the belt below stays; a belt goes from under a bridge and the bridge stands on the tile alone.
            if (bridgeAt[p.Cell] == slot + 1) bridgeAt[p.Cell] = 0;
            else { beltAt[p.Cell] = bridgeAt[p.Cell]; bridgeAt[p.Cell] = 0; }
            BeltPieces.slots.Free(slot);
            LinksChanged();
        }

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
            else RefundTiles(1, id, Grid.CellCentre(cell));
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

        // ----- links -----

        /// <summary>Works out every belt tile's look and what every tile, fork and building gives into. Runs at the tick after a change.</summary>
        void Relink()
        {
            linksDirty = false;
            LinkVersion++;
            for (int s = 0; s < Buildings.High; s++)
                if (Buildings.IsAlive(s))
                {
                    ref Building b = ref Buildings.items[s]; b.OutWayCount = 0; b.InPieceCount = 0; b.InFromCount = 0; b.InForkCount = 0; b.BeltsIn = 0;
                    for (int i = 0; i < b.CrossCount; i++) b.Crossing[i].Way = -1; // a junction's items choose their way out again
                }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece q = ref BeltPieces.items[p];
                q.In = (byte)InSide(q.Cell, q.Out);
                SetBeltEnds(ref q);
            }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece q = ref BeltPieces.items[p];
                q.NextType = BeltNext.None; q.NextSlot = -1;
                int back = Opposite(q.Out);
                int n = Neighbour(q.Cell, q.Out);
                if (n < 0 || BeltBars(q.Cell, n)) continue;
                if (forkAt[n] > 0) { q.NextType = BeltNext.Splitter; q.NextSlot = forkAt[n] - 1; continue; }
                if (beltAt[n] > 0)
                {
                    int touched = PieceTouching(n, back);
                    ref readonly BeltPiece t = ref BeltPieces.items[touched];
                    if (t.Out == back) continue; // head on: both stop
                    // Into its back, or onto its side (9 Nov: side joins work; the items take turns with the ones already on it, see HandOver).
                    if (t.In == back || (Rules < RulesTakeOver && BeltJoins(n, back))) { q.NextType = BeltNext.Piece; q.NextSlot = touched; }   // 18: no side join between lines
                    continue;
                }
                if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, back) && DoorAt(buildingAt[n] - 1, n, back))
                {
                    int into = buildingAt[n] - 1;
                    q.NextType = BeltNext.Building; q.NextSlot = into;
                    ref Building b = ref Buildings.items[into];
                    b.BeltsIn++;
                    if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge && b.InPieceCount < b.InPieces.Length) b.InPieces[b.InPieceCount++] = p;
                }
            }
            for (int f = 0; f < Splitters.High; f++)
            {
                if (!Splitters.IsAlive(f)) continue;
                ref Splitter sp = ref Splitters.items[f];
                sp.OutCount = 0; sp.IntoCount = 0;
                for (int s = 0; s < 4; s++)
                {
                    int n = Neighbour(sp.Cell, s);
                    if (n < 0) continue;
                    if (beltAt[n] > 0)
                    {
                        int touched = PieceTouching(n, Opposite(s));
                        ref readonly BeltPiece t = ref BeltPieces.items[touched];
                        if (t.In == Opposite(s) && t.Out != Opposite(s)) sp.Outs[sp.OutCount++] = touched;
                    }
                    else if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, Opposite(s)))
                    {
                        ref Building b = ref Buildings.items[buildingAt[n] - 1];
                        bool once = false;
                        for (int i = 0; i < sp.IntoCount; i++) once |= sp.Into[i] == buildingAt[n] - 1;
                        if (once) continue;
                        if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge) { if (b.InForkCount < b.InForks.Length) b.InForks[b.InForkCount++] = f; }
                        else sp.Into[sp.IntoCount++] = buildingAt[n] - 1;
                        b.BeltsIn++;
                    }
                }
            }
            FillJunctionPush();
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s) || !GivesOutput(Buildings.items[s].Kind)) continue;
                ref Building b = ref Buildings.items[s];
                int x0 = Grid.CellX(b.Pos.x - b.Half + 0.01f), x1 = Grid.CellX(b.Pos.x + b.Half - 0.01f), y0 = Grid.CellY(b.Pos.y - b.Half + 0.01f), y1 = Grid.CellY(b.Pos.y + b.Half - 0.01f);
                for (int side = 0; side < 4; side++)
                {
                    if (!GivesOn(s, side)) continue;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int n = Neighbour(y * Grid.Width + x, side);
                            if (n < 0 || buildingAt[n] == s + 1 || b.OutWayCount >= b.OutWays.Length) continue;
                            int back = Opposite(side);
                            if (forkAt[n] > 0) b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.Fork, Slot = forkAt[n] - 1 };
                            else if (beltAt[n] > 0)
                            {
                                int touched = PieceTouching(n, back);
                                ref readonly BeltPiece t = ref BeltPieces.items[touched];
                                if (!BuildingFeeds(n, back)) continue; // it runs into this side, passes by, or was drawn from open ground beside it
                                b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.BeltStart, Slot = touched };
                            }
                            else if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, back) && !UnloadsInto(s, buildingAt[n] - 1) && !JunctionBounces(s, buildingAt[n] - 1, back))
                            {
                                int into = buildingAt[n] - 1;
                                b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.Building, Slot = into };
                                ref Building t = ref Buildings.items[into];
                                t.BeltsIn++;
                                if (Tables.Buildings[t.Kind].Role == BuildingRole.Merge && t.InFromCount < t.InFrom.Length) t.InFrom[t.InFromCount++] = s;
                            }
                        }
                }
            }
            LinkForkChains();
        }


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
