using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov, "Makers take in at the back and give out at the front": a sawmill row says "in": ["north"], "out": ["south"]; rotation
    // turns them clockwise. A sawmill (3 by 3) on tiles 6 to 8 by 5 to 7, centred on T(7, 6), on open ground east of the fire.
    public class MakerAxisTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public MakerAxisTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Mill(int rotation)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            int kind = sim.Content.Tables.FindBuilding("sawmill");
            var r = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(T(7, 6), sim.Content.Tables.Buildings[kind].Size), rotation));
            Assert.True(r.Ok, r.ToString());
            return sim;
        }

        [Fact]
        public void The_sawmill_row_reads_its_axis()
        {
            var k = Mill(0).Content.Tables.Buildings[Mill(0).Content.Tables.FindBuilding("sawmill")];
            Assert.Equal(Sides.North, k.InSides);
            Assert.Equal(Sides.South, k.OutSides);
        }

        [Fact]
        public void A_belt_into_the_side_or_out_of_the_back_is_refused()
        {
            var sim = Mill(0);
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6)))).Reason);    // into its west side
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(7, 0), T(7, 5)))).Reason);    // into its front
            Assert.Equal("no_output", sim.Check(new PlaceBelt(L(T(8, 6), T(12, 6)))).Reason);  // out of its east side
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 12), T(7, 7)))).Ok);                    // into its back
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 5), T(7, 0)))).Ok);                     // out of its front
        }

        [Fact]
        public void A_turned_sawmill_takes_on_its_turned_back()
        {
            var sim = Mill(90);                                                                 // back east, front west
            Assert.True(sim.Check(new PlaceBelt(L(T(12, 6), T(8, 6)))).Ok, "a feed from the east");
            Assert.True(sim.Check(new PlaceBelt(L(T(6, 6), T(2, 6)))).Ok, "a take to the west");
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(7, 12), T(7, 7)))).Reason);
        }

        [Fact]
        public void A_storehouse_still_takes_from_any_side()
        {
            var k = Mill(0).Content.Tables.Buildings[Mill(0).Content.Tables.FindBuilding("storehouse")];
            Assert.Equal(Sides.All, World.InSidesFor(k));
        }
    }
}
