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

        // Night 5 had 7 kinds and the long line ran off the screen (13 Nov): past two kinds, the short form.
        [Fact]
        public void Many_kinds_read_short()
        {
            var g = new List<UiNightGroup>
            {
                new UiNightGroup { enemy = "runner", swarms = 5, count = 159, secondsApart = 15f },
                new UiNightGroup { enemy = "bone archers", swarms = 1, count = 16 },
                new UiNightGroup { enemy = "rift ox", swarms = 1, count = 1 },
            };
            Assert.Equal("Tonight: 5 x 159 runners, 16 bone archers, 1 rift ox", NightWords.Line(g, Name));
        }

        [Fact]
        public void No_night_known_is_no_line()
        {
            Assert.Equal("", NightWords.Line(null, Name));
            Assert.Equal("", NightWords.Line(new List<UiNightGroup>(), Name));
        }
    }
}
