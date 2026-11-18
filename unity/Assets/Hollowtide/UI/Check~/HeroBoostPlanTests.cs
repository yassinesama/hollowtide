using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class HeroBoostPlanTests
    {
        [Fact]
        public void The_cards_say_the_ring_and_its_boost()
        {
            Assert.Equal("Boosted by the hero: fires 50 percent faster", HeroBoostPlan.TowerLine(50));
            Assert.Equal("40 then 60/min", HeroBoostPlan.Rate(60, 50));
            Assert.Equal("Towers within 12 m fire 50 percent faster; his bow reaches the same ring", HeroBoostPlan.HeroLine(12, 50));
        }
    }
}
