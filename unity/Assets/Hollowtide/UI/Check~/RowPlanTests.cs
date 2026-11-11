using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Drag to lay a row: the spots, the pile running out, and every dragged junction against the real
    // sim. The ghost asks the game about each spot before anything is laid; junctions touching do not
    // link, so laying them one by one must give the arrows the ghost showed while dragging.
    public class RowPlanTests
    {
        const float Tile = GameContent.TileSize;
        const float Two = 2f;   // the plain sums below step 2 m, a row of 2 by 2 towers
        static Vec2 T(int x, int y) => ForkGhostSimTests.T(x, y);

        [Fact]
        public void One_spot_per_tile()
        {
            Assert.Equal(new[] { (1f, 1f), (3f, 1f), (5f, 1f), (7f, 1f) }, RowPlan.Spots(1, 1, 7.2f, 1.4f, Two));
            Assert.Equal(new[] { (5f, 5f), (5f, 3f), (5f, 1f) }, RowPlan.Spots(5, 5, 5.5f, 1f, Two));
        }

        [Fact]
        public void The_row_follows_the_longer_side_and_a_click_is_one_spot()
        {
            Assert.All(RowPlan.Spots(0, 0, -6, 2, 1), s => Assert.Equal(0f, s.y));
            Assert.All(RowPlan.Spots(0, 0, 2, -6, 1), s => Assert.Equal(0f, s.x));
            Assert.Single(RowPlan.Spots(4, 4, 4, 4, 1));
            Assert.Single(RowPlan.Spots(4, 4, 4.9f, 4, 2));
            Assert.Equal(RowPlan.MaxSpots, RowPlan.Spots(0, 0, 500, 0, 1).Count);
        }

        [Fact]
        public void A_click_off_centre_stays_one_spot_and_a_drag_moves_with_the_snap()
        {
            // The press at 7.6 lands on the tile centred on 7.
            Assert.Equal(new[] { (7f, 5f) }, RowPlan.Dragged(7, 5, 7.6f, 5, 7.6f, 5, Two));
            Assert.Equal(new[] { (7f, 5f), (7f, 7f), (7f, 9f) }, RowPlan.Dragged(7, 5, 7.6f, 5, 7.6f, 9, Two));
        }

        [Fact]
        public void The_pile_runs_out_part_way_and_the_rest_is_skipped()
        {
            var cost = new Dictionary<string, int> { ["wood"] = 5, ["iron"] = 2 };
            var pile = new Dictionary<string, int> { ["wood"] = 100, ["iron"] = 5 };
            var spent = new Dictionary<string, int>();
            Assert.True(RowPlan.Pay(spent, cost, k => pile.TryGetValue(k, out var n) ? n : 0, out _));
            Assert.True(RowPlan.Pay(spent, cost, k => pile.TryGetValue(k, out var n) ? n : 0, out _));
            Assert.False(RowPlan.Pay(spent, cost, k => pile.TryGetValue(k, out var n) ? n : 0, out string missing));
            Assert.Equal("iron", missing);
            Assert.Equal(10, spent["wood"]);   // a skipped spot pays nothing
            Assert.Equal(4, spent["iron"]);
        }

        // Lays the spots in order, checking at each that the ghost's arrows are the sim's.
        static void Row_matches_the_sim(Hollowtide.Game.Sim sim, IList<(float x, float y)> spots)
        {
            // What the ghost has while dragging: the game's answers with nothing of the row laid.
            var own = spots.Select(s => ForkGhostSimTests.Plan(sim.Check(new PlaceBuilding("belt_junction", new Vec2(s.x, s.y), 0)))).ToList();
            for (int i = 0; i < spots.Count; i++)
            {
                var at = new Vec2(spots[i].x, spots[i].y);
                var ghost = own[i];
                var cmd = new PlaceBuilding("belt_junction", at, 0);
                var real = sim.Check(cmd);
                Assert.True(real.Ok, real.ToString());
                Assert.Equal(ForkGhostSimTests.Marks(GhostArrows.ForFork(ForkGhostSimTests.Plan(real))).Distinct(), ForkGhostSimTests.Marks(GhostArrows.ForFork(ghost)).Distinct());
                Assert.True(sim.Apply(cmd).Ok);
                sim.Tick();
            }
        }

        [Fact]
        public void A_row_from_a_belt_shows_what_the_sim_links()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { T(-31, 1), T(-26, 1) })).Ok);
            var a = T(-29, 1); var b = T(-29, 5);
            Row_matches_the_sim(sim, RowPlan.Spots(a.x, a.y, b.x, b.y, Tile));
        }

        [Fact]
        public void A_row_on_empty_ground_links_nothing_along_itself()
        {
            var a = T(-29, 7); var b = T(-25, 7);
            Row_matches_the_sim(ForkGhostSimTests.Rich(), RowPlan.Spots(a.x, a.y, b.x, b.y, Tile));
        }

        [Fact]
        public void A_tower_row_one_per_footprint_all_fits()
        {
            // The first clear stretch of ground on the map: the row of 2 by 2 towers, stepping one
            // footprint as the placement tool does, must fit where one tower would.
            var sim = ForkGhostSimTests.Rich();
            float step = 2 * Tile;
            for (int y = -39; y <= 39; y += 2)
                for (int x = -39; x <= 31; x += 2)
                {
                    var spots = RowPlan.Spots(x, y, x + 4 * step, y, step);
                    if (!spots.All(s => sim.Check(new PlaceBuilding("arrow_tower", new Vec2(s.x, s.y), 0)).Ok)) continue;
                    Assert.Equal(5, spots.Count);
                    foreach (var (sx, sy) in spots)
                    {
                        var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(sx, sy), 0));
                        Assert.True(r.Ok, r.ToString());
                    }
                    return;
                }
            Assert.Fail("no clear ground found");
        }
    }
}
