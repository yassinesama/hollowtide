using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class LevelGoalPlanTests
    {
        [Fact]
        public void Each_item_reads_have_over_need()
        {
            Assert.Equal("180 / 300", LevelGoalPlan.Words(180, 300));
            Assert.Equal("300 / 300", LevelGoalPlan.Words(450, 300));
            Assert.Equal("0 / 80", LevelGoalPlan.Words(-3, 80));
        }

        [Fact]
        public void The_bar_fills_with_the_whole_price()
        {
            var bill = new List<(string, int)> { ("wood", 600), ("block", 80) };
            Assert.Equal(0.5f, LevelGoalPlan.Fill(bill, k => k == "wood" ? 340 : 0), 3);
            Assert.Equal(1f, LevelGoalPlan.Fill(bill, k => 9999));
            Assert.Equal(0f, LevelGoalPlan.Fill(bill, k => 0));
            Assert.Equal(1f, LevelGoalPlan.Fill(new List<(string, int)>(), k => 0));
        }
    }
}
