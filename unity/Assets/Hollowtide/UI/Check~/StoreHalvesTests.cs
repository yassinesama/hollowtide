using Xunit;

namespace Hollowtide.UI.Check
{
    public class StoreHalvesTests
    {
        [Fact]
        public void The_out_half_asks_for_what_that_store_holds()
        {
            Assert.Equal("stone", HeroControls.StoreHalves.OutItem("stone", 4));   // even when wood sits in another store
        }

        [Fact]
        public void An_empty_store_has_no_item_so_the_picker_asks()
        {
            Assert.Null(HeroControls.StoreHalves.OutItem("stone", 0));
            Assert.Null(HeroControls.StoreHalves.OutItem(null, 0));
        }

        [Theory]
        [InlineData(false, false, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, true, false)]
        public void A_ruin_or_a_rising_frame_shows_no_half(bool wrecked, bool rising, bool shows)
        {
            Assert.Equal(shows, HeroControls.StoreHalves.ShowsHalves(wrecked, rising));
        }

        [Theory]
        [InlineData(true, false, "wrecked")]
        [InlineData(false, true, "busy")]
        [InlineData(true, true, "wrecked")]
        [InlineData(false, false, null)]
        public void A_right_click_on_a_ruin_or_a_rising_store_sends_nothing_and_says_why(bool wrecked, bool rising, string why)
        {
            Assert.Equal(why, HeroControls.StoreHalves.Refusal(wrecked, rising));
        }
    }
}
