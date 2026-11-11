namespace Hollowtide.UI
{
    // Counts as number plus picture (docs/DESIGN.md, 11 Nov): wherever the player glances at an amount
    // the UI shows the item's picture and "3/10", never a sentence; the words live in tooltips. One
    // rule for the number and one for its colour, used by every place (ItemLines.Count draws it).
    // Pure, tested in Check~.
    public static class CountPlan
    {
        public enum Tone { Normal, Short, Enough, Full }

        // "3/10": what there is over what is needed, or over the cap for a stock; "3" with neither.
        public static string Text(int have, int need, int cap = 0)
        {
            int of = cap > 0 ? cap : need;
            return of > 0 ? have + "/" + of : have.ToString();
        }

        // Red when there is not enough for one batch (one unit, one shot, the bill); green once there
        // is; amber when the stock is full; normal when nothing is asked of it.
        public static Tone ToneOf(int have, int batch, int cap = 0)
        {
            if (cap > 0 && have >= cap) return Tone.Full;
            if (batch > 0) return have < batch ? Tone.Short : Tone.Enough;
            return Tone.Normal;
        }
    }
}
