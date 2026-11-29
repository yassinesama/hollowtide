using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Card FTT-488 (upgrade-shows-rate), the screen half: the Upgrade hover and the belt card say the top speed now and after the next step,
    // per minute, with the figures handed in (the rules' own, rules half FTT-501). Nothing is worked out here from a scale.
    public class UpgradeRateTests
    {
        [Fact]
        public void A_camp_says_its_wood_a_minute_now_and_after_the_step()
        {
            var g = LadderPlan.RateGains(new[] { ("wood", 60f, 80f) });
            Assert.Single(g);
            Assert.Equal("Wood a minute 60 +20 = 80", LadderPlan.Line(g[0], null));
        }

        [Fact]
        public void At_the_top_or_before_the_game_answers_there_is_no_line()
        {
            Assert.Empty(LadderPlan.RateGains(new[] { ("wood", 60f, 0f) }));    // the top: nothing after
            Assert.Empty(LadderPlan.RateGains(new[] { ("wood", -1f, -1f) }));   // not known yet
            Assert.Empty(LadderPlan.RateGains(new[] { ("plank", 20f, 20f) }));  // the step does not change it
        }

        [Fact]
        public void A_maker_says_each_thing_it_makes()
        {
            var g = LadderPlan.RateGains(new[] { ("plank", 20f, 26f), ("sawdust", 10f, 13f) });
            Assert.Equal(new[] { "Plank a minute 20 +6 = 26", "Sawdust a minute 10 +3 = 13" }, g.ConvertAll(x => LadderPlan.Line(x, null)));
        }

        static readonly List<(float, float)> Top = new List<(float, float)> { (150f, 2.5f), (210f, 3.5f) };

        [Fact]
        public void A_plain_belt_says_its_top_speed_and_the_next_steps()
        {
            Assert.Equal("Up to 150 items a minute, 2.5 tiles a second", BeltCardPlan.SpeedLine(Top, 0, null));
            Assert.Equal("Then up to 210 items a minute, 3.5 tiles a second", BeltCardPlan.NextTop(Top, 0));
        }

        [Fact]
        public void At_the_top_step_there_is_no_next_line()
        {
            Assert.Equal("Up to 210 items a minute, 3.5 tiles a second", BeltCardPlan.SpeedLine(Top, 1, new UiStep { rateScale = 1.4f }));
            Assert.Null(BeltCardPlan.NextTop(Top, 1));
        }

        [Fact]
        public void Before_the_game_hands_the_figures_the_old_speed_words_stay()
        {
            Assert.Equal("Carries 40% faster", BeltCardPlan.SpeedLine(new List<(float, float)>(), 1, new UiStep { rateScale = 1.4f }));
            Assert.Null(BeltCardPlan.NextTop(null, 0));
        }
    }
}
