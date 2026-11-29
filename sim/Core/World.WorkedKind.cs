#nullable enable

namespace Hollowtide.Core
{
    // 29 Nov, rules 160 (his shots: a camp beside more than four trees says "few trees left", the Gather button says 0/16 with a mine standing).
    // A gatherer that stands beside its node (rules 146, 156) never had Building.NodeKind written (only a gatherer working a circle did), so every
    // reader of "the kind this one works" saw -1: the camp's light counted no trees at all, and the mine's cap (rules 121, "maxByLevelOn": only
    // mines on stone count) never counted a mine standing beside its stone. One reader now: the kind it works, from its node or its row.
    public sealed partial class World
    {
        public const int RulesWorkedKind = 160;

        /// <summary>The node kind this gatherer works now: the kind stored for a circle worker, else the kind of the node it holds; -1 when it holds none.</summary>
        public int WorkedKind(in Building b)
        {
            if (b.NodeKind >= 0) return b.NodeKind;
            return b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) ? Nodes.items[b.NodeSlot].Kind : -1;
        }

        /// <summary>The nodes standing in reach of this gatherer for its light: of its worked kind, or of every kind its row works when it holds none this second (a bare node let go).</summary>
        int NodesStandingFor(in Building b, BuildingKind k)
        {
            int kind = WorkedKind(b);
            if (kind >= 0) return NodesStanding(b.Pos, FootRadius(b), k.WorkRadius, kind);
            int sum = 0;
            if (k.NodeKinds != null) foreach (int nk in k.NodeKinds) sum += NodesStanding(b.Pos, FootRadius(b), k.WorkRadius, nk);
            return sum;
        }
    }
}
