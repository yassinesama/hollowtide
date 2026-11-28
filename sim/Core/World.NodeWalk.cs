#nullable enable
using System;

namespace Hollowtide.Core
{
    // FTT-411: the walk over the live nodes, and the clearing of the trees under a new gatherer, written once (check T1 found the same loop
    // typed in seven places once the big rules files were split). Same order as the plain loops, allocation free, as ReadySlots.
    public sealed partial class World
    {
        /// <summary>The slots of the live nodes, in slot order. A struct: no allocation.</summary>
        NodeWalk LiveNodes() => new NodeWalk(this);

        /// <summary>The walk LiveNodes gives to foreach: each slot is tested as it is reached, as the plain loop did.</summary>
        struct NodeWalk
        {
            readonly World world;
            int slot;
            public NodeWalk(World world) { this.world = world; slot = -1; }
            public NodeWalk GetEnumerator() => this;
            public int Current => slot;
            public bool MoveNext()
            {
                while (++slot < world.Nodes.High) if (world.Nodes.IsAlive(slot)) return true;
                return false;
            }
        }

        /// <summary>A node of this kind with at least one left whose item is open.</summary>
        bool LeftAndOpen(in Node n, int kind) => n.Kind == kind && n.Remaining >= 1f && ItemOpen(n.Item);

        /// <summary>The nodes of kind nk (other than keep) whose centre lies under a footprint of half size h at pos are cleared away; the next tick says so.</summary>
        void ClearNodesUnder(int nk, Vec2 pos, Vec2 h, int keep)
        {
            foreach (int s in LiveNodes())
                if (s != keep && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - pos.x) <= h.x && Math.Abs(Nodes.items[s].Pos.y - pos.y) <= h.y)
                {
                    clearedNodes.Add((Nodes.items[s].Id, Nodes.items[s].Item, Nodes.items[s].Pos));
                    Nodes.slots.Free(s);
                }
        }
    }
}
