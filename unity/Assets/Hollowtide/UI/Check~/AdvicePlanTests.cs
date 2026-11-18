using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class AdvicePlanTests
    {
        [Fact]
        public void The_side_goes_into_the_line_and_a_closed_one_stays_closed()
        {
            Assert.Equal("An attack comes from the west by day.", AdvicePlan.Words("An attack comes from the {side} by day.", "west"));
            Assert.True(AdvicePlan.IsNew("first_bats", 400, "day_attack", 100));
            Assert.False(AdvicePlan.IsNew("first_bats", 400, "first_bats", 400));
            Assert.Equal(("Enemies", "bat"), AdvicePlan.Icon("Enemies/bat"));
        }
    }
}
