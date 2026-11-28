#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov (his words, last entry of docs/DESIGN.md; BRIEF-upgrades 1a): an upgrade step holds more ammunition. A tier's "stockScale" scales
    /// the plain tower's store (storeMax), each step against the plain tower, never the steps multiplied together; rounded down; absent keeps
    /// the plain store. A step whose store would be under one item's shots is a load error, like storeMax under shotsPerItem.
    /// The test writes its own numbers on the arrow tower: wood 3 shots an item, a store of 30.
    /// </summary>
    public class TierStockTests
    {
        readonly ITestOutputHelper output;
        public TierStockTests(ITestOutputHelper o) { output = o; }

        static ContentSet Content(params double[] scales)
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["arrow_tower"];
            var wood = (JObject)row["feeds"]!["wood"]!;
            wood["shotsPerItem"] = 3; wood["storeMax"] = 30;
            var tiers = new JArray();
            for (int i = 0; i < scales.Length; i++)
            {
                var tier = new JObject { ["name"] = "step" + (i + 1), ["price"] = new JObject { ["wood"] = 1 } };
                if (scales[i] > 0) tier["stockScale"] = scales[i];
                tiers.Add(tier);
            }
            row["tiers"] = tiers;
            return c;
        }

        /// <summary>Shots of wood the tower holds after taking wood until it refuses, after taking this many upgrade steps.</summary>
        int HeldAfter(ContentSet c, int steps, int rules = World.RulesNow)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "stone", "block", "iron" }) sim.Apply(new DebugGive(item, 90000));
            var tw = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(sim.State.Hearthfire.Pos + new Vec2(0, 10), 2), 0));
            Assert.True(tw.Ok, tw.ToString());
            G.Run(sim, 20 * 20);
            for (int i = 0; i < steps; i++) { var up = sim.Apply(new UpgradeBuilding(tw.Id)); Assert.True(up.Ok, up.ToString()); G.Run(sim, 20 * 20); }
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(tw.Id, out int s));
            int wood = sim.Content.Tables.Items.Find("wood");
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 200 && w.Insert(ref w.Buildings.items[s], wood, ev); i++) { }
            int held = w.Buildings.items[s].Shots[wood];
            output.WriteLine($"after {steps} steps: {held} shots held");
            return held;
        }

        [Fact]
        public void A_step_holds_its_scale_of_the_plain_store()
        {
            Assert.Equal(30, HeldAfter(Content(1.5), 0));
            Assert.Equal(45, HeldAfter(Content(1.5), 1));
            Assert.Equal(30, HeldAfter(Content(1.5), 1, World.RulesTierStock - 1));   // before rules 119 a step kept the plain store
        }

        [Fact]
        public void Each_step_scales_the_plain_store_not_the_step_before()
        {
            Assert.Equal(36, HeldAfter(Content(1.2, 1.5, 2), 1));
            Assert.Equal(45, HeldAfter(Content(1.2, 1.5, 2), 2));   // 30 x 1.5, not 30 x 1.2 x 1.5
            Assert.Equal(60, HeldAfter(Content(1.2, 1.5, 2), 3));
        }

        [Fact]
        public void A_step_without_a_scale_keeps_the_plain_store_and_rounds_down()
        {
            Assert.Equal(30, HeldAfter(Content(0), 1));               // no "stockScale" on the step
            Assert.Equal(39, HeldAfter(Content(1.33), 1));            // 39.9 rounded down to 39, 13 items of 3
        }

        [Fact]
        public void A_step_whose_store_is_under_one_items_shots_is_a_load_error()
        {
            var e = Assert.Throws<ContentException>(() => GameContent.Build(Content(0.05)));   // 30 x 0.05 = 1, under 3
            Assert.Contains("stockScale", e.Message);
        }
    }
}
