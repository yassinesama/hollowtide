#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (his: "when it tries to build somewhere there is a tree or smtg on the way, when it can't it says why + give coordinate ... if
    /// multiple things block, they should be shown and passed"): a refused placement and a refused belt list everything in their way, each
    /// with its kind, its id (a tree's node: Remove takes it down) and its spot, not only the first; the one word reason stays.
    /// </summary>
    public class BlockersTests
    {
        readonly ITestOutputHelper output;
        public BlockersTests(ITestOutputHelper o) { output = o; }

        static (Hollowtide.Game.Sim sim, Vec2 at, int treeA, int treeB) Scene()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, StartLevel = 5 }, map: G.Treeless());
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World; var t = sim.Content.Tables;
            var at = sim.SnapBuilding(sim.State.Hearthfire.Pos + new Vec2(14, 0), 2);
            int woods = t.NodeKinds.Find("woods"), wood = t.Items.Find("wood");
            int a = w.AddNode(woods, wood, at + new Vec2(-0.5f, -0.5f), 0.4f, 40, 1), b = w.AddNode(woods, wood, at + new Vec2(0.5f, 0.5f), 0.4f, 40, 1);
            w.StructureChanged();
            return (sim, at, a, b);
        }

        [Fact]
        public void A_refused_building_lists_every_tree_under_it_with_its_id_and_spot()
        {
            var (sim, at, a, b) = Scene();
            var r = sim.Check(new PlaceBuilding("arrow_tower", at, 0));
            output.WriteLine($"{r.Reason}: {string.Join("; ", r.Blockers ?? new Blocker[0])}");
            Assert.False(r.Ok);
            Assert.NotNull(r.Blockers);
            Assert.Contains(r.Blockers!, x => x.Kind == "tree" && x.Id == a);
            Assert.Contains(r.Blockers!, x => x.Kind == "tree" && x.Id == b);
            // clear what may be cleared (the trees: Remove), and it goes
            foreach (var x in r.Blockers!.Where(x => x.Kind == "tree")) Assert.True(sim.Apply(new Remove(x.Id)).Ok);
            G.Run(sim, 20 * 3);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", at, 0)).Ok);
        }

        [Fact]
        public void A_refused_belt_lists_the_trees_and_buildings_on_its_line()
        {
            var (sim, at, a, b) = Scene();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", at + new Vec2(0, 8), 0));
            Assert.True(tower.Ok, tower.ToString());
            var from = at + new Vec2(0, -6); var to = at + new Vec2(0, 14);
            var r = sim.Check(new PlaceBelt(new System.Collections.Generic.List<Vec2> { from, to }));
            output.WriteLine($"{r.Reason}: {string.Join("; ", r.Blockers ?? new Blocker[0])}");
            Assert.False(r.Ok);
            Assert.Contains(r.Blockers!, x => x.Kind == "tree");
            Assert.Contains(r.Blockers!, x => x.Kind == "building" && x.Id == tower.Id);
        }

        [Fact]
        public void A_placement_taken_has_no_list()
        {
            var (sim, at, _, _) = Scene();
            Assert.Null(sim.Check(new PlaceBuilding("arrow_tower", at + new Vec2(-8, -8), 0)).Blockers);
        }
    }
}
