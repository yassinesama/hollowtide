using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class PileRateTests
    {
        [Fact]
        public void The_first_count_is_no_income()
        {
            var r = new PileRate();
            r.Second(500);
            Assert.Equal((0, 0), (r.In, r.Out));
        }

        [Fact]
        public void Rises_and_falls_add_up_apart()
        {
            var r = new PileRate();
            foreach (var n in new[] { 10, 15, 12, 20 }) r.Second(n);
            Assert.Equal((13, 3), (r.In, r.Out));
        }

        [Fact]
        public void A_minute_later_it_is_forgotten()
        {
            var r = new PileRate();
            r.Second(0); r.Second(30);
            Assert.Equal(30, r.In);
            for (int i = 0; i < PileRate.Seconds; i++) r.Second(30);
            Assert.Equal((0, 0), (r.In, r.Out));
        }

        [Fact]
        public void A_steady_flow_reads_its_rate()
        {
            var r = new PileRate();
            int pile = 0;
            for (int i = 0; i < 200; i++) { pile += 2; r.Second(pile); }
            Assert.Equal(120, r.In);
        }
    }
}
