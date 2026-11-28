#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-408 (his words: "the mine can actually be also on the side like the wood gatherer ... but no character moving"; then "same for
    /// the mine or any gatherer. Let us keep it simple"; the lead: touching, no diagonal). From rules World.RulesNodeReach a gatherer whose row says
    /// "nodeReachTiles" may stand on its node or with the node's tile touching one of its four sides, never across a corner; it works the nearest
    /// such node, moves on to the next full one within reach when it is bare, and the picture says which node it works. A row without the word
    /// stands on top, as rules 146 had it. The rows are the frozen mine and camp with the words written here.
    /// </summary>
    public class GatherBesideTests
    {
        readonly ITestOutputHelper output;
        public GatherBesideTests(ITestOutputHelper o) { output = o; }

        static ContentSet Content(int reach)
        {
            var c = G.Content();
            foreach (var name in new[] { "mine", "lumber_camp" })
            {
                c.Buildings[name]!["onNode"] = true;
                if (reach > 0) c.Buildings[name]!["nodeReachTiles"] = reach; else ((JObject)c.Buildings[name]!).Remove("nodeReachTiles");   // the live rows have the word
            }
            return c;
        }

        static Hollowtide.Game.Sim Game(int reach = 1, int rules = World.RulesNodeReach)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(Content(reach), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone", "coal" }) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        static List<(int slot, Vec2 pos)> NodesOf(Hollowtide.Game.Sim sim, string kind)
        {
            var st = sim.State; var nodes = st.Nodes; var list = new List<(int, Vec2)>();
            for (int s = 0; s < nodes.High; s++)
                if (nodes.IsAlive(s) && nodes.Items[s].Kind >= 0 && nodes.Items[s].Remaining >= 1f && st.NodeKindName(nodes.Items[s].Kind) == kind) list.Add((s, nodes.Items[s].Pos));
            var fire = st.Hearthfire.Pos;
            return list.OrderBy(n => Vec2.Dist(n.Item2, fire)).ToList();
        }

        static int Alive(Hollowtide.Game.Sim sim) { int n = 0; for (int i = 0; i < sim.World.Units.High; i++) if (sim.World.Units.IsAlive(i)) n++; return n; }

        /// <summary>The centre of a 2 by 2 footprint whose lower left tile is this cell.</summary>
        static Vec2 TwoByTwo(Grid g, int lowerLeft) => g.CellCentre(lowerLeft) + new Vec2(0.5f * g.CellSize, 0.5f * g.CellSize);

        /// <summary>
        /// A node of the kind with a 2 by 2 spot right above it (the node's tile touches the footprint's south side) where the building is
        /// accepted with the reach game and refused on the plain game. Found by reading the map.
        /// </summary>
        static (int slot, Vec2 node, Vec2 spot) Beside(Hollowtide.Game.Sim reach, Hollowtide.Game.Sim plain, string kind, string building)
        {
            var g = reach.World.Grid;
            foreach (var (slot, pos) in NodesOf(reach, kind))
            {
                var spot = TwoByTwo(g, g.CellOf(pos) + g.Width);
                if (reach.Check(new PlaceBuilding(building, spot, 0)).Ok && !plain.Check(new PlaceBuilding(building, spot, 0)).Ok) return (slot, pos, spot);
            }
            throw new Xunit.Sdk.XunitException($"no {kind} node with a free spot beside it");
        }

        [Theory]
        [InlineData("mine", "quarry")]
        [InlineData("lumber_camp", "woods")]
        public void A_gatherer_touching_its_node_is_accepted_and_works_it_with_nothing_walking(string building, string kind)
        {
            var sim = Game();
            var plain = Game(reach: 0);
            var (slot, node, spot) = Beside(sim, plain, kind, building);
            var refused = plain.Check(new PlaceBuilding(building, spot, 0));
            output.WriteLine($"{building} at {spot} beside its {kind} at {node}: without the reach {refused.Reason}");
            Assert.Equal("not_a_node", refused.Reason);
            var r = sim.Apply(new PlaceBuilding(building, spot, 0));
            Assert.True(r.Ok, r.ToString());
            int units = Alive(sim);
            var events = G.Run(sim, 60 * SimTime.TicksPerSecond);
            Assert.True(events.Count(e => e.Type == CoreEvents.ItemProduced && e.Id == r.Id) > 0, "nothing gathered from the node beside it");   // a quarry never runs out: count what it made
            Assert.Equal(units, Alive(sim));                                              // nobody came to carry it
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int b));
            Assert.True(sim.World.WorksAt(sim.World.Buildings.items[b], out var at));
            Assert.Equal(node, at);                                                                          // the picture says where its tool works
        }

        [Fact]
        public void A_node_across_a_corner_is_not_in_reach()
        {
            var sim = Game();
            var plain = Game(reach: 0);
            var g = sim.World.Grid;
            var (_, node, spot) = Beside(sim, plain, "quarry", "mine");
            var corner = TwoByTwo(g, g.CellOf(node) + g.Width + 1);                                          // one tile east: the node touches only its corner
            var r = sim.Check(new PlaceBuilding("mine", corner, 0));
            output.WriteLine($"mine at {corner}, its node at {node} across the corner: {r.Reason}");
            Assert.Equal("not_a_node", r.Reason);
        }

        [Fact]
        public void When_its_node_is_bare_it_takes_the_next_full_one_within_reach()
        {
            var sim = Game();
            var plain = Game(reach: 0);
            var g = sim.World.Grid;
            var (slot, node, spot) = Beside(sim, plain, "woods", "lumber_camp");                             // trees run out (a quarry never does)
            var r = sim.Apply(new PlaceBuilding("lumber_camp", spot, 0));
            Assert.True(r.Ok, r.ToString());
            // a second tree set on the tile touching its east side (moved there from far away), then the first one runs dry
            var other = NodesOf(sim, "woods").Last(n => n.slot != slot);
            var east = g.CellCentre(g.CellOf(node) + g.Width + 2);
            sim.World.Nodes.items[other.slot].Pos = east;
            sim.World.Nodes.items[slot].Remaining = 0f;
            G.Run(sim, 3 * SimTime.TicksPerSecond);
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int b));
            Assert.Equal(other.slot, sim.World.Buildings.items[b].NodeSlot);
            Assert.True(sim.World.WorksAt(sim.World.Buildings.items[b], out var at));
            Assert.Equal(east, at);
        }

        [Fact]
        public void Without_the_word_or_before_the_reach_rules_it_stands_on_top_only()
        {
            foreach (var sim in new[] { Game(reach: 0), Game(rules: World.RulesNodeReach - 1) })
            {
                var g = sim.World.Grid;
                var (_, pos) = NodesOf(sim, "quarry").First(n => sim.Check(new PlaceBuilding("mine", n.pos, 0)).Ok);
                Assert.Equal("not_a_node", sim.Check(new PlaceBuilding("mine", TwoByTwo(g, g.CellOf(pos) + g.Width), 0)).Reason);
            }
            Assert.Equal(1, Game().Content.Tables.Buildings[Game().Content.Tables.FindBuilding("mine")].NodeReach);
            Assert.Equal(0, Game(reach: 0).Content.Tables.Buildings[Game(reach: 0).Content.Tables.FindBuilding("lumber_camp")].NodeReach);
        }
    }
}
