#nullable enable
using Hollowtide.Bridge;

namespace Hollowtide.View
{
    public sealed partial class SnapshotFiller
    {
        /// <summary>26 Nov, FTT-293: the wall holes from the rules' cached list (searched again only when a wall or building changed).</summary>
        void FillWallGaps(RenderSnapshot s)
        {
            var gaps = sim.World.WallGaps();
            int n = 0;
            for (; n < gaps.Count && n < RenderSnapshot.MaxWallGaps; n++) { s.WallGapX[n] = gaps[n].x; s.WallGapY[n] = gaps[n].y; }
            s.WallGapCount = n;
        }
    }
}
