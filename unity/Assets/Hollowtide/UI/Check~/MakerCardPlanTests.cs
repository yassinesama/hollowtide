using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class MakerCardPlanTests
    {
        [Fact]
        public void The_card_finds_the_running_recipe_and_its_numbers()
        {
            var outs = new List<IDictionary<string, int>> { new Dictionary<string, int> { ["plank"] = 1 }, new Dictionary<string, int> { ["stick"] = 2 } };
            Assert.Equal(1, MakerCardPlan.Active(outs, "stick"));
            Assert.Equal(0, MakerCardPlan.Active(outs, null));
            Assert.Equal("60/min", MakerCardPlan.Rate(60f));
            Assert.Equal("7.5/min", MakerCardPlan.Rate(7.5f));
            Assert.Equal(4f, MakerCardPlan.TotalSeconds(0.75f, 1f), 3);
            Assert.Equal("4 s", MakerCardPlan.Seconds(4f));
            Assert.Equal("81%", MakerCardPlan.Percent(0.81f));
            Assert.Equal("4 Wood", MakerCardPlan.Amount(4, "Wood"));
        }
    }
}
