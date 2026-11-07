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
    // The junction ghost against the real sim, spot by spot: the arrows planned from the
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
            var check = sim.Check(new PlaceBuilding("belt_junction", p, 0));
            Assert.True(check.Ok, check.ToString());
            var ghost = Marks(GhostArrows.ForFork(Plan(check))).ToList();
            Assert.Equal(2, ghost.Count);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", p, 0)).Ok);
            Assert.Equal(BeltsAt(sim, p).OrderBy(x => x), ghost);
            // Before the game answers, the plan from the belt's direction shows the same two.
            Assert.Equal(ghost, Marks(GhostArrows.ForFork(null, toX < fromX ? 180 : 0)));
        }

        [Fact]
        public void Fork_on_a_straight_belt_shows_in_out_and_two_dim_sides()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-31, 1), new Vec2(-21, 1) })).Ok);   // runs east
            var arrows = GhostArrows.WithFreeSides(GhostArrows.ForFork(Plan(sim.Check(new PlaceBuilding("belt_junction", new Vec2(-27, 1), 0)))));
            Assert.Equal(new[] { "in 180", "out 0", "out 270", "out 90" }, Marks(arrows));
            Assert.Equal(new[] { 90, 270 }, arrows.Where(a => a.color == ArrowColor.Dim).Select(a => a.angle).OrderBy(x => x));
        }

        [Fact]
        public void A_dim_side_gives_way_to_what_takes_there()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-35, 1), new Vec2(-31, 1) })).Ok);   // ends on the tile west of it
            var arrows = GhostArrows.WithFreeSides(GhostArrows.ForFork(Plan(sim.Check(new PlaceBuilding("belt_junction", new Vec2(-29, 1), 0)))));
            Assert.Equal(ArrowColor.Link, arrows.Single(a => a.angle == 180).color);
            Assert.Equal(3, arrows.Count(a => a.color == ArrowColor.Dim));
        }

        // Beside a building or a junction: the ghost shows what the game's Check answers, and that must
        // be what the placed junction then links (sim.BuildingLinks), whatever the rule is.
        [Theory]
        [InlineData("arrow_tower")]
        [InlineData("storehouse")]
        [InlineData("forge")]
        [InlineData("belt_junction")]
        public void Beside_a_building_the_ghost_shows_what_the_placed_junction_links(string kind)
        {
            var sim = Rich();
            var other = sim.Apply(new PlaceBuilding(kind, new Vec2(-31, 1), 0));
            Assert.True(other.Ok, other.ToString());
            var at = new Vec2(-29, 1);
            var check = sim.Check(new PlaceBuilding("belt_junction", at, 0));
            Assert.True(check.Ok, check.ToString());
            var placed = sim.Apply(new PlaceBuilding("belt_junction", at, 0));
            Assert.True(placed.Ok, placed.ToString());
            sim.Tick();
            var real = sim.BuildingLinks(placed.Id).Select(l => new PlanLink(l.Side, l.Out)).ToList();
            Assert.Equal(Marks(GhostArrows.ForFork(real)), Marks(GhostArrows.ForFork(Plan(check))));
            if (kind == "belt_junction") Assert.Empty(real);   // two junctions touching do not link
        }

        [Fact]
        public void A_junction_on_empty_ground_links_nothing()
        {
            var sim = Rich();
            var check = sim.Check(new PlaceBuilding("belt_junction", new Vec2(-27, 7), 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Empty(GhostArrows.ForFork(Plan(check)));
            Assert.Equal("Links nothing yet", GhostArrows.Words(Plan(check), new List<string>(), (k, s) => k));
        }

        [Fact]
        public void A_fork_keeps_no_fixed_sides_whatever_the_rotation()
        {
            var sim = Rich();
            foreach (var rot in new[] { 0, 90, 180, 270 })
                Assert.Empty(GhostArrows.ForFork(Plan(sim.Check(new PlaceBuilding("belt_junction", new Vec2(-27, 7), rot)))));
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

    }
}
