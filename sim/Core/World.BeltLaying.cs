using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Laying belts: the tiles a line walks, CheckBelt and its reasons, bridges, adding and freeing belt tiles, paying for them.
    public sealed partial class World
    {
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
        public string CheckBelt(IReadOnlyList<Vec2> points, out float newTiles, bool water = false, bool drawn = false, bool elevatorsUnlocked = true)
        {
            newTiles = 0;
            bridgeCells.Clear(); ElevatorCheckStart(elevatorsUnlocked);   // rules 147: the line's elevators (World.Elevator.cs); the fire's level says whether it may lay them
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
                if (why == ElevatorHere) { ElevatorTile(i, ref newTiles); continue; } if (why != null) return why;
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
                if (RockOnTile(c)) { RefusedCell = c; return RockInTheWay; }   // rules 162
                newTiles++;
            }
            RefusedCell = -1;
            int tail = walkCells[walkCells.Count - 1], tailWay = walkCells.Count > 1 ? walkOuts[walkCells.Count - 2] : -1;
            if (BeltEndIntoSideWhy(tail, tailWay) is string side) return side;   // rules 166: stopped just short of a side
            return BeltEndsWhy(newTiles > 0 || bridgeCells.Count > 0 || replaced > 0);
        }

        /// <summary>CheckBelt, the line's tile i: why the ground there takes no belt (off the map, wet, unbuildable, up a cliff, barred), or null.</summary>
        string BeltGroundWhy(int i, bool water, bool end)
        {
            int c = walkCells[i];
            var p = Grid.CellCentre(c);
            if (!Grid.InMap(p)) return "blocked";
            string wet = BeltWaterWhy(c, water, end);
            if (wet != null) return wet;
            if (!water && !BeltGround(c)) return Unbuildable(c);
            if (i > 0 && Grid.CliffBetween(walkCells[i - 1], c)) return Rules >= RulesElevator ? ElevatorWhy(i, water) : Rules >= RulesBeltSteps ? "too_steep" : "cliff"; // a belt crosses a cliff only at a ramp, or from rules 147 on an elevator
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
            if (last && PortWhy(b, c, Opposite(arriving), true) is string noEntry) return noEntry; if (last && !TakesOn(b, Opposite(arriving)))   // rules 150: off its one entry tile
                return Rules >= RulesMakerSides && GivesOn(b, Opposite(arriving)) ? "into_out_side" : "no_input";   // rules 78: brought into the side it gives on
            // A maker gives only at its front (8 Nov). One that gives nothing may still start a belt, simply not linked (4 Nov).
            if (first && !last && GivesOutput(Buildings.items[b].Kind) && PortWhy(b, c, walkOuts[0], false) is string noExit) return noExit; if (first && !last && GivesOutput(Buildings.items[b].Kind) && !GivesOn(b, walkOuts[0]))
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
            BindElevators(); LinksChanged();   // rules 147: its tiles across a cliff edge are an elevator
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
            FillBeltRuins(cell, bridge ? 1 : 0);   // a tile laid over a ruin fills it (World.BeltRuins.cs)
            LinksChanged();
            return id;
        }

        /// <summary>Per item, what was paid over the price of the tiles laid: half a wood a tile adds up exactly, however they are laid or taken up.</summary>
        float[] tilePaidAhead;

        float[] TilePaidAhead => tilePaidAhead ?? (tilePaidAhead = new float[Tables.Items.Count]);

        /// <summary>The reason these tiles and bridge tiles cannot be paid for, or null.</summary>
        public string MissingForTiles(float tiles, int bridges = 0, Cost per = null)
        {
            var c = per ?? Tables.Belt.CostPerTile;   // rules 131: a belt step's price per tile, kept the same way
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

        public void PayTiles(float tiles, int toId, Vec2 toPos, Cost per = null)
        {
            var c = per ?? Tables.Belt.CostPerTile;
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

        public void RefundTiles(float tiles, int fromId, Vec2 fromPos, Cost per = null)
        {
            var c = per ?? Tables.Belt.CostPerTile;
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
            string wet = BeltWaterWhy(cell, water, true);
            if (wet != null) return wet;
            if (!water && !BeltGround(cell)) return Unbuildable(cell);
            if (buildingAt[cell] > 0 || forkAt[cell] > 0) return "blocked";
            if (Grid.tree[cell] && beltAt[cell] == 0) return "forest";
            return beltAt[cell] == 0 && RockOnTile(cell) ? RockInTheWay : null;   // rules 162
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
            ref BeltPiece p = ref BeltPieces.items[slot]; int pair = UnbindElevator(slot);   // rules 147: an elevator's tile goes with its other tile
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
            BeltPieces.slots.Free(slot); if (pair >= 0) FreeBeltTile(pair, keepItems, BeltPieces.items[pair].Id, BeltPieces.items[pair].Pos);
            LinksChanged();
        }
    }
}
