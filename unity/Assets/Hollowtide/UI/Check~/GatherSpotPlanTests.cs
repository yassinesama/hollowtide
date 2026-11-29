using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Card gather-place-help: while a lumber camp or a mine is being placed, the lit spots round the pointer are exactly the spots the
    // rules' own place check accepts in that window, none more and none missing, on the real rules and a real map.
    public class GatherSpotPlanTests
    {
        [Theory]
        [InlineData("lumber_camp")]
        [InlineData("mine")]
        public void The_lit_spots_are_exactly_the_ones_the_rules_accept(string kind)
        {
            var sim = ForkGhostSimTests.Rich();
            var w = sim.World;
            int k = w.Tables.FindBuilding(kind);
            Assert.True(k >= 0, kind);
            var row = w.Tables.Buildings[k];
            float tile = GameContent.TileSize, size = w.FootHalf(k, 0).x * 2f;   // metres, as the ghost's Row.size
            var nodes = new List<Vec2>();
            for (int s = 0; s < w.Nodes.High; s++)
            {
                if (!w.Nodes.IsAlive(s)) continue;
                var n = w.Nodes.Get(s);
                if (n.Kind >= 0 && row.Works(n.Kind)) nodes.Add(n.Pos);
            }
            Assert.NotEmpty(nodes);
            bool Ok(float x, float y) => sim.Check(new PlaceBuilding(kind, new Vec2(x, y), 0)).Ok;

            // The pointer on a few nodes of the kind it works: each window must match the rules spot for spot, and at least one must
            // hold both yes and no spots (so the test is not passing on an all-green or all-red window).
            int mixed = 0, all = (2 * GatherSpotPlan.Around + 1) * (2 * GatherSpotPlan.Around + 1);
            foreach (var n in nodes.Take(4))
            {
                var p = sim.SnapBuilding(n, size);
                var lit = GatherSpotPlan.Spots(GatherSpotPlan.Candidates(p.x, p.y, tile), (x, y) => Ok(x, y)).OrderBy(c => c.y).ThenBy(c => c.x).ToList();
                var rules = new List<(float x, float y)>();
                for (int j = -GatherSpotPlan.Around; j <= GatherSpotPlan.Around; j++)
                    for (int i = -GatherSpotPlan.Around; i <= GatherSpotPlan.Around; i++)
                        if (Ok(p.x + i * tile, p.y + j * tile)) rules.Add((p.x + i * tile, p.y + j * tile));
                rules = rules.OrderBy(c => c.y).ThenBy(c => c.x).ToList();
                Assert.Equal(rules, lit);
                if (rules.Count > 0 && rules.Count < all) mixed++;
            }
            Assert.True(mixed > 0, "no window round a " + kind + " node held both yes and no spots");
        }

        [Fact]
        public void A_spot_with_no_answer_yet_is_not_lit()
        {
            var c = new List<(float x, float y)> { (0f, 0f), (1f, 0f), (2f, 0f) };
            var lit = GatherSpotPlan.Spots(c, (x, y) => x == 0f ? true : x == 1f ? (bool?)null : false);
            Assert.Equal(new List<(float x, float y)> { (0f, 0f) }, lit);
        }

        [Fact]
        public void The_window_is_whole_tiles_round_the_pointer()
        {
            var c = GatherSpotPlan.Candidates(10.5f, 20.5f, 1f);
            Assert.Equal((2 * GatherSpotPlan.Around + 1) * (2 * GatherSpotPlan.Around + 1), c.Count);
            Assert.Contains((10.5f, 20.5f), c);
            Assert.Contains((6.5f, 16.5f), c);
            Assert.Contains((14.5f, 24.5f), c);
        }
    }
}
