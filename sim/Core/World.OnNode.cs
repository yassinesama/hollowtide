#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// 27 Nov, FTT-371 (his words: "the mine should be buildable only on top of a stone or coal etc. ... You can't build a mine anywhere, only on
    /// top of the resource. And same for the tree. That's why I said then it grabs the next closest tree to process."). From rules 146, a gatherer
    /// whose row says "onNode" stands on top of one node of a kind it works: the node's centre lies inside its footprint, and no other gatherer
    /// holds that node. It gathers that node only. With "pullTiles", when its node is bare, the closest full node of the same kind, free, within
    /// that reach of its centre, is pulled onto the spot: the bare one is gone and EventNodePulled says which node moved. A deposit that never
    /// runs out (Unlimited) is never pulled from.
    /// </summary>
    public sealed partial class World
    {
        public const int RulesOnNode = 146;

        /// <summary>The event a pulled node raises: Id the node, Kind its item, Other the gatherer, Pos its new spot.</summary>
        public const int EventNodePulled = 92;

        /// <summary>This gatherer stands on its node under today's rules.</summary>
        public bool OnNodeNow(BuildingKind k) => k.OnNode && k.Role == BuildingRole.Extractor && Rules >= RulesOnNode;

        /// <summary>
        /// CheckBuilding, an onNode gatherer at pos: nodeSlot the free node of a kind it works whose centre lies inside its footprint (the one
        /// nearest its centre), null then; "blocked" when every such node is held by another gatherer; "not_a_node" when there is none.
        /// </summary>
        string? OnNodeWhy(BuildingKind k, Vec2 pos, Vec2 foot, ref int nodeSlot)
        {
            nodeSlot = -1;
            bool held = false;
            float best = float.MaxValue;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind) || !Reaches(k, pos, foot, n.Pos)) continue;   // FTT-408: on top, or within its reach beside it
                if (n.OccupiedBy != 0 && !Lifted(n.OccupiedBy)) { held = true; BlockedAt = n.Pos; continue; }
                float d = Vec2.DistSq(n.Pos, pos);
                if (d < best) { best = d; nodeSlot = s; }
            }
            if (nodeSlot < 0) return held ? "blocked" : "not_a_node";
            int item = Nodes.items[nodeSlot].Item;   // an ore the fire has not opened yet says its level, as a circle mine does
            if (!ItemOpen(item) && item < Tables.ItemLevel.Length) { LockedItem = Tables.Items[item]; return "locked_" + Tables.ItemLevel[item]; }
            return null;
        }

        /// <summary>AddBuilding, an onNode gatherer: it holds its node; the other trees of that kind under its footprint are cleared away.</summary>
        void HoldNodeUnder(int slot, int nodeSlot)
        {
            ref readonly Building b = ref Buildings.items[slot];
            var h = FootHalf(b);
            int nk = Nodes.items[nodeSlot].Kind;
            Nodes.items[nodeSlot].OccupiedBy = b.Id;
            if (!Blocks(nk)) return;
            for (int s = 0; s < Nodes.High; s++)
                if (s != nodeSlot && Nodes.IsAlive(s) && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - b.Pos.x) <= h.x && Math.Abs(Nodes.items[s].Pos.y - b.Pos.y) <= h.y)
                {
                    clearedNodes.Add((Nodes.items[s].Id, Nodes.items[s].Item, Nodes.items[s].Pos));
                    Nodes.slots.Free(s);
                }
        }

        /// <summary>
        /// Once a second, an onNode gatherer with a reach (PullRadius) whose node is bare: the closest full node of the same kind, free, within
        /// its reach, takes the bare one's spot; the bare one is gone.
        /// </summary>
        void PullNode(ref Building b, BuildingKind k, EventBuffer events)
        {
            if (OnNodeNow(k) && b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) && NextInReach(ref b, k)) return;   // FTT-408: a bare node, another full one within reach
            if (!OnNodeNow(k) || k.PullRadius <= 0 || b.NodeSlot < 0 || !Nodes.IsAlive(b.NodeSlot)) return;
            ref readonly Node old = ref Nodes.items[b.NodeSlot];
            if (old.Remaining >= 1f || Unlimited(old.Kind)) return;
            int kind = old.Kind, best = -1;
            var spot = old.Pos;
            float bestD = k.PullRadius * k.PullRadius + 1e-4f;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (s == b.NodeSlot || !Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != kind || n.OccupiedBy != 0 || n.MaxAmount <= 0 || n.Remaining < n.MaxAmount) continue;
                float d = Vec2.DistSq(n.Pos, b.Pos);
                if (d < bestD) { bestD = d; best = s; }   // the nearest; on a tie the first
            }
            if (best < 0) return;
            RemoveNode(b.NodeSlot, events);
            ref Node pulled = ref Nodes.items[best];
            pulled.Pos = spot;
            pulled.OccupiedBy = b.Id;
            b.NodeSlot = best;
            events.Add(EventNodePulled, pulled.Id, pulled.Item, b.Id, 0, spot);
            StructureChanged();
        }
    }
}
