#nullable enable
using System;

namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>
        /// 27 Nov, rules 150 (FTT-406): the row's "port", which tile of its "in" side is the entry, counted from 0 clockwise along the side as
        /// "doors" are (a north side west to east); -1 (no word): the middle tile, the west or south one of the two middles on an even side.
        /// </summary>
        [SaveAdded(51)] public int Port = -1;
        /// <summary>Set by Content (ReadPort): the row's "in" names one side, its footprint is more than one tile, it has no "doors" and is no junction.</summary>
        [SaveAdded(51)] public bool OnePort;
    }

    // 27 Nov late, rules 150, FTT-406 (his general rule, DESIGN.md: "make it the size of a mesh in terms of connection, but you can have it bigger
    // if you want to add details, but it won't connect. If 2x1, it enters from the 1 side and goes out from the same [opposite] side. If 2x3, it
    // enters from one tile of a side and goes out from the one in front. The rest is decoration, so the belts need to go at the right places."):
    // a row whose "in" names one side has one entry tile, its "port" on that side, and (when its "out" names one side) one exit tile, straight
    // across on the out side. A belt meets it there only: one ending or starting on any other tile of its edge is refused (belt_meets_no_port),
    // and links skip the other tiles. A 1x1 keeps its four sides (the lead, 27 Nov: it is one belt wide on every side already); rows with "doors"
    // (the base), junctions and rows whose "in" is left out or names more sides keep their rules too.
    public sealed partial class World
    {
        public const int RulesOnePort = 150;

        /// <summary>This row has one entry tile (and one exit tile when it gives) in these rules. Pure: the row and the rules alone.</summary>
        public static bool PortedFor(BuildingKind k, int rules) => rules >= RulesOnePort && k.OnePort;

        bool Ported(int slot) => PortedFor(Tables.Buildings[Buildings.items[slot].Kind], Rules);

        /// <summary>The port's index along a side of this many tiles (clockwise, as DoorIndex).</summary>
        static int PortIndex(BuildingKind k, int span) => k.Port >= 0 ? Math.Min(k.Port, span - 1) : (span - 1) / 2;

        int SpanOn(in Building b, int side)
        {
            FootTiles(b, out int x0, out int y0, out int x1, out int y1);
            return side == 0 || side == 2 ? x1 - x0 + 1 : y1 - y0 + 1;
        }

        /// <summary>The building's own tile cell, on its side side, is where a belt may come in (entry) or go out (exit). Always true for a row without a port.</summary>
        public bool PortAt(int slot, int cell, int side, bool entry)
        {
            if (!Ported(slot)) return true;
            ref readonly Building b = ref Buildings.items[slot];
            var k = Tables.Buildings[b.Kind];
            if (!entry && (k.OutSides <= 0 || (k.OutSides & (k.OutSides - 1)) != 0)) return true;   // it gives on no single side: its exits stay as they are
            if ((Sides.Rotate(entry ? k.InSides : k.OutSides, b.Rotation) & (1 << side)) == 0) return false;
            int span = SpanOn(b, side), at = PortIndex(k, span);
            return DoorIndex(b, cell, side) == (entry ? at : span - 1 - at);   // straight across: the opposite side counts the other way
        }

        /// <summary>belt_meets_no_port when a belt meets this building's tile cell on side off its entry (or exit); else null.</summary>
        string? PortWhy(int slot, int cell, int side, bool entry) => PortAt(slot, cell, side, entry) ? null : "belt_meets_no_port";

        /// <summary>
        /// Rules 166 (1 Dec, his game, run 2026-12-01-095428: a sawmill turned a quarter, then a belt drawn from the north stopping on the
        /// tile beside its side, pointing into it, was laid: "you can see it is legal and shouldn't"): only a belt whose last tile is ON the
        /// building was checked, so a belt stopping just short of a side looked joined and fed nothing. A line whose last tile points into a
        /// ported building's tile now meets it as a line ending on it does: off its one entry tile, belt_meets_no_port.
        /// </summary>
        public const int RulesBeltEndSide = 166;

        /// <summary>CheckBelt, the line's end (cell tail, last way out): why its end points into a ported building off its entry, or null.</summary>
        string? BeltEndIntoSideWhy(int tail, int way)
        {
            if (Rules < RulesBeltEndSide || buildingAt[tail] > 0 || way < 0) return null;
            int ahead = Neighbour(tail, way);
            if (ahead < 0 || buildingAt[ahead] <= 0) return null;
            int b = buildingAt[ahead] - 1;
            if (!Ported(b)) return null;
            var why = PortWhy(b, ahead, Opposite(way), true);
            if (why != null) RefusedCell = tail;
            return why;
        }
    }
}
