using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class NightLeftPlanTests
    {
        [Fact]
        public void Kinds_add_the_alive_and_the_ones_to_come()
        {
            var k = NightLeftPlan.Kinds(new[] { "runner", "bat", "runner" }, new Dictionary<string, int> { ["runner"] = 3, ["rift_ox"] = 1 });
            Assert.Equal(("runner", 5), k[0]);
            Assert.Equal(2, k.FindAll(x => x.count == 1).Count);
            Assert.Equal("Enemies left: 7", NightLeftPlan.Words(NightLeftPlan.Left(7, 3)));
            Assert.Equal(3, NightLeftPlan.Left(-1, 3));
        }

        [Fact]
        public void Few_left_cap_bar_and_find()
        {
            Assert.True(NightLeftPlan.Few(5));
            Assert.False(NightLeftPlan.Few(6));
            Assert.False(NightLeftPlan.Few(0));
            Assert.False(NightLeftPlan.CapBar(61f));
            Assert.True(NightLeftPlan.CapBar(30f));
            Assert.False(NightLeftPlan.CapBar(-1f));
            Assert.Equal(0.5f, NightLeftPlan.CapFill(30f), 3);
            Assert.Equal(0, NightLeftPlan.Next(3, 2));
            Assert.Equal(1, NightLeftPlan.Next(3, 0));
            Assert.Equal(-1, NightLeftPlan.Next(0, 0));
        }

        [Fact]
        public void The_end_line_says_cleared_or_the_cap()
        {
            Assert.Equal("Cleared in 1:42", NightLeftPlan.EndWords("cleared", 102f, null, null));
            Assert.Equal("Ended at the cap, 3 left: 2 runners, 1 bat", NightLeftPlan.EndWords("cap", 300f, new Dictionary<string, int> { ["runner"] = 2, ["bat"] = 1 }, k => k + "s"));
        }
    }
}
