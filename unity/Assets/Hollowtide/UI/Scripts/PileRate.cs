using System;

namespace Hollowtide.UI
{
    // What came in and went out of one item over the last game minute, with no Unity in it so a plain
    // dotnet test can check it (make ui-check). Fed once a game second with the pile's count: a rise
    // counts as in, a fall as out, so a second holding both shows only the difference.
    public class PileRate
    {
        public const int Seconds = 60;
        readonly int[] inBy = new int[Seconds], outBy = new int[Seconds];
        int at, last;
        bool started;

        public int In { get; private set; }
        public int Out { get; private set; }

        public void Second(int count)
        {
            int d = started ? count - last : 0;
            last = count; started = true;
            at = (at + 1) % Seconds;
            In += Math.Max(d, 0) - inBy[at];
            Out += Math.Max(-d, 0) - outBy[at];
            inBy[at] = Math.Max(d, 0);
            outBy[at] = Math.Max(-d, 0);
        }
    }
}
