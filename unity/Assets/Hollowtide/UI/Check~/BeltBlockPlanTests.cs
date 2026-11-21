using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    [Collection("NodeFacts")]   // NodePlan.Hand is shared state: these classes run one after the other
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
        public void The_one_upgrade_button_names_the_next_step_of_the_ladder()
        {
            // One order takes the next step and ONE button sends it (20 Nov, his yes): "Upgrade to <the step's name>", whether the
            // step changes the material (Stone, Iron) or keeps it (a tier, Braced). The ladder is the catalog's steps.
            UiStep Tier(string name) => new UiStep { name = name };
            UiStep To(string material) => new UiStep { name = char.ToUpper(material[0]) + material.Substring(1), material = material };
            var braced = new System.Collections.Generic.List<UiStep> { Tier("Braced") };
            Assert.Equal("Upgrade to Braced", LadderPlan.Label(LadderPlan.Next(braced, 1, 0)));   // an arrow tower as built
            Assert.Null(LadderPlan.Label(LadderPlan.Next(braced, 1, 1)));                          // braced: the top, no button
            var stoneIron = new System.Collections.Generic.List<UiStep> { To("stone"), To("iron") };
            Assert.Equal("Upgrade to Stone", LadderPlan.Label(LadderPlan.Next(stoneIron, 1, 0)));
            Assert.Equal("Upgrade to Iron", LadderPlan.Label(LadderPlan.Next(stoneIron, 2, 0)));
            Assert.Null(LadderPlan.Next(stoneIron, 3, 0));
            Assert.Equal("Stone", LadderPlan.To(stoneIron, "stone").name);
            Assert.Null(LadderPlan.To(braced, "stone"));
            // A ladder with both: a tier, then stone, then a second tier. A start set may hand out stone before the first tier.
            var both = new System.Collections.Generic.List<UiStep> { Tier("a"), To("stone"), Tier("b") };
            Assert.Equal("a", LadderPlan.Next(both, 1, 0).name);
            Assert.Equal("Stone", LadderPlan.Next(both, 1, 1).name);
            Assert.Equal("b", LadderPlan.Next(both, 2, 1).name);
            Assert.Equal("a", LadderPlan.Next(both, 2, 0).name);              // stone given free, the first tier not taken yet
            Assert.Null(LadderPlan.Next(both, 2, 2));
            Assert.Null(LadderPlan.Next(new System.Collections.Generic.List<UiStep>(), 1, 0));   // no ladder: nothing to offer
            Assert.Null(LadderPlan.Next(null, 1, 0));
            Assert.Equal("Upgrade", LadderPlan.Word);                          // a wall's step: its chain is the game's, no name here
        }

        [Fact]
        public void No_card_has_a_second_upgrade_key()
        {
            // One button, one key (U) on every card that can upgrade; the tower's old tier key is gone.
            foreach (var card in CardKeyPlan.Cards) Assert.DoesNotContain("Y", card.Value);
        }

        [Fact]
        public void A_row_says_what_its_kind_is_for_the_screens()
        {
            Assert.True(Row("{\"shape\":\"junction\"}").FreeJunction);
            Assert.False(Row("{\"shape\":\"junction\",\"front\":\"south\"}").FreeJunction);
            Assert.True(Row("{\"shape\":\"belt\"}").PlainBelt);
            Assert.False(Row("{\"shape\":\"belt\",\"placement\":\"water\"}").PlainBelt);
            Assert.True(Row("{\"recipes\":[{\"in\":{\"wood\":5},\"unit\":\"archer\"}]}").makesUnits);
            Assert.False(Row("{\"recipes\":[{\"in\":{\"wood\":2},\"out\":{\"plank\":1}}]}").makesUnits);
            // 21 Nov (check B1f): which node kinds are trees comes from their rows, handed in.
            NodePlan.Hand(new[] { "woods" }, new[] { new KeyValuePair<string, string>("woods", "wood"), new KeyValuePair<string, string>("quarry", "stone") });
            var camp = Row("{\"nodeKinds\":[\"woods\"]}"); Assert.True(camp.worksTrees); Assert.False(camp.digsDeposits);
            var mine = Row("{\"nodeKinds\":[\"quarry\",\"iron\"]}"); Assert.False(mine.worksTrees); Assert.True(mine.digsDeposits);
            Assert.True(Row("{\"kind\":\"unloader\"}").PicksItem); Assert.True(Row("{\"kind\":\"unloader\"}").GivesPick);
            Assert.True(Row("{\"beltFilter\":true}").PicksItem); Assert.False(Row("{\"beltFilter\":true}").GivesPick);
            Assert.True(Row("{\"kind\":\"storehouse\"}").IsStore); Assert.True(Row("{\"kind\":\"outpost\"}").SightIsJob);
        }
    }
}
