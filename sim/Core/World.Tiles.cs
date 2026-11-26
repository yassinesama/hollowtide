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
                    // 26 Nov, rules 126 (FTT-098, his overflow junction facing a junction fed by its own belt: the belt marks ran both ways along
                    // their line, both were fed, so they never linked and everything overflowed; a belt tile between them cured it): a front the
                    // player turned (an overflow's, a gate's, a filter's yellow arrow, a switch's rest) decides first, as the way the items go.
                    if (Rules >= RulesFrontJoins)
                    {
                        bool giverFaces = FrontOn(giver, toward), takerFaces = FrontOn(taker, takerSide);
                        if (giverFaces != takerFaces) return !giverFaces;
                    }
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
            return GivesOn(taker, takerSide) && !JunctionFeedsDoor(giver, taker, takerSide); // a maker with its sides set takes from it on its back, where it does not give; a store's door takes (rules 140)
        }

        /// <summary>Does this junction have a front the player turned (overflow, gate, filter, switch) facing this side?</summary>
        bool FrontOn(int slot, int side)
        {
            var k = Tables.Buildings[Buildings.items[slot].Kind];
            return (k.Overflow || k.BeltGate || k.BeltFilter || k.Switch) && FilterSide(Buildings.items[slot]) == side;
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
    }
}
