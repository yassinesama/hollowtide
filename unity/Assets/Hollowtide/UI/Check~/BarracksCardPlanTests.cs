using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 27 Nov, FTT-311: the barracks card (his words: it shows how many are inside, he selects how many of each, it says what must come).
    public class BarracksCardPlanTests
    {
        static UiGarrisonLine Line(string unit, int wanted, int max, int here, int fromLevel) => new UiGarrisonLine { unit = unit, wanted = wanted, max = max, here = here, fromLevel = fromLevel };

        [Fact]
        public void The_first_line_says_the_fish_of_the_last_minute_and_how_many_that_feeds()
        {
            var f = BarracksCardPlan.Fish(14, 14, 10, "fish");
            Assert.Equal("14 fish a minute: 14 can fight", f.text);
            Assert.False(f.warn);
        }

        [Fact]
        public void The_fish_line_is_in_the_warning_colour_when_it_feeds_fewer_than_are_alive()
        {
            var f = BarracksCardPlan.Fish(4, 4, 10, "fish");
            Assert.Equal("4 fish a minute: 4 can fight", f.text);
            Assert.True(f.warn);
            Assert.Equal("1 fish a minute: 1 can fight", BarracksCardPlan.Fish(1, 1, 0, "fish").text);
        }

        [Fact]
        public void One_line_per_kind_the_fire_level_allows_and_none_for_a_kind_it_does_not()
        {
            var lines = new List<UiGarrisonLine> { Line("warrior", 10, 10, 3, 2), Line("archer", 10, 10, 0, 2), Line("mage", 5, 5, 0, 3) };
            Assert.Equal(new[] { "warrior", "archer" }, BarracksCardPlan.Shown(lines, 2).ConvertAll(l => l.unit));
            Assert.Equal(3, BarracksCardPlan.Shown(lines, 3).Count);
            Assert.Empty(BarracksCardPlan.Shown(lines, 1));
        }

        [Fact]
        public void Minus_and_plus_move_the_wanted_number_between_zero_and_its_most()
        {
            var l = Line("warrior", 4, 10, 2, 2);
            Assert.Equal(3, BarracksCardPlan.Step(l, -1));
            Assert.Equal(5, BarracksCardPlan.Step(l, 1));
            Assert.Equal(-1, BarracksCardPlan.Step(Line("warrior", 0, 10, 0, 2), -1));    // nothing to send: the button is off
            Assert.Equal(-1, BarracksCardPlan.Step(Line("warrior", 10, 10, 0, 2), 1));
        }

        [Fact]
        public void Pressing_a_button_sends_the_rules_command_with_the_new_count()
        {
            var cmd = BarracksCardPlan.Order(7, Line("archer", 4, 10, 2, 2), 1);
            Assert.NotNull(cmd);
            Assert.Equal(7, cmd.id); Assert.Equal("archer", cmd.unit); Assert.Equal(5, cmd.count);
            Assert.Null(BarracksCardPlan.Order(7, Line("archer", 10, 10, 2, 2), 1));
        }

        // 27 Nov, Codex review: orders were built from the last drawn number, so quick presses did not add up.
        [Fact]
        public void Five_quick_minus_presses_from_ten_send_five_before_any_refresh()
        {
            var l = Line("warrior", 10, 10, 10, 2);
            var t = new BarracksCardPlan.PressTracker();
            int last = -1;
            for (int i = 0; i < 5; i++) { var o = t.Press(0, 7, l, -1); Assert.NotNull(o); last = o.count; }
            Assert.Equal(5, last);
            Assert.Equal(5, t.Wanted(0, l));        // the card shows the pending number until the picture catches up
        }

        [Fact]
        public void The_pending_number_goes_when_the_picture_catches_up_or_another_barracks_is_picked()
        {
            var l = Line("warrior", 10, 10, 10, 2);
            var t = new BarracksCardPlan.PressTracker();
            t.Press(0, 7, l, -1);
            Assert.Equal(9, t.Wanted(0, l));
            l.wanted = 9;
            t.Settle(0, l);
            Assert.Equal(9, t.Wanted(0, l));
            Assert.Equal(8, t.Press(0, 7, l, -1).count);       // from the drawn 9, the picture having caught up
            Assert.Equal(9, t.Press(0, 8, Line("warrior", 10, 10, 10, 2), -1).count);   // another barracks: from its own drawn number
        }

        // 27 Nov, Codex review: no limit of rows typed on the screen, and the fed item's name comes from its row.
        [Fact]
        public void A_garrison_of_five_kinds_shows_five_lines_and_five_rows_take_presses()
        {
            var lines = new List<UiGarrisonLine>();
            for (int i = 0; i < 5; i++) lines.Add(Line("unit" + i, 3, 10, 0, 1));
            Assert.Equal(5, BarracksCardPlan.Shown(lines, 1).Count);
            var tr = new BarracksCardPlan.PressTracker();
            Assert.Equal(2, tr.Press(4, 7, lines[4], -1).count);
            Assert.Equal(2, tr.Wanted(4, lines[4]));
        }

        [Fact]
        public void A_barracks_fed_another_item_says_that_item_not_fish()
        {
            Assert.Equal("14 iron a minute: 14 can fight", BarracksCardPlan.Fish(14, 14, 10, "iron").text);
            Assert.Equal("3 fish a minute: 3 can fight", BarracksCardPlan.Fish(3, 3, 1, "fish").text);
        }

        [Fact]
        public void One_line_says_what_is_still_to_come_per_material_and_full_when_nothing_is_missing()
        {
            var missing = new Dictionary<string, int> { ["wood"] = 30, ["coal"] = 10 };
            Assert.Equal("30 wood still to come, 10 coal still to come", BarracksCardPlan.ToCome(missing, k => k));
            Assert.Equal("Full", BarracksCardPlan.ToCome(new Dictionary<string, int>(), k => k));
            Assert.Equal("Full", BarracksCardPlan.ToCome(new Dictionary<string, int> { ["wood"] = 0 }, k => k));
        }
    }
}
