using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// One 1 m tile of belt, for drawing: where it is, the side items come in through and the side they leave through
    /// (0 north, 1 east, 2 south, 3 west). Opposite sides is a straight tile; neighbouring sides is a quarter turn (draw a curve).
    /// </summary>
    public struct BeltTile
    {
        public Vec2 Pos;
        public byte FromSide, ToSide;
        /// <summary>The belt piece this tile belongs to (its id in State.Belts).</summary>
        public int PieceId;
        public bool IsCorner => (FromSide + 2) % 4 != ToSide;
    }

    public sealed partial class State
    {
        readonly List<BeltTile> beltTiles = new List<BeltTile>();
        int beltTilesLayout = -1, beltTilesLinks = -1;
        int[] beltPred = new int[0];

        /// <summary>
        /// Every belt as 1 m tiles with their in and out sides, rebuilt only when the layout changes (allocates nothing otherwise).
        /// A tile sits on each whole metre point of a belt; the point where two pieces meet is one corner tile. A belt that ends at a
        /// building, a fork or the side of another belt has no tile on that last point (the building, the fork or the other belt is there).
        /// </summary>
        public IReadOnlyList<BeltTile> BeltTiles
        {
            get
            {
                var w = sim.World;
                // Links are worked out at the next tick after a change: rebuild when either moves.
                if (beltTilesLayout != w.LayoutVersion || beltTilesLinks != w.LinkVersion) { BuildBeltTiles(); beltTilesLayout = w.LayoutVersion; beltTilesLinks = w.LinkVersion; }
                return beltTiles;
            }
        }

        static byte SideOf(Vec2 d) => (byte)(Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2));
        static byte Opposite(byte s) => (byte)((s + 2) % 4);

        void BuildBeltTiles()
        {
            beltTiles.Clear();
            var pieces = sim.World.BeltPieces;
            if (beltPred.Length < pieces.High) beltPred = new int[Math.Max(pieces.High, 64)];
            for (int p = 0; p < pieces.High; p++) beltPred[p] = -1;
            for (int p = 0; p < pieces.High; p++)
                if (pieces.IsAlive(p) && pieces.items[p].NextType == BeltNext.Piece && pieces.items[p].NextSlot >= 0) beltPred[pieces.items[p].NextSlot] = p;
            for (int p = 0; p < pieces.High; p++)
            {
                if (!pieces.IsAlive(p)) continue;
                ref readonly BeltPiece piece = ref pieces.items[p];
                var d = piece.To - piece.From;
                float len = Math.Abs(d.x) + Math.Abs(d.y);
                if (len < 0.01f) continue;
                byte outSide = SideOf(d);
                var step = d * (1f / len);
                int id = pieces.IdOf(p);
                // The first point: a corner when another piece feeds this one, straight otherwise.
                byte inSide = Opposite(outSide);
                int pred = beltPred[p];
                if (pred >= 0) inSide = Opposite(SideOf(pieces.items[pred].To - pieces.items[pred].From));
                beltTiles.Add(new BeltTile { Pos = piece.From, FromSide = inSide, ToSide = outSide, PieceId = id });
                // The points along it, then its last point only when it is an open end (otherwise the next piece's corner, a building, a fork or a trunk is there).
                for (int k = 1; k < len - 0.01f; k++)
                    beltTiles.Add(new BeltTile { Pos = piece.From + step * k, FromSide = Opposite(outSide), ToSide = outSide, PieceId = id });
                if (piece.NextType == BeltNext.None)
                    beltTiles.Add(new BeltTile { Pos = piece.To, FromSide = Opposite(outSide), ToSide = outSide, PieceId = id });
            }
        }
    }
}
