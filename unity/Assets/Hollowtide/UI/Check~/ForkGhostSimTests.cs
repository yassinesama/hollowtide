using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The fork and merge ghost against the real sim, spot by spot: the arrows planned from the
    // game's Check answer must equal what the placed piece then does. Yassine's bug (4 Nov) was the
    // ghost showing something else than the placed fork, so nothing here uses hand written links.
    public class ForkGhostSimTests
    {
        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                return d.FullName;
            }
        }

        internal static Hollowtide.Game.Sim Rich()
        {
            string dir = Path.Combine(Repo, "content");
            var gc = GameContent.Build(ContentSet.FromDirectory(dir), 3, "desktop");
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(dir, "maps", "first.json")), gc, 1, new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone", "iron", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            sim.Apply(new DebugSetCoreLevel(5));   // these tests are about placing, not about what is unlocked
            return sim;
        }

        internal static List<PlanLink> Plan(Result r) => r.Links.Select(l => new PlanLink(l.Side, l.Out)).ToList();

        // "in 180": what a player reads from the arrows, colour left out.
        internal static IEnumerable<string> Marks(IEnumerable<GhostArrow> a) => a.Select(x => (x.inward ? "in " : "out ") + x.angle).OrderBy(x => x);

        // What really joins a tile after placing: each touching belt tile aimed at it comes in, any
        // other touching belt tile goes out.
        static List<string> BeltsAt(Hollowtide.Game.Sim sim, Vec2 p)
        {
            var seen = new List<string>();
            var w = sim.World;
            int cell = w.Grid.CellOf(p);
            for (int side = 0; side < 4; side++)
            {
                int n = w.Neighbour(cell, side);
                int o = n >= 0 ? w.TileOut(n) : -1;
                if (o >= 0) seen.Add((o == World.Opposite(side) ? "in " : "out ") + SideMath.SimToAngle(side));
            }
            seen.Sort(StringComparer.Ordinal);
            return seen;
        }

        [Theory]
        [InlineData(-21f, -31f)]   // a belt running west
        [InlineData(-31f, -21f)]   // a belt running east
        public void Fork_on_a_belt_shows_the_two_halves_the_placed_fork_cuts(float fromX, float toX)
        {
            var sim = Rich();
            var p = new Vec2(-27, 1);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(fromX, 1), new Vec2(toX, 1) })).Ok);
            var check = sim.Check(new PlaceSplitter(p, 0));
            Assert.True(check.Ok, check.ToString());
            var ghost = Marks(GhostArrows.ForFork(Plan(check))).ToList();
            Assert.Equal(2, ghost.Count);
            Assert.True(sim.Apply(new PlaceSplitter(p, 0)).Ok);
            Assert.Equal(BeltsAt(sim, p).OrderBy(x => x), ghost);
            // Before the game answers, the plan from the belt's direction shows the same two.
            Assert.Equal(ghost, Marks(GhostArrows.ForFork(null, toX < fromX ? 180 : 0)));
        }

        [Fact]
        public void Fork_on_a_straight_belt_shows_in_out_and_two_dim_sides()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-31, 1), new Vec2(-21, 1) })).Ok);   // runs east
            var arrows = GhostArrows.WithFreeSides(GhostArrows.ForFork(Plan(sim.Check(new PlaceSplitter(new Vec2(-27, 1), 0)))));
            Assert.Equal(new[] { "in 180", "out 0", "out 270", "out 90" }, Marks(arrows));
            Assert.Equal(new[] { 90, 270 }, arrows.Where(a => a.color == ArrowColor.Dim).Select(a => a.angle).OrderBy(x => x));
        }

        [Fact]
        public void A_dim_side_gives_way_to_what_takes_there()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-31, 1), 0)).Ok);
            var arrows = GhostArrows.WithFreeSides(GhostArrows.ForFork(Plan(sim.Check(new PlaceSplitter(new Vec2(-29, 1), 0)))));
            Assert.Equal(ArrowColor.Link, arrows.Single(a => a.angle == 180).color);
            Assert.Equal(3, arrows.Count(a => a.color == ArrowColor.Dim));
        }

        // The merge ghost reads these two: on a running belt R turns back with a word, off a belt nothing.
        [Fact]
        public void Merge_on_a_running_belt_says_when_it_turned_the_players_rotation()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-31, 1), new Vec2(-21, 1) })).Ok);   // runs east
            var fits = new List<int>();
            foreach (var rot in new[] { 0, 90, 180, 270 })
            {
                var r = sim.Check(new PlaceBuilding("belt_merge", new Vec2(-27, 1), rot));
                Assert.True(r.Ok, r.ToString());
                Assert.True(r.Rotation >= 0);
                if (!r.Turned) { Assert.Equal(rot, r.Rotation); fits.Add(rot); }
                else Assert.NotEqual(rot, r.Rotation);
            }
            Assert.Single(fits);
            Assert.Equal(-1, sim.Check(new PlaceBuilding("belt_merge", new Vec2(-27, 7), 0)).Rotation);
        }

        [Fact]
        public void Fork_at_an_entrance_shows_one_arrow_into_the_building()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-31, 1), 0)).Ok);
            var check = sim.Check(new PlaceSplitter(new Vec2(-29, 1), 0));   // the tile touching the tower's east side
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(new[] { "out 180" }, Marks(GhostArrows.ForFork(Plan(check))));
            Assert.Equal(new[] { "out 180" }, Marks(GhostArrows.ForFork(null, -1, 0, true)));
        }

        [Fact]
        public void Fork_beside_a_maker_shows_both_ways_and_the_planner_one()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("forge", new Vec2(-31, 1), 0)).Ok);   // the belts decide its sides: it takes and gives on all four
            var check = sim.Check(new PlaceSplitter(new Vec2(-29, 1), 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(new[] { "in 180", "out 180" }, Marks(GhostArrows.ForFork(Plan(check))));
            Assert.Equal(new[] { "in 180" }, Marks(GhostArrows.ForFork(null, -1, 0, false)));
        }

        [Fact]
        public void Fork_on_empty_ground_links_nothing()
        {
            var sim = Rich();
            var check = sim.Check(new PlaceSplitter(new Vec2(-27, 7), 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Empty(GhostArrows.ForFork(Plan(check)));
            Assert.Equal("Links nothing yet", GhostArrows.Words(Plan(check), new List<string>(), (k, s) => k));
        }

        [Fact]
        public void Fork_beside_a_fork_shows_one_arrow_toward_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceSplitter(new Vec2(-27, 7), 0)).Ok);
            var check = sim.Check(new PlaceSplitter(new Vec2(-27, 9), 0));
            Assert.True(check.Ok, check.ToString());
            var arrows = GhostArrows.ForFork(Plan(check));
            Assert.Equal(270, Assert.Single(arrows).angle);          // the other fork is south of it
            Assert.Equal(ArrowColor.Link, arrows[0].color);
        }

        [Fact]
        public void A_fork_keeps_no_fixed_sides_whatever_the_rotation()
        {
            var sim = Rich();
            foreach (var rot in new[] { 0, 90, 180, 270 })
                Assert.Empty(GhostArrows.ForFork(Plan(sim.Check(new PlaceSplitter(new Vec2(-27, 7), rot)))));
        }

        [Fact]
        public void A_belt_straight_across_another_names_its_bridge_and_price()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-21, 1), new Vec2(-31, 1) })).Ok);
            var check = sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-27, -3), new Vec2(-27, 5) }));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(new Vec2(-27, 1), Assert.Single(check.Bridges));
            Assert.Equal("Bridge 2 wood", new ReasonWords(k => k).Bridges(check.Bridges.Count, check.BridgeCost.ToDictionary(kv => kv.Key, kv => kv.Value)));
        }

        [Fact]
        public void Merge_on_a_belt_lights_the_two_sides_the_belt_uses()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-21, 1), new Vec2(-31, 1) })).Ok);
            var check = sim.Check(new PlaceBuilding("belt_merge", new Vec2(-27, 1), 0));
            Assert.True(check.Ok, check.ToString());
            // The sim turns it so its giving side points downstream, west: rotation 90 at content's sides.
            var arrows = GhostArrows.ForBuilding(GhostArrows.MergeIn, GhostArrows.MergeOut, 90, Plan(check));
            Assert.Equal(4, arrows.Count);
            Assert.Equal(2, arrows.Count(a => a.color == ArrowColor.Link));
            Assert.Contains(arrows, a => a.color == ArrowColor.Link && a.angle == 180 && !a.inward);
            Assert.Contains(arrows, a => a.color == ArrowColor.Link && a.angle == 0 && a.inward);
        }
    }
}
