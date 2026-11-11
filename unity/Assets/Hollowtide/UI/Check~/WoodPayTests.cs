using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class WoodPayTests
    {
        static Func<string, int> Pile(int wood, int planks, int stone = 0) => k => k == "wood" ? wood : k == "plank" ? planks : k == "stone" ? stone : 0;
        static Dictionary<string, double> C(params (string k, double v)[] parts) { var d = new Dictionary<string, double>(); foreach (var (k, v) in parts) d[k] = v; return d; }
        static string Name(string k) => k == "plank" ? "planks" : k == "block" ? "blocks" : k;

        [Fact]
        public void Wood_covers_it_alone()
        {
            Assert.Equal("3 wood", WoodPay.Words(C(("wood", 3)), Pile(5, 0), Name));
            Assert.True(WoodPay.CanPay(C(("wood", 3)), Pile(5, 0)));
        }

        [Fact]
        public void Planks_fill_in_after_the_wood_one_for_two()
        {
            // Design's example (11 Nov): 10 wood with 4 wood and 10 planks in the pile spends 4 wood and 3 planks.
            Assert.Equal("4 wood + 3 planks", WoodPay.Words(C(("wood", 10)), Pile(4, 10), Name));
            Assert.True(WoodPay.CanPay(C(("wood", 10)), Pile(4, 10)));
            // No wood left: planks only, an odd shortfall rounded up.
            Assert.Equal("2 planks", WoodPay.Words(C(("wood", 3)), Pile(0, 2), Name));
        }

        [Fact]
        public void Short_only_when_wood_and_twice_the_planks_fall_short()
        {
            Assert.False(WoodPay.CanPay(C(("wood", 6)), Pile(1, 2)));
            Assert.Equal("wood", WoodPay.FirstShort(C(("wood", 6)), Pile(1, 2)));
            Assert.Equal(1, WoodPay.ShortBy(C(("wood", 6)), Pile(1, 2), "wood"));
            Assert.Equal("6 wood", WoodPay.Words(C(("wood", 6)), Pile(1, 2), Name));
        }

        [Fact]
        public void Planks_the_cost_names_are_paid_before_any_stand_in()
        {
            // 3 wood and 3 planks, the pile holds 0 wood and 4 planks: 1 spare plank pays 2 wood, 1 short.
            Assert.Equal("wood", WoodPay.FirstShort(C(("wood", 3), ("plank", 3)), Pile(0, 4)));
            Assert.True(WoodPay.CanPay(C(("wood", 2), ("plank", 3)), Pile(0, 4)));
        }

        [Fact]
        public void Blocks_stand_in_for_stone_but_planks_never_do()
        {
            Assert.Equal("stone", WoodPay.FirstShort(C(("stone", 2)), Pile(0, 9, 1)));
            Func<string, int> withBlocks = k => k == "stone" ? 1 : k == "block" ? 2 : 0;
            Assert.True(WoodPay.CanPay(C(("stone", 5)), withBlocks));
            Assert.Equal("1 stone + 2 blocks", WoodPay.Words(C(("stone", 5)), withBlocks, Name));
        }

        [Fact]
        public void A_running_bill_counts_the_planks_already_standing_in()
        {
            var spent = new Dictionary<string, double>();
            Assert.True(WoodPay.Add(spent, C(("wood", 3)), Pile(2, 2), out _));    // 2 wood and 1 plank
            Assert.True(WoodPay.Add(spent, C(("wood", 3)), Pile(2, 2), out _));    // 6 wood: 2 wood and 2 planks
            Assert.False(WoodPay.Add(spent, C(("wood", 1)), Pile(2, 2), out var missing));
            Assert.Equal("wood", missing);
            Assert.Equal(6, spent["wood"]);
        }
    }
}
