using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // One belt tile at a time: the tile at Pos, its items leaving by ToSide, unless its neighbours say it flows the other way.
    public sealed partial class Sim
    {
        readonly List<BeltTile> previewAnswer = new List<BeltTile>();

        Result DoPlaceBeltPiece(PlaceBeltPiece c, bool apply)
        {
            if (!Content.BeltAllowed) return Result.Fail(Reasons.UnknownKind);
            bool water = c.Kind == Reasons.WaterBelt;
            if (c.Kind != null && !water) return Result.Fail(Reasons.UnknownKind);
            if (water && !Content.Tables.Belt.WaterAllowed) return Result.Fail(Reasons.UnknownKind);
            if (water && !LevelReached(Content.Tables.Belt.WaterLevel)) return Result.Fail(Reasons.LockedAt(Content.Tables.Belt.WaterLevel));
            var at = SnapTile(c.Pos);
            if (!InBuildCircle(at)) return Result.Fail(FarWhy(at));
            int cell = World.Grid.CellOf(at);
            int side = ((c.ToSide % 4) + 4) % 4;
            int ahead = World.Neighbour(cell, side), behind = World.Neighbour(cell, World.Opposite(side));
            bool flip = PieceFlows(ahead, behind);
            int outSide = flip ? World.Opposite(side) : side;
            bool under = World.GoesUnder(cell, side);
            int existing = under ? -1 : World.TileOut(cell);
            if (existing < 0) outSide = World.SideIntoMerge(cell, outSide);
            string why = under ? null : World.Pinned(cell) ? Reasons.NoCross : existing >= 0
                ? (World.TileHasNext(cell, existing) || existing == outSide ? "belt_crossing" : null) // only an open end may turn
                : World.CheckBeltTile(cell, water);
            if (why == null && existing < 0) why = water ? World.MissingReason(Content.Tables.Belt.WaterCost) : World.MissingForTiles(1f);
            // 13 Nov evening: the side it is drawn from, worked out once, for the preview and the build alike (they disagreed beside a building).
            int drawnIn = under || existing >= 0 ? -2 : World.EndPointingInto(cell, outSide);   // -2: a tile already there keeps its own
            var tiles = why == null ? PreviewTile(cell, outSide, drawnIn) : (IReadOnlyList<BeltTile>)new BeltTile[0];
            var points = new List<Vec2> { at, at + BeltShapes.Step(outSide) * World.Grid.CellSize };
            if (why != null) return new Result(false, why) { Tiles = tiles, Points = points, Reversed = flip };
            int id = 0;
            if (apply)
            {
                if (existing >= 0) { World.TurnBeltTile(cell, outSide); id = World.BeltPieces.items[World.BeltOn(cell)].Id; }
                else
                {
                    World.LayingWater = water && !under;
                    id = under ? World.AddBeltUnder(cell, outSide) : World.AddBeltTile(cell, outSide, drawnIn);
                    if (!under) World.TakeInFrom(cell, outSide);   // 16 Nov, rules 18: laid backwards, it becomes the dry tile's way in
                    World.LayingWater = false;
                    if (water && !under) World.Pay(Content.Tables.Belt.WaterCost, 1f, id, at);
                    else World.PayTiles(1f, id, at);
                    World.StartFrame(id, events);
                }
            }
            return new Result(true, null, null, id) { Tiles = tiles, Points = points, Reversed = flip };
        }

        /// <summary>The tile ahead and the tile behind vote like a belt's two ends: true when they say the piece flows the other way.</summary>
        bool PieceFlows(int ahead, int behind)
        {
            bool aheadGives = false, aheadTakes = false, behindGives = false, behindTakes = false;
            if (ahead >= 0) World.TileSays(ahead, out aheadGives, out aheadTakes);
            if (behind >= 0) World.TileSays(behind, out behindGives, out behindTakes);
            return (aheadGives ? 1 : 0) + (behindTakes ? 1 : 0) > (behindGives ? 1 : 0) + (aheadTakes ? 1 : 0);
        }

        /// <summary>
        /// The tiles that change if this belt tile is laid: the new one (IsNew) and the existing ones touching it whose look changes.
        /// Worked out without touching the world. Reused by the next call: copy to keep.
        /// </summary>
        IReadOnlyList<BeltTile> PreviewTile(int cell, int outSide, int drawnIn)
        {
            previewAnswer.Clear();
            var changed = new List<(int cell, BeltTile before)>();
            for (int s = 0; s < 4; s++)
            {
                int n = World.Neighbour(cell, s);
                int o = n >= 0 ? World.TileOut(n) : -1;
                if (o >= 0) changed.Add((n, BeltShapes.Look(World, n, o, World.BeltPieces.IdOf(World.BeltOn(n)), false)));
            }
            if (drawnIn == -2) World.PreviewTile(cell, outSide); else World.PreviewTile(cell, outSide, drawnIn);
            previewAnswer.Add(BeltShapes.Look(World, cell, outSide, 0, true));
            foreach (var (n, before) in changed)
            {
                var now = BeltShapes.Look(World, n, World.TileOut(n), before.PieceId, false);
                if (now.FromSide != before.FromSide || now.ToSide != before.ToSide || now.OpenEnd != before.OpenEnd) previewAnswer.Add(now);
            }
            World.ClearTilePreview();
            return previewAnswer;
        }
    }
}
