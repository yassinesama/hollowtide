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

        // ----- corners plus one live leg (13 Nov, Yassine: following every tile overfit) -----
        static List<(int x, int y)> Sketch(params (int x, int y)[] pointer)
        {
            var sk = new PathPlan.Sketch(0, 0);
            foreach (var p in pointer) sk.Move(p.x, p.y);
            return sk.Points();
        }

        [Fact]
        public void A_belt_one_turn_away_is_reached_not_left_beside()
        {
            // 14 Nov, his lumber camp: one tile west, then the pointer on a belt one tile south. The sketch alone keeps a stub.
            var sk = new PathPlan.Sketch(0, 0);
            sk.Move(-1, 0); sk.Move(-1, -1);
            var cells = sk.Cells();
            Assert.Equal(new[] { (0, 0), (-1, 0) }, PathPlan.Corners(cells));
            Assert.True(PathPlan.ReachBelt(cells, (-1, -1)));
            Assert.Equal(new[] { (0, 0), (-1, 0), (-1, -1) }, PathPlan.Corners(cells));
            // Already on the path, or too far: untouched.
            Assert.False(PathPlan.ReachBelt(cells, (0, 0)));
            Assert.False(PathPlan.ReachBelt(cells, (-1, -5)));
            // Two steps off the end of a straight run: on the way it was going first, then the turn.
            var run = new List<(int x, int y)> { (0, 0), (1, 0), (2, 0) };
            Assert.True(PathPlan.ReachBelt(run, (3, 1)));
            Assert.Equal(new[] { (0, 0), (3, 0), (3, 1) }, PathPlan.Corners(run));
        }

        [Fact]
        public void One_tile_out_of_a_building_then_a_turn_is_an_L()
        {
            // 14 Nov, his unloader: pressed on it at (0,0), out one tile down to (0,-1), then west along y -1.
            var sk = PathPlan.Sketch.OutOf((0, 0), (0, -1));
            sk.Move(-1, -1); sk.Move(-2, -1); sk.Move(-3, -1);
            Assert.Equal(new[] { (0, 0), (0, -1), (-3, -1) }, sk.Points());
            // Only one tile west: still an L, not a stub.
            var one = PathPlan.Sketch.OutOf((0, 0), (0, -1));
            one.Move(-1, -1);
            Assert.Equal(new[] { (0, 0), (0, -1), (-1, -1) }, one.Points());
            // A fast pointer that left the building two tiles away from the last tile on it starts beside the exit.
            var fast = PathPlan.Sketch.OutOf((1, 0), (-1, 0));
            Assert.Equal(new[] { (0, 0), (-1, 0) }, fast.Points());
        }

        [Fact]
        public void Near_something_a_one_tile_step_is_a_turn_and_the_zigzag_keeps_going()
        {
            var sk = new PathPlan.Sketch(0, 0);
            sk.Move(0, 1, true); sk.Move(1, 1, true);
            Assert.True(sk.Zigzag);
            sk.Move(1, 2); sk.Move(0, 2);   // no longer near anything: still precise, he is zigzagging
            Assert.Equal(new[] { (0, 0), (0, 1), (1, 1), (1, 2), (0, 2) }, sk.Points());
            // In open ground the same one tile steps are a wobble.
            var open = new PathPlan.Sketch(0, 0);
            open.Move(0, 1); open.Move(1, 1); open.Move(1, 2);
            Assert.False(open.Zigzag);
            Assert.Equal(new[] { (0, 0), (0, 2) }, open.Points());
        }

        [Fact]
        public void A_wobbly_straight_drag_is_straight() =>
            Assert.Equal(new[] { (0, 0), (6, 0) }, Sketch((1, 0), (2, 1), (3, 0), (4, 1), (5, 0), (6, 1)));

        [Fact]
        public void A_clear_turn_makes_an_L() =>
            Assert.Equal(new[] { (0, 0), (4, 0), (4, 3) }, Sketch((1, 0), (2, 0), (3, 0), (4, 0), (4, 1), (4, 2), (4, 3)));

        [Fact]
        public void Two_clear_turns_make_an_S() =>
            Assert.Equal(new[] { (0, 0), (3, 0), (3, 3), (6, 3) }, Sketch((1, 0), (2, 0), (3, 0), (3, 1), (3, 2), (3, 3), (4, 3), (5, 3), (6, 3)));

        [Fact]
        public void Out_six_back_three_is_three() =>
            Assert.Equal(new[] { (0, 0), (3, 0) }, Sketch((1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0), (5, 0), (4, 0), (3, 0)));

        [Fact]
        public void Back_behind_the_corner_undoes_the_turn() =>
            Assert.Equal(new[] { (0, 0), (4, 0) }, Sketch((1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (5, 1), (5, 2), (5, 3), (5, 2), (5, 1), (4, 1)));

        [Fact]
        public void A_zigzag_of_one_tile_steps_is_straight() =>
            Assert.Equal(new[] { (0, 0), (4, 0) }, Sketch((1, 0), (1, 1), (2, 1), (2, 0), (3, 0), (3, 1), (4, 1), (4, 0)));

        [Fact]
        public void Landing_on_an_earlier_leg_cuts_the_path_back_there() =>
            Assert.Equal(new[] { (0, 0), (2, 0) }, Sketch((1, 0), (2, 0), (3, 0), (4, 0), (4, 1), (4, 2), (4, 3), (3, 3), (2, 3), (1, 3), (1, 2), (1, 1), (2, 0)));

        // Right click bend points are hard corners: a one tile step a drag alone would call a wobble stays.
        [Fact]
        public void Right_click_bends_keep_a_one_tile_step()
        {
            var sk = new PathPlan.Sketch(0, 0);
            foreach (var p in new[] { (1, 0), (2, 0), (3, 0), (4, 0) }) sk.Move(p.Item1, p.Item2);
            sk.Hard(4, 0);
            sk.Move(4, 1);
            sk.Hard(4, 1);
            sk.Move(5, 1); sk.Move(6, 1);
            Assert.Equal(new[] { (0, 0), (4, 0), (4, 1), (6, 1) }, sk.Points());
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
