using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class TrapPlanTests
    {
        [Fact]
        public void Nothing_skipped_says_nothing() => Assert.Equal("", TrapPlan.Skipped(0, new List<string>()));

        [Fact]
        public void Skipped_tiles_say_how_many_and_why() => Assert.Equal(". 2 skipped: a trap is already here, pick another tile", TrapPlan.Skipped(2, new List<string> { "A trap is already here, pick another tile" }));

        // Rows along x face north or south, rows along y east or west, away from the base at (0, 0).
        [Theory]
        [InlineData(-4, 10, 4, 10, 0)]
        [InlineData(-4, -10, 4, -10, 2)]
        [InlineData(10, -4, 10, 4, 1)]
        [InlineData(-10, -4, -10, 4, 3)]
        [InlineData(0, -9, 0, -9, 2)]
        public void Stakes_face_away_from_the_base_square_to_the_row(float fx, float fy, float tx, float ty, int side) => Assert.Equal(side, SideMath.TrapAway(fx, fy, tx, ty, 0, 0));

        [Fact]
        public void A_rift_side_is_a_compass_word() => Assert.Equal("west", CompassPlan.SideWord(3));
    }
}
