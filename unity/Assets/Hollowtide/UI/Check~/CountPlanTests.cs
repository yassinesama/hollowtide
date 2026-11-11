using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Counts as number plus picture (11 Nov).
    public class CountPlanTests
    {
        [Fact]
        public void The_number_is_have_over_need_or_over_the_cap()
        {
            Assert.Equal("0/2", CountPlan.Text(0, 2));
            Assert.Equal("7/10", CountPlan.Text(7, 2, 10));
            Assert.Equal("5", CountPlan.Text(5, 0));
        }

        [Fact]
        public void Red_short_green_enough_amber_full()
        {
            // The forge waits for coal: 0 of the 2 one batch needs.
            Assert.Equal(CountPlan.Tone.Short, CountPlan.ToneOf(0, 2));
            Assert.Equal(CountPlan.Tone.Enough, CountPlan.ToneOf(2, 2));
            // A stock of 7 out of 10 with batches of 2: enough; at 10: full.
            Assert.Equal(CountPlan.Tone.Enough, CountPlan.ToneOf(7, 2, 10));
            Assert.Equal(CountPlan.Tone.Full, CountPlan.ToneOf(10, 2, 10));
            Assert.Equal(CountPlan.Tone.Normal, CountPlan.ToneOf(3, 0));
        }
    }
}
