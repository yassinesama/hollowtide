#nullable enable

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, FTT-371 (his words: "with time the stone gets smaller as it has less hp ... 3 sizes: one from full to 75%, then 75 to 25%, another
    /// one, and under 25% the smallest one"): per node, as NodeId, the share of it left, 0 to 1 (1 for a deposit that never runs out). The drawing
    /// picks its size from it.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        public readonly float[] NodeShare = new float[8192];
    }
}
