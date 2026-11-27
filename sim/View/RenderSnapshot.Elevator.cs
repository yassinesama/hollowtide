#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, rules 147, FTT-381: the belt elevators, for the drawing. Per elevator (ElevatorCount of them): the id of its first tile
    /// (ElevatorId, the one things come onto) and of its second, the centres of its tile at the foot and its tile on top, Up (true: it
    /// carries up, drawn from the foot), the rise in tiles, its step of the belt's ladder and its life. Per belt item (as ItemX): ItemRide,
    /// how far along its elevator it is, 0 coming on to 1 leaving, -1 when it rides none. His rule of 27 Nov: no belt item is ever hidden,
    /// so every thing riding one is drawn on a plate the whole way.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        public const int MaxElevators = 256;
        public int ElevatorCount;
        public readonly int[] ElevatorId = new int[MaxElevators], ElevatorTailId = new int[MaxElevators];
        public readonly float[] ElevatorFootX = new float[MaxElevators], ElevatorFootY = new float[MaxElevators], ElevatorTopX = new float[MaxElevators], ElevatorTopY = new float[MaxElevators];
        public readonly bool[] ElevatorUp = new bool[MaxElevators];
        public readonly float[] ElevatorRise = new float[MaxElevators], ElevatorHp = new float[MaxElevators], ElevatorMaxHp = new float[MaxElevators];
        public readonly byte[] ElevatorTier = new byte[MaxElevators];
        public float[] ItemRide = new float[0];

        readonly List<ElevatorView> elevatorViews = new List<ElevatorView>();

        /// <summary>The filler: the world's elevators into the arrays above.</summary>
        internal void FillElevators(World w)
        {
            w.ElevatorsInto(elevatorViews);
            int n = 0;
            foreach (var e in elevatorViews)
            {
                if (n >= MaxElevators) break;
                var foot = w.Grid.CellCentre(e.FootCell);
                var top = w.Grid.CellCentre(e.TopCell);
                ElevatorId[n] = e.LeadId; ElevatorTailId[n] = e.TailId;
                ElevatorFootX[n] = foot.x; ElevatorFootY[n] = foot.y; ElevatorTopX[n] = top.x; ElevatorTopY[n] = top.y;
                ElevatorUp[n] = e.Up; ElevatorRise[n] = e.Rise; ElevatorHp[n] = e.Hp; ElevatorMaxHp[n] = e.MaxHp; ElevatorTier[n] = e.Tier;
                n++;
            }
            ElevatorCount = n;
        }

        /// <summary>The filler: belt item slot (the world's) written at index ic of the item arrays: how far up its elevator it rides.</summary>
        internal void FillItemRide(World w, int ic, int itemSlot)
        {
            if (ItemRide.Length < ItemX.Length) ItemRide = new float[ItemX.Length];
            ItemRide[ic] = w.ElevatorRide(itemSlot);
        }
    }
}
