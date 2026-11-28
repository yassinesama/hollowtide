#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov (his words, last entry of docs/DESIGN.md; BRIEF-upgrades 1b, a stand in until the map limits the mines): a row's "maxByLevel" may
    /// count only the buildings on some kinds of node ("maxByLevelOn"). The mine row caps the mines on stone (quarry) at 4 at fire level 2 and
    /// 8 at level 3; mines on iron are never counted nor refused. Refused at_limit, the camps' word. The test writes its own map: sixteen
    /// stone seams and three iron seams.
    /// </summary>
    public class StoneMineCapTests
    {
        readonly ITestOutputHelper output;
        public StoneMineCapTests(ITestOutputHelper o) { output = o; }

        static readonly List<(int x, int y)> Stone = new(), Iron = new() { (6, -12), (14, -12) };
        static StoneMineCapTests() { for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) Stone.Add((6 + 6 * i, 6 + 6 * j)); }

        static Hollowtide.Game.Sim Make(int startLevel, int rules = World.RulesOnNode - 1)   // FTT-371: the circle gatherer, before rules 146 (the cap counts on stone)
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["mine"]!;
            row["maxByLevel"] = new JArray(4, 4, 8);
            row["maxByLevelOn"] = new JArray("quarry");
            var map = G.Treeless();
            map.Nodes.RemoveAll(n => n.Kind == "quarry" || n.Kind == "iron");
            int n = 0;
            foreach (var (x, y) in Stone) map.Nodes.Add(new MapNode { Name = "seam" + n++, Kind = "quarry", Pos = G.T(x, y), Amount = 2000, Radius = 2 });
            foreach (var (x, y) in Iron) map.Nodes.Add(new MapNode { Name = "ore" + n++, Kind = "iron", Pos = G.T(x, y), Amount = 2000, Radius = 2 });
            map.Nodes.Add(new MapNode { Name = "ore_late", Kind = "iron", Pos = G.T(10, -18), Amount = 2000, Radius = 2 });   // one more, laid after the stone cap
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = startLevel; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "stone", "block", "iron" }) sim.Apply(new DebugGive(item, 90000));
            return sim;
        }

        /// <summary>Mines laid on the seams one after another until one is refused at_limit; the count laid.</summary>
        int LayOn(Hollowtide.Game.Sim sim, List<(int x, int y)> seams, out string? why)
        {
            int laid = 0; why = null;
            foreach (var (x, y) in seams)
            {
                var r = sim.Apply(new PlaceBuilding("mine", G.Foot(x, y, 2), 0) { ByPlayer = true });
                if (r.Ok) { laid++; continue; }
                output.WriteLine($"seam at {x},{y}: {r.Reason}");
                if (r.Reason == Reasons.AtLimit) { why = r.Reason; break; }
            }
            return laid;
        }

        [Fact]
        public void At_level_2_four_stone_mines()
        {
            var sim = Make(2);
            Assert.Equal(4, LayOn(sim, Stone, out var why));
            Assert.Equal(Reasons.AtLimit, why);
        }

        [Fact]
        public void At_level_3_eight_stone_mines_and_iron_never_counted()
        {
            var sim = Make(3);
            Assert.Equal(2, LayOn(sim, Iron, out _));          // iron first (it opens at level 3): not counted against the stone cap
            Assert.Equal(8, LayOn(sim, Stone, out var why));
            Assert.Equal(Reasons.AtLimit, why);
            var after = sim.Apply(new PlaceBuilding("mine", G.Foot(10, -18, 2), 0) { ByPlayer = true });   // nor refused once the stone cap is reached
            Assert.NotEqual(Reasons.AtLimit, after.Reason);
        }

        [Fact]
        public void A_ruined_stone_mine_keeps_its_place_until_cleared_or_rebuilt()
        {
            var sim = Make(2);
            var spots = new List<Vec2>();
            foreach (var (x, y) in Stone) spots.Add(G.Foot(x, y, 2));
            CapRuins.RuinKeepsItsPlace(sim, "mine", spots, 4, output);
        }

        [Fact]
        public void Before_rules_121_every_mine_counts()
        {
            var sim = Make(3, World.RulesNodeCap - 1);
            Assert.Equal(2, LayOn(sim, Iron, out _));
            Assert.Equal(6, LayOn(sim, Stone, out var why));
            Assert.Equal(Reasons.AtLimit, why);
        }
    }
}
