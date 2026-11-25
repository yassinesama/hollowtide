using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 19 Nov night (design's queue: bone_drakeling, "small flying bone dragon, a fire spit that lights wood, goes with the bats"): can a flyer
    // carry the dragon's breath fields as a content row only?
    public class DrakelingTests
    {
        readonly ITestOutputHelper output;
        public DrakelingTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void A_small_flyer_with_breath_fields_spits_fire_on_a_wooden_tower()
        {
            var c = G.Content();
            c.Enemies["test_drakeling"] = JObject.Parse(@"{""breathUnitBurnSeconds"": 3, ""behaviour"": ""walker"", ""class"": ""flyer"", ""ring"": 0, ""hp"": 2000, ""speed"": 4, ""size"": 0.7, ""range"": 0.5, ""damage"": 4,
                ""attacksPerSecond"": 1, ""windupSeconds"": 0.4, ""flies"": true, ""targets"": ""nearest_building"", ""breathEverySeconds"": 4, ""breathTiles"": 4, ""breathDegrees"": 30,
                ""breathBurnSeconds"": 4, ""breathBurnPerSecond"": 15, ""breathStoneScale"": 0.1}");
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(14, 0), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 20);
            sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_drakeling"), h + new Vec2(30, 0), 0);
            int breaths = 0;
            for (int i = 0; i < 20 * 30; i++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.FireBreath) breaths++;
            sim.World.Buildings.TryResolve(t.Id, out int s);
            var b = sim.World.Buildings.Items[s];
            output.WriteLine($"breaths {breaths}, tower {b.Hp:0}/{b.MaxHp:0}");
            Assert.True(breaths > 0, "the flyer never spat");
            Assert.True(b.Hp < b.MaxHp);
        }
    }
}
