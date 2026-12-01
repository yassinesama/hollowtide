using Xunit;

namespace Hollowtide.UI.Check
{
    public class SideMathTests
    {
        [Fact]
        public void Side_numbers_and_angles_agree()
        {
            for (int s = 0; s < 4; s++) Assert.Equal(s, SideMath.AngleToSim(SideMath.SimToAngle(s)));
            Assert.Equal(1, SideMath.AngleToSim(360));
            Assert.Equal(3, SideMath.AngleToSim(-180));
        }

        [Theory]
        [InlineData("north", 90, 0)]    // a quarter clockwise takes north to east
        [InlineData("east", 90, 270)]
        [InlineData("south", 180, 90)]
        [InlineData("west", 0, 180)]
        [InlineData("west", 270, 270)]
        public void A_turn_goes_clockwise(string side, int rotation, int angle) => Assert.Equal(angle, SideMath.Turned(side, rotation));

        [Fact]
        public void A_step_leaves_by_the_side_its_direction_names()
        {
            for (int s = 0; s < 4; s++)
            {
                var (x, y) = SideMath.Step(s);
                Assert.Equal(s, SideMath.SideOf(x, y));
                Assert.Equal(SideMath.SimToAngle(s), SideMath.AngleOf(x, y));
            }
        }

        [Theory]
        [InlineData(2, 2, 1)]
        [InlineData(-2, 2, 3)]
        [InlineData(2, -2, 1)]
        [InlineData(-2, -2, 3)]
        public void An_exact_diagonal_goes_east_or_west(float dx, float dy, int side) => Assert.Equal(side, SideMath.SideOf(dx, dy));

        // A trap's stakes: R turns them clockwise from north, four ways.
        [Theory]
        [InlineData(0, 0)]
        [InlineData(90, 1)]
        [InlineData(180, 2)]
        [InlineData(270, 3)]
        [InlineData(360, 0)]
        public void A_rotation_is_the_side_the_stakes_point_to(int rotation, int side) => Assert.Equal(side, SideMath.FromRotation(rotation));

        // FTT-471: the four screen edges scroll the same way: the same zone thickness, whatever the window size.
        [Theory]
        [InlineData(1920f, 1080f)]
        [InlineData(3456f, 2168f)]
        [InlineData(960f, 540f)]
        public void The_four_screen_edges_pan_with_the_same_zone(float w, float h)
        {
            float zone = SideMath.EdgeZone(w, h), inside = zone * 0.5f;
            Assert.Equal((-1, 0), SideMath.EdgePan(inside, h / 2f, w, h));          // left
            Assert.Equal((1, 0), SideMath.EdgePan(w - inside, h / 2f, w, h));       // right
            Assert.Equal((0, -1), SideMath.EdgePan(w / 2f, inside, w, h));          // bottom
            Assert.Equal((0, 1), SideMath.EdgePan(w / 2f, h - inside, w, h));       // top, as deep in as the others
            Assert.Equal((0, 0), SideMath.EdgePan(w / 2f, h / 2f, w, h));           // the middle never pans
        }

        [Fact]
        public void The_top_edge_pans_even_when_the_cursor_cannot_reach_the_last_pixels_and_a_corner_pans_both_ways()
        {
            Assert.Equal((0, 1), SideMath.EdgePan(960f, 1080f - 9f, 1920f, 1080f));   // nine pixels short of the top, still inside the zone
            Assert.Equal((-1, 1), SideMath.EdgePan(2f, 1078f, 1920f, 1080f));
            Assert.Equal((0, 1), SideMath.EdgePan(960f, 1090f, 1920f, 1080f));        // gone above, under the menu bar that slid down: still pans up (1 Dec)
            Assert.Equal((0, 0), SideMath.EdgePan(-10f, 540f, 1920f, 1080f));         // gone through a side: no pan
            Assert.Equal((0, 0), SideMath.EdgePan(960f, -10f, 1920f, 1080f));         // gone below: no pan
        }
    }
}
