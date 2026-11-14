using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, Yassine's 22:23 valley game: his stone wall on the low ground ended at the foot of a cliff and he feared "otherwise we can pass".
    // Content's test-cliff-ramp map: a plateau north of y 0 (rift at (0, 25)), its one ramp at x -3..3, the fire south at (0, -20). A box of
    // stone walls on the low ground round the ramp's foot, its two sides ending at the cliff foot (y 0), the way he built it.
    public class CliffWallTests
    {
        readonly ITestOutputHelper output;
        public CliffWallTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Box(float sideTop, out HashSet<int> box)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugSetPhase("night"));
            foreach (var item in new[] { "block", "plank", "stone", "wood" }) sim.Apply(new DebugGive(item, 2000));
            var before = new HashSet<int>(Ids(sim));
            foreach (var (a, b) in new[] { (new Vec2(-8, sideTop), new Vec2(-8, -14)), (new Vec2(-8, -14), new Vec2(8, -14)), (new Vec2(8, -14), new Vec2(8, sideTop)) })
            {
                var r = sim.Apply(new PlaceWall(a, b, "stone"));
                Assert.True(r.Ok, $"wall {a} to {b}: {r.Reason}");
            }
            G.Run(sim, 20 * 10);                                                                     // the walls rise
            box = new HashSet<int>(Ids(sim).Where(id => !before.Contains(id)));
            Assert.NotEmpty(box);
            return sim;
        }

        static IEnumerable<int> Ids(Hollowtide.Game.Sim sim)
        {
            var b = sim.World.Walls;
            for (int s = 0; s < b.High; s++) if (b.IsAlive(s)) yield return b.Items[s].Id;
        }

        /// <summary>
        /// Walkers break what they meet (World's field gives a wall no cost), so whether a wall line SEALS is read on the field one's own units
        /// use, where a wall is solid: from the fire, can the top of the ramp be reached without going through a wall? Same steps, cliffs and
        /// no corner cutting as the walkers' field.
        /// </summary>
        static bool RampTopReached(Hollowtide.Game.Sim sim)
        {
            var g = sim.World.Grid;
            var field = new FlowField(g);
            field.BuildForUnits(g.CellOf(new Vec2(12.5f, -18.5f)), false);
            return field.Distance[g.CellOf(new Vec2(0.5f, 12.5f))] != FlowField.Unreachable;
        }

        [Fact]
        public void A_wall_ending_at_the_foot_of_a_cliff_seals_against_it()
        {
            var sim = Box(0, out _);
            Assert.False(RampTopReached(sim), "a way round the box: past a side's end at the cliff");
        }

        [Fact]
        public void A_wall_stopping_one_tile_short_of_the_cliff_leaves_a_way_past()
        {
            // The control: the same box with its sides one tile short of the cliff foot. The test above would catch a gap.
            var open = Box(0, out var box);
            foreach (int id in box) open.Apply(new Remove(id));
            G.Run(open, 20);
            Assert.True(RampTopReached(open), "no walls at all: the ramp is the way up");
            var sim = Box(-1, out _);
            Assert.True(RampTopReached(sim), "a one tile gap at the cliff foot");
        }
    }
}
