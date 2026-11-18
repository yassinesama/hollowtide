using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class FaultPlanTests
    {
        [Fact]
        public void The_banner_says_what_broke_and_what_happens_next()
        {
            Assert.Equal("Laying a belt failed. The game goes on. It was reported.", FaultPlan.Words("laying a belt failed", true, true));
            Assert.Equal("Something in the game failed. The game cannot go on.", FaultPlan.Words(null, false, false));
            Assert.False(FaultPlan.IsNew(5, 1.5f, 5, 1.5f));
            Assert.True(FaultPlan.IsNew(6, 1.5f, 5, 1.5f));
        }
    }
}
