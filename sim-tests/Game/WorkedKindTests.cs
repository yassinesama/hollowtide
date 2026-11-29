#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 29 Nov, rules 160 (his shot: the Gather button said 0/16 with a mine standing): a mine beside its stone counts against the stone mine cap
    /// ("maxByLevelOn": ["quarry"]) and one beside iron does not. Before 160 a gatherer beside its node had no worked kind stored, so none counted.
    /// </summary>
    public class WorkedKindTests
    {
        static (Hollowtide.Game.Sim sim, int stoneMine, int ironMine) Play(int rules)
        {
            var c = G.Content();
            foreach (var name in new[] { "mine" })
            {
                var row = (JObject)c.Buildings[name]!;
                row["onNode"] = true; row["nodeReachTiles"] = 1;
                row["maxByLevel"] = new JArray(4, 4, 8); row["maxByLevelOn"] = new JArray("quarry");
            }
            var map = G.Treeless();
            map.Nodes.RemoveAll(n => n.Kind == "quarry" || n.Kind == "iron");
            map.Nodes.Add(new MapNode { Name = "seam", Kind = "quarry", Pos = G.T(10, 10), Amount = 2000, Radius = 2 });
            map.Nodes.Add(new MapNode { Name = "ore", Kind = "iron", Pos = G.T(10, -14), Amount = 2000, Radius = 2 });
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 3; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "stone", "block", "iron" }) sim.Apply(new DebugGive(item, 90000));
            int Lay(Vec2 node)
            {
                var spot = G.SpotAt(sim, "mine", node);
                Assert.True(spot is Vec2, $"a spot beside the node at {node}");
                var r = sim.Apply(new PlaceBuilding("mine", (Vec2)spot!, 0) { ByPlayer = true });
                Assert.True(r.Ok, r.ToString());
                return r.Id;
            }
            int stone = Lay(G.T(10, 10)), iron = Lay(G.T(10, -14));
            G.Run(sim, 40);
            return (sim, stone, iron);
        }

        [Fact]
        public void From_rules_160_a_mine_beside_stone_counts_and_one_beside_iron_does_not()
        {
            var (sim, _, _) = Play(World.RulesWorkedKind);
            var (have, cap, _) = sim.State.BuildCap("mine");
            Assert.Equal(1, have);
            Assert.True(cap > 0);
        }

        [Fact]
        public void Before_rules_160_no_mine_beside_its_node_counted()
        {
            var (sim, _, _) = Play(World.RulesWorkedKind - 1);
            Assert.Equal(0, sim.State.BuildCap("mine").have);
        }
    }
}
