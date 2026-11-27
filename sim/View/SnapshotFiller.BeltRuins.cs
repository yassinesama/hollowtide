#nullable enable
using Hollowtide.Bridge;
using Hollowtide.Core;

namespace Hollowtide.View
{
    public sealed partial class SnapshotFiller
    {
        /// <summary>26 Nov, rules 142 (FTT-304): what belt ruin number i was (RenderSnapshot.GapId and the rest).</summary>
        static void FillBeltRuin(RenderSnapshot s, int i, in BeltGap g)
        {
            s.GapId[i] = g.Id; s.GapRotation[i] = g.Rotation;
            s.GapIn[i] = g.In; s.GapOut[i] = (byte)g.Out; s.GapTier[i] = g.Tier;
            s.GapBridge[i] = g.Bridge; s.GapWater[i] = g.Water; s.GapSplitter[i] = g.Splitter;
        }
    }
}
