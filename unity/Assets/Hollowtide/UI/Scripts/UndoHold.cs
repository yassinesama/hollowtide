namespace Hollowtide.UI
{
    // When an undo entry still has something to undo (26 Nov, FTT-258). UndoPlan.Take passes over an entry that holds nothing and goes
    // on to an OLDER one, so what counts as "holds something" decides what Undo reaches. A take down holds something while it is under
    // way (undo calls it off) AND after it has finished and the thing is gone (undo puts it back); before FTT-258 only the first, so
    // after a finished take down undo skipped it and took an older belt back instead. No Unity in here (make ui-check).
    public static class UndoHold
    {
        public static bool Holds(int tiles, int edges, bool swapStands, bool takeDownUnderWay, int goneAndMissing) =>
            tiles > 0 || edges > 0 || swapStands || takeDownUnderWay || goneAndMissing > 0;
    }
}
