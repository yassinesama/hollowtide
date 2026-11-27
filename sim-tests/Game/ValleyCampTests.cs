using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov, Yassine could not place lumber camps on the valley's high ground. Replayed, his three spots (4,-112), (5,-110) and (7,-109) had
    // no woods node within 6 m (the nearest 7 to 9 m off): the sim's refusal was right, the spot under his mouse was not where he pointed
    // (the picking ignores the 3 m plateau). This holds the sim side: beside real trees on the high ground a camp stands.
    public class ValleyCampTests
    {
        [Fact]
        public void A_camp_beside_trees_on_the_valley_high_ground_stands()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 2, new SimOptions { MaxRing = 3, IgnoreFog = true });
            sim.Apply(new DebugBuildRadius(0));
            var st = sim.State;
            var g = sim.World.Grid;
            int woods = sim.Content.Tables.NodeKinds.Find("woods");
            // A woods node on the high ground near where Yassine stood, with a free spot 2 or 3 m from it.
            var trees = Enumerable.Range(0, st.Nodes.High)
                .Where(s => st.Nodes.IsAlive(s) && st.Nodes.Items[s].Kind == woods && g.level[g.CellOf(st.Nodes.Items[s].Pos)] > 0)
                .OrderBy(s => Vec2.DistSq(st.Nodes.Items[s].Pos, new Vec2(5, -110))).Take(20).ToList();
            Assert.NotEmpty(trees);
            string placed = null;
            foreach (int s in trees)
            {
                var tree = st.Nodes.Items[s].Pos;
                foreach (var off in new[] { new Vec2(2, 0), new Vec2(-2, 0), new Vec2(0, 2), new Vec2(0, -2), new Vec2(3, 0), new Vec2(0, 3) })
                {
                    var p = sim.SnapBuilding(tree + off, 2);
                    if (g.level[g.CellOf(p)] == 0) continue;
                    var r = sim.Apply(new PlaceBuilding("lumber_camp", p, 0));
                    if (r.Ok) { placed = $"{p} beside the tree at {tree}"; break; }
                    Assert.NotEqual("no_node", r.Reason);                                       // never "no trees in reach" right beside one
                }
                if (placed != null) break;
            }
            Assert.NotNull(placed);
        }
    
        [Fact]
        public void A_mine_beside_an_ore_the_core_has_not_opened_says_the_level_not_no_rocks()
        {
            // 11 Nov, Yassine's valley night 5: mines 2 m from coal, iron and lapis said "no rocks in reach" at core level 2.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 2, new SimOptions { MaxRing = 3, IgnoreFog = true, Rules = World.RulesOnNode - 1 });   // FTT-371: the circle gatherer, before rules 146 (a mine beside the ore)
            sim.Apply(new DebugBuildRadius(0));
            foreach (var item in new[] { "wood", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            sim.Apply(new DebugSetCoreLevel(2));
            var st = sim.State;
            var w = sim.World;
            int ore = Enumerable.Range(0, st.Nodes.High).First(s => st.Nodes.IsAlive(s) && !w.ItemOpen(st.Nodes.Items[s].Item) && st.NodeKindName(st.Nodes.Items[s].Kind) != "woods");
            var at = st.Nodes.Items[ore].Pos;
            string reason = null;
            foreach (var off in new[] { new Vec2(3, 0), new Vec2(-3, 0), new Vec2(0, 3), new Vec2(0, -3) })
            {
                reason = sim.Check(new PlaceBuilding("mine", sim.SnapBuilding(at + off, 2), 0)).Reason;
                if (reason != null && reason.StartsWith("locked_")) break;
            }
            Assert.StartsWith("locked_", reason);
        }
    }
}
