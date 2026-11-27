using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-374: the selection square of a building at a cliff edge keeps every corner at the building's base height.
    public class LevelSquareTests
    {
        [Fact]
        public void Every_piece_of_the_square_lies_at_the_base_height_whatever_the_ground_below_a_corner()
        {
            var pieces = TilePlan.LevelSquare(10f, 20f, 4f, 0.12f, 7.5f);
            Assert.Equal(4, pieces.Count);
            foreach (var p in pieces) Assert.Equal(7.5f, p.y, 3);
        }

        [Fact]
        public void The_four_sides_close_the_corners_round_the_building()
        {
            var pieces = TilePlan.LevelSquare(10f, 20f, 4f, 0.12f, 0f);
            Assert.Equal(4, pieces.Count);
            foreach (var p in pieces) Assert.Equal(4.12f, p.length, 3);
            Assert.Contains(pieces, p => System.Math.Abs(p.x - 10f) < 1e-3f && System.Math.Abs(p.z - 18f) < 1e-3f);
            Assert.Contains(pieces, p => System.Math.Abs(p.x - 10f) < 1e-3f && System.Math.Abs(p.z - 22f) < 1e-3f);
            Assert.Contains(pieces, p => System.Math.Abs(p.x - 8f) < 1e-3f && System.Math.Abs(p.z - 20f) < 1e-3f);
            Assert.Contains(pieces, p => System.Math.Abs(p.x - 12f) < 1e-3f && System.Math.Abs(p.z - 20f) < 1e-3f);
        }
    }
}
