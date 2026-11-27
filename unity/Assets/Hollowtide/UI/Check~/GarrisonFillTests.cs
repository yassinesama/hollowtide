using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 27 Nov, FTT-311 garrison-bridge: the rules' card of a garrison barracks lands in the screens' own fields, renamed and nothing worked out.
    public class GarrisonFillTests
    {
        static readonly string[] Units = { "worker", "warrior", "archer", "pyromancer" };
        static readonly string[] Items = { "wood", "fish", "coal" };

        [Fact]
        public void A_garrison_card_fills_one_line_per_kind_the_fish_and_what_is_still_to_come()
        {
            var c = new Hollowtide.Game.BuildingCard { Id = 7, FedCount = 14, FedSoldiers = 14 };
            c.Garrison.Add(new GarrisonLine { Unit = 1, Alive = 5, Inside = 5, Wanted = 7, Most = 10, FromLevel = 1 });
            c.Garrison.Add(new GarrisonLine { Unit = 2, Alive = 2, Inside = 1, Wanted = 4, Most = 6, FromLevel = 2 });
            c.ToCome.Add(new ItemShort { Item = 2, Short = 9 });
            var lines = new List<UiGarrisonLine>(); var toCome = new Dictionary<string, int>();
            bool garrison = GarrisonFill.Fill(c, Units, Items, lines, toCome, out int fish, out int feeds, out int alive);
            Assert.True(garrison);
            Assert.Equal(2, lines.Count);
            Assert.Equal("warrior", lines[0].unit); Assert.Equal(7, lines[0].wanted); Assert.Equal(10, lines[0].max); Assert.Equal(5, lines[0].here); Assert.Equal(1, lines[0].fromLevel);
            Assert.Equal("archer", lines[1].unit); Assert.Equal(4, lines[1].wanted); Assert.Equal(6, lines[1].max); Assert.Equal(1, lines[1].here); Assert.Equal(2, lines[1].fromLevel);
            Assert.Equal(9, toCome["coal"]);
            Assert.Equal(14, fish); Assert.Equal(14, feeds); Assert.Equal(7, alive);
        }

        [Fact]
        public void Here_counts_the_soldiers_inside_not_all_the_living_ones()
        {
            var c = new Hollowtide.Game.BuildingCard { Id = 7 };
            c.Garrison.Add(new GarrisonLine { Unit = 1, Alive = 3, Inside = 1, Wanted = 3, Most = 5, FromLevel = 1 });
            var lines = new List<UiGarrisonLine>(); var toCome = new Dictionary<string, int>();
            GarrisonFill.Fill(c, Units, Items, lines, toCome, out int fish, out int feeds, out int alive);
            Assert.Equal(1, lines[0].here);
            Assert.Equal(3, alive);
        }

        [Fact]
        public void The_fed_item_word_comes_from_the_row_whatever_the_item_is()
        {
            Assert.Equal("fish", GarrisonFill.FedItemName(Items, 1));
            Assert.Equal("coal", GarrisonFill.FedItemName(Items, 2));
            Assert.Null(GarrisonFill.FedItemName(Items, -1));
        }

        [Fact]
        public void A_card_with_no_garrison_fills_nothing_and_clears_the_old_lines()
        {
            var lines = new List<UiGarrisonLine> { new UiGarrisonLine { unit = "old" } }; var toCome = new Dictionary<string, int> { ["wood"] = 3 };
            bool garrison = GarrisonFill.Fill(new Hollowtide.Game.BuildingCard { Id = 3 }, Units, Items, lines, toCome, out int fish, out int feeds, out int alive);
            Assert.False(garrison);
            Assert.Empty(lines); Assert.Empty(toCome);
            Assert.Equal(0, fish + feeds + alive);
        }

        [Fact]
        public void A_barracks_that_is_not_fed_says_no_fish_not_minus_one()
        {
            var c = new Hollowtide.Game.BuildingCard { Id = 1 };
            c.Garrison.Add(new GarrisonLine { Unit = 1, Wanted = 1, Most = 2 });
            var lines = new List<UiGarrisonLine>(); var toCome = new Dictionary<string, int>();
            Assert.True(GarrisonFill.Fill(c, Units, Items, lines, toCome, out int fish, out int feeds, out _));
            Assert.Equal(0, fish); Assert.Equal(0, feeds);
        }
    }
}
