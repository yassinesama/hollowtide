using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (design: tower levels 2 and 3, rules and numbers only): level 2 is stone (stoneUpgradeCost), level 3 iron (ironUpgradeCost);
    /// each level scales the tower's damage, range and rate of fire by the row's levelDamage, levelRange, levelRate.
    /// </summary>
    public class TowerLevelTests
    {
        [Fact]
        public void A_tower_goes_to_level_3_and_its_numbers_follow_the_row()
        {
            var c = G.Content();
            c.Buildings["arrow_tower"]["stoneUpgradeCost"] = JObject.Parse(@"{""block"": 4}");   // 19 Nov night: content dropped it from the arrow tower (his plank tier only); the levels stay a rule of any row that has them
            c.Buildings["arrow_tower"]["ironUpgradeCost"] = JObject.Parse(@"{""iron"": 4}");
            c.Buildings["arrow_tower"]["levelRange"] = new JArray(1f, 1.25f, 1.5f);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "block", "iron", "plank" }) Assert.True(sim.Apply(new DebugGive(item, 900)).Ok);
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            Assert.True(r.Ok, r.ToString());
            int id = r.Id;
            G.Run(sim, 20 * 10);
            Assert.True(sim.World.Buildings.TryResolve(id, out int slot));
            float range1 = sim.World.TowerReach(sim.World.Buildings.items[slot]);
            float hp1 = sim.World.Buildings.items[slot].MaxHp;

            Assert.True(sim.Apply(new UpgradeBuilding(id)).Ok);                     // level 2, stone
            var up = sim.Apply(new UpgradeBuilding(id));                               // level 3, iron: before, "already_stone"
            Assert.True(up.Ok, up.ToString());
            Assert.Equal(2, sim.World.Buildings.items[slot].Material);
            Assert.Equal(hp1 * sim.Content.StoneHpScale * sim.Content.IronHpScale, sim.World.Buildings.items[slot].MaxHp, 2);
            Assert.Equal(range1 + sim.Content.Tables.Buildings[sim.World.Buildings.items[slot].Kind].Range * 0.5f, sim.World.TowerReach(sim.World.Buildings.items[slot]), 2);
            Assert.Equal(Reasons.TopLevel, sim.Apply(new UpgradeBuilding(id)).Reason);

            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, id, 0, s.BuildingCount);
            Assert.Equal(3, s.BuildingLevel[i]);
            Assert.True(s.BuildingStone[i]);
        }

        [Fact]
        public void A_kind_with_no_level_3_row_stops_at_stone()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var c = G.Content();
            c.Buildings["arrow_tower"]["stoneUpgradeCost"] = JObject.Parse(@"{""block"": 4}");   // 19 Nov night: content dropped it from the arrow tower (his plank tier only); the levels stay a rule of any row that has them
            ((JObject)c.Buildings["arrow_tower"]).Remove("ironUpgradeCost");
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "block", "plank" }) Assert.True(sim.Apply(new DebugGive(item, 900)).Ok);
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new UpgradeBuilding(r.Id)).Ok);
            Assert.Equal("already_stone", sim.Apply(new UpgradeBuilding(r.Id)).Reason);
        }
    
        [Fact]
        public void Iron_waits_for_its_own_fire_level()
        {
            var c = G.Content();
            c.Buildings["arrow_tower"]["stoneUpgradeCost"] = JObject.Parse(@"{""block"": 4}");   // 19 Nov night: content dropped it from the arrow tower (his plank tier only); the levels stay a rule of any row that has them
            foreach (var row in c.Buildings.Properties()) if (row.Value is JObject r && r["reinforceLevel"] != null) { r["reinforceLevel"] = 1; r["ironUpgradeLevel"] = 3; }
            var o = new SimOptions { IgnoreFog = true, StartLevel = 2 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.Equal(3, sim.Content.IronUpgradeLevel);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "block", "iron", "plank" }) Assert.True(sim.Apply(new DebugGive(item, 900)).Ok);
            var r0 = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new UpgradeBuilding(r0.Id)).Ok);                               // stone at level 2
            Assert.Equal(Reasons.LockedAt(3), sim.Apply(new UpgradeBuilding(r0.Id)).Reason);    // iron: before, it went through
        }
    }
}
