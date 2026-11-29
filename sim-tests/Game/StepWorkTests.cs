#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 141 (FTT-297, his pick): an upgrade step's rateScale speeds up a maker's recipe and a gatherer's seconds per item. The test
    /// writes its own step on the sawmill and the lumber camp: rateScale 1.5, so the first item comes in two thirds of the time.
    /// </summary>
    public class StepWorkTests
    {
        readonly ITestOutputHelper output;
        public StepWorkTests(ITestOutputHelper o) { output = o; }

        static ContentSet Content()
        {
            var c = G.Content();
            foreach (var kind in new[] { "sawmill", "lumber_camp" })
                ((JObject)c.Buildings[kind]!)["tiers"] = new JArray(new JObject { ["name"] = "Quick", ["price"] = new JObject { ["wood"] = 1 }, ["rateScale"] = 1.5 });
            return c;
        }

        /// <summary>Ticks from placing (and stepping) the building to its first item made.</summary>
        static int FirstItem(string kind, bool step, int rules)
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            int id = 0;
            if (kind == "lumber_camp")
            {
                for (int s = 0; s < sim.World.Nodes.High && id == 0; s++)
                {
                    if (!sim.World.Nodes.IsAlive(s) || sim.State.NodeKindName(sim.World.Nodes.items[s].Kind) != "woods") continue;
                    var p = sim.World.Nodes.items[s].Pos;
                    if (G.SpotAt(sim, kind, new Vec2((float)System.Math.Round(p.x), (float)System.Math.Round(p.y))) is not Vec2 spot) continue;   // from rules 156 beside the tree
                    var r = sim.Apply(new PlaceBuilding(kind, spot, 0));
                    if (r.Ok) id = r.Id;
                }
            }
            else
            {
                var r = sim.Apply(new PlaceBuilding(kind, G.Foot(20, 20, 3), 0));
                Assert.True(r.Ok, r.ToString());
                id = r.Id;
            }
            Assert.NotEqual(0, id);
            if (step) { var u = sim.Apply(new UpgradeBuilding(id)); Assert.True(u.Ok, u.ToString()); }
            Assert.True(sim.World.Buildings.TryResolve(id, out int slot));
            var ev = new EventBuffer(4096);
            if (kind == "sawmill") for (int i = 0; i < 2; i++) Assert.True(sim.World.Insert(ref sim.World.Buildings.items[slot], sim.Content.Tables.Items.Find("wood"), ev));
            for (int t = 1; t <= 20 * 120; t++)
            {
                sim.Tick();
                if (sim.World.Buildings.Items[slot].OutTotal > 0) return t;
            }
            return -1;
        }

        [Theory]
        [InlineData("sawmill")]
        [InlineData("lumber_camp")]
        public void A_step_with_rateScale_one_and_a_half_makes_its_first_item_in_two_thirds_of_the_time(string kind)
        {
            int plain = FirstItem(kind, false, World.RulesNow), quick = FirstItem(kind, true, World.RulesNow);
            output.WriteLine($"{kind}: plain {plain} ticks, stepped {quick} ticks");
            Assert.True(plain > 0 && quick > 0);
            Assert.InRange(quick, plain * 2 / 3 - 1, plain * 2 / 3 + 1);
        }

        [Theory]
        [InlineData("sawmill")]
        [InlineData("lumber_camp")]
        public void Under_rules_140_the_step_does_not_change_the_pace(string kind) =>
            Assert.Equal(FirstItem(kind, false, World.RulesStepWork - 1), FirstItem(kind, true, World.RulesStepWork - 1));
    }
}
