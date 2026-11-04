using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// One 1 m tile of belt, for drawing. A tile stores only where items leave it (ToSide); its look comes from who feeds it, the way
    /// Factorio does it: a feeder behind gives a straight tile, one feeder from the left or right a curve (FromSide is that side), a feeder
    /// behind plus one or two from the sides a straight tile with a side join. Sides: 0 north, 1 east, 2 south, 3 west.
    /// The items on a tile move from its centre toward the next tile's centre.
    /// </summary>
    public struct BeltTile
    {
        public Vec2 Pos;
        public byte FromSide, ToSide;
        /// <summary>The belt piece this tile belongs to (its id in State.Belts); 0 for a tile that only exists in a Check answer.</summary>
        public int PieceId;
        /// <summary>A quarter turn: draw a curve from FromSide to ToSide.</summary>
        public bool IsCorner => (FromSide + 2) % 4 != ToSide;
        /// <summary>Straight, with another belt joining from a side.</summary>
        public bool SideJoin;
        /// <summary>The end of a belt that leads nowhere: where its items stop. Draw it as a half tile with an end cap.</summary>
        public bool OpenEnd;
        /// <summary>In a Check(PlaceBeltPiece) answer: a tile the new piece adds (the others listed are existing tiles whose look changes).</summary>
        public bool IsNew;
    }

    /// <summary>A tile before its look is worked out: where it is, where its items leave, which piece.</summary>
    internal struct RawBeltTile
    {
        public Vec2 Pos;
        public byte Out;
        public int PieceId;
        public bool OpenEnd, IsNew;
    }

    internal static class BeltShapes
    {
        public static byte SideOf(Vec2 d) => (byte)(Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2));
        public static byte Opposite(int s) => (byte)((s + 2) % 4);
        public static Vec2 Step(int side) => side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
        public static long Key(Vec2 p) => ((long)Math.Round(p.x * 2) << 32) ^ (uint)(int)Math.Round(p.y * 2);

        /// <summary>The raw tiles of every belt in the world: each whole metre point of a piece except its last (the next tile is there), plus an open end.</summary>
        public static void FromWorld(World w, List<RawBeltTile> into)
        {
            into.Clear();
            var pieces = w.BeltPieces;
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
                for (int k = 0; k < len - 0.01f; k++) into.Add(new RawBeltTile { Pos = piece.From + step * k, Out = outSide, PieceId = id });
                if (piece.NextType == BeltNext.None) into.Add(new RawBeltTile { Pos = piece.To, Out = outSide, PieceId = id, OpenEnd = true });
            }
        }

        /// <summary>Works out every tile's look from its feeders.</summary>
        public static void Derive(List<RawBeltTile> raw, List<BeltTile> into, Dictionary<long, int> index)
        {
            into.Clear();
            index.Clear();
            for (int i = 0; i < raw.Count; i++) if (!raw[i].OpenEnd) index[Key(raw[i].Pos)] = i;
            for (int i = 0; i < raw.Count; i++)
            {
                var t = raw[i];
                bool behind = false;
                int sideFeeds = 0, sideFrom = -1;
                for (int s = 0; s < 4; s++)
                {
                    // A neighbour on side s whose items leave toward this tile feeds it.
                    if (!index.TryGetValue(Key(t.Pos + Step(s)), out int n) || raw[n].Out != Opposite(s)) continue;
                    if (s == Opposite(t.Out)) behind = true;
                    else if (s != t.Out) { sideFeeds++; sideFrom = s; }
                }
                byte from = Opposite(t.Out);
                bool join = false;
                if (!t.OpenEnd)
                {
                    if (!behind && sideFeeds == 1) from = (byte)sideFrom;
                    else if (behind && sideFeeds > 0) join = true;
                    else if (!behind && sideFeeds > 1) join = true;
                }
                into.Add(new BeltTile { Pos = t.Pos, FromSide = from, ToSide = t.Out, PieceId = t.PieceId, SideJoin = join, OpenEnd = t.OpenEnd, IsNew = t.IsNew });
            }
        }
    }

    public sealed partial class State
    {
        readonly List<BeltTile> beltTiles = new List<BeltTile>();
        readonly List<RawBeltTile> rawTiles = new List<RawBeltTile>();
        readonly Dictionary<long, int> tileIndex = new Dictionary<long, int>();
        int beltTilesLayout = -1, beltTilesLinks = -1;

        /// <summary>
        /// Every belt as 1 m tiles, their look worked out from their feeders (see BeltTile), rebuilt only when the layout or the belt links
        /// change, so reading it every frame allocates nothing. A belt that ends at a building, a fork or the side of another belt has no
        /// tile on that last point (the building, the fork or the other belt is there); one that leads nowhere ends in an OpenEnd tile.
        /// </summary>
        public IReadOnlyList<BeltTile> BeltTiles
        {
            get
            {
                var w = sim.World;
                // Links are worked out at the next tick after a change: rebuild when either moves.
                if (beltTilesLayout != w.LayoutVersion || beltTilesLinks != w.LinkVersion)
                {
                    BeltShapes.FromWorld(w, rawTiles);
                    BeltShapes.Derive(rawTiles, beltTiles, tileIndex);
                    beltTilesLayout = w.LayoutVersion; beltTilesLinks = w.LinkVersion;
                }
                return beltTiles;
            }
        }
    }
}
