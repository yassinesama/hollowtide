using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class BeltBlockPlanTests
    {
        [Fact]
        public void The_cards_say_what_each_block_does_now()
        {
            Assert.Equal(BeltBlockPlan.ClosedHelp, BeltBlockPlan.GateLine(false, false));
            Assert.Equal(BeltBlockPlan.NothingInFront, BeltBlockPlan.GateLine(true, false, false));
            Assert.Equal(BeltBlockPlan.WatchesNothing, BeltBlockPlan.WatcherLine(true, false));
            Assert.Equal("Open: items pass\nDriven by a watcher", BeltBlockPlan.GateLine(true, true));
            Assert.Equal("Close", BeltBlockPlan.GateButton(true));
            Assert.Equal("On: the belt in front is empty", BeltBlockPlan.WatcherLine(true));
            Assert.Equal("Off: items are passing", BeltBlockPlan.WatcherLine(false));
            Assert.Equal("Turns Copper out to the side; the rest goes straight on", BeltBlockPlan.FilterLine("Copper"));
        }

        [Fact]
        public void R_turns_the_filter_and_the_watcher_but_the_gate_has_no_side()
        {
            Assert.True(BeltBlockPlan.TurnsWithR(BeltBlockPlan.Filter));
            Assert.True(BeltBlockPlan.TurnsWithR(BeltBlockPlan.Watcher));
            Assert.False(BeltBlockPlan.TurnsWithR(BeltBlockPlan.Gate));
            Assert.True(BeltBlockPlan.ShowsFront(BeltBlockPlan.Watcher));
        }
    }
}
