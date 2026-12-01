#nullable enable
using System;

namespace Hollowtide.Core
{
    // 28 Nov, rules 156, FTT-481 (his call while playing: "the wood just dries up super quick ... I want the same as old in terms of wood"; a camp or
    // mine is built next to trees or rocks, never on top of them, and gathers from a distance as the old lumber camp did). From rules 156 a
    // gatherer whose row says onNode no longer stands on its node. It stands BESIDE: its footprint covers no tile of a node it works ("on_node"
    // says so), and a node of a kind it works whose centre lies within its workRadius (8 tiles) of its centre, ring of the node included, is one it
    // may work ("not_a_node" when there is none). It holds the nearest free one; when that one is bare the next full free one in the ring takes over
    // (World.NodeReach.cs, NextInReach) and the bare one is let go: it regrows (a held node does not), which is how the old camp never ran dry.
    // Nothing is pulled onto the camp's spot and no tree is cut down under it any more.
    public sealed partial class World
    {
        public const int RulesBeside = 156;

        /// <summary>From rules 156: this gatherer stands beside its nodes and works them within its workRadius.</summary>
        public bool BesideNow(BuildingKind k) => OnNodeNow(k) && Rules >= RulesBeside && k.WorkRadius > 0;

        /// <summary>The tiles a footprint at pos (half size foot) covers, a hair inside its edges.</summary>
        void FootCells(Vec2 pos, Vec2 foot, out int fx0, out int fy0, out int fx1, out int fy1)
        {
            float e = Grid.CellSize * 0.01f;
            fx0 = Grid.CellX(pos.x - foot.x + e); fx1 = Grid.CellX(pos.x + foot.x - e); fy0 = Grid.CellY(pos.y - foot.y + e); fy1 = Grid.CellY(pos.y + foot.y - e);
        }

        /// <summary>The node holds a tile (NodeHolds) inside the box of tiles fx0..fx1, fy0..fy1.</summary>
        bool NodeHoldsIn(in Node n, int fx0, int fy0, int fx1, int fy1)
        {
            NodeBox(n.Pos, n.Radius, out int nx0, out int ny0, out int nx1, out int ny1);
            for (int y = Math.Max(ny0, fy0); y <= Math.Min(ny1, fy1); y++)
                for (int x = Math.Max(nx0, fx0); x <= Math.Min(nx1, fx1); x++)
                    if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x)) return true;
            return false;
        }

        /// <summary>From rules 156: a node of a kind this gatherer works holds a tile of its footprint at pos (half size foot): it may not stand there.</summary>
        bool StandsOnNode(BuildingKind k, Vec2 pos, Vec2 foot)
        {
            FootCells(pos, foot, out int fx0, out int fy0, out int fx1, out int fy1);
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind)) continue;
                if (NodeHoldsIn(n, fx0, fy0, fx1, fy1)) return true;
            }
            return false;
        }

        /// <summary>
        /// From rules 156, a prebuilt gatherer a map authors on a node (maps written before the rule, and test maps): the nodes of a kind it works
        /// that hold a tile of its footprint are left out, as the map makers do now, so the grove or the rock stands beside it. Returns how many.
        /// </summary>
        public int LeaveOutNodesBeneath(BuildingKind k, Vec2 pos)
        {
            if (!BesideNow(k)) return 0;
            var foot = new Vec2(k.Size * 0.5f, (k.Depth > 0 ? k.Depth : k.Size) * 0.5f);
            FootCells(pos, foot, out int fx0, out int fy0, out int fx1, out int fy1);
            int gone = 0;
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind)) continue;
                if (!NodeHoldsIn(n, fx0, fy0, fx1, fy1)) continue;
                clearedNodes.Add((n.Id, n.Item, n.Pos));
                Nodes.slots.Free(s);
                gone++;
            }
            return gone;
        }

        /// <summary>1 Dec: a start set's "cleared" place: the node standing there (within half a tile) is left out, as a camp clears one.</summary>
        public bool LeaveOutNodeAt(Vec2 pos)
        {
            foreach (int s in LiveNodes())
            {
                ref readonly Node n = ref Nodes.items[s];
                if (Vec2.Dist(n.Pos, pos) > Grid.CellSize * 0.5f) continue;
                clearedNodes.Add((n.Id, n.Item, n.Pos));
                Nodes.slots.Free(s);
                return true;
            }
            return false;
        }
    }
}
