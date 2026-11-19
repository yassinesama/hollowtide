using Xunit;

namespace Hollowtide.UI.Check
{
    public class WavePlanTests
    {
        [Fact]
        public void By_day_with_nothing_coming_it_shows_tonight() => Assert.Equal(WavePlan.Mode.Tonight, WavePlan.Of(true, false, false, false, true));

        [Fact]
        public void A_day_attack_is_named_as_the_day_s()
        {
            Assert.Equal("Day 1 scouts", WavePlan.DayTitle(0, null));
            Assert.Equal("Day 3 scouts", WavePlan.DayTitle(3, ""));
            Assert.Equal("Day 2 raiders", WavePlan.DayTitle(2, "Raiders"));
        }

        [Fact]
        public void A_day_attack_wins_over_tonight() => Assert.Equal(WavePlan.Mode.DayAttack, WavePlan.Of(true, false, false, true, true));

        [Fact]
        public void At_night_it_is_the_fight() => Assert.Equal(WavePlan.Mode.Fight, WavePlan.Of(true, false, true, false, true));

        [Fact]
        public void The_tutorial_hides_tonight() => Assert.Equal(WavePlan.Mode.Hidden, WavePlan.Of(true, true, false, false, true));

        [Fact]
        public void A_finished_run_hides_it() => Assert.Equal(WavePlan.Mode.Hidden, WavePlan.Of(false, false, true, false, true));

        [Fact]
        public void The_bar_drains_from_the_most_seen() => Assert.Equal(0.25f, WavePlan.Drain(10, 40));

        [Fact]
        public void The_peak_grows_then_starts_again_with_a_new_night()
        {
            int p = WavePlan.Peak(0, 30, true);
            p = WavePlan.Peak(p, 40, false);
            p = WavePlan.Peak(p, 12, false);
            Assert.Equal(40, p);
            Assert.Equal(25, WavePlan.Peak(p, 25, true));
        }
    }
}
