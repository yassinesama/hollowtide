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

        [Fact]
        public void A_rate_holds_still_and_a_bar_only_goes_forward()
        {
            var r = new MakerCardPlan.SteadyRate();
            float first = r.Feed("a", 6f);
            float after = r.Feed("a", 7f);   // a bucket dropped off: the game's figure jumped by one
            Assert.Equal(6f, first, 3);
            Assert.InRange(after, 6f, 6.3f);
            Assert.Equal(9f, r.Feed("b", 9f), 3);   // another thing: starts again

            var bar = new MakerCardPlan.ForwardBar();
            Assert.Equal(0.2f, bar.Step("a", 0.2f, 10f, 0.1f), 3);
            Assert.Equal(0.21f, bar.Step("a", 0.2f, 10f, 0.1f), 3);   // moves on by itself while the figure waits
            Assert.True(bar.Step("a", 0.2f, 10f, 0.1f) > 0.21f);      // a late figure never pulls it back
            Assert.Equal(0.98f, bar.Step("a", 0.5f, 10f, 100f), 3);   // holds just short of full until the figure says the item ended
            Assert.Equal(0.05f, bar.Step("a", 0.05f, 10f, 0.1f), 3);  // new item: the figure fell by more than half
        }
    }
}
