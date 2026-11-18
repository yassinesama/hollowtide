using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class LeverPlanTests
    {
        [Fact]
        public void The_pull_button_says_what_a_click_does()
        {
            Assert.Equal("Pull", LeverPlan.PullLabel(false, false));
            Assert.Equal("Push back", LeverPlan.PullLabel(true, false));
            Assert.Equal("Hero on the way", LeverPlan.PullLabel(false, true));
        }

        [Fact]
        public void The_lever_card_counts_its_switches()
        {
            Assert.Equal("The lever is up, tied to no switch", LeverPlan.LeverLine(false, 0));
            Assert.Equal("The lever is down, tied to 2 switches", LeverPlan.LeverLine(true, 2));
        }

        [Fact]
        public void Overflow_and_switch_have_a_front_the_plain_junction_has_none()
        {
            Assert.True(LeverPlan.HasFront("belt_switch"));
            Assert.True(LeverPlan.HasFront("belt_overflow"));
            Assert.False(LeverPlan.HasFront("belt_junction"));
        }
    }
}
