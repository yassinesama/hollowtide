using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-385 (rules 147): what he reads while he drags a belt across a cliff and when the game refuses it. Every number comes from the
    // game's row or answer, none is typed in the words.
    public class ElevatorWordsTests
    {
        static readonly ReasonWords W = new ReasonWords(k => k);

        static Dictionary<string, int> Price(int wood, int plank) => new Dictionary<string, int> { ["wood"] = wood, ["plank"] = plank };

        [Fact]
        public void No_elevator_adds_nothing_to_the_cost_line() => Assert.Equal("", W.Elevators(0, true, null));

        [Fact]
        public void One_elevator_says_its_way_and_its_price() => Assert.Equal("Elevator up 20 wood, 10 plank", W.Elevators(1, true, Price(20, 10)));

        [Fact]
        public void An_elevator_going_down_says_down() => Assert.Equal("Elevator down 20 wood, 10 plank", W.Elevators(1, false, Price(20, 10)));

        [Fact]
        public void Two_elevators_say_the_count_and_the_price_of_both() => Assert.Equal("2 elevators 40 wood, 20 plank", W.Elevators(2, true, Price(40, 20)));

        [Fact]
        public void Too_low_a_fire_says_the_level_from_the_row() => Assert.Equal("A belt elevator needs fire level 2", W.ElevatorRefused("elevator_level", 2, 4));

        [Fact]
        public void Too_tall_says_how_far_it_climbs_from_the_row() => Assert.Equal("This cliff is too tall for a belt elevator: it climbs 4 tiles at most", W.ElevatorRefused("elevator_too_tall", 2, 4));

        [Fact]
        public void No_flat_ground_says_flat_ground_at_the_foot_and_on_top() => Assert.Equal("A belt elevator needs flat ground at the foot and on top", W.ElevatorRefused("elevator_needs_flat", 2, 4));

        [Fact]
        public void A_bent_line_says_to_cross_in_a_straight_line() => Assert.Equal("Cross the cliff edge in a straight line", W.ElevatorRefused("elevator_straight", 2, 4));

        [Fact]
        public void The_old_too_steep_sentence_no_longer_says_a_belt_can_never_cross_a_cliff()
        {
            string t = W.ElevatorRefused("too_steep", 2, 4);
            Assert.DoesNotContain("never", t);
            Assert.Contains("ramp", t);
        }

        [Fact]
        public void Other_refusals_pass_through_unchanged() => Assert.Equal(W.Text("blocked"), W.ElevatorRefused("blocked", 2, 4));
    }
}
