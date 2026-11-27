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
    // the game names. Then the fixed cases of the junction (one green arrow per link, the two halves
    // on a belt).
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

        // ----- fixed cases -----

        static GhostArrow A(int angle, bool inward, ArrowColor c) => new GhostArrow { angle = angle, inward = inward, color = c };

        static void Same(IEnumerable<GhostArrow> want, IEnumerable<GhostArrow> got) =>
            Assert.Equal(want.Select(a => a.ToString()).OrderBy(x => x), got.Select(a => a.ToString()).OrderBy(x => x));

        [Fact]
        public void The_sim_gives_a_junction_every_side_both_ways()
        {
            var socks = TheSim.Value.Content.Sockets("belt_junction", 0);
            Assert.Equal(new[] { 0, 1, 2, 3 }, socks.Where(s => s.input).Select(s => (int)s.side).OrderBy(x => x));
            Assert.Equal(new[] { 0, 1, 2, 3 }, socks.Where(s => !s.input).Select(s => (int)s.side).OrderBy(x => x));
        }

        // Makers take in at the back and give out at the front (DESIGN.md, 8 Nov): for every maker in content
        // and every turn, the ghost's axis arrows are the very sides the sim links belts to.
        [Fact]
        public void A_makers_axis_arrows_are_the_sims_sides_at_every_turn()
        {
            var content = TheSim.Value.Content;
            int makers = 0;
            foreach (var b in content.Tables.Buildings)
            {
                if (b.Role != BuildingRole.Refiner) continue;
                makers++;
                int ins = 0, outs = 0;
                foreach (var (side, input) in content.Sockets(b.Name, 0)) { if (input) ins |= 1 << side; else outs |= 1 << side; }
                Assert.True(GhostArrows.HasAxis(ins, outs), b.Name + " has no fixed axis in content");
                foreach (var rot in new[] { 0, 90, 180, 270 })
                {
                    var want = content.Sockets(b.Name, rot).Select(x => new GhostArrow { angle = SideMath.SimToAngle(x.side), inward = x.input, color = x.input ? ArrowColor.In : ArrowColor.Out });
                    Same(want, GhostArrows.ForAxis(ins, outs, rot));
                }
            }
            Assert.True(makers >= 4);   // sawmill, mason, forge, combiner (kiln and pot maker left, content 07eda86)
        }

        [Fact]
        public void A_turn_of_90_takes_the_back_from_north_to_east()
        {
            Same(new[] { new GhostArrow { angle = 0, inward = true, color = ArrowColor.In }, new GhostArrow { angle = 180, inward = false, color = ArrowColor.Out } },
                GhostArrows.ForAxis(1, 4, 90));
            Assert.Empty(GhostArrows.ForAxis(15, 15, 0));   // a tower takes from any side: no axis
            Assert.Empty(GhostArrows.ForAxis(0, 0, 0));
        }

        [Fact]
        public void A_three_in_maker_shows_three_red_and_one_blue_at_every_turn()
        {
            // The combiner, forge and kiln (content, 8 Nov): in north, east and west (1 + 2 + 8), out south (4).
            foreach (var rot in new[] { 0, 90, 180, 270 })
            {
                var arrows = GhostArrows.ForAxis(11, 4, rot);
                Assert.Equal(3, arrows.FindAll(a => a.color == ArrowColor.In && a.inward).Count);
                Assert.Single(arrows.FindAll(a => a.color == ArrowColor.Out && !a.inward));
                // The out side is never one of the in sides.
                var outAngle = arrows.Find(a => a.color == ArrowColor.Out).angle;
                Assert.DoesNotContain(arrows, a => a.color == ArrowColor.In && a.angle == outAngle);
            }
            // At rotation 0: in at 90 (north), 0 (east) and 180 (west), out at 270 (south).
            var at0 = GhostArrows.ForAxis(11, 4, 0);
            Assert.Equal(new[] { 0, 90, 180 }, at0.FindAll(a => a.color == ArrowColor.In).ConvertAll(a => a.angle).OrderBy(x => x).ToArray());
            Assert.Equal(270, at0.Find(a => a.color == ArrowColor.Out).angle);
        }

        // Splicing into a belt (9 Nov): the turn the ghost picks lets the sim link the belt in at an in
        // side and out at the out side, for every maker and every way the belt can run.
        [Fact]
        public void A_maker_over_a_belt_turns_so_the_sim_takes_it_in_and_gives_it_on()
        {
            var content = TheSim.Value.Content;
            foreach (var b in content.Tables.Buildings)
            {
                if (b.Role != BuildingRole.Refiner) continue;
                int ins = 0, outs = 0;
                foreach (var (side, input) in content.Sockets(b.Name, 0)) { if (input) ins |= 1 << side; else outs |= 1 << side; }
                for (int enter = 0; enter < 4; enter++)
                {
                    int exit = (enter + 2) % 4;   // a straight belt
                    int rot = SideMath.SpliceTurn(ins, outs, enter, exit);
                    if (rot < 0) continue;
                    var socks = content.Sockets(b.Name, rot);
                    Assert.Contains(socks, x => x.input && x.side == enter);
                    Assert.Contains(socks, x => !x.input && x.side == exit);
                }
            }
            // The mason over an east to west belt: in from the east (1), out to the west (3).
            int sIn = 0, sOut = 0;
            foreach (var (side, input) in content.Sockets("mason", 0)) { if (input) sIn |= 1 << side; else sOut |= 1 << side; }
            Assert.True(SideMath.SpliceTurn(sIn, sOut, 1, 3) >= 0);
            Assert.Equal(-1, SideMath.SpliceTurn(0, 0, 1, 3));   // a tower: no turn fits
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
        public void Before_the_game_answers_the_words_count_the_arrows_drawn()
        {
            Assert.Equal("Linked: 1 in, 1 out", GhostArrows.Counted(GhostArrows.WithFreeSides(GhostArrows.ForFork(null, beltDown: 0))));
            Assert.Null(GhostArrows.Counted(GhostArrows.WithFreeSides(GhostArrows.ForFork(null))));   // dim sides only
            Assert.Equal("Linked: 2 out", GhostArrows.Counted(GhostArrows.ForLinks(new List<PlanLink> { new PlanLink(0, true), new PlanLink(1, true) })));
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
        public void An_elevator_tile_is_neither_the_red_nor_the_green_of_a_belt_nor_the_bridge_colour()
        {
            Assert.True(Apart(GhostTint.Elevator, GhostTint.Belt) > 0.5f);
            Assert.True(Apart(GhostTint.Elevator, GhostTint.Refused) > 0.4f);
            Assert.True(Apart(GhostTint.Elevator, GhostTint.Bridge) > 0.4f);
        }

        [Fact]
        public void A_bridge_tile_is_neither_the_red_nor_the_green_of_a_belt()
        {
            Assert.True(Apart(GhostTint.Bridge, GhostTint.Belt) > 0.5f);
            Assert.True(Apart(GhostTint.Bridge, GhostTint.Refused) > 0.4f);
        }
    }
}
