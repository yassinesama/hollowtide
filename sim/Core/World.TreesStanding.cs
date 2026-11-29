#nullable enable
using System;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>
        /// 29 Nov (his rule: four trees are endless wood, and the camp's light must not warn then): how many nodes of this kind stand in a camp's reach,
        /// whether they hold wood now or are bare and growing back. CircleNode counts only the ones with wood left, so a camp that had cut its trees
        /// down to the roots lost them from the count and showed "few trees left" amber while it still ran on their regrowth. Same reach test as
        /// CircleNode (the circle touching the node's edge, a tree under the footprint cleared with the camp), without the wood-left test; a node
        /// whose item is still closed does not count, as there.
        /// </summary>
        int NodesStanding(Vec2 pos, float half, float radius, int kind)
        {
            int standing = 0;
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != kind || !ItemOpen(n.Item)) continue;
                if (Blocks(n.Kind) && Math.Abs(n.Pos.x - pos.x) <= half && Math.Abs(n.Pos.y - pos.y) <= half) continue;
                if (InNodeCircle(n.Pos, radius + n.Radius, pos)) standing++;   // the work circle touches the node's edge
            }
            return standing;
        }
    }
}
