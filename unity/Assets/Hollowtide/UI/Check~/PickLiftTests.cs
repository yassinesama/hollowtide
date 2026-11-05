using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class PickLiftTests
    {
        const float Tile = 80f, Extra = 60f, Screen = 620f, Top = 60f, Bottom = 90f;
        const float Up = Tile + Extra;

        static float Lift(float y) => PickLift.Lift(y, Tile, Extra, Screen, Top, Bottom);

        static int TileOf(float y) => (int)System.Math.Floor(y / Tile);

        [Fact]
        public void The_spot_sits_one_tile_and_a_bit_above_the_finger()
        {
            Assert.Equal(Up, Lift(200f));
            Assert.True(TileOf(200f + Lift(200f)) >= TileOf(200f) + 1);
        }

        [Fact]
        public void Near_the_top_it_flips_below_the_finger()
        {
            Assert.Equal(-Up, Lift(500f));
            Assert.True(TileOf(500f + Lift(500f)) < TileOf(500f));
        }

        [Fact]
        public void It_flips_only_once_above_would_run_under_the_strip()
        {
            Assert.Equal(Up, Lift(Screen - Top - Up));
            Assert.Equal(-Up, Lift(Screen - Top - Up + 1f));
        }

        [Fact]
        public void With_no_room_either_way_it_takes_the_roomier_side()
        {
            Assert.Equal(360f, PickLift.Lift(300f, 300f, 60f, 620f, 60f, 90f));
            Assert.Equal(-360f, PickLift.Lift(400f, 300f, 60f, 620f, 60f, 90f));
        }

        // One frame of a finger at (x, y).
        static PickFrame Step(PickGate g, float x, float y, bool down = false, bool held = true, bool up = false, bool overUi = false, bool two = false, float now = 0f) =>
            g.Step(x, y, down, held, up, overUi, two, now, 100f);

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
        public void A_slide_presses_at_the_lifted_spot_and_it_follows_the_finger()
        {
            var g = new PickGate();
            Step(g, 50, 60, down: true);
            Assert.False(Step(g, 55, 60, now: 0.02f).down);
            var open = Step(g, 70, 60, now: 0.04f);
            Assert.True(open.down && open.world);
            Assert.Equal((70f, 160f), (open.x, open.y));
            Assert.True(g.Aiming);
            var moved = Step(g, 90, 70, now: 0.06f);
            Assert.True(moved.held && !moved.down);
            Assert.Equal((90f, 170f), (moved.x, moved.y));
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
            Assert.Equal(160f, open.y);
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
        public void One_press_keeps_the_side_it_chose()
        {
            var g = new PickGate();
            g.Step(50, 60, true, true, false, false, false, 0f, -100f);
            var open = g.Step(70, 60, false, true, false, false, false, 0.01f, 100f);
            Assert.Equal(-40f, open.y);
        }
    }
}
