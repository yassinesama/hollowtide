using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class TowerLevelPlanTests
    {
        [Fact]
        public void The_card_names_the_level_and_the_next_step()
        {
            Assert.Equal("", TowerLevelPlan.Line(1, false));
            Assert.Equal("Stone, level 2. ", TowerLevelPlan.Line(1, true));
            Assert.Equal("Iron, level 3. ", TowerLevelPlan.Line(3, true));
            Assert.Equal("Reinforce to stone", TowerLevelPlan.UpLabel(1));
            Assert.Equal("Reinforce to iron", TowerLevelPlan.UpLabel(2));
        }
    }
}
