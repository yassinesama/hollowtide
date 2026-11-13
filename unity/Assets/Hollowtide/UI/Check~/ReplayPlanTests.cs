using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The replay viewer (13 Nov, Yassine): keys 1 to 5 are speeds 1, 2, 3, 5, 10; marks sit where their tick is;
    // jumps stay inside the game; the numbers panel lists kills most first.
    public class ReplayPlanTests
    {
        [Theory]
        [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(3, 3)] [InlineData(4, 5)] [InlineData(5, 10)] [InlineData(6, 0)] [InlineData(0, 0)]
        public void Keys_one_to_five_pick_the_speeds(int key, int speed) => Assert.Equal(speed, ReplayPlan.SpeedOfKey(key));

        [Fact]
        public void A_mark_sits_where_its_tick_is_and_a_click_asks_for_that_tick()
        {
            Assert.Equal(0.25f, ReplayPlan.At(250, 1000));
            Assert.Equal(1f, ReplayPlan.At(2000, 1000));
            Assert.Equal(0f, ReplayPlan.At(5, 0));
            Assert.Equal(250, ReplayPlan.TickAt(0.25f, 1000));
            Assert.Equal(1000, ReplayPlan.TickAt(1.4f, 1000));
        }

        [Fact]
        public void A_jump_stays_inside_the_game()
        {
            Assert.Equal(400, ReplayPlan.Jump(200, 1000, 20f, 10f));
            Assert.Equal(0, ReplayPlan.Jump(100, 1000, 20f, -10f));
            Assert.Equal(1000, ReplayPlan.Jump(950, 1000, 20f, 10f));
        }

        [Fact]
        public void Time_reads_minutes_and_seconds() => Assert.Equal("4:05 / 31:20", ReplayPlan.Time(4900, 37600, 20f));

        [Fact]
        public void The_numbers_list_kills_most_first()
        {
            var kills = new Dictionary<string, int> { ["hero"] = 3, ["arrow_tower"] = 41, ["catapult"] = 0 };
            Assert.Equal(new[] { "Night 4", "Hearthfire 312 of 500", "arrow_tower 41", "hero 3" }, ReplayPlan.Lines(4, 311.2f, 500f, kills, null));
            Assert.Equal("No kills yet", ReplayPlan.Lines(1, 500, 500, null, null)[2]);
        }
    }
}
