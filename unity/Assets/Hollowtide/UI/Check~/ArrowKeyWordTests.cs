using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT filter-arrow-word (his words, 27 Nov): a filter's yellow arrow is where the picked item goes, not a priority.
    public class ArrowKeyWordTests
    {
        [Fact] public void FilterYellowIsWherePickedItemGoes() => Assert.Equal("Picked item goes here", ArrowKeyWords.Yellow(true));
        [Fact] public void OtherBlocksStillSayPriority() => Assert.Equal("Priority", ArrowKeyWords.Yellow(false));
        [Fact] public void BookKeyNamesBothMeanings() { Assert.Contains("first choice on a split", ArrowKeyWords.BothYellow); Assert.Contains("filter", ArrowKeyWords.BothYellow); }
        [Fact] public void FilterWordNeverSaysPriority() => Assert.DoesNotContain("Priority", ArrowKeyWords.Yellow(true));
    }
}
