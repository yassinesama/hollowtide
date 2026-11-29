#nullable enable
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Hollowtide.View;
using Xunit;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// FTT-499, rules 158: one item sent straight through a junction or an overflow moves at most the belt's step in any tick of the picture. Before
    /// 158 the router handed its lead to the out belt with its leftover step and the belt stepped it a whole step again in the same tick: 0.25 m
    /// in one tick, twice the speed, a hop on screen at every router.
    /// </summary>
    public class RouterGlideTests
    {
        /// <summary>The most one lone item moved in one tick, from a belt through the router in the middle of the line and on.</summary>
        static float MostStep(int rules, string router)
        {
            var sim = G.Rich(5, map: G.Treeless(), rules: rules);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(11, 2), G.T(11, 14) }));
            Assert.True(belt.Ok, belt.ToString());
            var put = sim.Apply(new PlaceBuilding(router, G.T(11, 8), 0));
            Assert.True(put.Ok, put.ToString());
            var w = sim.World;
            Assert.True(w.SeedBeltItem(w.BeltPieces.IdOf(w.BeltOn(w.Grid.CellOf(G.T(11, 2)))), sim.State.ItemIndex("wood"), 0f));
            var snap = new RenderSnapshot(Caps.Default(false));
            var filler = new SnapshotFiller(sim);
            float most = 0f; Vec2 last = default; bool have = false;
            for (int t = 0; t < 20 * 14; t++)
            {
                sim.Tick(); filler.Fill(snap);
                if (snap.BeltItemCount != 1) { have = false; continue; }
                var at = new Vec2(snap.ItemX[0], snap.ItemY[0]);
                if (have) most = System.MathF.Max(most, Vec2.Dist(at, last));
                last = at; have = true;
            }
            return most;
        }

        const float BeltStep = 2.5f / 20f;

        [Theory]
        [InlineData("belt_junction")]
        [InlineData("belt_overflow")]
        public void A_lone_item_never_moves_more_than_the_belt_step_through_a_router(string router)
        {
            Assert.InRange(MostStep(World.RulesHandoverWait, router), 0.05f, BeltStep + 0.002f);
        }

        [Fact]
        public void Before_rules_158_it_still_hopped_two_steps()
        {
            Assert.True(MostStep(World.RulesHandoverWait - 1, "belt_junction") > BeltStep * 1.5f, "the old rules hop is the red this test pins");
        }
    }
}
