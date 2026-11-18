using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class DifficultyPlanTests
    {
        [Fact]
        public void Only_the_real_games_ask_and_the_pick_rides_on_the_mode()
        {
            Assert.True(DifficultyPlan.Asks("campaign", "play", "campaign"));
            Assert.False(DifficultyPlan.Asks("guided:wood", "play", "campaign"));
            Assert.False(DifficultyPlan.Asks("campaign@easy", "play", "campaign"));
            Assert.Equal("campaign@easy", DifficultyPlan.Mode("campaign", DifficultyPlan.Easy));
            Assert.Equal("campaign", DifficultyPlan.Base("campaign@easy"));
            Assert.Equal(1, DifficultyPlan.OpenRifts(DifficultyPlan.Easy));
        }
    }
}
