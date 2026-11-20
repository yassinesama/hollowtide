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
            // Rows in content's shape: what each block is comes from its flags, not from its name.
            Assert.True(Row("{\"shape\":\"junction\",\"kind\":\"merge\",\"beltFilter\":true,\"front\":\"south\"}").TurnsWithR);
            Assert.True(Row("{\"watcher\":true,\"front\":\"south\"}").TurnsWithR);
            Assert.True(Row("{\"shape\":\"junction\",\"kind\":\"merge\",\"overflow\":true,\"front\":\"south\"}").TurnsWithR);
            Assert.False(Row("{\"shape\":\"junction\",\"kind\":\"merge\",\"beltGate\":true,\"front\":\"south\"}").TurnsWithR);
            Assert.False(KindTraits.From(null).TurnsWithR);
        }

        static KindTraits Row(string json) => KindTraits.From(MiniJson.Obj(MiniJson.Parse(json)));

        [Fact]
        public void A_row_says_what_its_kind_is_for_the_screens()
        {
            Assert.True(Row("{\"shape\":\"junction\"}").FreeJunction);
            Assert.False(Row("{\"shape\":\"junction\",\"front\":\"south\"}").FreeJunction);
            Assert.True(Row("{\"shape\":\"belt\"}").PlainBelt);
            Assert.False(Row("{\"shape\":\"belt\",\"placement\":\"water\"}").PlainBelt);
            Assert.True(Row("{\"recipes\":[{\"in\":{\"wood\":5},\"unit\":\"archer\"}]}").makesUnits);
            Assert.False(Row("{\"recipes\":[{\"in\":{\"wood\":2},\"out\":{\"plank\":1}}]}").makesUnits);
            var camp = Row("{\"nodeKinds\":[\"woods\"]}"); Assert.True(camp.worksTrees); Assert.False(camp.digsDeposits);
            var mine = Row("{\"nodeKinds\":[\"quarry\",\"iron\"]}"); Assert.False(mine.worksTrees); Assert.True(mine.digsDeposits);
            Assert.True(Row("{\"kind\":\"unloader\"}").PicksItem); Assert.True(Row("{\"kind\":\"unloader\"}").GivesPick);
            Assert.True(Row("{\"beltFilter\":true}").PicksItem); Assert.False(Row("{\"beltFilter\":true}").GivesPick);
            Assert.True(Row("{\"kind\":\"storehouse\"}").IsStore); Assert.True(Row("{\"kind\":\"outpost\"}").SightIsJob);
        }
    }
}
