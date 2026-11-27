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
            var f = BarracksCardPlan.Fish(14, 14, 10);
            Assert.Equal("14 fish a minute: 14 can fight", f.text);
            Assert.False(f.warn);
        }

        [Fact]
        public void The_fish_line_is_in_the_warning_colour_when_it_feeds_fewer_than_are_alive()
        {
            var f = BarracksCardPlan.Fish(4, 4, 10);
            Assert.Equal("4 fish a minute: 4 can fight", f.text);
            Assert.True(f.warn);
            Assert.Equal("1 fish a minute: 1 can fight", BarracksCardPlan.Fish(1, 1, 0).text);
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
