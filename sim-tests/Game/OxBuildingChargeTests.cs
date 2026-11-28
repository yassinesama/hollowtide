using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 76 (Yassine accepted design's pick): the ox charges buildings and towers in its way too, not only walls, under the
    /// same clear run rule (rules 50).
    /// </summary>
    public class OxBuildingChargeTests
    {
        readonly ITestOutputHelper output;
        public OxBuildingChargeTests(ITestOutputHelper o) { output = o; }

        (int charges, int hits, int blows) TowerInItsWay(int rules, string building)
        {
            var sim = G.Rich(rules: rules, map: G.Treeless(), edit: c => { var row = (Newtonsoft.Json.Linq.JObject)c.Buildings["sawmill"]!; row["tiles"] = 2; row.Remove("depth"); row["in"] = new Newtonsoft.Json.Linq.JArray("north", "east", "west"); });   // FTT-420: a 2 by 2 sawmill across its way; the live one is 1 wide and the ox walks round it
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var b = sim.Apply(new PlaceBuilding(building, sim.SnapBuilding(h + new Vec2(0, 11), 2), 0));
            Assert.True(b.Ok, b.ToString());
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", h + new Vec2(0, 26), 1, 1f)).Ok);
            int charges = 0, hits = 0, blows = 0;
            foreach (var ev in G.Run(sim, 20 * 25))
            {
                if (ev.Type == CoreEvents.ChargeStarted && ev.Other == b.Id) charges++;
                if (ev.Type == CoreEvents.ChargeHit && ev.Other == b.Id) hits++;
                if (ev.Type == CoreEvents.EnemyStruck && ev.Other == b.Id) blows++;
            }
            output.WriteLine($"rules {rules}, {building} in the ox's way: charges {charges}, charge hits {hits}, plain blows {blows}");
            return (charges, hits, blows);
        }

        [Theory]
        [InlineData("arrow_tower")]
        [InlineData("sawmill")]
        public void The_ox_charges_a_building_in_its_way(string building)
        {
            var old = TowerInItsWay(World.RulesOxBuildings - 1, building);
            Assert.Equal(0, old.hits);
            var now = TowerInItsWay(World.RulesNow, building);
            Assert.True(now.hits > 0, "it charged the building");
            Assert.Equal(now.charges, now.hits);   // every charge it starts lands (the clear run rule)
        }
    }
}
