namespace Hollowtide.UI
{
    // What one belt click lays, worked out with no Unity in it so a plain dotnet test can check it
    // against the real sim (make ui-check). Sides are the sim's: 0 north, 1 east, 2 south, 3 west.
    public struct TileAround
    {
        public int openEndOut;   // a belt's open end stands here: the side it gives by; -1 otherwise
        public bool openStart;   // a belt's first tile stands here, nothing feeds it yet
        public bool gives;       // a building here gives on the side that touches this tile
        public bool takes;       // a building here takes on the side that touches this tile

        public static TileAround Empty => new TileAround { openEndOut = -1 };
    }

    public static class TilePlan
    {
        public static int Opposite(int side) => (side + 2) % 4;

        // The side the items of a new belt tile leave by. around holds what stands on each of the four
        // touching tiles. In order: carry on from an open end aimed at this tile, leave a building that
        // gives here, feed a belt's first tile, feed a building that takes here, carry on away from an
        // open end beside it. With none of those it runs the way R turned it (facing).
        public static int PieceSide(TileAround[] around, int facing)
        {
            for (int s = 0; s < 4; s++) if (around[s].openEndOut == Opposite(s)) return Opposite(s);
            for (int s = 0; s < 4; s++) if (around[s].gives) return Opposite(s);
            for (int s = 0; s < 4; s++) if (around[s].openStart) return s;
            for (int s = 0; s < 4; s++) if (around[s].takes) return s;
            for (int s = 0; s < 4; s++) if (around[s].openEndOut >= 0) return Opposite(s);
            return facing;
        }

        // How many new tiles a drag lays: every tile it walks, both ends included, except an end that
        // already holds something (the belt leaves or arrives there). length is in tiles.
        public static int NewTiles(float length, bool firstTaken, bool lastTaken)
        {
            int walked = (int)System.Math.Round(length) + 1;
            return System.Math.Max(0, walked - (firstTaken ? 1 : 0) - (lastTaken ? 1 : 0));
        }
    }
}
