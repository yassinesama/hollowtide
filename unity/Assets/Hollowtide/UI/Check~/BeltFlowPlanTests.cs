using System.Collections.Generic;
using Xunit;
using P = Hollowtide.UI.BeltFlowPlan.Piece;

namespace Hollowtide.UI.Check
{
    public class BeltFlowPlanTests
    {
        // A straight belt of n pieces going east, 2 m each, from x 0.
        static List<P> East(int n, float y = 0) { var l = new List<P>(); for (int i = 0; i < n; i++) l.Add(new P(i * 2, y, i * 2 + 2, y)); return l; }

        [Fact]
        public void Nothing_is_under_a_pointer_far_from_every_belt() => Assert.Equal(-1, BeltFlowPlan.Under(East(5), 0, 30, 2));

        [Fact]
        public void The_piece_under_the_pointer_is_the_nearest_middle() => Assert.Equal(2, BeltFlowPlan.Under(East(5), 5.2f, 0.3f, 2));

        [Fact]
        public void The_line_runs_from_its_first_piece_to_its_last_whichever_piece_is_hovered()
        {
            var pieces = East(6);
            pieces.Reverse();   // order in the list does not matter
            var line = BeltFlowPlan.Line(pieces, 2);
            Assert.Equal(6, line.Count);
            Assert.Equal(0f, pieces[line[0]].fx);
            Assert.Equal(12f, pieces[line[5]].tx);
        }

        [Fact]
        public void Another_belt_beside_it_is_not_part_of_the_line()
        {
            var pieces = East(4); pieces.AddRange(East(4, 6));
            Assert.Equal(4, BeltFlowPlan.Line(pieces, 1).Count);
        }

        [Fact]
        public void A_long_line_gets_one_chevron_every_four_pieces() => Assert.Equal(new List<int> { 2, 6, 10 }, BeltFlowPlan.Marked(new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, 4));

        [Fact]
        public void A_short_line_gets_one_in_its_middle() => Assert.Equal(new List<int> { 1 }, BeltFlowPlan.Marked(new List<int> { 0, 1, 2 }, 4));

        [Fact]
        public void A_loop_ends() => Assert.Equal(4, BeltFlowPlan.Line(new List<P> { new P(0, 0, 2, 0), new P(2, 0, 2, 2), new P(2, 2, 0, 2), new P(0, 2, 0, 0) }, 0).Count);
    }
}
