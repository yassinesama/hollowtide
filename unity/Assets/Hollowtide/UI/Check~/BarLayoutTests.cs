using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class BarLayoutTests
    {
        static readonly string[] All = { "Belts", "Gather", "Refine", "Store", "Towers", "Walls", "Tools" };

        [Fact]
        public void A_mouse_keeps_one_line()
        {
            Assert.Equal(All, Assert.Single(BarLayout.Lines(All, false)));
        }

        [Fact]
        public void A_phone_splits_what_makes_from_what_defends()
        {
            var lines = BarLayout.Lines(All, true);
            Assert.Equal(new[] { "Belts", "Gather", "Refine", "Store" }, lines[0]);
            Assert.Equal(new[] { "Towers", "Walls", "Tools" }, lines[1]);
        }

        [Fact]
        public void An_early_bar_with_one_side_empty_is_one_line()
        {
            Assert.Single(BarLayout.Lines(new[] { "Towers", "Walls" }, true));
        }
    }
}
