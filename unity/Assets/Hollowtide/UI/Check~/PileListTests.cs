using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The strip and the load picker show every kind the pile holds (9 Nov): arrows of every kind,
    // a kind the catalog does not list yet, and nothing at zero.
    public class PileListTests
    {
        static readonly List<string> Order = new List<string> { "wood", "stone", "arrow", "stone_arrow", "iron_arrow" };

        [Fact]
        public void Every_kind_held_shows_in_catalog_order_then_the_rest()
        {
            var pile = new Dictionary<string, int> { ["sharp_arrow"] = 4, ["stone_arrow"] = 25, ["wood"] = 59, ["iron_arrow"] = 0, ["stone"] = 56 };
            Assert.Equal(new[] { "wood", "stone", "stone_arrow", "sharp_arrow" }, PileList.Kinds(Order, pile));
        }

        [Fact]
        public void Only_unlisted_kinds_get_new_cells()
        {
            var pile = new Dictionary<string, int> { ["stone_arrow"] = 25, ["sharp_arrow"] = 4, ["zinc"] = 0 };
            Assert.Equal(new[] { "sharp_arrow" }, PileList.Unlisted(Order, pile));
            Assert.Empty(PileList.Kinds(Order, null));
        }
    }
}
