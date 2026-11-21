using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Clicking a resource (13 Nov, Yassine): what is left like a health bar, "Unlimited", and the mines on a deposit.
    [Collection("NodeFacts")]   // NodePlan.Hand is shared state: these classes run one after the other
    public class NodePlanTests
    {
        [Fact]
        public void Trees_show_a_bar_of_what_is_left()
        {
            Assert.Equal("Trees", NodePlan.Title(true, "wood"));
            Assert.Equal("34 of 50 left", NodePlan.Left(34, 50, false));
            Assert.Equal(0.68f, NodePlan.Fill(34, 50, false), 3);
            Assert.Null(NodePlan.Mines(true, 0, 4));
        }

        [Fact]
        public void A_deposit_that_never_runs_out_says_unlimited_and_counts_its_mines()
        {
            Assert.Equal("Iron ore deposit", NodePlan.Title(false, "iron ore"));
            Assert.Equal("Unlimited", NodePlan.Left(0, 0, true));
            Assert.Equal(-1f, NodePlan.Fill(5, 10, true));
            Assert.Equal("Mines here: 2 of 4", NodePlan.Mines(false, 2, 4));
        }

        [Fact]
        public void Before_the_game_says_the_most_only_the_count_shows()
        {
            Assert.Equal("34 left", NodePlan.Left(34, 0, false));
            Assert.Equal(-1f, NodePlan.Fill(34, 0, false));
            Assert.Null(NodePlan.Mines(false, 1, 0));
            Assert.Equal("Nothing left", NodePlan.Left(0, 50, false));
            Assert.Equal("Deposit", NodePlan.Title(false, null));
        }

        // 21 Nov (check B1f, one reader of nodes.json): the bridge hands the rules' node facts in; no node name in screen code.
        [Fact]
        public void Node_facts_are_the_ones_handed_in()
        {
            NodePlan.Hand(new[] { "woods" }, new[] { new KeyValuePair<string, string>("woods", "wood"), new KeyValuePair<string, string>("quarry", "stone") });
            Assert.True(NodePlan.IsTrees("woods"));
            Assert.False(NodePlan.IsTrees("quarry"));
            Assert.False(NodePlan.IsTrees(null));
            Assert.Equal("stone", NodePlan.Gives("quarry"));
            Assert.Null(NodePlan.Gives("unknown"));
        }
    }
}
