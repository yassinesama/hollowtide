using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // From the sieve of Yassine's plays: a refused belt must show its tile, and the admin panel must
    // offer only the units this run has.
    public class SieveTests
    {
        [Fact]
        public void Walk_gives_each_tile_once_round_a_corner()
        {
            var tiles = TilePlan.Walk(new List<(float x, float y)> { (1, 1), (5, 1), (5, 5) }, 2f);
            Assert.Equal(new (float, float)[] { (1, 1), (3, 1), (5, 1), (5, 3), (5, 5) }, tiles);
        }

        [Fact]
        public void A_belt_in_the_middle_is_the_crossing_even_with_one_at_the_end()
        {
            Assert.Equal(2, TilePlan.Crossing(5, i => i == 2 || i == 4));
        }

        [Fact]
        public void With_a_clear_middle_the_far_end_then_the_start_is_the_crossing()
        {
            Assert.Equal(4, TilePlan.Crossing(5, i => i == 0 || i == 4));
            Assert.Equal(0, TilePlan.Crossing(5, i => i == 0));
        }

        [Fact]
        public void No_belt_on_the_line_marks_nothing()
        {
            Assert.Equal(-1, TilePlan.Crossing(5, i => false));
            Assert.Equal(-1, TilePlan.Crossing(0, i => true));
        }

        [Fact]
        public void A_ring_0_run_on_a_bigger_map_has_no_knight()
        {
            Assert.False(RunRing.HasUnit(2, 3, new[] { 0, 0, 0 }));
        }

        [Fact]
        public void A_ring_2_run_has_it_and_not_the_ring_3_unit()
        {
            var rings = new[] { 0, 1, 2 };
            Assert.True(RunRing.HasUnit(2, 3, rings));
            Assert.False(RunRing.HasUnit(3, 3, rings));
        }

        [Fact]
        public void The_same_piece_right_after_is_one_click()
        {
            Assert.True(TilePlan.SameClick(1, 1, 2, 10f, 1, 1, 2, 10.1f));
        }

        [Fact]
        public void A_later_try_or_another_piece_goes_through()
        {
            Assert.False(TilePlan.SameClick(1, 1, 2, 10f, 1, 1, 2, 11.2f));   // Yassine trying again a second later
            Assert.False(TilePlan.SameClick(1, 1, 2, 10f, 3, 1, 2, 10.1f));   // the next tile
            Assert.False(TilePlan.SameClick(1, 1, 2, 10f, 1, 1, 3, 10.1f));   // the same tile, turned
        }

        [Fact]
        public void A_gate_takes_the_wall_edge_next_to_the_cursor()
        {
            var edges = new List<(float, float, float, float)> { (0, 0, 2, 0), (2, 0, 2, 2) };
            Assert.Equal(0, TilePlan.EdgeUnder(1, 0.4f, edges, 0.7f));
            Assert.Equal(1, TilePlan.EdgeUnder(1.6f, 1.5f, edges, 0.7f));
        }

        [Fact]
        public void A_gate_far_from_any_wall_takes_no_edge()
        {
            var edges = new List<(float, float, float, float)> { (0, 0, 2, 0) };
            Assert.Equal(-1, TilePlan.EdgeUnder(1, 1f, edges, 0.7f));
        }

        [Fact]
        public void Before_the_run_loads_only_the_map_ring_counts()
        {
            Assert.True(RunRing.HasUnit(2, 3, new int[0]));
            Assert.False(RunRing.HasUnit(2, 1, new int[0]));
        }
    }
}
