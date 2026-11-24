using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CardPlanTests
    {
        // 23 Nov, world's filmclick shot: a tower's card in a film showed Repair and Edit. One rule for every card button.
        [Theory]
        [InlineData("upgrade")] [InlineData("grow")] [InlineData("rebuild")] [InlineData("edit")] [InlineData("dismantle")]
        [InlineData("keep")] [InlineData("lever")] [InlineData("pause")] [InlineData("gate")] [InlineData("turn")]
        [InlineData("attack")] [InlineData("pick")] [InlineData("reset")] [InlineData("ammo")]
        public void A_film_card_hides_every_action_the_game_shows_it(string button)
        {
            Assert.False(CardPlan.Shows(button, true));
            Assert.True(CardPlan.Shows(button, false));
        }

        [Fact]
        public void A_film_card_can_still_be_closed() => Assert.True(CardPlan.Shows("close", true));

        // 23 Nov, design: in a film the tall tower card's title sat under the top left night box (bottom 226 under the top).
        [Theory]
        [InlineData(900f, 124f, 226f)]   // a film at 1600x900: foot on the play bar, the numbers box the lowest
        [InlineData(1080f, 124f, 226f)]
        [InlineData(900f, 8f, 140f)]     // the live game: the hero's portrait the lowest
        [InlineData(600f, 124f, 226f)]
        public void The_card_never_reaches_the_top_left_panels(float screenH, float foot, float lowest)
        {
            float room = CardPlan.CardRoom(screenH, foot, lowest);
            Assert.True(foot + room <= screenH - lowest);
            Assert.True(room >= 0f);
        }

        [Fact]
        public void A_film_card_stands_on_the_play_bar() => Assert.True(ReplayPlan.DockFoot > ReplayPlan.BarBottom + ReplayPlan.BarHeight);

        [Fact]
        public void The_hero_card_shows_his_health_points_never_one_of_one()
        {
            Assert.Equal("80/100", CardPlan.HeroHealth(80f, 100f));
            Assert.Equal("80/100", CardPlan.HeroHealth(79.2f, 100f));
            Assert.Equal("80%", CardPlan.HeroHealth(0.8f, 1f));   // a share from an old bridge: a percent, not "1/1"
            Assert.NotEqual("1/1", CardPlan.HeroHealth(1f, 1f));
        }

        [Fact]
        public void Eats_lists_each_item_once_catalog_then_recipes_then_hoppers()
        {
            var eats = CardPlan.Eats(new[] { "wood" },
                new IDictionary<string, int>[] { new Dictionary<string, int> { ["wood"] = 1, ["iron"] = 1 }, new Dictionary<string, int> { ["coal"] = 1 } },
                new[] { "iron", "lapis" });
            Assert.Equal(new[] { "wood", "iron", "coal", "lapis" }, eats.ToArray());
        }

        [Fact]
        public void Makes_lists_each_item_once()
        {
            var makes = CardPlan.Makes(new[] { "block" }, new IDictionary<string, int>[] { new Dictionary<string, int> { ["block"] = 1, ["dust"] = 1 } });
            Assert.Equal(new[] { "block", "dust" }, makes.ToArray());
        }

        [Theory]
        [InlineData(12f, "12/min")]
        [InlineData(1.5f, "1.5/min")]
        [InlineData(0f, "0/min")]
        [InlineData(6.02f, "6/min")]
        public void One_number_a_line(float v, string words) => Assert.Equal(words, CardPlan.PerMinute(v));

        [Fact]
        public void Unknown_rate_reads_dots() => Assert.Equal("...", CardPlan.PerMinute(null));

        [Fact]
        public void Health_bands()
        {
            Assert.Equal(0, CardPlan.HealthBand(200, 200));
            Assert.Equal(1, CardPlan.HealthBand(90, 200));
            Assert.Equal(2, CardPlan.HealthBand(40, 200));
        }

        [Fact]
        public void A_tip_for_every_target_rule() => Assert.Equal(5, CardPlan.RuleTips.Length);

        // Idle (9 Nov): the card shows what it makes next, greyed, and what it lacks in words.
        [Fact]
        public void Idle_shows_the_next_unit_or_item_and_what_it_needs()
        {
            var barracks = new List<(string unit, IDictionary<string, int> output)> { ("archer", new Dictionary<string, int>()) };
            Assert.Equal(("archer", true), CardPlan.Next(barracks));
            var forge = new List<(string unit, IDictionary<string, int> output)> { (null, new Dictionary<string, int> { ["iron"] = 1 }) };
            Assert.Equal(("iron", false), CardPlan.Next(forge));
            Assert.Equal(((string)null, false), CardPlan.Next(null));

            Assert.Equal("needs 5 stone", CardPlan.Needs(new Dictionary<string, int> { ["stone"] = 5 }, k => k));
            Assert.Equal("needs 5 stone and 2 wood", CardPlan.Needs(new List<KeyValuePair<string, int>> { new("stone", 5), new("wood", 2) }, k => k));
            Assert.Equal("needs 5 stone, 2 wood and 1 iron", CardPlan.Needs(new List<KeyValuePair<string, int>> { new("stone", 5), new("wood", 2), new("iron", 1) }, k => k));
            Assert.Equal("", CardPlan.Needs(new Dictionary<string, int> { ["stone"] = 0 }, k => k));
        }
    }
}
