using System;

namespace Hollowtide.UI
{
    // What came in and went out of one item over the last game minute, with no Unity in it so a plain
    // dotnet test can check it (make ui-check). Fed once a game second with the pile's count: a rise
    // counts as in, a fall as out, so a second holding both shows only the difference.
    // What the player spent on building is told apart (16 Nov, Yassine: "wood -15, why? nothing is consuming it"): the UI
    // notes each accepted order's price with Spend, and a fall up to that price counts as Built, not Out. A noted price the
    // pile never shows falling is let go after SpendKeep seconds.
    public class PileRate
    {
        public const int Seconds = 60, SpendKeep = 10;
        readonly int[] inBy = new int[Seconds], outBy = new int[Seconds], builtBy = new int[Seconds];
        int at, last, owed, owedAge;
        bool started;

        public int In { get; private set; }
        public int Out { get; private set; }
        public int Built { get; private set; }

        // An accepted order took this much from the pile (or will within a few seconds).
        public void Spend(int n) { if (n > 0) { owed += n; owedAge = 0; } }

        public void Second(int count)
        {
            int d = started ? count - last : 0;
            last = count; started = true;
            at = (at + 1) % Seconds;
            int fall = Math.Max(-d, 0);
            int built = Math.Min(owed, fall);
            owed -= built; fall -= built;
            if (owed > 0 && ++owedAge > SpendKeep) owed = 0;
            In += Math.Max(d, 0) - inBy[at];
            Out += fall - outBy[at];
            Built += built - builtBy[at];
            inBy[at] = Math.Max(d, 0);
            outBy[at] = fall;
            builtBy[at] = built;
        }

        // "wood +12 -3, 15 built": the parts that are not zero.
        public static string Words(string name, int @in, int @out, int built)
        {
            var s = name + " +" + @in;
            if (@out > 0) s += " -" + @out;
            if (built > 0) s += ", " + built + " built";
            return s;
        }
    }
}
