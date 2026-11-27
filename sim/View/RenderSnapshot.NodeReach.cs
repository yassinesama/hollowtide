#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, rules 151, FTT-408: per building (as BuildingId), the centre of the node a gatherer works, so the drawing turns its tool toward it
    /// (on top or on a tile beside it); NaN for a building that works none.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        public float[] BuildingWorksX = new float[0], BuildingWorksY = new float[0];

        /// <summary>The filler: building index bc of the picture is b.</summary>
        internal void FillWorks(World w, int bc, in Building b)
        {
            if (BuildingWorksX.Length < BuildingId.Length) { BuildingWorksX = new float[BuildingId.Length]; BuildingWorksY = new float[BuildingId.Length]; }
            if (w.WorksAt(b, out var at)) { BuildingWorksX[bc] = at.x; BuildingWorksY[bc] = at.y; }
            else { BuildingWorksX[bc] = float.NaN; BuildingWorksY[bc] = float.NaN; }
        }
    }
}
