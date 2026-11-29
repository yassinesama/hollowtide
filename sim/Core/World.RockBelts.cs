#nullable enable
using System;

namespace Hollowtide.Core
{
    // 29 Nov, rules 162 (his words playing: "I shouldn't be able to build anything and also belts on top of rocks"). A building was
    // already refused on the tiles a rock or ore holds (CheckBuilding, NodeInTheWay), but a belt, a fork, a junction and the belt router
    // asked only for trees (Grid.tree), so a belt could be laid across a boulder. From rules 162 a rock or ore holds its tiles against belts
    // too. The tiles are stamped with the trees (StampTrees) into rockTiles, a cache the rules rebuild, never saved.
    public sealed partial class World
    {
        public const int RulesRockBelts = 162;

        /// <summary>The reason a belt piece gives on a rock or ore's tile.</summary>
        public const string RockInTheWay = "rock_in_way";

        [NotSaved] bool[]? rockTiles;

        /// <summary>True when, under today's rules, a rock or ore (not a tree: Grid.tree says those) holds this tile.</summary>
        bool RockOnTile(int cell)
        {
            if (Rules < RulesRockBelts) return false;
            if (rockTiles == null) StampRocks();
            return rockTiles![cell];
        }

        /// <summary>Marks every tile a rock or ore holds (its body, NodeHolds). Called with StampTrees, and once lazily after a load.</summary>
        void StampRocks()
        {
            if (rockTiles == null || rockTiles.Length != Grid.Width * Grid.Height) rockTiles = new bool[Grid.Width * Grid.Height];
            else Array.Clear(rockTiles, 0, rockTiles.Length);
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || Blocks(n.Kind)) continue;
                NodeBox(n.Pos, n.Radius, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x)) rockTiles[y * Grid.Width + x] = true;
            }
        }
    }
}
