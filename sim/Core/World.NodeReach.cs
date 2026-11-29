#nullable enable
using System;

namespace Hollowtide.Core
{
    // 27 Nov, rules 151, FTT-408 (his words: "the mine can actually be also on the side like the wood gatherer ... but no character moving"; then
    // "same for the mine or any gatherer. Let us keep it simple"; the lead's reading: touching, no diagonal). A gatherer whose row says
    // "nodeReachTiles" N may stand on its node, as rules 146 put it, or beside it: the node's tile is within N tiles straight out from one of the
    // four sides of its footprint (a diagonal corner does not count). It works the nearest such free node; when that one is bare, the next full
    // one within reach (and only then a pull, per pullTiles). Nothing walks. One rule for every gatherer row, no kind named.
    public sealed partial class World
    {
        public const int RulesNodeReach = 151;

        /// <summary>A node at nodePos is one this gatherer at pos (footprint half size foot) may work: inside its footprint, or within its reach beside a side.</summary>
        bool Reaches(BuildingKind k, Vec2 pos, Vec2 foot, Vec2 nodePos, float nodeRadius = 0f)
        {
            if (BesideNow(k)) { float ring = k.WorkRadius + nodeRadius; return Vec2.DistSq(nodePos, pos) <= ring * ring; }   // rules 156: beside it, anywhere in the work ring
            if (Math.Abs(nodePos.x - pos.x) <= foot.x && Math.Abs(nodePos.y - pos.y) <= foot.y) return true;   // on top, as rules 146
            int reach = Rules >= RulesNodeReach ? k.NodeReach : 0;
            if (reach <= 0) return false;
            float e = Grid.CellSize * 0.01f;
            int x0 = Grid.CellX(pos.x - foot.x + e), x1 = Grid.CellX(pos.x + foot.x - e), y0 = Grid.CellY(pos.y - foot.y + e), y1 = Grid.CellY(pos.y + foot.y - e);
            int c = Grid.CellOf(nodePos), cx = c % Grid.Width, cy = c / Grid.Width;
            bool acrossX = cx >= x0 && cx <= x1, acrossY = cy >= y0 && cy <= y1;
            return (acrossX && ((cy < y0 && y0 - cy <= reach) || (cy > y1 && cy - y1 <= reach)))
                || (acrossY && ((cx < x0 && x0 - cx <= reach) || (cx > x1 && cx - x1 <= reach)));
        }

        /// <summary>
        /// Once a second (PullNode), a gatherer with a reach whose node is bare: the nearest full free node of a kind it works within its reach
        /// becomes its node. True when it moved on.
        /// </summary>
        bool NextInReach(ref Building b, BuildingKind k)
        {
            if (Rules < RulesNodeReach || (k.NodeReach <= 0 && !BesideNow(k))) return false;
            ref Node old = ref Nodes.items[b.NodeSlot];
            if (old.Remaining >= 1f || Unlimited(old.Kind)) return false;
            var foot = FootHalf(b);
            int best = -1;
            float bestD = float.MaxValue;
            foreach (int s in LiveNodes())
            {
                if (s == b.NodeSlot) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind) || n.OccupiedBy != 0 || n.Remaining < 1f || !Reaches(k, b.Pos, foot, n.Pos, n.Radius)) continue;
                float d = Vec2.DistSq(n.Pos, b.Pos);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best < 0) return false;
            old.OccupiedBy = 0;
            Nodes.items[best].OccupiedBy = b.Id;
            b.NodeSlot = best;
            StructureChanged();
            return true;
        }

        /// <summary>For the drawing: the centre of the node this gatherer works (so its tool turns toward it); false when it works none.</summary>
        public bool WorksAt(in Building b, out Vec2 at)
        {
            at = default;
            if (b.NodeSlot < 0 || !Nodes.IsAlive(b.NodeSlot) || !OnNodeNow(Tables.Buildings[b.Kind])) return false;
            at = Nodes.items[b.NodeSlot].Pos;
            return true;
        }
    }
}
