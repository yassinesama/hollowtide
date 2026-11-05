using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Every building's ghost arrows, checked against the sim. For each building the run loads (from
    // the same content folder the sim reads) and each of the four turns: one red arrow pointing in
    // per taking side, one blue arrow pointing out per giving side, never two on a side, and exactly
    // the sides the sim's own socket rules give for that kind and turn. Then the fixed cases: the
    // fork (no fixed sides, one green arrow per link, the two halves on a belt), the merge, the
    // combiner, the arrow tower.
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

        static readonly Lazy<JObject> Buildings = new Lazy<JObject>(() => JObject.Parse(File.ReadAllText(Path.Combine(ContentDir, "buildings.json"))));

        // The sides the UI reads for a kind: content's "inputs" and "outputs", as the bridge copies them onto the bar row.
        static List<string> Sides(string kind, string field) =>
            Buildings.Value[kind]?[field] is JArray a ? a.Select(x => (string)x).ToList() : new List<string>();


        public static IEnumerable<object[]> LoadedKindsAndTurns()
        {
            var sim = TheSim.Value;
            foreach (var name in sim.State.LoadedBuildings)
                foreach (var rot in new[] { 0, 90, 180, 270 })
                    yield return new object[] { name, rot };
        }

        [Theory]
        [MemberData(nameof(LoadedKindsAndTurns))]
        public void Every_building_matches_the_sim(string kind, int rotation)
        {
            var sim = TheSim.Value;
            int k = sim.State.BuildingKindIndex(kind);
            Assert.True(k >= 0, kind + " is not a loaded kind");
            var ins = Sides(kind, "inputs"); var outs = Sides(kind, "outputs");
            var arrows = GhostArrows.ForBuilding(ins, outs, rotation);

            Assert.Equal(ins.Count + outs.Count, arrows.Count);
            Assert.Equal(arrows.Count, arrows.Select(a => a.angle).Distinct().Count());   // no side has two arrows
            Assert.All(arrows.Where(a => a.inward), a => Assert.Equal(ArrowColor.In, a.color));
            Assert.All(arrows.Where(a => !a.inward), a => Assert.Equal(ArrowColor.Out, a.color));

            // The sim's own answer (GameContent.Sockets, the sides placement and Check link to).
            var socks = sim.Content.Sockets(kind, rotation);
            var simIn = new HashSet<int>(socks.Where(x => x.input).Select(x => GhostArrows.SimSideToAngle(x.side)));
            var simOut = new HashSet<int>(socks.Where(x => !x.input).Select(x => GhostArrows.SimSideToAngle(x.side)));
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
        public void Combiner_three_in_one_out_and_arrow_tower_four_in()
        {
            var comb = GhostArrows.ForBuilding(Sides("combiner", "inputs"), Sides("combiner", "outputs"), 0);
            Assert.Equal(3, comb.Count(a => a.inward)); Assert.Equal(1, comb.Count(a => !a.inward));
            var tower = GhostArrows.ForBuilding(Sides("arrow_tower", "inputs"), Sides("arrow_tower", "outputs"), 0);
            Assert.Equal(4, tower.Count(a => a.inward)); Assert.Equal(0, tower.Count(a => !a.inward));
        }

        [Fact]
        public void Side_numbers_and_angles_agree()
        {
            for (int s = 0; s < 4; s++) Assert.Equal(s, GhostArrows.AngleToSimSide(GhostArrows.SimSideToAngle(s)));
            Assert.Equal(0, GhostArrows.Turned("north", 90));   // a quarter clockwise takes north to east
        }
    }
}
