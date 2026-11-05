using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class NightWordsTests
    {
        static string Name(string kind) => kind == "runner" ? "Runners" : kind;

        [Fact]
        public void Says_swarms_size_and_gap()
        {
            var g = new List<UiNightGroup> { new UiNightGroup { enemy = "runner", swarms = 2, count = 10, secondsApart = 20f } };
            Assert.Equal("Tonight: 2 swarms of 10 runners, 20 s apart", NightWords.Line(g, Name));
        }

        [Fact]
        public void One_swarm_has_no_gap_and_one_enemy_is_singular()
        {
            var g = new List<UiNightGroup> { new UiNightGroup { enemy = "runner", swarms = 1, count = 1, secondsApart = 20f } };
            Assert.Equal("Tonight: 1 swarm of 1 runner", NightWords.Line(g, Name));
        }

        [Fact]
        public void No_night_known_is_no_line()
        {
            Assert.Equal("", NightWords.Line(null, Name));
            Assert.Equal("", NightWords.Line(new List<UiNightGroup>(), Name));
        }
    }
}
