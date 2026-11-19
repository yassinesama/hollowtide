using System;

namespace Hollowtide.UI
{
    // A step's demonstration (19 Nov, Yassine: "show the animation of gold ghost of building the right belt from the lumberjack to
    // the base, one at a time"): a gold mark presses at the start, gold pieces appear one by one along the line with the mark
    // leading, the mark lets go at the end, a pause, then again. One moving thing at a time. Pure, tested in Check~.
    public static class DemoPlan
    {
        public const float Press = 0.6f, Piece = 0.15f, Release = 0.5f, Pause = 1.2f;

        public static float Loop(int pieces) => Press + Math.Max(0, pieces) * Piece + Release + Pause;

        // At t seconds into the demo: how many pieces show, where the mark is (a fractional index along the line, -1 hidden),
        // and whether it is pressed.
        public static (int shown, float markAt, bool pressed) At(float t, int pieces)
        {
            if (pieces <= 0) return (0, -1f, false);
            float tm = t % Loop(pieces);
            if (tm < Press) return (0, 0f, tm >= Press * 0.5f);
            tm -= Press;
            if (tm < pieces * Piece)
            {
                float k = tm / Piece;
                return (Math.Min(pieces, (int)k + 1), Math.Min(pieces - 1, k), true);
            }
            tm -= pieces * Piece;
            if (tm < Release) return (pieces, pieces - 1, false);
            return (pieces, -1f, false);
        }
    }
}
