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

        // FTT-472: the walk step's mark (circle and arrow) must be gone once the hero stands in it, for the rest of that step.
        [Fact]
        public void A_place_mark_is_done_once_the_hero_stood_in_it_and_stays_done_for_that_step()
        {
            string doneFor = null;
            Assert.False(WalkPlan.ReachedMark(ref doneFor, "g0:0", 20f, 0f, 0f, 0f, 3f));   // far: the mark shows
            Assert.True(WalkPlan.ReachedMark(ref doneFor, "g0:0", 2f, 0f, 0f, 0f, 3f));     // in the circle: done
            Assert.True(WalkPlan.ReachedMark(ref doneFor, "g0:0", 30f, 0f, 0f, 0f, 3f));    // walked off to a tree: it does not come back
        }

        [Fact]
        public void The_next_step_does_not_inherit_the_finished_marks_and_shows_its_own_until_the_hero_is_in_it()
        {
            string doneFor = null;
            Assert.True(WalkPlan.ReachedMark(ref doneFor, "g0:0", 1f, 0f, 0f, 0f, 3f));
            Assert.False(WalkPlan.ReachedMark(ref doneFor, "g0:3", 40f, 0f, 0f, 0f, 3f));   // a new step, its mark far away: shown
            Assert.True(WalkPlan.ReachedMark(ref doneFor, "g0:3", 41f, 0f, 41f, 0f, 3f));   // reached it: done
            Assert.True(WalkPlan.ReachedMark(ref doneFor, "g0:4", 1f, 0f, 0f, 0f, 3f));     // the next step's mark, hero already inside: done at once
        }
    }
}
