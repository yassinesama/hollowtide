using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class RoadDotsTests
    {
        [Fact]
        public void Dots_keep_their_spacing_round_a_corner()
        {
            var dots = RoadDots.Along(new List<(float x, float y)> { (0, 0), (3, 0), (3, 3) }, 2f);
            Assert.Equal(new (float, float)[] { (0, 0), (2, 0), (3, 1), (3, 3) }, dots);
        }

        [Fact]
        public void No_road_is_no_dots()
        {
            Assert.Empty(RoadDots.Along(null, 2f));
            Assert.Empty(RoadDots.Along(new List<(float x, float y)>(), 2f));
        }
    }
}
