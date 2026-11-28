using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The sides of a building that take and give. The belts decide (DESIGN.md, 7 Nov): every side of a kind takes and gives, unless the kind
    // has its sides set. Rotation turns only those. A junction (role Merge) takes and gives on all four. See World.Tiles.cs for how they link.
    public sealed partial class World
    {
        /// <summary>
        /// 13 Nov (a sawmill dropped with its front flush against the fire made planks that went nowhere): every tile beside every side this
        /// kind gives on, placed here turned so, is taken by a building or ground no belt can stand on, so its goods cannot leave. At: the first
        /// such tile's thing (the building's centre, else the tile). False for a junction or a kind that gives nothing.
        /// </summary>
        public bool OutputBlocked(int kind, Vec2 pos, int rotation, out Vec2 at)
        {
            at = default;
            var k = Tables.Buildings[kind];
            if (k.Role == BuildingRole.Merge || !GivesOutput(kind)) return false;
            int outs = Sides.Rotate(OutSidesOf(kind), rotation);
            if (outs == 0) return false;
            // 26 Nov: the tiles it covers turned so (a 2 by 1 too, World.Footprint.cs).
            FootTiles(kind, pos, rotation, out int x0, out int y0, out int x1, out int y1);
            bool any = false;
            for (int side = 0; side < 4; side++)
            {
                if ((outs & (1 << side)) == 0) continue;
                int n = side == 0 || side == 2 ? x1 - x0 + 1 : y1 - y0 + 1;
                for (int i = 0; i < n; i++)
                {
                    int x = side == 1 ? x1 + 1 : side == 3 ? x0 - 1 : x0 + i, y = side == 0 ? y1 + 1 : side == 2 ? y0 - 1 : y0 + i;
                    if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                    int c = y * Grid.Width + x;
                    if (beltAt[c] > 0 || forkAt[c] > 0 || (buildingAt[c] == 0 && CheckBeltTile(c) == null)) return false;   // a belt or fork to give into, or room for one
                    if (!any) { at = buildingAt[c] > 0 ? Buildings.items[buildingAt[c] - 1].Pos : Grid.CellCentre(c); any = true; }
                }
            }
            return any;
        }

        /// <summary>The input sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int InSidesOf(int kind) => InSidesFor(Tables.Buildings[kind], Rules);

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none.</summary>
        public int OutSidesOf(int kind) => OutSidesFor(Tables.Buildings[kind]);

        /// <summary>
        /// The input sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row and the rules alone.
        /// 19 Nov night, rules 78 (Yassine accepted design's pick: "one fixed output side, the front; the other three all take inputs"): a maker
        /// with its out sides set takes on every other side, whatever its "in" says, so a one input maker takes its belt on any of three sides
        /// and a two or three input one a belt per side.
        /// </summary>
        public static int InSidesFor(BuildingKind k, int rules = RulesNow)
        {
            if (k.Role == BuildingRole.Merge) return Sides.All;
            if (PortedFor(k, rules)) return k.InSides; if (rules >= RulesRefinerLanes && k.Lanes > 1 && k.OutSides > 0) return Sides.Rotate(k.OutSides, 180); if (rules >= RulesMakerSides && k.Role == BuildingRole.Refiner && k.OutSides > 0) return Sides.All & ~k.OutSides;   // rules 148: a laned row takes at its back only, one lane per tile
            if (k.InSides >= 0) return k.InSides;
            switch (k.Role)
            {
                case BuildingRole.Extractor: return 0;
                case BuildingRole.Refiner: case BuildingRole.Tower: case BuildingRole.Storehouse: case BuildingRole.Barracks: case BuildingRole.Sink:
                    return Sides.All; // any side
                default: return 0;
            }
        }

        /// <summary>The output sides of a kind at rotation 0, with the role's default when content gives none. Pure: the row alone.</summary>
        public static int OutSidesFor(BuildingKind k)
        {
            if (k.Role == BuildingRole.Merge) return Sides.All;
            if (k.OutSides >= 0) return k.OutSides;
            return k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Unloader || (k.Role == BuildingRole.Storehouse && k.StoreMax > 0) ? Sides.All : 0;
        }

        /// <summary>The middle of one side (0 north, 1 east, 2 south, 3 west) lying half from the centre (World.FootHalfTo for a building).</summary>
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
                    var p = SidePoint(b.Pos, FootHalfTo(b.Kind, b.Rotation, side), side);
                    into.Add(new Socket { Pos = p, Side = side, In = input, Free = SideFree(slot, side) });
                }
        }

        public bool TakesInput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Tower || r == BuildingRole.Refiner || r == BuildingRole.Storehouse || r == BuildingRole.Barracks || r == BuildingRole.Sink || r == BuildingRole.Merge;
        }

        public bool GivesOutput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Extractor || r == BuildingRole.Refiner || r == BuildingRole.Merge || r == BuildingRole.Unloader || OwnStore(Tables.Buildings[kind]);   // rules 123: a store with its own stock gives
        }
    }
}
