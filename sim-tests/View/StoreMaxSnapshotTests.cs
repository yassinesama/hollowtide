#nullable enable
using System;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// 26 Nov (FTT-095, his rule "one fact in one place"): the picture's BuildingHopperMax of a storehouse with its own stock is the rules'
    /// World.StoreMaxOf, so the drawing reads it and keeps no copy. Before, it was the kind's HopperMax and the drawing worked the step out itself.
    /// The test writes its own storehouse numbers: 60, then 100, 150, 250.
    /// </summary>
    public class StoreMaxSnapshotTests
    {
        [Fact]
        public void A_plain_plank_stone_and_iron_storehouse_report_their_own_most_in_the_snapshot()
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["storehouse"]!;
            row["tiles"] = 2;
            row["storeMax"] = 60;
            row["itemsPerSecond"] = 1;
            row["tiers"] = new JArray(
                new JObject { ["name"] = "Plank", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 100 },
                new JObject { ["name"] = "Stone", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 150 },
                new JObject { ["name"] = "Iron", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 250 });
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 50)).Ok);
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 2), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            foreach (int most in new[] { 60, 100, 150, 250 })
            {
                if (most != 60) { var up = sim.Apply(new UpgradeBuilding(r.Id)); Assert.True(up.Ok, up.ToString()); }
                var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
                new Hollowtide.View.SnapshotFiller(sim).Fill(s);
                int i = Array.IndexOf(s.BuildingId, r.Id, 0, s.BuildingCount);
                Assert.True(i >= 0);
                Assert.Equal(most, s.BuildingHopperMax[i]);
            }
        }
    }
}
