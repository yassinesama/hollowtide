#nullable enable
using System.Collections.Generic;

namespace Hollowtide.Bridge
{
    public sealed partial class MapView
    {
        // 25 Nov, rules 122: the rock the rules check arrows against, drawn as it is (World.RockTops.cs). Set once by MapFill.
        float[] rockTop = new float[0];
        Hollowtide.Core.RockPeak[] rockPeaks = new Hollowtide.Core.RockPeak[0];

        /// <summary>Rules 122: every peak of rock (its middle, width across and height over the ground, metres) and each rock tile's height over its ground.</summary>
        public void SetRocks(IReadOnlyList<Hollowtide.Core.RockPeak> peaks, System.Func<int, float> topOfCell)
        {
            rockPeaks = new Hollowtide.Core.RockPeak[peaks.Count];
            for (int i = 0; i < peaks.Count; i++) rockPeaks[i] = peaks[i];
            rockTop = new float[GridWidth * GridHeight];
            for (int c = 0; c < rockTop.Length; c++) rockTop[c] = topOfCell(c);
        }

        /// <summary>Rules 122: the peaks of rock to draw, each at exactly its height (the drawing picks no height of its own).</summary>
        public IReadOnlyList<Hollowtide.Core.RockPeak> RockPeaks => rockPeaks;

        /// <summary>Rules 122: how high the rock tile under this point stands over its ground, metres (0 off rock).</summary>
        public float RockTopAt(float x, float y)
        {
            if (GridCell <= 0f || rockTop.Length == 0) return 0f;
            int cx = (int)System.Math.Floor((x - GridOriginX) / GridCell), cy = (int)System.Math.Floor((y - GridOriginY) / GridCell);
            return cx < 0 || cy < 0 || cx >= GridWidth || cy >= GridHeight ? 0f : rockTop[cy * GridWidth + cx];
        }
    }
}
