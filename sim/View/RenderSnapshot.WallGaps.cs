#nullable enable
namespace Hollowtide.Bridge
{
    public sealed partial class RenderSnapshot
    {
        /// <summary>
        /// 26 Nov, FTT-293: the holes in the wall lines that walking monsters pass through (World.WallGaps says what counts): WallGapCount of
        /// them, each the middle of the gap in sim metres. Worked out by the rules only when a wall or building changes; WallVersion moves with
        /// the walls, and these change only then or when a building fills or leaves a gap.
        /// </summary>
        public const int MaxWallGaps = 256;
        public int WallGapCount;
        public readonly float[] WallGapX = new float[MaxWallGaps], WallGapY = new float[MaxWallGaps];
    }
}
