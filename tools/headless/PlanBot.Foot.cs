#nullable enable
using System;
using System.Collections.Generic;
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
            for (float o = -wide + 0.5f; o < wide; o++) yield return feed + side * (along + 0.5f) + across * o;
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
