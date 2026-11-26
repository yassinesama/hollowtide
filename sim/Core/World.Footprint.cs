#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov (refiner-footprint-2x1, the new sawmill and fletcher are 2 by 1 tiles): the one reader of the ground a building covers. A kind's row says
    /// "tiles" (its width across) and "depth" (its length from front to back, "tiles" when absent). At rotation 0 the width runs east to west and the
    /// depth north to south, so the front (south at rotation 0, where a maker gives) is a short end; R turns it a quarter clockwise. A square kind
    /// reads as before: its half is Size / 2 on both axes, the very number Building.Half holds. Every rule that asks where a building stands, which
    /// tiles it holds, how near something is to it or where its sides are asks here, never Half alone.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Half the footprint along world x and along world y, for a kind at a rotation in degrees.</summary>
        public Vec2 FootHalf(int kind, int rotation)
        {
            var k = Tables.Buildings[kind];
            float across = k.Size * 0.5f, along = (k.Depth > 0 ? k.Depth : k.Size) * 0.5f;
            return QuarterTurned(rotation) ? new Vec2(along, across) : new Vec2(across, along);
        }

        /// <summary>Half the footprint along world x and y of a standing building.</summary>
        public Vec2 FootHalf(in Building b) => FootHalf(b.Kind, b.Rotation);

        /// <summary>The footprint's lower left and upper right corners in world metres.</summary>
        public Vec2 FootMin(in Building b) { var h = FootHalf(b); return new Vec2(b.Pos.x - h.x, b.Pos.y - h.y); }
        public Vec2 FootMax(in Building b) { var h = FootHalf(b); return new Vec2(b.Pos.x + h.x, b.Pos.y + h.y); }

        /// <summary>The tiles a kind turned so and centred at pos covers: columns x0 to x1, rows y0 to y1.</summary>
        public void FootTiles(int kind, Vec2 pos, int rotation, out int x0, out int y0, out int x1, out int y1)
        {
            var h = FootHalf(kind, rotation);
            x0 = Grid.CellX(pos.x - h.x + 0.01f); x1 = Grid.CellX(pos.x + h.x - 0.01f);
            y0 = Grid.CellY(pos.y - h.y + 0.01f); y1 = Grid.CellY(pos.y + h.y - 0.01f);
        }

        /// <summary>The tiles a standing building covers.</summary>
        public void FootTiles(in Building b, out int x0, out int y0, out int x1, out int y1) => FootTiles(b.Kind, b.Pos, b.Rotation, out x0, out y0, out x1, out y1);

        /// <summary>How many tiles a standing building spans along world x and along world y (the snapshot's BuildingTilesX, BuildingTilesY).</summary>
        public void FootSpan(in Building b, out int alongX, out int alongY)
        {
            FootTiles(b, out int x0, out int y0, out int x1, out int y1);
            alongX = x1 - x0 + 1; alongY = y1 - y0 + 1;
        }

        /// <summary>Point p within the footprint grown by pad on every side (edges counted in).</summary>
        public bool InFoot(in Building b, Vec2 p, float pad = 0f)
        {
            var h = FootHalf(b);
            return Math.Abs(p.x - b.Pos.x) <= h.x + pad && Math.Abs(p.y - b.Pos.y) <= h.y + pad;
        }

        /// <summary>Point p strictly inside the footprint (edges left out).</summary>
        public bool InsideFoot(in Building b, Vec2 p)
        {
            var h = FootHalf(b);
            return Math.Abs(p.x - b.Pos.x) < h.x && Math.Abs(p.y - b.Pos.y) < h.y;
        }

        /// <summary>The gap from p to the footprint along each axis (0 on an axis p lies within).</summary>
        public Vec2 FootGap(in Building b, Vec2 p)
        {
            var h = FootHalf(b);
            return new Vec2(Math.Max(0f, Math.Abs(p.x - b.Pos.x) - h.x), Math.Max(0f, Math.Abs(p.y - b.Pos.y) - h.y));
        }

        /// <summary>The point of the footprint nearest p.</summary>
        public Vec2 FootNearest(in Building b, Vec2 p)
        {
            var h = FootHalf(b);
            return new Vec2(Math.Max(b.Pos.x - h.x, Math.Min(b.Pos.x + h.x, p.x)), Math.Max(b.Pos.y - h.y, Math.Min(b.Pos.y + h.y, p.y)));
        }

        /// <summary>The larger half: the circle round the centre that holds the whole width (reach, flame, a worker's circle start).</summary>
        public float FootRadius(in Building b) => FootRadius(b.Kind, b.Rotation);
        public float FootRadius(int kind, int rotation) { var h = FootHalf(kind, rotation); return Math.Max(h.x, h.y); }

        /// <summary>Half the footprint across a side (0 north, 1 east, 2 south, 3 west): how far that side's edge lies from the centre.</summary>
        public float FootHalfTo(int kind, int rotation, int side) { var h = FootHalf(kind, rotation); return side % 2 == 0 ? h.y : h.x; }

        static bool QuarterTurned(int rotation) => ((rotation / 90) % 2 + 2) % 2 == 1;
    }
}
