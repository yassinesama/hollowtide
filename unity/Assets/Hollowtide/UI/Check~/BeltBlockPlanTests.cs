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
            Assert.True(T(role: "merge", shape: "junction", front: true, filter: true).TurnsWithR);
            Assert.True(T(front: true, watcher: true).TurnsWithR);
            Assert.True(T(role: "merge", shape: "junction", front: true, overflow: true).TurnsWithR);
            Assert.False(T(role: "merge", shape: "junction", front: true, gate: true).TurnsWithR);
            Assert.False(KindTraits.None.TurnsWithR);
        }

        // Traits as the bridge builds them from the rules' facts (21 Nov, check B5c).
        static KindTraits T(string role = null, string shape = null, string placement = null, bool front = false, bool gate = false, bool filter = false,
            bool overflow = false, bool watcher = false, bool makesUnits = false, string[] nodeKinds = null)
            => KindTraits.Of(role, shape, placement, front, gate, filter, overflow, watcher, makesUnits, nodeKinds);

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
            Assert.True(T(shape: "junction").FreeJunction);
            Assert.False(T(shape: "junction", front: true).FreeJunction);
            Assert.True(T(shape: "belt").PlainBelt);
            Assert.False(T(shape: "belt", placement: "water").PlainBelt);
            Assert.True(T(makesUnits: true).makesUnits);
            Assert.False(T().makesUnits);
            // 21 Nov (check B1f): which node kinds are trees comes from their rows, handed in.
            NodePlan.Hand(new[] { "woods" }, new[] { new KeyValuePair<string, string>("woods", "wood"), new KeyValuePair<string, string>("quarry", "stone") });
            var camp = T(nodeKinds: new[] { "woods" }); Assert.True(camp.worksTrees); Assert.False(camp.digsDeposits);
            var mine = T(nodeKinds: new[] { "quarry", "iron" }); Assert.False(mine.worksTrees); Assert.True(mine.digsDeposits);
            Assert.True(T(role: "unloader").PicksItem); Assert.True(T(role: "unloader").GivesPick);
            Assert.True(T(filter: true).PicksItem); Assert.False(T(filter: true).GivesPick);
            Assert.True(T(role: "storehouse").IsStore); Assert.True(T(role: "outpost").SightIsJob);
        }
    }
}
