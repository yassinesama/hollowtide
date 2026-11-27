#nullable enable
using System;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-346: a fishing hero stands on the bank and faces the water, not in the middle of the pond. A node kind whose row says
    /// "workFromEdge" is worked from the nearest walkable tile just outside its circle, the hero turned to its middle.
    /// </summary>
    public class HeroFishEdgeTests
    {
        readonly ITestOutputHelper output;
        public HeroFishEdgeTests(ITestOutputHelper o) { output = o; }

        static ContentSet BankContent()
        {
            var c = GarrisonFishTests.FedContent();
            c.Nodes["pond"]!["workFromEdge"] = true;
            return c;
        }

        /// <summary>Sends the hero to fish a pond at this offset from where he stands, then checks he works it from its bank, facing it.</summary>
        void FishesFromTheBank(Vec2 offset)
        {
            var sim = GarrisonTests.Game(2, BankContent());
            var w = sim.World;
            var centre = sim.State.Hero.Pos + offset;
            const float radius = 1.5f;
            int pond = w.AddNode(sim.Content.Tables.NodeKinds.Find("pond"), sim.State.ItemIndex("fish"), centre, radius, 100f, 1f);
            Assert.True(sim.Apply(new HeroGather(pond)).Ok);
            G.Run(sim, 20 * 10);
            var hero = sim.State.Hero;
            float dist = Vec2.Dist(hero.Pos, centre), toward = (centre - hero.Pos).AngleDegrees;
            float turn = Math.Abs(((hero.Facing - toward) % 360f + 540f) % 360f - 180f);
            output.WriteLine($"pond at {centre}: he stands at {hero.Pos}, {dist:0.00} m from its middle, facing {hero.Facing:0} (the pond is at {toward:0}), carrying {hero.StackCount}");
            Assert.True(dist >= radius, "he stands outside the pond");
            Assert.True(dist <= radius + w.Grid.CellSize + 0.5f, "on the tile at its edge");
            Assert.False(w.Grid.Solid(w.Grid.CellOf(hero.Pos), false));
            Assert.True(turn <= 10f, $"he faces the pond ({turn:0} degrees off)");
            Assert.True(hero.StackCount >= 1, "and he fishes");
        }

        [Fact]
        public void Sent_to_a_pond_across_the_field_the_hero_stops_on_its_bank_and_faces_the_water() => FishesFromTheBank(new Vec2(10, 3));

        [Fact]
        public void Standing_in_the_middle_of_the_pond_the_hero_steps_out_onto_the_bank_and_turns_to_the_water() => FishesFromTheBank(new Vec2(0.2f, 0.1f));
    }
}
