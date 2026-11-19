using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class DemoPlanTests
    {
        [Fact]
        public void The_mark_presses_then_lays_one_piece_at_a_time_then_lets_go()
        {
            Assert.Equal((0, 0f, false), DemoPlan.At(0.1f, 10));
            Assert.True(DemoPlan.At(0.5f, 10).pressed);
            var mid = DemoPlan.At(DemoPlan.Press + 0.31f, 10);
            Assert.Equal(3, mid.shown);
            Assert.True(mid.markAt > 2f && mid.markAt < 2.2f);
            var let = DemoPlan.At(DemoPlan.Press + 10 * DemoPlan.Piece + 0.1f, 10);
            Assert.Equal((10, 9f, false), let);
            Assert.Equal(-1f, DemoPlan.At(DemoPlan.Loop(10) - 0.1f, 10).markAt);
        }

        [Fact]
        public void It_loops_and_needs_a_line()
        {
            Assert.Equal(DemoPlan.At(0.2f, 5), DemoPlan.At(DemoPlan.Loop(5) + 0.2f, 5));
            Assert.Equal((0, -1f, false), DemoPlan.At(1f, 0));
        }
    }
}
