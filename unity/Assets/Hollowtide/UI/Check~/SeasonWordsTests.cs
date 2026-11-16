using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The top strip's season (8 Nov): any season name content gives, and the nights counted.
    public class SeasonWordsTests
    {
        [Fact]
        public void Any_season_name_reads_as_a_word()
        {
            Assert.Equal("Autumn", SeasonWords.Name("autumn"));
            Assert.Equal("Spring", SeasonWords.Name("SPRING"));
            Assert.Equal("", SeasonWords.Name(null));
        }

        [Fact]
        public void Nights_count_against_the_total_when_known()
        {
            Assert.Equal("Night 3 of 12", SeasonWords.Nights(3, 12));
            Assert.Equal("Night 3", SeasonWords.Nights(3, 0));
            // 16 Nov: a newcomer never reads "Night 0".
            Assert.Equal("The first night", SeasonWords.Nights(0, 4));
            Assert.Equal("Night 1 of 4", SeasonWords.Nights(1, 4));
            Assert.Equal("The first night", SeasonWords.NightName(0));
        }

        [Fact]
        public void Winter_keeps_its_frost_and_the_four_seasons_differ()
        {
            Assert.True(SeasonWords.IsWinter("Winter"));
            var w = SeasonWords.Tint("winter");
            Assert.True(w.b > w.r);   // frost blue
            var names = new[] { "summer", "autumn", "winter", "spring" };
            for (int i = 0; i < names.Length; i++)
                for (int j = i + 1; j < names.Length; j++)
                    Assert.NotEqual(SeasonWords.Tint(names[i]), SeasonWords.Tint(names[j]));
        }
    }
}
