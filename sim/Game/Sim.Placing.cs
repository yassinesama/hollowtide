#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The placing orders: a building, a belt (with its tiles' statuses), a splitter, a wall; undoing a wall upgrade, removing a belt run.
    public sealed partial class Sim
    {
        Result DoPlaceBuilding(PlaceBuilding c, bool apply)
        {
            var t = Content.Tables;
            int kind = t.FindBuilding(c.Kind);
            if (kind < 0 || kind == Content.HearthfireKind) return Result.Fail(Reasons.UnknownKind);
            if (t.Buildings[kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: the sawmill is gone (one wood)
            var k = t.Buildings[kind];
            if (!LevelReached(k.Level)) return Result.Fail(Reasons.LockedAt(k.Level));
            if (!NodeCapped(k) && CapOf(kind) is int cap && cap >= 0 && CountOf(kind) >= cap) return Result.Fail(Reasons.AtLimit);   // maxPerMap, and rules 109's maxByLevel (rules 121: a node capped kind is checked once its node is known)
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
            int turn = Rotation(c.Rotation);
            string why = World.CheckBuildingOverBelts(kind, c.Pos, out int nodeSlot, out int replaced, turn);
            if (why != null) return Result.Fail(why);
            // On a belt line it splices in (Yassine, 9 Nov, overturning the morning's belt_in_the_way): only along its in and out sides; a belt
            // crossing it sideways refuses with belt_crosses_<kind>. An item on the line it does not take is a warning, not a refusal.
            int notTaken = -1;
            if (replaced > 0)
            {
                string splice = World.SpliceWhy(kind, c.Pos, Rotation(c.Rotation), out notTaken);
                if (splice != null) return Result.Fail(splice);
            }
            string? warning = notTaken >= 0 ? "belt_item_not_taken_" + t.Items[notTaken] : null;
            // Rules 92 (his pick B): over a ramp it pays its price with the slope extra in stone, and not before stone's level.
            var price = World.PriceAt(kind, c.Pos, turn);
            bool slope = !World.SlopeExtra(kind, c.Pos, turn).IsFree;
            if (SlopeWhy(kind, c.Pos, turn) is string needs) return new Result(false, needs) { OnSlope = true };
            // A drill on a node whose item belongs to a later ring is refused, naming the item (resource_locked_iron_ore): it is not open on this map yet.
            if (nodeSlot >= 0 && Content.ItemAllowed != null && !Content.ItemAllowed[World.Nodes.items[nodeSlot].Item]) return Result.Fail("resource_locked_" + Content.Tables.Items[World.Nodes.items[nodeSlot].Item]);
            if (NodeCapped(k) && nodeSlot >= 0 && CountsToCap(k, World.Nodes.items[nodeSlot].Kind) && CapOf(kind) is int nodeCap && nodeCap >= 0 && CountOf(kind) >= nodeCap) return Result.Fail(Reasons.AtLimit);   // rules 121
            why = World.MissingReason(price);
            if (why != null) return new Result(false, why) { Missing = World.MissingOf(price), Pays = PaysFor(price), OnSlope = slope };   // how many it lacks, for the ghost
            if (!apply)
            {
                if (replaced == 0) return new Result(true, null) { Pays = PaysFor(price), OnSlope = slope };
                var back = new int[Content.Tables.Items.Count]; // the ghost's "M wood back"
                World.BeltsUnderRefund(kind, c.Pos, back, turn);
                var preview = new Dictionary<string, int>();
                for (int i = 0; i < back.Length; i++) if (back[i] > 0) preview[Content.Tables.Items[i]] = back[i];
                return new Result(true, null, preview) { Replaced = replaced, Pays = PaysFor(price), Warning = warning, OnSlope = slope };
            }
            Dictionary<string, int>? refund = null;
            if (replaced > 0)
            {
                var before = World.Pile.ToArray();
                World.ClearBeltsUnder(kind, c.Pos, events, turn);
                refund = PileChange(before);
            }
            int id = World.AddBuilding(kind, c.Pos, turn, nodeSlot);
            if (c.ByPlayer == true) World.MarkPlayerBuilt(id);                                        // 14 Nov: a hand drawn belt leaving it is fed
            if (c.ByPlayer == true && k.Role == BuildingRole.Merge) World.JoinLooseEndsAround(id);  // 13 Nov evening: the loose ends touching it join it
            World.Pay(price, 1f, id, c.Pos);
            events.Add((int)EventType.BuildingPlaced, id, kind, 0, 0, c.Pos);
            World.StartFrame(id, events);
            UpdateSight();
            return new Result(true, null, refund, id) { Replaced = replaced, Warning = warning, OnSlope = slope };
        }

        /// <summary>20 Nov: what the pile gained or lost since before (a copy of it taken before the order), by item name; the order's refund.</summary>
        Dictionary<string, int> PileChange(int[] before)
        {
            var refund = new Dictionary<string, int>();
            var after = World.Pile;
            for (int i = 0; i < after.Length; i++)
                if (after[i] != before[i]) refund[Content.Tables.Items[i]] = after[i] - before[i];
            return refund;
        }

        /// <summary>20 Nov: why a belt of this kind (null plain, or the water belt) cannot be laid now, or null; water says which it is.</summary>
        string? BeltKindWhy(string? kind, out bool water)
        {
            water = kind == Reasons.WaterBelt;
            if (!Content.BeltAllowed) return Reasons.UnknownKind;
            if (kind != null && !water) return Reasons.UnknownKind;
            if (water && !Content.Tables.Belt.WaterAllowed) return Reasons.UnknownKind;
            if (water && !LevelReached(Content.Tables.Belt.WaterLevel)) return Reasons.LockedAt(Content.Tables.Belt.WaterLevel);
            return null;
        }

        static List<Vec2> Backwards(IReadOnlyList<Vec2> points) { var r = new List<Vec2>(points); r.Reverse(); return r; }

        Result DoPlaceBelt(PlaceBelt c, bool apply)
        {
            string? kindWhy = BeltKindWhy(c.Kind, out bool water);
            if (kindWhy != null) return Result.Fail(kindWhy);
            var points = InsideCircle(c.Points, out bool cut);
            if (points == null) return Result.Fail(FarWhy(c.Points[0]));
            bool drawnByHand = c.PressedOn.HasValue && c.ReleasedOn.HasValue;   // 13 Nov evening: a line drawn with the mouse gets belt over belt and is laid up to a blocked tile
            string? why = World.CheckBelt(points, out float tiles, water, drawnByHand);
            // 14 Nov (his belt lab: a leg drawn again refused bad_shape, the whole line again belt_crossing): a line drawn by hand over a belt
            // already running exactly that way is accepted and lays nothing. A line differing anywhere is checked as before.
            if (why != null && drawnByHand && !water && (World.AlreadyLaid(points) || (c.Reversed && World.AlreadyLaid(Backwards(points)))))   // as he drew it, before Snap turned it round
                return new Result(true, null, null, World.BeltPieces.items[World.BeltOn(World.Grid.CellOf(points[0]))].Id) { Points = points, Reversed = c.Reversed, CutAtCircle = cut };
            // 13 Nov evening (his red line: one tree at the end refused the whole drag): every tile's own answer, and a line refused on a tile is
            // laid up to the tile before it when that leaves two tiles or more. The rest of the line still shows what each tile would be.
            var cells = new List<int>();
            World.BeltCells(points, cells);
            int stop = why != null && World.RefusedCell >= 0 && why != "no_input" && why != "no_output" && why != "belt_crossing" ? cells.IndexOf(World.RefusedCell) : -1;   // a wrong side or head on refuses the line
            string? stopWhy = why;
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
        List<LineTile> LineStatuses(List<int> cells, int stop, string? stopWhy, bool water)
        {
            var list = new List<LineTile>(cells.Count);
            var bridgeSet = new HashSet<int>(World.BridgeCells);
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                bool belt = World.TileOut(c) >= 0, building = World.BuildingOn(c) >= 0;
                string? status;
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
        IReadOnlyList<Vec2> BridgeTiles(out IReadOnlyDictionary<string, int>? cost)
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
            string? why = null;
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
            why = NightWallPieces(pieces) ?? why;   // rules 116: no wall put back at night
            if (badShape) return new Result(false, Reasons.BadShape) { Plan = pieces, Cost = cost };
            // Short of something: the pieces the pile still covers, in order, stay Ok; from the first it does not, each is marked and skipped.
            string? shortOf = null;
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
                string? gateWhy = null;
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
            var refund = PileChange(before);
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
            var refund = PileChange(before);
            return new Result(true, null, refund);
        }
    }
}
