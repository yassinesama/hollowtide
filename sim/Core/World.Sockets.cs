using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The sides of a building that take and give: the catalog's word, turned by the rotation. See World.Tiles.cs for how they link.
    public sealed partial class World
    {
        /// <summary>The input sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int InSidesOf(int kind) => InSidesFor(Tables.Buildings[kind]);

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int OutSidesOf(int kind) => OutSidesFor(Tables.Buildings[kind]);

        /// <summary>The input sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row alone.</summary>
        public static int InSidesFor(BuildingKind k)
        {
            if (k.InSides >= 0) return k.InSides;
            switch (k.Role)
            {
                // Front and back in, both flanks out. A recipe of two items (wood and iron) needs two belts, since one mixed belt jams
                // once one hopper is full; two outputs feed two towers without a splitter.
                case BuildingRole.Refiner: return Sides.North | Sides.South;
                case BuildingRole.Extractor: return 0;
                case BuildingRole.Tower: case BuildingRole.Storehouse: case BuildingRole.Barracks: case BuildingRole.Sink: case BuildingRole.Merge:
                    return Sides.All; // any side
                default: return 0;
            }
        }

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row alone.</summary>
        public static int OutSidesFor(BuildingKind k)
        {
            if (k.OutSides >= 0) return k.OutSides;
            if (k.Role == BuildingRole.Refiner) return Sides.East | Sides.West;
            return k.Role == BuildingRole.Extractor ? Sides.South : 0;
        }

        /// <summary>The middle of one side (0 north, 1 east, 2 south, 3 west) of a square of this half size.</summary>
        public static Vec2 SidePoint(Vec2 pos, float half, int side)
        {
            switch (side)
            {
                case 0: return new Vec2(pos.x, pos.y + half);
                case 1: return new Vec2(pos.x + half, pos.y);
                case 2: return new Vec2(pos.x, pos.y - half);
                default: return new Vec2(pos.x - half, pos.y);
            }
        }

        /// <summary>Fills the list with the building's taking and giving sides: taking first, each in order north, east, south, west. Pos is the side's middle.</summary>
        public void SocketsOf(int slot, List<Socket> into)
        {
            into.Clear();
            ref readonly Building b = ref Buildings.items[slot];
            int ins = Sides.Rotate(InSidesOf(b.Kind), b.Rotation), outs = Sides.Rotate(OutSidesOf(b.Kind), b.Rotation);
            for (int pass = 0; pass < 2; pass++)
                for (int side = 0; side < 4; side++)
                {
                    bool input = pass == 0;
                    if (((input ? ins : outs) & (1 << side)) == 0) continue;
                    var p = SidePoint(b.Pos, b.Half, side);
                    into.Add(new Socket { Pos = p, Side = side, In = input, Free = SideFree(slot, side) });
                }
        }

    }
}
