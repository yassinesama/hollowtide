using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 16 Nov, Yassine: "I see wood -15, why? nothing is consuming it": his own building, now counted apart.
    public class PileRateSpendTests
    {
        [Fact]
        public void A_camp_and_a_belt_count_as_built_not_used()
        {
            var r = new PileRate();
            r.Second(60);
            r.Spend(10); r.Second(50);          // the lumber camp
            r.Spend(5); r.Second(47);           // a 10 tile belt, while 2 wood came in
            Assert.Equal(0, r.In);
            Assert.Equal(0, r.Out);
            Assert.Equal(13, r.Built);
            Assert.Equal("wood +0, 13 built", PileRate.Words("wood", r.In, r.Out, r.Built));
        }

        [Fact]
        public void A_real_drain_stays_used()
        {
            var r = new PileRate();
            r.Second(100);
            r.Second(90);                       // a tower took 10, nothing was ordered
            Assert.Equal(10, r.Out);
            Assert.Equal(0, r.Built);
            Assert.Equal("wood +0 -10", PileRate.Words("wood", r.In, r.Out, r.Built));
        }

        [Fact]
        public void A_price_the_pile_never_shows_is_let_go()
        {
            var r = new PileRate();
            r.Second(100);
            r.Spend(20);
            for (int i = 0; i < PileRate.SpendKeep + 2; i++) r.Second(100);
            r.Second(90);                       // later a real drain
            Assert.Equal(10, r.Out);
            Assert.Equal(0, r.Built);
        }
    }
}
