using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    [Collection("StandIns")]   // WoodPay.StandIns is shared state: these classes run one after the other
    public class GroupPlanTests
    {
        // The rules' pair, as the bridge hands it in each run (21 Nov, check B1g).
        public GroupPlanTests() => WoodPay.StandIns(new[] { ("stone", "block") });

        [Fact]
        public void The_button_keeps_the_verb_and_count_when_the_price_shows_as_pictures()
        {
            var bill = new GroupBill();
            GroupPlan.Add(bill, true, true, null, new System.Collections.Generic.Dictionary<string, int> { ["wood"] = 5 });
            GroupPlan.Add(bill, true, false, "blocked", null);
            Assert.Equal("Repair 1 of 2", GroupPlan.VerbWords("Repair", bill));
            GroupPlan.Add(bill, false, false, null, null);
            Assert.Equal("Repair 2 of 3 ...", GroupPlan.VerbWords("Repair", bill));
        }

        static List<GroupMember> Box()
        {
            var list = new List<GroupMember>();
            for (int i = 0; i < 12; i++) list.Add(new GroupMember(100 + i, GroupThing.Wall, "stone", "Stone wall"));
            for (int i = 0; i < 3; i++) list.Add(new GroupMember(200 + i, GroupThing.Building, "arrow_tower", "Arrow tower"));
            for (int i = 0; i < 8; i++) list.Add(new GroupMember(300 + i, GroupThing.Unit, "archer", "Archer"));
            return list;
        }

        [Fact]
        public void A_box_groups_by_type_biggest_first_with_counts()
        {
            var rows = GroupPlan.Rows(Box());
            Assert.Equal(new[] { "12 stone walls", "8 archers", "3 arrow towers" }, rows.ConvertAll(r => r.Words).ToArray());
        }

        [Fact]
        public void A_click_on_a_group_keeps_only_that_group()
        {
            var narrowed = GroupPlan.Narrow(Box(), "arrow_tower", GroupThing.Building);
            Assert.Equal(3, narrowed.Count);
            Assert.All(narrowed, m => Assert.Equal("arrow_tower", m.type));
        }

        [Fact]
        public void The_same_kind_as_a_building_and_a_unit_stays_two_groups()
        {
            var list = new List<GroupMember> { new GroupMember(1, GroupThing.Building, "x", "X"), new GroupMember(2, GroupThing.Unit, "x", "X") };
            Assert.Equal(2, GroupPlan.Rows(list).Count);
        }

        [Fact]
        public void A_gate_steps_up_one_kind_and_a_wall_goes_to_stone()
        {
            // The first stone kind up each chain, as the bridge hands it in from the rules (21 Nov, check B1h).
            GroupPlan.StoneSteps(new[] { ("palisade", "stone"), ("plank", "stone"), ("gate", "gate_stone"), ("gate_plank", "gate_stone") });
            Assert.Equal("gate_stone", GroupPlan.ReinforcedKind("gate"));
            Assert.Null(GroupPlan.ReinforcedKind("gate_stone"));
            Assert.Equal("stone", GroupPlan.ReinforcedKind("palisade"));
            Assert.Null(GroupPlan.ReinforcedKind("stone"));
            Assert.Null(GroupPlan.ReinforcedKind(null));
        }

        [Fact]
        public void Words_count_one_and_many()
        {
            Assert.Equal("1 arrow tower", GroupPlan.Counted(1, "Arrow tower"));
            Assert.Equal("2 forges", GroupPlan.Counted(2, "Forge"));
            Assert.Equal("4 ruined factories", GroupPlan.Counted(4, "Ruined factory"));
            Assert.Equal("5 bellows", GroupPlan.Counted(5, "Bellows"));
        }

        [Fact]
        public void The_bill_sums_every_answer_and_counts_the_refusals()
        {
            var bill = new GroupBill();
            GroupPlan.Add(bill, true, true, null, new Dictionary<string, int> { ["wood"] = 5 });
            GroupPlan.Add(bill, true, true, null, new Dictionary<string, int> { ["wood"] = 3, ["stone"] = 1 });
            GroupPlan.Add(bill, true, false, "not_damaged", null);
            Assert.Equal(8, bill.cost["wood"]);
            Assert.Equal(1, bill.cost["stone"]);
            Assert.Equal(1, bill.refused);
            Assert.Equal("Repair 2 of 3 (8 wood, 1 stone)", GroupPlan.ButtonWords("Repair", bill, k => k));
        }

        [Fact]
        public void A_bill_still_waiting_on_answers_shows_dots_not_a_wrong_price()
        {
            var bill = new GroupBill();
            GroupPlan.Add(bill, true, true, null, new Dictionary<string, int> { ["wood"] = 5 });
            GroupPlan.Add(bill, false, false, null, null);
            Assert.Equal("Repair 2 ...", GroupPlan.ButtonWords("Repair", bill, k => k));
        }

        [Fact]
        public void Paying_checks_every_item_against_the_pile()
        {
            var cost = new Dictionary<string, int> { ["wood"] = 45, ["stone"] = 6 };
            Assert.True(GroupPlan.CanPay(cost, k => k == "wood" ? 50 : k == "block" ? 0 : 6));
            Assert.False(GroupPlan.CanPay(cost, k => k == "wood" ? 44 : k == "block" ? 9 : 6));   // nothing fills in for wood
            Assert.True(GroupPlan.CanPay(cost, k => k == "wood" ? 45 : k == "block" ? 1 : 5));   // a block fills in for the last stone
        }
    }
}
