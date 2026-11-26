#nullable enable
using Hollowtide.Bridge;
using Hollowtide.Core;

namespace Hollowtide.View
{
    public sealed partial class SnapshotFiller
    {
        /// <summary>26 Nov (refiner-footprint-2x1): the tiles building number bc covers along x and y (RenderSnapshot.BuildingTilesX, BuildingTilesY).</summary>
        void FillFootprint(RenderSnapshot s, int bc, in Building b)
        {
            if (s.BuildingTilesX.Length != s.BuildingX.Length) { s.BuildingTilesX = new int[s.BuildingX.Length]; s.BuildingTilesY = new int[s.BuildingX.Length]; }
            sim.World.FootSpan(b, out s.BuildingTilesX[bc], out s.BuildingTilesY[bc]);
        }
    }
}
