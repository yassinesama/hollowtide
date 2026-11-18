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
    }
}
