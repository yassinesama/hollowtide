#nullable enable
using Hollowtide.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>FTT-440 (cover-fight): ClipSegment, the part of a line inside a box, as distances from its start (the rule behind what a wall line touches).</summary>
    public class WallClipTests
    {
        static readonly Vec2 Min = new Vec2(0, 0), Max = new Vec2(10, 10);

        [Fact]
        public void A_line_through_the_box_is_cut_at_both_sides()
        {
            Assert.True(World.ClipSegment(new Vec2(-5, 5), new Vec2(15, 5), Min, Max, out float t0, out float t1));
            Assert.Equal(5f, t0, 3);
            Assert.Equal(15f, t1, 3);
        }

        [Fact]
        public void A_line_that_stops_short_of_the_box_misses_it()
        {
            Assert.False(World.ClipSegment(new Vec2(-5, 5), new Vec2(-1, 5), Min, Max, out _, out _));
        }

        [Fact]
        public void A_line_running_beside_the_box_misses_it()
        {
            Assert.False(World.ClipSegment(new Vec2(-5, 15), new Vec2(15, 15), Min, Max, out _, out _));
        }

        [Fact]
        public void A_straight_up_line_inside_the_box_sides_is_cut_at_the_top_and_bottom()
        {
            Assert.True(World.ClipSegment(new Vec2(5, -5), new Vec2(5, 15), Min, Max, out float t0, out float t1));
            Assert.Equal(5f, t0, 3);
            Assert.Equal(15f, t1, 3);
        }

        [Fact]
        public void A_line_wholly_inside_the_box_is_kept_whole()
        {
            Assert.True(World.ClipSegment(new Vec2(2, 2), new Vec2(4, 2), Min, Max, out float t0, out float t1));
            Assert.Equal(0f, t0, 3);
            Assert.Equal(2f, t1, 3);
        }
    }
}
