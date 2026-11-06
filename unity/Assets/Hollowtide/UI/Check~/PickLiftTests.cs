using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class PickLiftTests
    {
        const float Reach = 150f, Screen = 620f, Top = 150f, Bottom = 100f;

        static float Lift(float y) => PickLift.Lift(y, Reach, Screen, Top, Bottom);

        [Fact]
        public void The_window_sits_above_the_finger()
        {
            Assert.Equal(Reach, Lift(200f));
        }

        [Fact]
        public void Near_the_top_it_flips_below_the_finger()
        {
            Assert.Equal(-Reach, Lift(450f));
        }

        [Fact]
        public void It_flips_only_once_above_would_run_under_the_strip()
        {
            Assert.Equal(Reach, Lift(Screen - Top - Reach));
            Assert.Equal(-Reach, Lift(Screen - Top - Reach + 1f));
        }

        [Fact]
        public void With_no_room_either_way_it_takes_the_roomier_side()
        {
            Assert.Equal(360f, PickLift.Lift(300f, 360f, 620f, 60f, 90f));
            Assert.Equal(-360f, PickLift.Lift(400f, 360f, 620f, 60f, 90f));
        }

        // One frame of a finger at (x, y).
        static PickFrame Step(PickGate g, float x, float y, bool down = false, bool held = true, bool up = false, bool overUi = false, bool two = false, float now = 0f) =>
            g.Step(x, y, down, held, up, overUi, two, now);

        [Fact]
        public void A_quick_tap_lands_under_the_finger()
        {
            var g = new PickGate();
            var press = Step(g, 50, 60, down: true);
            Assert.False(press.down);
            Assert.False(g.Aiming);
            var first = Step(g, 50, 60, held: false, up: true, now: 0.05f);
            Assert.True(first.down && first.held && !first.up);
            Assert.Equal((50f, 60f), (first.x, first.y));
            var second = Step(g, 50, 60, held: false, now: 0.07f);
            Assert.True(second.up && !second.down && !second.held);
            Assert.Equal((50f, 60f), (second.x, second.y));
        }

        [Fact]
        public void A_slide_presses_where_the_finger_first_touched_then_stays_under_it()
        {
            var g = new PickGate();
            Step(g, 50, 60, down: true);
            Assert.False(Step(g, 55, 60, now: 0.02f).down);
            var open = Step(g, 70, 60, now: 0.04f);
            Assert.True(open.down && open.world);
            Assert.Equal((50f, 60f), (open.x, open.y));
            Assert.True(g.Aiming);
            var moved = Step(g, 90, 70, now: 0.06f);
            Assert.True(moved.held && !moved.down);
            Assert.Equal((90f, 70f), (moved.x, moved.y));
            var lift = Step(g, 90, 70, held: false, up: true, now: 0.08f);
            Assert.True(lift.up);
            Assert.False(g.Aiming);
        }

        [Fact]
        public void A_still_finger_starts_aiming_after_the_hold()
        {
            var g = new PickGate();
            Step(g, 50, 60, down: true);
            Assert.False(Step(g, 50, 60, now: 0.1f).down);
            var open = Step(g, 50, 60, now: 0.2f);
            Assert.True(open.down);
            Assert.Equal((50f, 60f), (open.x, open.y));
            Assert.True(g.Aiming);
        }

        [Fact]
        public void A_second_finger_before_aiming_is_no_press()
        {
            var g = new PickGate();
            Step(g, 50, 60, down: true);
            Assert.False(Step(g, 50, 60, two: true, now: 0.05f).down);
            var after = Step(g, 300, 300, now: 0.3f);
            Assert.False(after.down || after.held);
            Assert.False(Step(g, 300, 300, held: false, up: true, now: 0.4f).up);
        }

        [Fact]
        public void A_tap_on_a_button_is_no_press_and_leaves_the_spot_alone()
        {
            var g = new PickGate();
            Step(g, 50, 60, down: true);
            Step(g, 50, 60, held: false, up: true, now: 0.05f);
            Step(g, 50, 60, held: false, now: 0.06f);
            var button = Step(g, 500, 20, down: true, overUi: true, now: 1f);
            Assert.False(button.down);
            Assert.Equal((50f, 60f), (button.x, button.y));
            Assert.False(Step(g, 500, 20, held: false, up: true, overUi: true, now: 1.1f).down);
        }

        [Fact]
        public void A_quick_tap_near_the_ghost_brings_it_without_the_zoomed_window()
        {
            var d = new GhostDrag();
            Assert.True(d.Step(50, 60, down: true, held: true, up: false, nearGhost: true, now: 0f));
            Assert.True(d.Dragging);
            Assert.True(d.Step(52, 60, down: false, held: false, up: true, nearGhost: true, now: 0.05f));
            Assert.False(d.Aiming);
            Assert.False(d.Dragging);
        }

        [Fact]
        public void A_slide_carries_the_ghost_and_aims_and_the_lift_leaves_it_where_it_was()
        {
            var d = new GhostDrag();
            d.Step(50, 60, down: true, held: true, up: false, nearGhost: true, now: 0f);
            Assert.True(d.Step(80, 60, down: false, held: true, up: false, nearGhost: false, now: 0.05f));
            Assert.True(d.Aiming);
            Assert.False(d.Step(80, 60, down: false, held: false, up: true, nearGhost: false, now: 0.1f));
            Assert.False(d.Aiming);
        }

        [Fact]
        public void A_hold_near_the_ghost_aims_without_moving()
        {
            var d = new GhostDrag();
            d.Step(50, 60, down: true, held: true, up: false, nearGhost: true, now: 0f);
            d.Step(50, 60, down: false, held: true, up: false, nearGhost: true, now: PickLift.HoldSeconds);
            Assert.True(d.Aiming);
        }

        [Fact]
        public void A_finger_far_from_the_ghost_leaves_it_alone()
        {
            var d = new GhostDrag();
            Assert.False(d.Step(500, 60, down: true, held: true, up: false, nearGhost: false, now: 0f));
            Assert.False(d.Step(520, 60, down: false, held: true, up: false, nearGhost: false, now: 0.5f));
            Assert.False(d.Step(520, 60, down: false, held: false, up: true, nearGhost: false, now: 0.6f));
            Assert.False(d.Aiming);
        }
    }
}
