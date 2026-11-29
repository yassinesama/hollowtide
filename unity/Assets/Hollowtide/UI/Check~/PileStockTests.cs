using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-511 (his ask 29 Nov): the top bar shows only the materials; the hearthfire's card lists the whole stock.
    public class PileStockTests
    {
        // The groups as the catalog builds them from the item rows (raw, junk, fed to a building, else refined): no item name decides.
        static readonly Dictionary<string, PileList.Group> Groups = new Dictionary<string, PileList.Group>
        {
            ["wood"] = PileList.GroupFor(true, false, true), ["stone"] = PileList.GroupFor(true, false, true), ["iron_ore"] = PileList.GroupFor(true, false, false),
            ["coal"] = PileList.GroupFor(true, false, false), ["plank"] = PileList.GroupFor(false, false, false), ["block"] = PileList.GroupFor(false, false, false),
            ["iron"] = PileList.GroupFor(false, false, false), ["arrow"] = PileList.GroupFor(false, false, true), ["stone_arrow"] = PileList.GroupFor(false, false, true),
            ["skull"] = PileList.GroupFor(false, true, false),
        };

        [Fact]
        public void The_top_bar_lists_only_the_materials()
        {
            foreach (var m in new[] { "wood", "stone", "iron_ore", "coal", "plank", "block", "iron" }) Assert.True(PileList.OnStrip(m, Groups), m + " is a material");
            foreach (var x in new[] { "arrow", "stone_arrow", "skull", "unknown_thing" }) Assert.False(PileList.OnStrip(x, Groups), x + " is not a material");
        }

        [Fact]
        public void The_hearthfire_card_lists_every_item_in_stock()
        {
            var pile = new Dictionary<string, int> { ["wood"] = 12, ["arrow"] = 30, ["skull"] = 2, ["stone"] = 0 };
            var order = new List<string> { "wood", "stone", "arrow", "skull" };
            string note = PileList.StockNote("Grow it for more room.", order, k => pile.TryGetValue(k, out int n) ? n : 0, k => k + "s");
            Assert.Equal("Grow it for more room.\nIn stock: woods 12, arrows 30, skulls 2", note);
            Assert.Equal("In stock: nothing yet", PileList.StockNote("", order, k => 0, k => k));
            Assert.Equal(1, PileList.StockLines(3));
            Assert.Equal(2, PileList.StockLines(4));
        }
    }
}
