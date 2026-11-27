#nullable enable
using System;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// FTT-365 (his word, 27 Nov: "There shouldn't be any fog anymore"): the fog is retired, the player sees the whole map. The rules fill
    /// none of this: FogWidth stays 0, which every reader already takes as "no fog", and Visible and Known are always true. It stays only
    /// while the drawing, the screens and the bridge still read it (the list is on card FTT-365); delete this file when those lines are gone.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        public int FogVersion;
        public int FogWidth, FogHeight;
        public float FogCell, FogOriginX, FogOriginY;
        public byte[] Fog = Array.Empty<byte>();

        /// <summary>Always true: everything moving is shown.</summary>
        public bool Visible(float x, float y) => true;

        /// <summary>Always true: the whole ground, every node, ruin, rift and building is shown.</summary>
        public bool Known(float x, float y) => true;
    }
}
