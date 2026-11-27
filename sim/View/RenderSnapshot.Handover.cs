#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, rules 149, FTT-391: per building (as BuildingId), for the drawing to slide a made thing out while the rules hold it back:
    /// HandoverShare, how far the oldest held thing is through its wait, 0 to 1 (-1: it holds nothing back); HandoverSeconds, the row's
    /// handoverSeconds (0: none); HandoverTileX/Y, where that thing goes onto the belt, the in edge of the belt tile of its next way out (a
    /// fork's or a building's centre), NaN when it holds nothing back or has no way out. Gatherers name no out side: only the rules know.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        public float[] BuildingHandoverShare = new float[0], BuildingHandoverSeconds = new float[0], BuildingHandoverTileX = new float[0], BuildingHandoverTileY = new float[0];

        /// <summary>The filler: building index bc of the picture is b.</summary>
        internal void FillHandover(World w, int bc, in Building b)
        {
            if (BuildingHandoverShare.Length < BuildingId.Length)
            {
                int n = BuildingId.Length;
                BuildingHandoverShare = new float[n]; BuildingHandoverSeconds = new float[n]; BuildingHandoverTileX = new float[n]; BuildingHandoverTileY = new float[n];
            }
            BuildingHandoverSeconds[bc] = w.Tables.Buildings[b.Kind].HandoverSeconds;
            BuildingHandoverShare[bc] = w.HandoverShare(b.Id);
            if (w.HandoverTo(b, out var at)) { BuildingHandoverTileX[bc] = at.x; BuildingHandoverTileY[bc] = at.y; }
            else { BuildingHandoverTileX[bc] = float.NaN; BuildingHandoverTileY[bc] = float.NaN; }
        }
    }
}
