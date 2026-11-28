#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Deposits: the rock and ore nodes a mine works, how many mines one holds, and whether it runs out.
    public sealed partial class World
    {
        /// <summary>14 Nov: a node that is no tree (rock, ore): a mine's deposit.</summary>
        public bool IsDeposit(int nodeKind) => nodeKind >= 0 && !Blocks(nodeKind);

        /// <summary>14 Nov: a deposit never runs out (Tables.DepositsUnlimited); trees do.</summary>
        public bool Unlimited(int nodeKind) => Tables.DepositsUnlimited && !OldDeposits && IsDeposit(nodeKind);

        bool OldDeposits => Rules < RulesDeposits;

        /// <summary>14 Nov: the extractors working this node (standing or rising, not ruins; the one being moved not counted).</summary>
        public int MinesOn(int nodeSlot)
        {
            int count = 0;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (b.NodeSlot == nodeSlot && !b.Wrecked && !Lifted(b.Id) && Tables.Buildings[b.Kind].Role == BuildingRole.Extractor) count++;
            }
            return count;
        }

        /// <summary>14 Nov: per node slot, the extractors working it (as MinesOn, all at once); counts must hold Nodes.High.</summary>
        public void MinesPerNode(int[] counts)
        {
            Array.Clear(counts, 0, counts.Length);
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (b.NodeSlot >= 0 && b.NodeSlot < counts.Length && !b.Wrecked && Tables.Buildings[b.Kind].Role == BuildingRole.Extractor) counts[b.NodeSlot]++;
            }
        }

        /// <summary>The nearest node of this kind in reach with something left and room for one more mine; -1 when none.</summary>
        int DepositWithRoom(Vec2 pos, float half, float radius, int nodeKind)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != nodeKind || n.Remaining < 1f || !ItemOpen(n.Item)) continue;
                float d = Vec2.DistSq(n.Pos, pos), reach = radius + n.Radius;
                if (d > reach * reach || d >= bestD || MinesOn(s) >= Tables.MinesPerDeposit) continue;
                bestD = d; best = s;
            }
            return best;
        }
    }
}
