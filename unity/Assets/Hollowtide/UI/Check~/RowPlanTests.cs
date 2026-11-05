using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Drag to lay a row: the spots, the pile running out, and every dragged fork against the real
    // sim. The ghost asks the game about each spot before anything is laid and adds the link to the
    // row's last fork; laying the forks one by one must then give the arrows the ghost promised.
    public class RowPlanTests
    {
        [Fact]
        public void Forks_every_metre_towers_every_two()
        {
            Assert.Equal(new[] { (0f, 0f), (1f, 0f), (2f, 0f), (3f, 0f) }, RowPlan.Spots(0, 0, 3.2f, 0.4f, RowPlan.ForkStep));
            Assert.Equal(new[] { (5f, 5f), (5f, 3f), (5f, 1f) }, RowPlan.Spots(5, 5, 5.5f, 1f, RowPlan.TowerStep));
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
        public void A_click_off_a_socket_stays_one_spot_and_a_drag_moves_with_the_snap()
        {
            // The click at 7.1 snaps to the socket at 8 (the Mac shot read "2 belt forks").
            Assert.Equal(new[] { (8f, 5f) }, RowPlan.Dragged(8, 5, 7.1f, 5, 7.1f, 5, RowPlan.ForkStep));
            Assert.Equal(new[] { (8f, 5f), (8f, 6f), (8f, 7f) }, RowPlan.Dragged(8, 5, 7.1f, 5, 7.1f, 7, RowPlan.ForkStep));
        }

        [Fact]
        public void The_pile_runs_out_part_way_and_the_rest_is_skipped()
        {
            var cost = new Dictionary<string, int> { ["wood"] = 5, ["iron"] = 2 };
            var pile = new Dictionary<string, int> { ["wood"] = 100, ["iron"] = 5 };
            var spent = new Dictionary<string, int>();
            Assert.True(RowPlan.Pay(spent, cost, k => pile[k], out _));
            Assert.True(RowPlan.Pay(spent, cost, k => pile[k], out _));
            Assert.False(RowPlan.Pay(spent, cost, k => pile[k], out string missing));
            Assert.Equal("iron", missing);
            Assert.Equal(10, spent["wood"]);   // a skipped spot pays nothing
            Assert.Equal(4, spent["iron"]);
        }

        // Lays the spots in order, checking at each that the ghost's arrows are the sim's.
        static void Row_matches_the_sim(Hollowtide.Game.Sim sim, IList<(float x, float y)> spots)
        {
            // What the ghost has while dragging: the game's answers with nothing of the row laid.
            var own = spots.Select(s => ForkGhostSimTests.Plan(sim.Check(new PlaceSplitter(new Vec2(s.x, s.y), 0)))).ToList();
            bool fed = false;
            for (int i = 0; i < spots.Count; i++)
            {
                var at = new Vec2(spots[i].x, spots[i].y);
                int side = i == 0 ? -1 : RowPlan.SideToward(at.x, at.y, spots[i - 1].x, spots[i - 1].y);
                var ghost = RowPlan.ForkInRow(own[i], side, fed, out fed);
                var cmd = new PlaceSplitter(at, 0);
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
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-30, 0), new Vec2(-22, 0) })).Ok);
            Row_matches_the_sim(sim, RowPlan.Spots(-26, 0, -26, 6, RowPlan.ForkStep));
        }

        [Fact]
        public void A_row_on_empty_ground_links_along_itself()
        {
            Row_matches_the_sim(ForkGhostSimTests.Rich(), RowPlan.Spots(-26, 6, -20, 6, RowPlan.ForkStep));
        }

        [Fact]
        public void A_tower_row_every_two_metres_all_fits()
        {
            // The first clear stretch of ground on the map: the row must fit where one tower would.
            var sim = ForkGhostSimTests.Rich();
            for (int y = -40; y <= 40; y += 2)
                for (int x = -40; x <= 30; x += 2)
                {
                    var spots = RowPlan.Spots(x, y, x + 8, y, RowPlan.TowerStep);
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
