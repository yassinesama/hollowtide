#nullable enable
namespace Hollowtide.Bridge
{
    public sealed partial class RenderSnapshot
    {
        /// <summary>
        /// 26 Nov, rules 142 (FTT-304, belt ruins): beside GapFromX..GapToY, what each ruin was, so the world draws the broken piece and the
        /// player can pick it to Rebuild or Remove. GapId the ruin's id (the command's target); GapIn, GapOut the sides it took from and gave by
        /// (0 north, 1 east, 2 south, 3 west: a turn when they are not opposite); GapTier its step of the belt's ladder (0 plain, 1 plank, 2 stone,
        /// 3 iron); GapBridge a bridge tile, GapWater a water tile; GapSplitter a splitter's ruin, turned by GapRotation (degrees).
        /// </summary>
        public readonly int[] GapId = new int[512], GapRotation = new int[512];
        public readonly byte[] GapIn = new byte[512], GapOut = new byte[512], GapTier = new byte[512];
        public readonly bool[] GapBridge = new bool[512], GapWater = new bool[512], GapSplitter = new bool[512];
    }
}
