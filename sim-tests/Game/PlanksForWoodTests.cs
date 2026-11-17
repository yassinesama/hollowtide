using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Planks pay for wood (DESIGN.md, 8 Nov evening; 11 Nov "refined pays double": a plank pays two wood, rounded up); the pile pays wood first, then planks; a refund
    // gives back what was paid; not_enough_wood only when wood and planks together fall short.
    public class PlanksForWoodTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public PlanksForWoodTests() => Fixtures.UsePlanks();

        static Hollowtide.Game.Sim Sim(int wood, int planks)
        {
            // Rules 23 and before: from 24 (17 Nov, planks back as their own item) a plank no longer pays for wood (PlanksOwnTests).
            var sim = G.New(o: new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = World.RulesTowerSideTake }, tweak: gc =>
            {
                var t = gc.Tables;
                t.Buildings[t.FindBuilding("arrow_tower")].Cost = new Cost(new[] { t.Items.Find("wood") }, new[] { 10f });
            });
            foreach (var item in new[] { "wood", "plank" }) sim.Apply(new DebugGive(item, -sim.State.Pile[item]));
            sim.Apply(new DebugGive("wood", wood));
            sim.Apply(new DebugGive("plank", planks));
            return sim;
        }

        static int Pile(Hollowtide.Game.Sim sim, string item) => sim.State.Pile[item];

        [Fact]
        public void A_wood_cost_takes_the_wood_first_then_planks_and_the_check_says_so()
        {
            var sim = Sim(wood: 4, planks: 20);
            var at = new Vec2(6, -6);
            var check = sim.Check(new PlaceBuilding("arrow_tower", at, 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(4, check.Pays["wood"]);
            Assert.Equal(3, check.Pays["plank"]);                                              // 6 wood short: 3 planks
            var built = sim.Apply(new PlaceBuilding("arrow_tower", at, 0));
            Assert.True(built.Ok, built.ToString());
            Assert.Equal(0, Pile(sim, "wood"));
            Assert.Equal(17, Pile(sim, "plank"));
            Assert.Equal(3, sim.World.PlanksPaidFor(built.Id));
        }

        [Fact]
        public void Taking_it_down_gives_back_the_planks_it_took_and_the_wood()
        {
            var sim = Sim(wood: 4, planks: 20);
            var built = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new Remove(built.Id)).Ok);
            G.Run(sim, 20 * 10);
            Assert.Equal(4, Pile(sim, "wood"));
            Assert.Equal(20, Pile(sim, "plank"));
        }

        [Fact]
        public void Not_enough_wood_only_when_wood_and_planks_together_fall_short()
        {
            Assert.Equal("not_enough_wood", Sim(wood: 4, planks: 2).Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Reason);
            Assert.True(Sim(wood: 4, planks: 3).Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Ok);
            Assert.True(Sim(wood: 0, planks: 5).Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Ok);
        }

        [Fact]
        public void A_wall_line_says_how_much_of_its_wood_the_planks_will_pay()
        {
            var sim = Sim(wood: 4, planks: 100);
            var check = sim.Check(new PlaceWall(new Vec2(-4, -4), new Vec2(2, -4), "palisade"));
            Assert.True(check.Ok, check.ToString());
            Assert.True(check.Cost.ContainsKey("wood"), "a palisade costs wood");
            int wood = check.Cost["wood"];
            Assert.Equal(4, check.Pays["wood"]);
            Assert.Equal((wood - 4 + 1) / 2 + (check.Cost.TryGetValue("plank", out int own) ? own : 0), check.Pays["plank"]);
        }

        /// <summary>17 Nov, rules 24 (content 77b3db4: planks back, their own item in the fire's level 2 bill): a plank no longer pays for wood.</summary>
        [Theory]
        [InlineData(World.RulesTowerSideTake, true)]
        [InlineData(World.RulesNow, false)]
        public void From_rules_24_planks_no_longer_pay_for_wood(int rules, bool pays)
        {
            var sim = Sim(4, 10);
            sim.World.Rules = rules;
            var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.Equal(pays, r.Ok);
            if (!pays) Assert.Equal("not_enough_wood", r.Reason);
        }
    }
}
