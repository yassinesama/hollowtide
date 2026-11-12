using Xunit;

namespace Hollowtide.UI.Check
{
    // The first minute hints (HintPlan, 12 Nov): the screen and the newcomer run read the same timing.
    public class HintPlanTests
    {
        static int Step(HintPlan p, float t, bool carrying = false, int stack = 0, bool wall = false, bool tutorial = false) =>
            p.Update(t, true, tutorial, true, carrying, stack, wall, out _);

        [Fact]
        public void Gather_then_bring_then_build_each_once()
        {
            var p = new HintPlan();
            Assert.Equal(-1, Step(p, 0f));
            Assert.Equal(0, Step(p, 2f));
            Assert.Equal(-1, Step(p, 10.5f));                    // 7 s shown, 1 s fade, then gone
            Assert.Equal(1, Step(p, 11f, carrying: true, stack: 3));
            Assert.Equal(-1, Step(p, 20f, carrying: true, stack: 3));
            Assert.Equal(2, Step(p, 21f, carrying: false, stack: 0));   // his back emptied: the camp hint
            Assert.True(p.Shown[0] && p.Shown[1] && p.Shown[2]);
        }

        [Fact]
        public void A_tutorial_shows_no_hint() => Assert.Equal(-1, Step(new HintPlan(), 5f, tutorial: true));

        [Fact]
        public void The_wall_hint_waits_for_a_hurt_wall()
        {
            var p = new HintPlan();
            Step(p, 0f); Step(p, 2f); Step(p, 11f);   // the first hint shows at 2 s and is gone by 11 s
            Assert.False(p.Shown[3]);
            Assert.Equal(3, Step(p, 12f, wall: true));
        }
    }
}
