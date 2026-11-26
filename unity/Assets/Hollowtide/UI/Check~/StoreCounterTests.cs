using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-253: the number over a storehouse is its own stock, with its kind's icon, never the town total.
    public class StoreCounterTests
    {
        [Fact]
        public void Two_stores_of_one_kind_show_their_own_numbers_with_the_kind_icon()
        {
            var a = MakerPlan.StoreCounter("wood", 12);
            var b = MakerPlan.StoreCounter("wood", 3);
            Assert.True(a.itemIcon);
            Assert.True(b.itemIcon);
            Assert.Equal("12", a.text);
            Assert.Equal("3", b.text);
        }

        [Fact]
        public void An_empty_store_shows_zero_and_its_own_picture()
        {
            var e = MakerPlan.StoreCounter(null, 0);
            Assert.False(e.itemIcon);
            Assert.Equal("0", e.text);
        }
    }
}
