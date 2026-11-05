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
            foreach (var item in new[] { "wood", "stone", "iron" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        internal static List<PlanLink> Plan(Result r) => r.Links.Select(l => new PlanLink(l.Side, l.Out)).ToList();

        // "in 180": what a player reads from the arrows, colour left out.
        internal static IEnumerable<string> Marks(IEnumerable<GhostArrow> a) => a.Select(x => (x.inward ? "in " : "out ") + x.angle).OrderBy(x => x);

        static int SideAngleToward(Vec2 from, Vec2 to)
        {
            var d = to - from;
            return Math.Abs(d.x) >= Math.Abs(d.y) ? (d.x >= 0 ? 0 : 180) : (d.y >= 0 ? 90 : 270);
        }

        // What really joins a point after placing: each belt ending there comes in from where it
        // started, each belt starting there goes out toward its end.
        static List<string> BeltsAt(Hollowtide.Game.Sim sim, Vec2 p)
        {
            var seen = new List<string>();
            var b = sim.World.BeltPieces;
            for (int i = 0; i < b.High; i++)
            {
                if (!b.IsAlive(i)) continue;
                var q = b.Items[i];
                if (Vec2.DistSq(q.To, p) < 0.01f) seen.Add("in " + SideAngleToward(p, q.From));
                else if (Vec2.DistSq(q.From, p) < 0.01f) seen.Add("out " + SideAngleToward(p, q.To));
            }
            seen.Sort(StringComparer.Ordinal);
            return seen;
        }

        [Theory]
        [InlineData(-22f, -30f)]   // a belt running west
        [InlineData(-30f, -22f)]   // a belt running east
        public void Fork_on_a_belt_shows_the_two_halves_the_placed_fork_cuts(float fromX, float toX)
        {
            var sim = Rich();
            var p = new Vec2(-26, 0);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(fromX, 0), new Vec2(toX, 0) })).Ok);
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
        public void Fork_at_an_entrance_shows_one_arrow_into_the_building()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-30, 0), 0)).Ok);
            var check = sim.Check(new PlaceSplitter(new Vec2(-29, 0), 0));   // the tower's east socket
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(new[] { "out 180" }, Marks(GhostArrows.ForFork(Plan(check))));
            Assert.Equal(new[] { "out 180" }, Marks(GhostArrows.ForFork(null, -1, 0, true)));
        }

        [Fact]
        public void Fork_at_an_exit_shows_one_arrow_out_of_the_building()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("forge", new Vec2(-30, 0), 0)).Ok);   // gives east and west
            var check = sim.Check(new PlaceSplitter(new Vec2(-29, 0), 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(new[] { "in 180" }, Marks(GhostArrows.ForFork(Plan(check))));
            Assert.Equal(new[] { "in 180" }, Marks(GhostArrows.ForFork(null, -1, 0, false)));
        }

        [Fact]
        public void Fork_on_empty_ground_links_nothing()
        {
            var sim = Rich();
            var check = sim.Check(new PlaceSplitter(new Vec2(-26, 6), 0));
            Assert.True(check.Ok, check.ToString());
            Assert.Empty(GhostArrows.ForFork(Plan(check)));
            Assert.Equal("Links nothing yet", GhostArrows.Words(Plan(check), new List<string>(), (k, s) => k));
        }

        [Fact]
        public void Fork_beside_a_fork_shows_one_arrow_toward_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceSplitter(new Vec2(-26, 6), 0)).Ok);
            var check = sim.Check(new PlaceSplitter(new Vec2(-26, 7), 0));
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
                Assert.Empty(GhostArrows.ForFork(Plan(sim.Check(new PlaceSplitter(new Vec2(-26, 6), rot)))));
        }

        [Fact]
        public void Merge_on_a_belt_lights_the_two_sides_the_belt_uses()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-22, 0), new Vec2(-30, 0) })).Ok);
            var check = sim.Check(new PlaceBuilding("belt_merge", new Vec2(-26, 0), 0));
            Assert.True(check.Ok, check.ToString());
            // The sim turns it so its giving side points downstream, west: rotation 90 at content's sides.
            var arrows = GhostArrows.ForBuilding(new[] { "north", "east", "west" }, new[] { "south" }, 90, Plan(check));
            Assert.Equal(4, arrows.Count);
            Assert.Equal(2, arrows.Count(a => a.color == ArrowColor.Link));
            Assert.Contains(arrows, a => a.color == ArrowColor.Link && a.angle == 180 && !a.inward);
            Assert.Contains(arrows, a => a.color == ArrowColor.Link && a.angle == 0 && a.inward);
        }
    }
}
