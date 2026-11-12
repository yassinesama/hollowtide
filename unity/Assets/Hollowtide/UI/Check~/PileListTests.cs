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
        static readonly List<string> Catalog = new List<string> { "wood", "stone", "plank", "block", "iron_ore", "iron", "coal", "arrow", "iron_arrow", "fire_pot", "frost_crystal", "relic" };

        [Fact]
        public void Items_group_by_resource_type()
        {
            Assert.Equal(PileList.Group.Raw, PileList.GroupOf("iron_ore"));
            Assert.Equal(PileList.Group.Raw, PileList.GroupOf("coal"));
            Assert.Equal(PileList.Group.Refined, PileList.GroupOf("plank"));
            Assert.Equal(PileList.Group.Ammo, PileList.GroupOf("iron_arrow"));
            Assert.Equal(PileList.Group.Ammo, PileList.GroupOf("fire_pot"));
            Assert.Equal(PileList.Group.Other, PileList.GroupOf("relic"));
        }

        [Fact]
        public void A_menu_slot_never_moves_when_a_count_goes_from_0_to_1()
        {
            var before = PileList.Slots(Catalog, null);
            // The pile changes, the slots do not even read it: the same list, item by item.
            var after = PileList.Slots(Catalog, null);
            Assert.Equal(before, after);
            // Raw first, then refined, ammo, other, each in catalog order.
            Assert.Equal(new[] { "wood", "stone", "iron_ore", "coal", "frost_crystal", "plank", "block", "iron", "arrow", "iron_arrow", "fire_pot", "relic" }, before.ConvertAll(x => x.item));
            // An item content adds later takes a slot at the end: nothing before it moves.
            var grown = PileList.Slots(Catalog, new List<string> { "zinc" });
            for (int i = 0; i < before.Count; i++) Assert.Equal(before[i], grown[i]);
        }

        [Fact]
        public void The_strip_row_only_grows_at_its_end()
        {
            var row = new List<string>();
            Assert.True(PileList.Grow(row, Catalog, new HashSet<string> { "plank", "wood", "arrow", "stone" }));
            Assert.Equal(new[] { "wood", "stone", "plank", "arrow" }, row);
            // Coal unlocked later: at the end, the others stay where they were.
            Assert.True(PileList.Grow(row, Catalog, new HashSet<string> { "plank", "wood", "arrow", "stone", "coal" }));
            Assert.Equal(new[] { "wood", "stone", "plank", "arrow", "coal" }, row);
            Assert.False(PileList.Grow(row, Catalog, new HashSet<string> { "wood", "coal" }));
        }
    }
}
