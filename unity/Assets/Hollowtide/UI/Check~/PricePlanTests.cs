using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class PricePlanTests
    {
        static System.Func<string, int> Pile(Dictionary<string, int> p) => k => p.TryGetValue(k, out var n) ? n : 0;

        [Fact]
        public void Every_item_shows_have_and_need_and_whether_it_is_enough()
        {
            var rows = PricePlan.Rows(new Dictionary<string, int> { ["block"] = 50, ["plank"] = 30 }, Pile(new Dictionary<string, int> { ["block"] = 12, ["plank"] = 40 }));
            Assert.Equal(2, rows.Count);
            Assert.Equal(("block", 12, 50, false), (rows[0].item, rows[0].have, rows[0].need, rows[0].enough));
            Assert.Equal(("plank", 40, 30, true), (rows[1].item, rows[1].have, rows[1].need, rows[1].enough));
        }

        [Fact]
        public void The_missing_amounts_are_spelled_once() =>
            Assert.Equal("Missing 38 blocks", PricePlan.Missing(new Dictionary<string, int> { ["block"] = 50, ["plank"] = 30 }, Pile(new Dictionary<string, int> { ["block"] = 12, ["plank"] = 40 }), k => k == "block" ? "Block" : "Plank"));

        [Fact]
        public void Nothing_missing_is_null() =>
            Assert.Null(PricePlan.Missing(new Dictionary<string, int> { ["plank"] = 3 }, Pile(new Dictionary<string, int> { ["plank"] = 3 }), null));

        [Fact]
        public void A_base_level_lock_says_the_level() => Assert.Equal("Needs base level 2", PricePlan.Button("Reinforce to stone", false, "locked_2", "Missing 3 blocks", "x"));

        [Fact]
        public void Not_enough_says_what_is_missing() => Assert.Equal("Missing 3 blocks", PricePlan.Button("Reinforce to stone", false, "not_enough", "Missing 3 blocks", "Not enough"));

        [Fact]
        public void When_it_can_be_done_the_button_says_the_action() => Assert.Equal("Reinforce to stone", PricePlan.Button("Reinforce to stone", true, null, null, null));
    }
}
