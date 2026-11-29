#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 29 Nov, rules 161 (his shot at rules 156: no tile beside the ore and coal rocks took a mine, "Next to the trees or rocks, not on them"):
    /// an ore of radius 2.5 m is drawn as a boulder at most 2.4 m across, but held every tile within 2.5 m. A mine whose footprint starts one
    /// tile past the boulder's edge stands there from 161; before, that tile was still the rock's.
    /// </summary>
    public class NodeBodyTests
    {
        static string? Why(int rules)
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["mine"]!;
            row["onNode"] = true; row["nodeReachTiles"] = 1; row["workRadius"] = 8;
            var map = G.Treeless();
            map.Nodes.RemoveAll(n => n.Kind == "iron");
            map.Nodes.Add(new MapNode { Name = "ore", Kind = "iron", Pos = G.T(10, -14), Amount = 2000, Radius = 2.5f });
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 3; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 90000));
            // The 2 by 2 mine round the corner (13, -13): its nearest tiles' centres lie 2 m from the ore's, outside the 1.2 m body, inside 2.5 m.
            return sim.Check(new PlaceBuilding("mine", new Vec2(13f, -13f), 0)).Reason;
        }

        [Fact]
        public void From_rules_161_a_mine_stands_on_the_tile_beside_the_drawn_ore() => Assert.Null(Why(World.RulesNodeBody));

        [Fact]
        public void Before_rules_161_the_ore_held_that_tile() => Assert.Equal("on_node", Why(World.RulesNodeBody - 1));
    }
}
