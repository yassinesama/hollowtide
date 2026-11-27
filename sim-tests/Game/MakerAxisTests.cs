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

        static Hollowtide.Game.Sim Mill(int rotation, int rules = World.RulesNow)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map, rules: rules);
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
            var sim = Mill(0, World.RulesMakerSides - 1);   // before rules 78: the back only
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6)))).Reason);    // into its west side
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(7, 0), T(7, 5)))).Reason);    // into its front
            Assert.Equal("no_output", sim.Check(new PlaceBelt(L(T(8, 6), T(12, 6)))).Reason);  // out of its east side
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 12), T(7, 7)))).Ok);                    // into its back
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 5), T(7, 0)))).Ok);                     // out of its front
        }

        [Fact]
        public void A_turned_sawmill_takes_on_its_turned_back()
        {
            var sim = Mill(90, World.RulesMakerSides - 1);                                      // back east, front west
            Assert.True(sim.Check(new PlaceBelt(L(T(12, 6), T(8, 6)))).Ok, "a feed from the east");
            Assert.True(sim.Check(new PlaceBelt(L(T(6, 6), T(2, 6)))).Ok, "a take to the west");
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(7, 12), T(7, 7)))).Reason);
        }

        /// <summary>
        /// 19 Nov night, rules 78 (Yassine accepted design's pick, then "how about the refiners that need multiple inputs?"): one out side, the
        /// front; the other three all take. A belt into the front is refused "into_out_side"; one led out of a side that takes "out_of_in_side".
        /// </summary>
        [Fact]
        public void A_maker_takes_on_its_three_other_sides_and_refuses_its_front()
        {
            var sim = Mill(0, World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            Assert.True(sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6)))).Ok, "into its west side");
            Assert.True(sim.Check(new PlaceBelt(L(T(12, 6), T(8, 6)))).Ok, "into its east side");
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 12), T(7, 7)))).Ok, "into its back");
            Assert.Equal("into_out_side", sim.Check(new PlaceBelt(L(T(7, 0), T(7, 5)))).Reason);   // into its front
            Assert.Equal("out_of_in_side", sim.Check(new PlaceBelt(L(T(8, 6), T(12, 6)))).Reason); // out of its east side, which takes
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 5), T(7, 0)))).Ok);                         // out of its front
            Assert.Equal(Sides.All & ~Sides.South, sim.World.InSidesOf(sim.Content.Tables.FindBuilding("sawmill")));
        }

        /// <summary>Rules 78: a placed maker turns in place (MoveBuilding to its own spot, rotation plus 90): its front moves, its belts follow the new sides.</summary>
        [Fact]
        public void A_placed_maker_turns_in_place()
        {
            var sim = Mill(0, World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            int id = 0, mill = sim.Content.Tables.FindBuilding("sawmill");
            for (int b = 0; b < sim.World.Buildings.High; b++) if (sim.World.Buildings.IsAlive(b) && sim.World.Buildings.items[b].Kind == mill) id = sim.World.Buildings.items[b].Id;
            Assert.True(sim.World.Buildings.TryResolve(id, out int slot));
            var pos = sim.World.Buildings.items[slot].Pos;
            var r = sim.Apply(new MoveBuilding(id, pos, 90));
            Assert.True(r.Ok, r.ToString());
            Assert.True(sim.World.Buildings.TryResolve(id, out slot));
            Assert.Equal(90, sim.World.Buildings.items[slot].Rotation);
            Assert.Equal(pos, sim.World.Buildings.items[slot].Pos);
            Assert.Equal("into_out_side", sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6)))).Reason);   // its front is west now
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 0), T(7, 5)))).Ok, "the old front takes now");
        }

        [Fact]
        public void A_storehouse_still_takes_from_any_side()
        {
            var k = Mill(0).Content.Tables.Buildings[Mill(0).Content.Tables.FindBuilding("storehouse")];
            Assert.Equal(Sides.All, World.InSidesFor(k));
        }
    }
}
