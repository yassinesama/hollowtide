using Hollowtide.Core;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Card rotate-hint: while a building is being placed, "R to rotate" shows over its ghost only when turning it changes something.
    // The sides are the rules' own (World.InSidesFor, OutSidesFor, as the bridge hands them to the bar row), the key the key table's.
    public class RotateHintTests
    {
        static string LineFor(string kind, bool front = false)
        {
            var t = ForkGhostSimTests.Rich().World.Tables;
            int k = t.FindBuilding(kind);
            Assert.True(k >= 0, kind);
            var b = t.Buildings[k];
            return RotateHint.For(true, front, World.InSidesFor(b), World.OutSidesFor(b));
        }

        [Fact]
        public void A_maker_with_an_in_side_and_an_out_side_says_R_to_rotate() => Assert.Equal("{key:R} rotate", LineFor("sawmill"));

        [Fact]
        public void A_tower_open_on_every_side_says_nothing() => Assert.Null(LineFor("arrow_tower"));

        [Fact]
        public void A_piece_with_a_front_says_it() => Assert.Equal("{key:R} rotate", RotateHint.For(true, true, 15, 15));

        // FTT-529: the line is drawn as a keycap, the same piece the tutorial's lines make of {key:R}.
        [Fact]
        public void The_line_draws_the_R_keycap() => Assert.Contains(StepLinePlan.Pieces(LineFor("sawmill")), p => p.key && p.text == BarKeyMap.RotateKey);

        [Fact]
        public void A_line_tool_says_nothing_even_with_sides() => Assert.Null(RotateHint.For(false, true, 1, 4));

        [Fact]
        public void The_key_is_the_key_tables() => Assert.StartsWith("{" + StepLinePlan.KeyPrefix + BarKeyMap.RotateKey + "}", RotateHint.For(true, true, 0, 0));
    }
}
