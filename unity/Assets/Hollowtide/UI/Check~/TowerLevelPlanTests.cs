using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class TowerLevelPlanTests
    {
        [Fact]
        public void The_card_names_the_level()
        {
            Assert.Equal("", TowerLevelPlan.Line(1, false));
            Assert.Equal("Stone, level 2. ", TowerLevelPlan.Line(1, true));
            Assert.Equal("Iron, level 3. ", TowerLevelPlan.Line(3, true));
        }
    }
}
