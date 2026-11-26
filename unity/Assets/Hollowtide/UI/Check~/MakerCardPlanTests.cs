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

        [Fact]
        public void A_refiner_holding_its_input_between_two_cycles_shows_working_not_idle()
        {
            // 26 Nov (sawmill-card-flicker): the rules clear the job for one tick between a plank done and the next started.
            Assert.True(MakerCardPlan.Working(false, null, false, true));      // between two cycles, 5 wood in: working
            Assert.True(MakerCardPlan.Working(false, "None", false, true));
            Assert.True(MakerCardPlan.Working(true, null, false, false));      // the game says it cooks: working
            Assert.False(MakerCardPlan.Working(false, null, false, false));    // nothing in: idle
            Assert.False(MakerCardPlan.Working(false, "Paused", false, true)); // a named reason is a real wait
            Assert.False(MakerCardPlan.Working(false, "NoWayOut", false, true));
            Assert.False(MakerCardPlan.Working(false, null, true, true));      // a belt end that runs along it feeds nothing
        }

        [Fact]
        public void A_two_recipe_maker_works_only_on_its_active_recipe_with_no_idle_flicker()
        {
            // A combiner with two recipes: plank (recipe 0) and stick (recipe 1). It runs sticks.
            var outs = new List<IDictionary<string, int>> { new Dictionary<string, int> { { "plank", 1 } }, new Dictionary<string, int> { { "stick", 2 } } };
            var active = new MakerCardPlan.ActiveRecipe();
            Assert.Equal(1, active.Pick(outs, "stick"));
            // The one tick between two stick cycles: the game names nothing cooking. Still recipe 1, still working.
            int gap = active.Pick(outs, null);
            Assert.Equal(1, gap);
            Assert.True(MakerCardPlan.ShownWorking(gap == 1, false, null, false, true));
            // The player looks at the plank recipe while it holds plank inputs: not working, it does not run planks.
            Assert.False(MakerCardPlan.ShownWorking(0 == gap, false, null, false, true));
            Assert.False(MakerCardPlan.ShownWorking(false, true, null, false, true));
            // A new building starts on its first recipe.
            active.Reset();
            Assert.Equal(0, active.Pick(outs, null));
            // A remembered recipe past the end of a shorter list falls back to the first.
            active.Pick(outs, "stick");
            Assert.Equal(0, active.Pick(new List<IDictionary<string, int>> { outs[0] }, null));
        }

        [Fact]
        public void The_cycle_end_does_not_drift_when_the_bar_is_stepped_on()
        {
            // The game says 51 percent with 0.98 s left on a 2 s cycle: 2 s however far the bar has been stepped since.
            Assert.Equal(2f, MakerCardPlan.TotalSeconds(0.51f, 0.98f), 2);
            Assert.Equal(2f, MakerCardPlan.TotalSeconds(0.92f, 0.16f), 2);
        }
    }
}
