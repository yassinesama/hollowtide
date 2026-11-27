using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The minimap shades the sim's fog grid like the world (11 Nov, the valley bug).
    public class MapFogTests
    {
        [Fact]
        public void A_fully_revealed_map_has_no_dark_cell()
        {
            // The valley: startRevealRadius 250 marks every cell seen. Whether the game says "in sight"
            // or only "seen before", no cell may draw dark.
            var inSight = new byte[] { 1, 1, 1, 1 };
            var none = new byte[] { 0, 0, 0, 0 };
            var all = new byte[] { 1, 1, 1, 1 };
            Assert.Equal(0, MapFog.DarkCells(inSight, all, 4));
            Assert.Equal(0, MapFog.DarkCells(none, all, 4));
        }

        [Fact]
        public void Each_cell_reads_in_sight_then_seen_then_never()
        {
            var fog = new byte[] { 1, 0, 0 };
            var explored = new byte[] { 1, 1, 0 };
            Assert.Equal(MapFog.Clear, MapFog.Shade(fog, explored, 0));
            Assert.Equal(MapFog.Dim, MapFog.Shade(fog, explored, 1));
            Assert.Equal(MapFog.Dark, MapFog.Shade(fog, explored, 2));
            // No grid from the game: all clear. Off the grid: dark.
            Assert.Equal(MapFog.Clear, MapFog.Shade(null, null, 5));
            Assert.Equal(MapFog.Dark, MapFog.Shade(fog, explored, 9));
        }
    }
}
