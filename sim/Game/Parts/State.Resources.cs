#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class State
    {
        /// <summary>Resource nodes. Slots with Kind -1 are other map markers: skip them.</summary>
        public StructStore<Node> Nodes => sim.World.Nodes;

        /// <summary>
        /// 14 Nov, a click on a resource: what is left, its full amount, whether it never runs out (a deposit), the mines on it and the cap
        /// (Tables.MinesPerDeposit, 4; a fifth is refused deposit_full). Default (all 0) for an unknown id.
        /// </summary>
        public NodeInfo NodeInfo(int nodeId)
        {
            var w = sim.World;
            if (!w.Nodes.TryResolve(nodeId, out int s)) return default;
            ref readonly var n = ref w.Nodes.items[s];
            return new NodeInfo { Remaining = n.Remaining, MaxAmount = n.MaxAmount > 0 ? n.MaxAmount : n.Initial, Unlimited = w.Unlimited(n.Kind), Mines = w.MinesOn(s), MineCap = w.IsDeposit(n.Kind) ? t.MinesPerDeposit : 0 };
        }
    }

    /// <summary>14 Nov: one resource node as a click on it shows it (State.NodeInfo).</summary>
    public struct NodeInfo
    {
        /// <summary>Units left (a deposit never goes down).</summary>
        public float Remaining;
        /// <summary>Its full amount: what a tree grows back to, or the map's amount.</summary>
        public float MaxAmount;
        /// <summary>A deposit (rock, ore): it never runs out.</summary>
        public bool Unlimited;
        /// <summary>Mines working it now, and how many it takes (0 for a tree: no cap).</summary>
        public int Mines, MineCap;
    }
}
