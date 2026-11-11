using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Units you can command (10 Nov): who an order goes to, shift click, double click, saved groups.
    public class OrderPlanTests
    {
        static GroupMember Unit(int id, string kind) => new GroupMember(id, GroupThing.Unit, kind, kind);
        static GroupMember Building(int id, string kind) => new GroupMember(id, GroupThing.Building, kind, kind);
        static bool Tower(string kind) => kind == "arrow_tower";

        [Fact]
        public void A_move_takes_the_units_and_the_hero_by_his_real_id()
        {
            var sel = new List<GroupMember> { OrderPlan.Hero, Unit(11, "archer"), Unit(12, "knight"), Building(30, "sawmill") };
            Assert.Equal(new List<int> { 7, 11, 12 }, OrderPlan.MoveIds(sel, 7));
            // The game has not said his id: he walks by his own command, the units by theirs.
            Assert.Equal(new List<int> { 11, 12 }, OrderPlan.MoveIds(sel, 0));
            Assert.True(OrderPlan.HasHero(sel));
        }

        [Fact]
        public void An_attack_adds_the_towers_but_never_other_buildings()
        {
            var sel = new List<GroupMember> { Unit(11, "archer"), Building(30, "arrow_tower"), Building(31, "sawmill") };
            Assert.Equal(new List<int> { 11, 30 }, OrderPlan.AttackIds(sel, 7, Tower));
            Assert.True(OrderPlan.CanAttack(new List<GroupMember> { Building(30, "arrow_tower") }, Tower));
            Assert.False(OrderPlan.CanAttack(new List<GroupMember> { Building(31, "sawmill") }, Tower));
            // A tower cannot walk: no attack-move for it.
            Assert.False(OrderPlan.CanMove(new List<GroupMember> { Building(30, "arrow_tower") }));
        }

        [Fact]
        public void Shift_click_adds_then_takes_out()
        {
            var sel = new List<GroupMember> { OrderPlan.Hero };
            sel = OrderPlan.Toggle(sel, Unit(11, "archer"));
            Assert.Equal(2, sel.Count);
            sel = OrderPlan.Toggle(sel, Unit(11, "archer"));
            Assert.Single(sel);
            Assert.Equal(GroupThing.Hero, sel[0].thing);
            // A shift box adds only the new ones.
            var merged = OrderPlan.Merge(new List<GroupMember> { Unit(11, "archer") }, new List<GroupMember> { Unit(11, "archer"), Unit(12, "knight") });
            Assert.Equal(2, merged.Count);
        }

        [Fact]
        public void A_double_click_is_quick_and_in_one_place()
        {
            Assert.True(OrderPlan.IsDouble(1f, 100, 100, 1.2f, 105, 104));
            Assert.False(OrderPlan.IsDouble(1f, 100, 100, 1.5f, 100, 100));   // too slow
            Assert.False(OrderPlan.IsDouble(1f, 100, 100, 1.1f, 140, 100));   // moved away
        }

        [Fact]
        public void The_first_unit_speaks_else_the_hero_else_nobody()
        {
            Assert.Equal("knight", OrderPlan.VoiceKind(new List<GroupMember> { OrderPlan.Hero, Unit(12, "knight"), Unit(11, "archer") }));
            Assert.Equal("hero", OrderPlan.VoiceKind(new List<GroupMember> { OrderPlan.Hero, Building(30, "arrow_tower") }));
            Assert.Null(OrderPlan.VoiceKind(new List<GroupMember> { Building(30, "arrow_tower") }));
        }

        [Fact]
        public void Saved_groups_keep_the_living_and_go_when_empty()
        {
            var g = new SavedGroups();
            g.Save(1, new List<GroupMember> { OrderPlan.Hero, Unit(11, "archer"), Unit(12, "knight") });
            g.Save(2, new List<GroupMember> { Unit(12, "knight") });
            Assert.Equal(3, g.Count(1));
            // The knight dies: group 1 keeps two, group 2 is gone.
            g.Prune(m => m.id != 12);
            Assert.Equal(2, g.Count(1));
            Assert.Equal(0, g.Count(2));
            // Saving nothing clears the number; numbers outside 1 to 9 are ignored.
            g.Save(1, new List<GroupMember>());
            Assert.Equal(0, g.Count(1));
            g.Save(10, new List<GroupMember> { Unit(11, "archer") });
            Assert.Equal(0, g.Count(10));
        }
    }
}
