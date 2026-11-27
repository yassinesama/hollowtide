namespace Hollowtide.UI
{
    // The word beside the yellow arrow in the little key under the cursor. A filter's yellow arrow is where the picked item
    // goes out (27 Nov, his words: "It's not priority, though: filtered items go there"); the overflow's is the lane served first.
    // No Unity in here (make ui-check).
    public static class ArrowKeyWords
    {
        public const string FilterYellow = "Picked item goes here";
        public const string PriorityYellow = "Priority";
        // The Rules book has no block in hand, so it says both.
        public const string BothYellow = "Yellow arrow: first choice on a split; on a filter, where the picked item goes";
        public static string Yellow(bool isFilter) => isFilter ? FilterYellow : PriorityYellow;
    }
}
