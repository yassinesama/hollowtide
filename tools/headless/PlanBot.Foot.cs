#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-389 (the 2 by 1 sawmill and arrow maker, FTT-300): the bots' one reader of the ground a building covers and where its sides
    /// take and give, asked of the rules (World.FootHalf, FootTiles, InSidesOf, OutSidesOf), never a size typed or worked out from "tiles" alone.
    /// A row's "tiles" is its width and "depth" its length front to back; a turn swaps them. A piece of a plan that sits beside a face puts its
    /// belt row inside that face: on the face's middle when the face is an odd number of tiles long, half a tile aside when even (RowShift).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>Half the footprint along world x and y of a kind turned so (degrees).</summary>
        Vec2 Half(int kind, int rotation) => sim.World.FootHalf(kind, rotation);
        Vec2 Half(string kind, int rotation) => sim.World.FootHalf(T.FindBuilding(kind), rotation);

        /// <summary>Half the footprint along a direction (one of the four unit steps).</summary>
        static float HalfAlong(Vec2 half, Vec2 dir) => Math.Abs(dir.x) > 0.5f ? half.x : half.y;

        /// <summary>How far a belt row is set off a face's middle so it runs on a tile row: 0 for a face of odd tiles, half a tile for even.</summary>
        static float RowShift(float half) => ((int)Math.Round(half * 2)) % 2 == 0 ? 0.5f : 0f;

        /// <summary>The side number (0 north, 1 east, 2 south, 3 west) a unit step points to.</summary>
        static int SideOf(Vec2 dir) => Math.Abs(dir.x) > 0.5f ? (dir.x > 0 ? 1 : 3) : (dir.y > 0 ? 0 : 2);

        /// <summary>A kind turned so takes goods in on the side that faces this way.</summary>
        bool TakesOnSide(int kind, int rotation, Vec2 facing) => (Sides.Rotate(sim.World.InSidesOf(kind), rotation) & (1 << SideOf(facing))) != 0;

        /// <summary>A kind turned so gives goods out on the side that faces this way.</summary>
        bool GivesOnSide(int kind, int rotation, Vec2 facing) => (Sides.Rotate(sim.World.OutSidesOf(kind), rotation) & (1 << SideOf(facing))) != 0;

        /// <summary>
        /// The middles a kind turned so may stand at, beyond the tile feed in the direction side, touching it with the face that looks back at it:
        /// every place along that face where the feed tile lies against it (one for a face one tile long, two for two tiles, and so on).
        /// </summary>
        IEnumerable<Vec2> AgainstFace(int kind, int rotation, Vec2 feed, Vec2 side)
        {
            var h = Half(kind, rotation); var across = new Vec2(-side.y, side.x);
            float along = HalfAlong(h, side), wide = HalfAlong(h, across);
            for (float o = -wide + 0.5f; o < wide; o++)
            {
                var p = feed + side * (along + 0.5f) + across * o;
                if (OnPort(kind, rotation, p, feed, side * -1f, true)) yield return p;   // FTT-397: rules 150, a one-port row takes at its entry tile only
            }
        }

        /// <summary>
        /// FTT-397: the tile a kind turned so, standing at pos, is fed from when its feed lies in the direction -side (side points from the feed to
        /// it): its entry port on that face for a one-port row, else the middle of the face (the west or south one of two).
        /// </summary>
        Vec2 EntryTile(int kind, int rotation, Vec2 pos, Vec2 side)
        {
            var h = Half(kind, rotation); var across = new Vec2(-side.y, side.x);
            float along = HalfAlong(h, side), wide = HalfAlong(h, across);
            for (float o = -wide + 0.5f; o < wide; o++) { var t = pos - side * (along + 0.5f) + across * o; if (World.PortedFor(T.Buildings[kind], sim.World.Rules) && OnPort(kind, rotation, pos, t, side * -1f, true)) return t; }
            return pos - side * (along + 0.5f) + across * RowShift(wide);
        }

        /// <summary>
        /// FTT-397 (rules 150, World.Ports.cs): the tile next to a kind turned so, standing at pos, on its face that looks toward face, is where a belt
        /// may come in (entry) or go out (exit): always for a row without one port; for a one-port row only its port tile (the row's "port", the
        /// middle when left out, counted clockwise as the rules count doors) and straight across from it for the exit.
        /// </summary>
        bool OnPort(int kind, int rotation, Vec2 pos, Vec2 tile, Vec2 face, bool entry)
        {
            var k = T.Buildings[kind];
            if (!World.PortedFor(k, sim.World.Rules)) return true;
            int sideMask = Sides.Rotate(entry ? k.InSides : k.OutSides, rotation), s = SideOf(face);
            if (!entry && (k.OutSides <= 0 || (k.OutSides & (k.OutSides - 1)) != 0)) return true;
            if ((sideMask & (1 << s)) == 0) return false;
            var h = Half(kind, rotation); var g = sim.World.Grid; float e = g.CellSize * 0.01f;
            int x0 = g.CellX(pos.x - h.x + e), x1 = g.CellX(pos.x + h.x - e), y0 = g.CellY(pos.y - h.y + e), y1 = g.CellY(pos.y + h.y - e);
            int c = g.CellOf(tile - face), cx = c % g.Width, cy = c / g.Width;   // the building's own tile beside it
            int index = s switch { 0 => cx - x0, 1 => y1 - cy, 2 => x1 - cx, _ => cy - y0 };
            int span = s == 0 || s == 2 ? x1 - x0 + 1 : y1 - y0 + 1;
            int at = k.Port >= 0 ? Math.Min(k.Port, span - 1) : (span - 1) / 2;
            return index == (entry ? at : span - 1 - at);
        }

        /// <summary>
        /// FTT-397: from rules 146 a camp or mine of this kind stands on top of a node it works (World.OnNodeNow), not beside it. FTT-504: from
        /// rules 156 (World.BesideNow) it stands beside again, never on one, so the spots are found the older way, beside, each asked of the rules.
        /// </summary>
        bool OnNode(int kind) => kind >= 0 && sim.World.OnNodeNow(T.Buildings[kind]) && !sim.World.BesideNow(T.Buildings[kind]);
        /// <summary>FTT-504: from rules 156 this kind may not stand on any node it works (World.BesideNow): a small rock is worked from beside it too.</summary>
        bool Beside(int kind) => kind >= 0 && sim.World.BesideNow(T.Buildings[kind]);

        /// <summary>
        /// FTT-397: the middles a kind turned so may stand at with this node under its footprint: centred on it first, then moved by a tile
        /// each way while the node stays under it (a belt start or a free tile may want one of those), then beside it within the row's reach.
        /// </summary>
        internal IEnumerable<Vec2> OnNodeSpots(int kind, Vec2 node, int rotation)
        {
            var h = Half(kind, rotation); var c = sim.SnapBuilding(node, kind, rotation);
            yield return c;
            foreach (var u in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1), new Vec2(1, 1), new Vec2(1, -1), new Vec2(-1, 1), new Vec2(-1, -1) })
            {
                var q = c + u;
                if (Math.Abs(node.x - q.x) <= h.x && Math.Abs(node.y - q.y) <= h.y) yield return q;
            }
            // FTT-408 (rules 151): a row's nodeReachTiles lets it stand beside its node, the node's tile within that many tiles straight out from a
            // side of its footprint, never across a corner; the nearest first
            int reach = sim.World.Rules >= World.RulesNodeReach ? T.Buildings[kind].NodeReach : 0;
            if (reach <= 0) yield break;
            var g = sim.World.Grid; int cell = g.CellOf(node), nx = cell % g.Width, ny = cell / g.Width;
            var beside = new List<Vec2>();
            for (int dx = -(int)Math.Ceiling(h.x) - reach; dx <= (int)Math.Ceiling(h.x) + reach; dx++)
                for (int dy = -(int)Math.Ceiling(h.y) - reach; dy <= (int)Math.Ceiling(h.y) + reach; dy++)
                {
                    var q = c + new Vec2(dx, dy);
                    if (Math.Abs(node.x - q.x) <= h.x && Math.Abs(node.y - q.y) <= h.y) continue;   // on top: given above
                    float e = g.CellSize * 0.01f;
                    int x0 = g.CellX(q.x - h.x + e), x1 = g.CellX(q.x + h.x - e), y0 = g.CellY(q.y - h.y + e), y1 = g.CellY(q.y + h.y - e);
                    bool acrossX = nx >= x0 && nx <= x1, acrossY = ny >= y0 && ny <= y1;
                    if ((acrossX && ((ny < y0 && y0 - ny <= reach) || (ny > y1 && ny - y1 <= reach))) || (acrossY && ((nx < x0 && x0 - nx <= reach) || (nx > x1 && nx - x1 <= reach)))) beside.Add(q);
                }
            foreach (var q in beside.OrderBy(q => Vec2.DistSq(q, node))) yield return q;
        }

        /// <summary>The tiles a kind turned so covers with its middle at pos (the rules' own count), -1 for any off the map.</summary>
        List<int> FootCells(int kind, Vec2 pos, int rotation)
        {
            var w = sim.World; var list = new List<int>();
            var h = w.FootHalf(kind, rotation);
            for (float x = -h.x + 0.5f; x < h.x; x++) for (float y = -h.y + 0.5f; y < h.y; y++) { var q = pos + new Vec2(x, y); list.Add(w.Grid.InMap(q) ? w.Grid.CellOf(q) : -1); }
            return list;
        }
    }
}
