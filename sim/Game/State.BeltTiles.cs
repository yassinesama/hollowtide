using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// One belt tile, for drawing. A tile stores only where items leave it (ToSide); its look comes from who feeds it: a feeder behind gives
    /// a straight tile, one feeder from the left or right a curve (FromSide is that side). A belt ending against a running belt's flank does
    /// not feed it. Sides: 0 north, 1 east, 2 south, 3 west.
    /// </summary>
    public struct BeltTile
    {
        public Vec2 Pos;
        public byte FromSide, ToSide;
        /// <summary>Its id in State.Belts; 0 for a tile that only exists in a Check answer.</summary>
        public int PieceId;
        /// <summary>A quarter turn: draw a curve from FromSide to ToSide.</summary>
        public bool IsCorner => (FromSide + 2) % 4 != ToSide;
        /// <summary>Nothing takes what leaves it: its items stop here.</summary>
        public bool OpenEnd;
        /// <summary>In a Check(PlaceBeltPiece) answer: a tile the new piece adds (the others listed are existing tiles whose look changes).</summary>
        public bool IsNew;
        /// <summary>A bridge tile. A crossed tile is listed twice at one Pos: the belt below, then this one.</summary>
        public bool Bridge;
        /// <summary>Its kind, for the look: "belt", "belt_bridge" (riding over another belt), "belt_water" (on water) or "belt_elevator" (rules 147, one of an elevator's two tiles).</summary>
        public string Kind; public byte Tier;   // Tier: 26 Nov, rules 131, how many steps of the belt's ladder it has taken (0 plain; 1, 2, 3 the belt row's tiers in order)
    }

    internal static class BeltShapes
    {
        public static byte SideOf(Vec2 d) => (byte)(Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2));
        public static byte Opposite(int s) => (byte)((s + 2) % 4);
        public static Vec2 Step(int side) => side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);

        public static BeltTile Look(World w, int cell, int outSide, int id, bool isNew)
        {
            w.TileLook(cell, outSide, out int from, out bool open);
            string kind = "belt"; byte tier = 0;
            if (id != 0 && w.BeltPieces.TryResolve(id, out int p)) { kind = w.IsElevator(id) ? "belt_elevator" : w.BeltPieces.Items[p].Bridge ? "belt_bridge" : w.BeltPieces.Items[p].Water ? "belt_water" : "belt"; tier = w.BeltPieces.Items[p].Tier; }
            return new BeltTile { Pos = w.Grid.CellCentre(cell), FromSide = (byte)from, ToSide = (byte)outSide, PieceId = id, OpenEnd = open, IsNew = isNew, Kind = kind, Tier = tier };
        }
    }

    public sealed partial class State
    {
        readonly List<BeltTile> beltTiles = new List<BeltTile>();
        int beltTilesLayout = -1, beltTilesLinks = -1;

        /// <summary>Every belt tile with its look (see BeltTile), rebuilt only when the layout or the links change, so reading it every frame allocates nothing.</summary>
        public IReadOnlyList<BeltTile> BeltTiles
        {
            get
            {
                var w = sim.World;
                if (beltTilesLayout != w.LayoutVersion || beltTilesLinks != w.LinkVersion)
                {
                    beltTiles.Clear();
                    var pieces = w.BeltPieces;
                    for (int p = 0; p < pieces.High; p++)
                        if (pieces.IsAlive(p))
                        {
                            var tile = BeltShapes.Look(w, pieces.items[p].Cell, pieces.items[p].Out, pieces.IdOf(p), false);
                            tile.Bridge = pieces.items[p].Bridge;
                            beltTiles.Add(tile);
                        }
                    beltTilesLayout = w.LayoutVersion; beltTilesLinks = w.LinkVersion;
                }
                return beltTiles;
            }
        }
    }
}
