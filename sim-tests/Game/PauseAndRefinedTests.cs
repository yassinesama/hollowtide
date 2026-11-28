using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "Pausing a building, and refined pays double", 11 Nov 2026.
    public class PauseAndRefinedTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public PauseAndRefinedTests() => Fixtures.UsePlanks();

        static Hollowtide.Game.Sim New()
        {
            var sim = G.New(o: TestGame.Options(so => so.Rules = World.RulesTowerSideTake));   // rules 23 and before: from 24 a plank no longer pays for wood
            sim.Apply(new DebugBuildRadius(0));
            return sim;
        }

        static void Pile(Hollowtide.Game.Sim sim, string item, int count)
        {
            sim.Apply(new DebugGive(item, -100000));
            if (count > 0) sim.Apply(new DebugGive(item, count));
        }

        [Fact]
        public void A_paused_sawmill_finishes_its_batch_then_starts_none_and_takes_nothing_until_resumed()
        {
            var sim = New();
            Pile(sim, "wood", 200);
            var r = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(new Vec2(8, 8), 3), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(r.Id, 1f);
            sim.World.Buildings.TryResolve(r.Id, out int s);
            ref var b = ref sim.World.Buildings.items[s];
            G.Run(sim, 2);
            Assert.True(b.Recipe >= 0, "a batch under way");
            Assert.True(sim.Apply(new SetPaused(r.Id, true)).Ok);
            Assert.True(sim.State.Buildings.Items[s].Paused);
            int made = G.Run(sim, 20 * 3).Count(e => e.Type == CoreEvents.ItemProduced && e.Id == r.Id);
            Assert.Equal(1, made);                                                              // the batch under way finished
            int stock = b.StockTotal;
            Assert.DoesNotContain(G.Run(sim, 20 * 6), e => e.Type == CoreEvents.ItemProduced && e.Id == r.Id);
            Assert.Equal(StallReason.Paused, b.Stall);
            Assert.Equal(stock, b.StockTotal);
            Assert.False(sim.World.Accepts(b, sim.State.ItemIndex("wood")));                    // its belt backs up
            Assert.Equal(BuildingLight.Amber, sim.World.LightOfId(r.Id, out var why));
            Assert.Equal(LightReason.Paused, why);
            Assert.True(sim.Apply(new SetPaused(r.Id, false)).Ok);
            sim.World.FillTower(r.Id, 1f);                                                      // its first fill went into the batch
            Assert.Contains(G.Run(sim, 20 * 4), e => e.Type == CoreEvents.ItemProduced && e.Id == r.Id);
        }

        [Fact]
        public void Only_a_producing_building_can_be_paused()
        {
            var sim = New();
            Pile(sim, "wood", 200);
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(8, -8), 2), 0));
            Assert.True(t.Ok, t.ToString());
            Assert.Equal(Reasons.CannotPause, sim.Apply(new SetPaused(t.Id, true)).Reason);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new SetPaused(12345, true)).Reason);
        }

        [Fact]
        public void A_plank_pays_two_wood_after_the_wood_rounding_up_and_only_when_both_together_fall_short()
        {
            var sim = New();
            var spot = sim.SnapBuilding(new Vec2(8, -8), 2);                                    // an arrow tower asks for 10 wood
            Pile(sim, "wood", 4); Pile(sim, "plank", 3);
            var check = sim.Check(new PlaceBuilding("arrow_tower", spot, 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(4, check.Pays["wood"]);                                                // the wood first
            Assert.Equal(3, check.Pays["plank"]);                                               // 6 short: 3 planks
            var built = sim.Apply(new PlaceBuilding("arrow_tower", spot, 0));
            Assert.True(built.Ok);
            Assert.Equal(0, sim.World.PileOf(sim.State.ItemIndex("wood")));
            Assert.Equal(0, sim.World.PileOf(sim.State.ItemIndex("plank")));

            Pile(sim, "wood", 3); Pile(sim, "plank", 4);                                        // 7 short: 4 planks, half a plank lost
            var odd = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(-8, -8), 2), 0));
            Assert.True(odd.Ok, odd.ToString());
            Assert.Equal(0, sim.World.PileOf(sim.State.ItemIndex("plank")));

            Pile(sim, "wood", 4); Pile(sim, "plank", 2);                                        // 4 + 2 x 2 = 8: short
            Assert.Equal("not_enough_wood", sim.Check(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(-8, 8), 2), 0)).Reason);
        }

        [Fact]
        public void Planks_a_cost_asks_for_by_name_are_kept_for_it_and_a_refund_gives_the_planks_back_first()
        {
            var sim = New();
            var w = sim.World;
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            var both = new Cost(new[] { wood, plank }, new[] { 6, 3 });
            Pile(sim, "wood", 2); Pile(sim, "plank", 4);                                        // 3 planks are its own: 1 spare pays 2 of the 4 wood short
            Assert.Equal("not_enough_wood", w.MissingReason(both));
            Pile(sim, "plank", 5);                                                              // 2 spare pay the 4 short
            Assert.Null(w.MissingReason(both));
            w.Pay(both, 1f, 777);
            Assert.Equal(0, w.PileOf(wood));
            Assert.Equal(0, w.PileOf(plank));
            Assert.Equal(2, w.RefinedPaidFor(777, wood));
            w.Refund(both, 1f, 777);
            Assert.Equal(5, w.PileOf(plank));                                                   // its 3 and the 2 that stood in
            Assert.Equal(2, w.PileOf(wood));                                                    // 6 wood back: 2 planks worth 4, then 2 wood
        }

        [Fact]
        public void A_block_pays_two_stone_the_same_way()
        {
            var sim = New();
            var w = sim.World;
            int stone = sim.State.ItemIndex("stone"), block = sim.State.ItemIndex("block");
            var c = new Cost(new[] { stone }, new[] { 9 });
            Pile(sim, "stone", 4); Pile(sim, "block", 3);
            Assert.Null(w.MissingReason(c));
            w.Pay(c, 1f, 55);
            Assert.Equal(0, w.PileOf(stone));
            Assert.Equal(0, w.PileOf(block));                                                   // 5 short: 3 blocks, half one lost
            Pile(sim, "stone", 4); Pile(sim, "block", 2);
            Assert.Equal("not_enough_stone", w.MissingReason(c));
        }
    }
}
