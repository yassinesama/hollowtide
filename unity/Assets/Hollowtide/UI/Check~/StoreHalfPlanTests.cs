using Xunit;

namespace Hollowtide.UI.Check
{
    public class StoreHalfPlanTests
    {
        [Fact]
        public void The_out_half_asks_for_what_that_store_holds()
        {
            Assert.Equal("stone", StoreHalfPlan.OutItem("stone", 4));   // even when wood sits in another store
        }

        [Fact]
        public void An_empty_store_has_no_item_so_the_picker_asks()
        {
            Assert.Null(StoreHalfPlan.OutItem("stone", 0));
            Assert.Null(StoreHalfPlan.OutItem(null, 0));
        }

        [Theory]
        [InlineData(false, false, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, true, false)]
        public void A_ruin_or_a_rising_frame_shows_no_half(bool wrecked, bool rising, bool shows)
        {
            Assert.Equal(shows, StoreHalfPlan.ShowsHalves(wrecked, rising));
        }
    }
}
