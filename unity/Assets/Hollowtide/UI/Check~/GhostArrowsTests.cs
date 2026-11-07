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
    // The ghost's arrows. The belts decide a building's sides, so a building shows one arrow per link
    // the game names. The merge keeps fixed sides, checked against the sim at all four turns. Then
    // the fixed cases of the fork (one green arrow per link, the two halves on a belt) and the merge.
    public class GhostArrowsTests
    {
        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                if (d == null) throw new InvalidOperationException("repo root not found");
                return d.FullName;
            }
        }

        static string ContentDir => Path.Combine(Repo, "content");

        static readonly Lazy<Hollowtide.Game.Sim> TheSim = new Lazy<Hollowtide.Game.Sim>(() =>
            Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(ContentDir, "maps", "first.json")), ContentSet.FromDirectory(ContentDir), 1, new SimOptions { MaxRing = 3 }));

        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void The_merge_matches_the_sim(int rotation)
        {
            var arrows = GhostArrows.ForBuilding(GhostArrows.MergeIn, GhostArrows.MergeOut, rotation);
            Assert.Equal(arrows.Count, arrows.Select(a => a.angle).Distinct().Count());   // no side has two arrows

            // The sim's own answer (GameContent.Sockets, the sides placement and Check link to).
            var socks = TheSim.Value.Content.Sockets("belt_merge", rotation);
            var simIn = new HashSet<int>(socks.Where(x => x.input).Select(x => SideMath.SimToAngle(x.side)));
            var simOut = new HashSet<int>(socks.Where(x => !x.input).Select(x => SideMath.SimToAngle(x.side)));
            Assert.Equal(simIn.OrderBy(x => x), arrows.Where(a => a.inward).Select(a => a.angle).OrderBy(x => x));
            Assert.Equal(simOut.OrderBy(x => x), arrows.Where(a => !a.inward).Select(a => a.angle).OrderBy(x => x));
        }


        // ----- fixed cases -----

        static GhostArrow A(int angle, bool inward, ArrowColor c) => new GhostArrow { angle = angle, inward = inward, color = c };

        static void Same(IEnumerable<GhostArrow> want, IEnumerable<GhostArrow> got) =>
            Assert.Equal(want.Select(a => a.ToString()).OrderBy(x => x), got.Select(a => a.ToString()).OrderBy(x => x));

        [Fact]
        public void The_sim_gives_a_fork_no_sides()
        {
            Assert.Empty(TheSim.Value.Content.Sockets("splitter", 0));
        }

        [Fact]
        public void Fork_on_empty_ground_has_no_arrows_and_says_so()
        {
            Assert.Empty(GhostArrows.ForFork(null));
            Assert.Empty(GhostArrows.ForFork(new List<PlanLink>()));
            Assert.Equal("Links nothing yet", GhostArrows.Words(new List<PlanLink>(), new List<string>(), (k, s) => k));
        }

        [Fact]
        public void Fork_one_green_arrow_per_link()
        {
            // Fed by a belt from the west, feeding the arrow tower to the north and a fork to the east.
            var links = new List<PlanLink> { new PlanLink(3, false), new PlanLink(0, true), new PlanLink(1, true) };
            Same(new[] { A(180, true, ArrowColor.Link), A(90, false, ArrowColor.Link), A(0, false, ArrowColor.Link) }, GhostArrows.ForFork(links));
            Assert.Equal("Feeds the arrow tower and the fork to the right, fed by the belt",
                GhostArrows.Words(links, new List<string> { "belt", "arrow_tower", "fork" }, (k, s) => k == "belt" ? "the belt" : k == "fork" ? "the fork to the right" : "the arrow tower"));
        }

        [Fact]
        public void A_side_that_goes_both_ways_reads_linked_and_not_as_a_loop()
        {
            string Name(string k, int s) => "the " + k;
            var forge = new List<PlanLink> { new PlanLink(3, true), new PlanLink(3, false) };
            Assert.Equal("Linked to the forge", GhostArrows.Words(forge, new List<string> { "forge", "forge" }, Name));
            // Beside a belt going on through: each side keeps its own words.
            var mixed = new List<PlanLink> { new PlanLink(3, true), new PlanLink(3, false), new PlanLink(1, true), new PlanLink(0, false) };
            Assert.Equal("Feeds the belt, fed by the tower, linked to the forge", GhostArrows.Words(mixed, new List<string> { "forge", "forge", "belt", "tower" }, Name));
            // Fed by a belt and feeding a belt, on two sides, is no loop.
            var through = new List<PlanLink> { new PlanLink(3, false), new PlanLink(1, true) };
            Assert.Equal("Feeds the belt, fed by the belt", GhostArrows.Words(through, new List<string> { "belt", "belt" }, Name));
        }

        [Fact]
        public void Fork_on_a_belt_shows_both_halves()
        {
            // The sim's links for a fork on a belt running east: fed from the west, giving to the east.
            Same(new[] { A(180, true, ArrowColor.Link), A(0, false, ArrowColor.Link) },
                GhostArrows.ForFork(new List<PlanLink> { new PlanLink(3, false), new PlanLink(1, true) }));
            // Before the game answers: the same two halves from the belt's direction.
            Same(new[] { A(180, true, ArrowColor.In), A(0, false, ArrowColor.Out) }, GhostArrows.ForFork(null, beltDown: 0));
            Same(new[] { A(90, true, ArrowColor.In), A(270, false, ArrowColor.Out) }, GhostArrows.ForFork(null, beltDown: 270));
        }

        [Fact]
        public void Fork_at_an_entrance_points_in_and_at_an_exit_points_out()
        {
            // A tower's west entrance: its socket side faces west (180); the fork sits on it and feeds east, into the tower.
            Same(new[] { A(0, false, ArrowColor.Out) }, GhostArrows.ForFork(null, socketSide: 180, socketIsEntrance: true));
            // A camp's south exit: the fork sits on it and is fed from the north.
            Same(new[] { A(90, true, ArrowColor.In) }, GhostArrows.ForFork(null, socketSide: 270, socketIsEntrance: false));
        }

        [Fact]
        public void Merge_three_in_one_out_turned()
        {
            var ins = new List<string> { "north", "east", "west" }; var outs = new List<string> { "south" };
            Same(new[] { A(90, true, ArrowColor.In), A(0, true, ArrowColor.In), A(180, true, ArrowColor.In), A(270, false, ArrowColor.Out) }, GhostArrows.ForBuilding(ins, outs, 0));
            // Turned a quarter clockwise: the out side goes from south to west.
            Same(new[] { A(0, true, ArrowColor.In), A(270, true, ArrowColor.In), A(90, true, ArrowColor.In), A(180, false, ArrowColor.Out) }, GhostArrows.ForBuilding(ins, outs, 90));
            // A link the game names lights that side green.
            var lit = GhostArrows.ForBuilding(ins, outs, 0, new List<PlanLink> { new PlanLink(2, true) });
            Assert.Equal(ArrowColor.Link, lit.Single(a => a.angle == 270).color);
            Assert.Equal(3, lit.Count(a => a.color == ArrowColor.In));
        }

        [Fact]
        public void A_building_shows_only_the_belts_that_meet_it()
        {
            Assert.Empty(GhostArrows.ForLinks(null));
            Assert.Empty(GhostArrows.ForLinks(new List<PlanLink>()));
            // Fed from the north, feeding to the east: red in, blue out, whatever way it is turned.
            Same(new[] { A(90, true, ArrowColor.In), A(0, false, ArrowColor.Out) }, GhostArrows.ForLinks(new List<PlanLink> { new PlanLink(0, false), new PlanLink(1, true) }));
        }

        static float Apart((float r, float g, float b, float a) x, (float r, float g, float b, float a) y) => Math.Abs(x.r - y.r) + Math.Abs(x.g - y.g) + Math.Abs(x.b - y.b);

        [Fact]
        public void A_bridge_tile_is_neither_the_red_nor_the_green_of_a_belt()
        {
            Assert.True(Apart(GhostTint.Bridge, GhostTint.Belt) > 0.5f);
            Assert.True(Apart(GhostTint.Bridge, GhostTint.Refused) > 0.4f);
        }
    }
}
