using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class AdminPlanTests
    {
        [Fact]
        public void One_line_per_kind_with_the_whole_night_added_up()
        {
            var g = new List<UiNightGroup>
            {
                new UiNightGroup { enemy = "runner", swarms = 3, count = 40 },
                new UiNightGroup { enemy = "bat", swarms = 1, count = 6 },
                new UiNightGroup { enemy = "runner", swarms = 1, count = 40 },
            };
            var lines = AdminPlan.NextNight(g);
            Assert.Equal(2, lines.Count);
            Assert.Equal("runner", lines[0].kind);
            Assert.Equal(160, lines[0].total);
            Assert.Equal("bat", lines[1].kind);
            Assert.Equal(6, lines[1].total);
            Assert.Empty(AdminPlan.NextNight(null));
        }

        [Theory]
        [InlineData("runners", 160, "Runners: 160")]
        [InlineData("rift ox", 1, "Rift ox: 1")]
        [InlineData("bats", 0, "Bats: none")]
        public void A_line_in_words(string name, int total, string words) =>
            Assert.Equal(words, AdminPlan.Words(name, total));
    }
}
