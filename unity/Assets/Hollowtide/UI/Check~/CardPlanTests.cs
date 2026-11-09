using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CardPlanTests
    {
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
            var makes = CardPlan.Makes(new[] { "plank" }, new IDictionary<string, int>[] { new Dictionary<string, int> { ["plank"] = 1, ["sawdust"] = 1 } });
            Assert.Equal(new[] { "plank", "sawdust" }, makes.ToArray());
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
    }
}
