using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // A too far action walks the hero there first (9 Nov).
    public class WalkPlanTests
    {
        [Fact]
        public void The_stop_puts_the_nearest_target_well_inside_the_circle()
        {
            // Hero at 0,0, reach 10: towers at 70 and 90 east. He walks to 62 east, 8 short of the nearer.
            var w = WalkPlan.Stop(0, 0, new List<(float x, float y)> { (90, 0), (70, 0) }, 10f);
            Assert.True(w.far);
            Assert.Equal(62f, w.x, 3);
            Assert.Equal(0f, w.y, 3);
            Assert.Equal(62f, w.metres, 3);
            Assert.Equal("walk 60 m", WalkPlan.Words(w.metres));
        }

        [Fact]
        public void Already_in_reach_or_no_circle_means_no_walk()
        {
            Assert.False(WalkPlan.Stop(0, 0, new List<(float x, float y)> { (5, 0) }, 10f).far);
            Assert.False(WalkPlan.Stop(0, 0, new List<(float x, float y)> { (50, 0) }, 0f).far);
            Assert.False(WalkPlan.Stop(0, 0, new List<(float x, float y)>(), 10f).far);
            Assert.Equal("walk 5 m", WalkPlan.Words(1f));
        }

        [Fact]
        public void Only_distance_saying_no_makes_a_walk_button()
        {
            var far = new GroupBill();
            GroupPlan.Add(far, true, false, "too_far", null);
            GroupPlan.Add(far, true, false, "too_far", null);
            Assert.True(far.OnlyFar);
            var mixed = new GroupBill();
            GroupPlan.Add(mixed, true, false, "too_far", null);
            GroupPlan.Add(mixed, true, false, "under_attack", null);
            Assert.False(mixed.OnlyFar);
            var waiting = new GroupBill();
            GroupPlan.Add(waiting, true, false, "too_far", null);
            GroupPlan.Add(waiting, false, false, null, null);
            Assert.False(waiting.OnlyFar);
        }
    }
}
