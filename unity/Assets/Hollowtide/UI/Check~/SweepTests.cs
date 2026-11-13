using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The 12 Nov sweep: places where the UI repeats a rule of the sim, pinned to the sim so a change there fails here.
    public class SweepTests
    {
        // The range ring adds towerRangeAdd as metres; the sim adds it times TileSize. Equal only while a tile is 1 m.
        [Fact]
        public void A_tile_is_one_metre_as_the_range_ring_assumes() => Assert.Equal(1f, Hollowtide.Game.GameContent.TileSize);

        [Fact]
        public void Only_bought_technologies_add_to_the_ring()
        {
            var all = new List<TechRow> { new TechRow { id = "long_sight", effect = "towerRangeAdd", amount = 2 }, new TechRow { id = "sharp", effect = "arrowDamagePct", amount = 25 } };
            Assert.Equal(0f, TechPlan.Added(all, new List<string>(), "towerRangeAdd"));
            Assert.Equal(2f, TechPlan.Added(all, new List<string> { "long_sight", "sharp" }, "towerRangeAdd"));
        }
    }
}
