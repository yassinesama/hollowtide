#nullable enable
using System;

namespace Hollowtide.Core
{
    // 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope, at a price): which footprints stand over a ramp.
    public sealed partial class World
    {
        /// <summary>
        /// 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope): a footprint is astride a cliff when a
        /// tile of it that is no ramp tile lies lower than its highest tile. Ramp tiles join the two floors, so a footprint over a ramp
        /// and the plateau above it stands; one over the plateau's edge and the plain ground below it, with no ramp, does not.
        /// </summary>
        bool Astride(int x0, int x1, int y0, int y1, int top)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (!Grid.ramp[c] && Grid.level[c] != top) return true;
                }
            return false;
        }

        /// <summary>
        /// 20 Nov, rules 92: what a building of this kind at pos is worth, times its price: 1 on flat ground, 1 plus the slope surcharge
        /// (Tables.RampSurchargePct) over a ramp tile. Placing pays it, a move pays or gives back the difference, a ruin's rebuild pays half
        /// of it and taking down gives it back (half for a ruin): so what comes back is what was paid. Below rules 92, 1.
        /// </summary>
        public float SlopeScale(int kind, Vec2 pos) => Rules >= RulesRampBuild && FootprintOnRamp(kind, pos) ? 1f + Tables.RampSurchargePct / 100f : 1f;

        /// <summary>20 Nov, rules 92: a building of this kind at pos covers a ramp tile (its price takes the slope surcharge).</summary>
        public bool FootprintOnRamp(int kind, Vec2 pos)
        {
            FootprintCells(kind, pos, out int x0, out int y0, out int x1, out int y1);
            for (int y = Math.Max(0, y0); y <= Math.Min(Grid.Height - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(Grid.Width - 1, x1); x++)
                    if (Grid.ramp[y * Grid.Width + x]) return true;
            return false;
        }
    }
}
