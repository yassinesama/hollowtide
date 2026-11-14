using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // A belt follows the mouse (13 Nov, Yassine): the tiles the pointer crossed, bends where he bent, and only the
    // stretches the game refuses are rerouted.
    public class PathPlanTests
    {
        static List<(int x, int y)> Drag(params (int x, int y)[] pointer)
        {
            var cells = new List<(int x, int y)>();
            foreach (var p in pointer) PathPlan.Cross(cells, p.x, p.y);
            return cells;
        }

        [Fact]
        public void An_L_is_built_where_he_bent()
        {
            var cells = Drag((0, 0), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2));
            Assert.Equal(new[] { (0, 0), (3, 0), (3, 2) }, PathPlan.Corners(cells));
            Assert.False(PathPlan.IsFlick(cells));
        }

        [Fact]
        public void An_S_keeps_both_bends()
        {
            var cells = Drag((0, 0), (2, 0), (2, 2), (4, 2));
            Assert.Equal(new[] { (0, 0), (1, 0), (2, 0), (2, 1), (2, 2), (3, 2), (4, 2) }, cells);
            Assert.Equal(new[] { (0, 0), (2, 0), (2, 2), (4, 2) }, PathPlan.Corners(cells));
        }

        [Fact]
        public void A_fast_jump_fills_in_one_tile_at_a_time_and_moving_back_shortens()
        {
            Assert.Equal(new[] { (0, 0), (1, 0), (2, 0), (2, 1) }, Drag((0, 0), (2, 1)));
            Assert.Equal(new[] { (0, 0), (1, 0) }, Drag((0, 0), (3, 0), (1, 0)));
        }

        [Fact]
        public void A_straight_press_and_release_is_a_flick()
        {
            Assert.True(PathPlan.IsFlick(Drag((0, 0), (5, 0))));
            Assert.True(PathPlan.IsFlick(Drag((0, 0))));
        }

        [Fact]
        public void Only_the_blocked_tile_is_rerouted()
        {
            var cells = Drag((0, 0), (4, 0));
            var legs = PathPlan.Legs(cells, (x, y) => x == 2 && y == 0);
            Assert.Equal(3, legs.Count);
            Assert.False(legs[0].reroute); Assert.Equal(new[] { (0, 0), (1, 0) }, legs[0].cells);
            Assert.True(legs[1].reroute); Assert.Equal(new[] { (1, 0), (3, 0) }, legs[1].cells);
            Assert.False(legs[2].reroute); Assert.Equal(new[] { (3, 0), (4, 0) }, legs[2].cells);
        }

        [Fact]
        public void A_path_with_nothing_blocked_is_one_leg_as_drawn()
        {
            var cells = Drag((0, 0), (2, 0), (2, 2), (4, 2));
            var legs = PathPlan.Legs(cells, (x, y) => false);
            Assert.Single(legs);
            Assert.False(legs[0].reroute);
            Assert.Equal(cells, legs[0].cells);
        }
    }
}
