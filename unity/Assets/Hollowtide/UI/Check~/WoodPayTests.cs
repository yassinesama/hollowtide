using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Since 15 Nov wood has no refined form (wood and plank are one item): only blocks stand in, for stone.
    [Collection("StandIns")]   // WoodPay.StandIns is shared state: these classes run one after the other
    public class WoodPayTests
    {
        // The rules' pair, as the bridge hands it in each run (21 Nov, check B1g).
        public WoodPayTests() => WoodPay.StandIns(new[] { ("stone", "block") });

        static Func<string, int> Pile(int stone, int blocks, int wood = 0) => k => k == "stone" ? stone : k == "block" ? blocks : k == "wood" ? wood : 0;
        static Dictionary<string, double> C(params (string k, double v)[] parts) { var d = new Dictionary<string, double>(); foreach (var (k, v) in parts) d[k] = v; return d; }
        static string Name(string k) => k == "block" ? "blocks" : k;

        [Fact]
        public void Stone_covers_it_alone()
        {
            Assert.Equal("3 stone", WoodPay.Words(C(("stone", 3)), Pile(5, 0), Name));
            Assert.True(WoodPay.CanPay(C(("stone", 3)), Pile(5, 0)));
        }

        [Fact]
        public void Blocks_fill_in_after_the_stone_one_for_two()
        {
            // 10 stone with 4 stone and 10 blocks in the pile spends 4 stone and 3 blocks.
            Assert.Equal("4 stone + 3 blocks", WoodPay.Words(C(("stone", 10)), Pile(4, 10), Name));
            Assert.True(WoodPay.CanPay(C(("stone", 10)), Pile(4, 10)));
            // No stone left: blocks only, an odd shortfall rounded up.
            Assert.Equal("2 blocks", WoodPay.Words(C(("stone", 3)), Pile(0, 2), Name));
        }

        [Fact]
        public void Short_only_when_stone_and_twice_the_blocks_fall_short()
        {
            Assert.False(WoodPay.CanPay(C(("stone", 6)), Pile(1, 2)));
            Assert.Equal("stone", WoodPay.FirstShort(C(("stone", 6)), Pile(1, 2)));
            Assert.Equal(1, WoodPay.ShortBy(C(("stone", 6)), Pile(1, 2), "stone"));
            Assert.Equal("6 stone", WoodPay.Words(C(("stone", 6)), Pile(1, 2), Name));
        }

        [Fact]
        public void Blocks_the_cost_names_are_paid_before_any_stand_in()
        {
            // 3 stone and 3 blocks, the pile holds 0 stone and 4 blocks: 1 spare block pays 2 stone, 1 short.
            Assert.Equal("stone", WoodPay.FirstShort(C(("stone", 3), ("block", 3)), Pile(0, 4)));
            Assert.True(WoodPay.CanPay(C(("stone", 2), ("block", 3)), Pile(0, 4)));
        }

        [Fact]
        public void Nothing_stands_in_for_wood()
        {
            Assert.Equal("wood", WoodPay.FirstShort(C(("wood", 2)), Pile(9, 9, 1)));
            Assert.Equal(0, WoodPay.FromRefined(C(("wood", 2)), Pile(9, 9, 1), "wood"));
            Assert.Equal("2 wood", WoodPay.Words(C(("wood", 2)), Pile(9, 9, 1), Name));
        }

        [Fact]
        public void A_running_bill_counts_the_blocks_already_standing_in()
        {
            var spent = new Dictionary<string, double>();
            Assert.True(WoodPay.Add(spent, C(("stone", 3)), Pile(2, 2), out _));    // 2 stone and 1 block
            Assert.True(WoodPay.Add(spent, C(("stone", 3)), Pile(2, 2), out _));    // 6 stone: 2 stone and 2 blocks
            Assert.False(WoodPay.Add(spent, C(("stone", 1)), Pile(2, 2), out var missing));
            Assert.Equal("stone", missing);
            Assert.Equal(6, spent["stone"]);
        }
    }
}
