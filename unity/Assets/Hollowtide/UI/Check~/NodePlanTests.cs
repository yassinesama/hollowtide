using Xunit;

namespace Hollowtide.UI.Check
{
    // Clicking a resource (13 Nov, Yassine): what is left like a health bar, "Unlimited", and the mines on a deposit.
    public class NodePlanTests
    {
        [Fact]
        public void Trees_show_a_bar_of_what_is_left()
        {
            Assert.Equal("Trees", NodePlan.Title("woods", k => k));
            Assert.Equal("34 of 50 left", NodePlan.Left(34, 50, false));
            Assert.Equal(0.68f, NodePlan.Fill(34, 50, false), 3);
            Assert.Null(NodePlan.Mines("woods", 0, 4));
        }

        [Fact]
        public void A_deposit_that_never_runs_out_says_unlimited_and_counts_its_mines()
        {
            Assert.Equal("Iron ore deposit", NodePlan.Title("iron", k => k == "iron" ? "iron ore" : k));
            Assert.Equal("Unlimited", NodePlan.Left(0, 0, true));
            Assert.Equal(-1f, NodePlan.Fill(5, 10, true));
            Assert.Equal("Mines here: 2 of 4", NodePlan.Mines("iron", 2, 4));
        }

        [Fact]
        public void Before_the_game_says_the_most_only_the_count_shows()
        {
            Assert.Equal("34 left", NodePlan.Left(34, 0, false));
            Assert.Equal(-1f, NodePlan.Fill(34, 0, false));
            Assert.Null(NodePlan.Mines("stone", 1, 0));
            Assert.Equal("Nothing left", NodePlan.Left(0, 50, false));
        }
    }
}
