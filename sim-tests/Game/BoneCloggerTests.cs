using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 19 Nov night, rules 86 (his pick, the Bone Clogger: "it throws skulls onto the belts as junk that blocks the cargo; a filter turns them aside").
    public class BoneCloggerTests
    {
        readonly ITestOutputHelper output;
        public BoneCloggerTests(ITestOutputHelper output) { this.output = output; }

        static Vec2 T(int x, int y) => G.T(x, y);

        static Hollowtide.Game.Sim New(int rules)
        {
            var c = G.Content();
            c.Items["skull"] = JObject.Parse(@"{""color"": ""#e8e2d0"", ""raw"": false, ""level"": 1, ""ring"": 0, ""name"": ""skull"", ""plural"": ""skulls"", ""junk"": true}");
            c.Enemies["test_clogger"] = JObject.Parse(@"{""behaviour"": ""walker"", ""class"": ""swarm"", ""ring"": 0, ""hp"": 5000, ""speed"": 0, ""size"": 1, ""range"": 0.25, ""damage"": 0,
                ""attacksPerSecond"": 1, ""targets"": ""hearthfire"", ""ignoresTowers"": true, ""throwsJunk"": {""item"": ""skull"", ""everySeconds"": 30, ""rangeTiles"": 8, ""count"": 1}}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            return sim;
        }

        static int Place(Hollowtide.Game.Sim sim, string kind, Vec2 at, int rot = 0)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, rot));
            Assert.True(r.Ok, $"{kind}: {r}");
            return r.Id;
        }

        static int Belt(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(new List<Vec2>(points)));
            Assert.True(r.Ok, $"{r} {string.Join(" ", points)}");
            return r.Id;
        }

        /// <summary>Wood down a belt from the north into a storehouse (it takes anything), a clogger standing beside the belt; with a filter, its spur west leads nowhere.</summary>
        static (Hollowtide.Game.Sim sim, int input, int store, List<SimEvent> events) Run(int rules, bool filter)
        {
            var sim = New(rules);
            int store = Place(sim, "storehouse", sim.SnapBuilding(new Vec2(7f, -2f), 4));
            int input;
            if (filter)
            {
                int f = Place(sim, "belt_filter", T(6, 4), 90);
                input = Belt(sim, T(6, 9), T(6, 5));
                Belt(sim, T(6, 3), T(6, 0));
                Belt(sim, T(5, 4), T(3, 4));                                                    // the spur: leads nowhere
                Assert.True(sim.Apply(new SetFilter(f, "skull")).Ok);
            }
            else
            {
                input = Belt(sim, T(6, 9), T(6, 0));
            }
            G.Run(sim, 20);
            sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_clogger"), T(10, 6), 0);
            var events = new List<SimEvent>();
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 40; i++)
            {
                if (i % 4 == 0) { Assert.True(sim.World.BeltPieces.TryResolve(input, out int p)); sim.World.AppendItem(p, wood, 0f); }
                for (int t = 0; t < 5; t++) foreach (var e in sim.Tick()) events.Add(e);
            }
            for (int t = 0; t < 20 * 10; t++) foreach (var e in sim.Tick()) events.Add(e);
            return (sim, input, store, events);
        }

        /// <summary>What reached the storehouse by belt (it passes its goods to the pile at once).</summary>
        static int Arrived(Hollowtide.Game.Sim sim, List<SimEvent> events, int store, string item)
            => events.Count(e => e.Type == CoreEvents.ItemArrived && e.Id == store && e.Kind == sim.State.ItemIndex(item));

        [Theory]
        [InlineData(GameRules.RulesJunk - 1)]
        [InlineData(GameRules.RulesJunk)]
        public void A_skull_thrown_on_a_belt_blocks_the_cargo_behind_it(int rules)
        {
            var (sim, _, store, events) = Run(rules, filter: false);
            int thrown = events.Count(e => e.Type == (int)EventType.JunkThrown);
            int wood = Arrived(sim, events, store, "wood"), skulls = Arrived(sim, events, store, "skull");
            output.WriteLine($"rules {rules}: thrown {thrown}, wood stored {wood} of 10, skulls stored {skulls}");
            if (rules < GameRules.RulesJunk)
            {
                Assert.Equal(0, thrown);
                Assert.Equal(10, wood);
            }
            else
            {
                Assert.Equal(1, thrown);
                Assert.Equal(0, skulls);                       // nothing takes junk
                Assert.True(wood < 10, "the skull at the belt's end held the wood back");
            }
        }

        [Fact]
        public void A_filter_set_to_skulls_turns_them_onto_a_spur_where_they_fall_off_and_the_cargo_flows()
        {
            var (sim, _, store, events) = Run(GameRules.RulesJunk, filter: true);
            int thrown = events.Count(e => e.Type == (int)EventType.JunkThrown), dropped = events.Count(e => e.Type == (int)EventType.JunkDropped);
            int wood = Arrived(sim, events, store, "wood");
            output.WriteLine($"thrown {thrown}, dropped {dropped}, wood stored {wood}");
            Assert.Equal(1, thrown);
            Assert.Equal(1, dropped);
            Assert.Equal(10, wood);
        }

        [Fact]
        public void With_no_belt_in_reach_it_throws_nothing()
        {
            var sim = New(GameRules.RulesJunk);
            Belt(sim, T(-20, 9), T(-20, 1));
            sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_clogger"), T(10, 6), 0);
            int thrown = 0;
            for (int t = 0; t < 20 * 40; t++) foreach (var e in sim.Tick()) if (e.Type == (int)EventType.JunkThrown) thrown++;
            Assert.Equal(0, thrown);
        }
    }
}
