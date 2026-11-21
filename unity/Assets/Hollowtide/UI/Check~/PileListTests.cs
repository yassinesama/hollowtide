using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The strip and the load picker show every kind the pile holds (9 Nov): arrows of every kind,
    // a kind the catalog does not list yet, and nothing at zero.
    public class PileListTests
    {
        [Fact]
        public void The_resource_row_shrinks_only_when_it_does_not_fit()
        {
            Assert.Equal(1f, PileList.Fit(500f, 600f));
            Assert.Equal(0.5f, PileList.Fit(800f, 400f), 3);
            Assert.Equal(1f, PileList.Fit(0f, 400f));
            Assert.True(PileList.Fit(800f, 0f) > 0f);
        }

        [Fact]
        public void The_resource_row_takes_its_own_line_below_85_percent()
        {
            // 900 wide in 800 of room: 89 percent, stays in the strip.
            var a = PileList.Place(900f, 800f, 1500f);
            Assert.False(a.below);
            Assert.Equal(800f / 900f, a.scale, 3);
            // 1200 wide in 600: it would be 50 percent, so it goes under the strip at full size.
            var b = PileList.Place(1200f, 600f, 1500f);
            Assert.True(b.below);
            Assert.Equal(1f, b.scale);
        }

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

        // Pickers never move (11 Nov).
        static readonly List<string> Catalog = new List<string> { "wood", "stone", "block", "iron_ore", "iron", "coal", "arrow", "iron_arrow", "stone_arrow", "copper", "relic" };

        // The groups as the catalog builds them from item rows (21 Nov, check B1g): raw, junk, fed to a building, else refined.
        static readonly Dictionary<string, PileList.Group> Groups = new Dictionary<string, PileList.Group>
        {
            ["wood"] = PileList.GroupFor(true, false, true), ["stone"] = PileList.GroupFor(true, false, true), ["iron_ore"] = PileList.GroupFor(true, false, false),
            ["coal"] = PileList.GroupFor(true, false, false), ["copper"] = PileList.GroupFor(true, false, true), ["block"] = PileList.GroupFor(false, false, false),
            ["iron"] = PileList.GroupFor(false, false, false), ["arrow"] = PileList.GroupFor(false, false, true), ["iron_arrow"] = PileList.GroupFor(false, false, true),
            ["stone_arrow"] = PileList.GroupFor(false, false, true), ["skull"] = PileList.GroupFor(false, true, false),
        };

        [Fact]
        public void Items_group_by_resource_type()
        {
            Assert.Equal(PileList.Group.Raw, PileList.GroupOf("iron_ore", Groups));
            Assert.Equal(PileList.Group.Raw, PileList.GroupOf("coal", Groups));
            Assert.Equal(PileList.Group.Refined, PileList.GroupOf("block", Groups));
            Assert.Equal(PileList.Group.Ammo, PileList.GroupOf("iron_arrow", Groups));
            Assert.Equal(PileList.Group.Ammo, PileList.GroupOf("stone_arrow", Groups));
            Assert.Equal(PileList.Group.Other, PileList.GroupOf("skull", Groups));
            Assert.Equal(PileList.Group.Other, PileList.GroupOf("relic", Groups));
        }

        [Fact]
        public void A_menu_slot_never_moves_when_a_count_goes_from_0_to_1()
        {
            var before = PileList.Slots(Catalog, null, Groups);
            // The pile changes, the slots do not even read it: the same list, item by item.
            var after = PileList.Slots(Catalog, null, Groups);
            Assert.Equal(before, after);
            // Raw first, then refined, ammo, other, each in catalog order.
            Assert.Equal(new[] { "wood", "stone", "iron_ore", "coal", "copper", "block", "iron", "arrow", "iron_arrow", "stone_arrow", "relic" }, before.ConvertAll(x => x.item));
            // An item content adds later takes a slot at the end: nothing before it moves.
            var grown = PileList.Slots(Catalog, new List<string> { "zinc" }, Groups);
            for (int i = 0; i < before.Count; i++) Assert.Equal(before[i], grown[i]);
        }

        [Fact]
        public void The_strip_row_only_grows_at_its_end()
        {
            var row = new List<string>();
            Assert.True(PileList.Grow(row, Catalog, new HashSet<string> { "block", "wood", "arrow", "stone" }, Groups));
            Assert.Equal(new[] { "wood", "stone", "block", "arrow" }, row);
            // Coal unlocked later: at the end, the others stay where they were.
            Assert.True(PileList.Grow(row, Catalog, new HashSet<string> { "block", "wood", "arrow", "stone", "coal" }, Groups));
            Assert.Equal(new[] { "wood", "stone", "block", "arrow", "coal" }, row);
            Assert.False(PileList.Grow(row, Catalog, new HashSet<string> { "wood", "coal" }, Groups));
        }
    }
}
