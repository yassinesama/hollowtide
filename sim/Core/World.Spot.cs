#nullable enable
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, FTT-288 (his words: "when creating a storehouse I can put it on top of a belt, but when editing (moving) it I cannot"): what a
    /// building's spot takes, worked out once for a new building and for a moved one. CheckSpot is the one check, TakeSpot the one apply.
    /// </summary>
    public struct SpotPlan
    {
        /// <summary>The node an extractor would work there, or -1.</summary>
        public int NodeSlot;
        /// <summary>How many belt pieces under the footprint it takes the place of (a merge dropped on one belt tile: 0, as before).</summary>
        public int Replaced;
        /// <summary>The first item on the line it splices into that it would not take, or -1 (a warning, not a refusal).</summary>
        public int NotTaken;
        /// <summary>A merge dropped on a belt tile, standing in that tile's place, turned to MergeRotation.</summary>
        public bool OnBelt;
        public int MergeRotation;
    }

    public sealed partial class World
    {
        /// <summary>
        /// Can a building of this kind stand at pos, turned to rotation? movingId 0 for a new one; a moved one's id, so its old footprint counts
        /// free. A merge on a belt tile takes that tile (CheckMergeOnBelt); anything else over belts takes the tiles under it when the line
        /// splices into it along its in and out sides (CheckBuildingOverBelts, SpliceWhy). Null and the plan, or the reason. Read only.
        /// </summary>
        public string? CheckSpot(int kind, Vec2 pos, int rotation, int movingId, out SpotPlan plan)
        {
            plan = new SpotPlan { NodeSlot = -1, NotTaken = -1, MergeRotation = rotation };
            moveIgnore = movingId;
            try
            {
                if (IsJunctionKind(kind))
                {
                    string onBelt = CheckMergeOnBelt(kind, pos, rotation, out int mergeRotation);
                    if (onBelt != "not_on_belt") { plan.OnBelt = onBelt == null; plan.MergeRotation = mergeRotation; return onBelt; }
                }
                string why = CheckBuildingOverBelts(kind, pos, out plan.NodeSlot, out plan.Replaced, rotation);
                if (why != null || plan.Replaced == 0) return why;
                return SpliceWhy(kind, pos, rotation, out plan.NotTaken);
            }
            finally { moveIgnore = 0; }
        }

        /// <summary>
        /// Clears what a checked spot takes, before the building goes there: a merge's belt tile (its price back, and a bridge over it), or every
        /// belt piece under the footprint (ClearBeltsUnder). Returns the ways a merge keeps on (KeepWays), 0 for none.
        /// </summary>
        public int TakeSpot(int kind, Vec2 pos, int rotation, in SpotPlan plan, EventBuffer events)
        {
            if (plan.OnBelt) return TakeMergeTile(Grid.CellOf(pos));
            if (plan.Replaced > 0) ClearBeltsUnder(kind, pos, events, rotation);
            return 0;
        }

        /// <summary>A merge's belt tile given up (and the bridge over it, at level 8): the ways its items went on, kept by the junction.</summary>
        int TakeMergeTile(int cell)
        {
            int o = TileOut(cell);
            int way = o >= 0 && TileHasNext(cell, o) ? 1 << o : 0;
            if (bridgeAt[cell] > 0)
            {
                // A crossing (level 8): the bridge goes too, its price back, and its way on is kept as well.
                int up = bridgeAt[cell] - 1, upId = BeltPieces.items[up].Id, upOut = BeltPieces.items[up].Out;
                if (TileHasNext(cell, upOut)) way |= 1 << upOut;
                Refund(Tables.Belt.BridgeCost, 1f, upId, Grid.CellCentre(cell));
                FreeBeltTile(up, true, upId, Grid.CellCentre(cell));
            }
            ReplaceBeltTile(cell);
            return way;
        }

        /// <summary>The ways on a merge keeps from the tile it took (TakeSpot); a moved merge forgets those of its old tile.</summary>
        public void KeepWays(int id, int way)
        {
            if (way == 0 && (junctionWays == null || !junctionWays.Remove(id))) return;
            if (way != 0) (junctionWays ??= new Dictionary<int, int>())[id] = way;
            LinksChanged();
        }

        /// <summary>FTT-288: a building stands on this tile, other than the one being moved.</summary>
        bool HeldByOther(int cell) => buildingAt[cell] > 0 && !Lifted(Buildings.items[buildingAt[cell] - 1].Id);
    }
}
