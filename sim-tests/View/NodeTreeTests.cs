#nullable enable
using System.Linq;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// 23 Nov (world: no gatherable tree was ever drawn as a pine, the map's per node "tree" being keyed by map ids the drawing cannot see):
    /// each node the drawing gets (NodeView) carries its map entry's "tree" word itself; a node that names none carries none.
    /// </summary>
    public class NodeTreeTests
    {
        readonly ITestOutputHelper output;
        public NodeTreeTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void Every_node_the_map_calls_a_pine_is_drawn_with_its_tree_word()
        {
            string file = System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json");
            var map = MapData.FromFile(file);
            int named = map.Nodes.Count(n => n.Tree != null), pines = map.Nodes.Count(n => n.Tree == "pine");
            Assert.True(pines > 0, "the map names pines (the test proves nothing otherwise)");
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content()), 1, new SimOptions { IgnoreFog = true });
            var view = new Hollowtide.Bridge.MapView();
            Hollowtide.View.MapFill.Fill(view, sim, MapData.FromFile(file), System.IO.File.ReadAllText(file));
            int drawnPines = view.Nodes.Count(n => n.Tree == "pine"), drawnNamed = view.Nodes.Count(n => n.Tree != null);
            output.WriteLine($"first: the map names a tree on {named} nodes ({pines} pines); the drawing gets {drawnNamed} ({drawnPines} pines) of {view.Nodes.Count} nodes");
            Assert.Equal(pines, drawnPines);
            Assert.Equal(named, drawnNamed);
            Assert.Equal(MapRow.Of(map).NodeTree!.Count, named);   // the screens' list reads the same words
        }
    }
}
