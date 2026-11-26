using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (design: tower levels 2 and 3, rules and numbers only): level 2 is stone, level 3 iron, each a step of the row's ladder
    /// ("tiers" with a "material", since 20 Nov); each scales the tower's damage, range and rate of fire by its own damageScale, rangeScale, rateScale.
    /// </summary>
    public class TowerLevelTests
    {
        [Fact]
        public void A_tower_goes_to_level_3_and_its_numbers_follow_the_row()
        {
            var c = G.Content();
            // 19 Nov night: content dropped the stone and iron steps from the arrow tower (his plank tier only); they stay steps any row's ladder may have
            c.Buildings["arrow_tower"]["tiers"] = JArray.Parse(@"[{""name"": ""Stone"", ""material"": ""stone"", ""price"": {""block"": 4}, ""rangeScale"": 1.25}, {""name"": ""Iron"", ""material"": ""iron"", ""price"": {""iron"": 4}, ""rangeScale"": 1.5}]");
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

        /// <summary>
        /// FTT-080's gap: one ladder counts two ways. Life multiplies what the tower had at each step (200 x1.25 x1.6 x2 = 800); damage, shots per
        /// second and reach read the step it stands on, each against the plain tower (step 2's 1.6, never 1.25 x 1.6). A test ladder of three steps.
        /// </summary>
        [Fact]
        public void On_a_ladder_life_multiplies_and_damage_rate_and_reach_scale_the_plain_tower()
        {
            var c = G.Content();
            c.Buildings["arrow_tower"]["tiers"] = JArray.Parse(@"[
                {""name"": ""One"", ""price"": {""plank"": 1}, ""damageScale"": 1.25, ""rateScale"": 1.4, ""rangeScale"": 1.1, ""hpScale"": 1.25},
                {""name"": ""Two"", ""price"": {""plank"": 1}, ""damageScale"": 1.6, ""rateScale"": 1.8, ""rangeScale"": 1.2, ""hpScale"": 1.6},
                {""name"": ""Three"", ""price"": {""plank"": 1}, ""damageScale"": 2, ""rateScale"": 2.5, ""rangeScale"": 1.3, ""hpScale"": 2}]");
            float[] damage = { 1.25f, 1.6f, 2f }, rate = { 1.4f, 1.8f, 2.5f }, reach = { 1.1f, 1.2f, 1.3f }, life = { 1.25f, 1.6f, 2f };
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank" }) Assert.True(sim.Apply(new DebugGive(item, 900)).Ok);
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int slot));
            var k = sim.Content.Tables.Buildings[sim.World.Buildings.items[slot].Kind];
            float plainHp = sim.World.Buildings.items[slot].MaxHp, add = sim.World.TowerRangeAdd;
            Assert.Equal(1f, sim.World.TowerDamageScale(sim.World.Buildings.items[slot]));
            Assert.Equal(k.Range + add, sim.World.TowerReach(sim.World.Buildings.items[slot]), 3);
            float lifeSoFar = plainHp;
            for (int step = 0; step < 3; step++)
            {
                var up = sim.Apply(new UpgradeBuilding(r.Id));
                Assert.True(up.Ok, up.ToString());
                ref Building b = ref sim.World.Buildings.items[slot];
                lifeSoFar *= life[step];
                Assert.Equal(damage[step], sim.World.TowerDamageScale(b), 3);          // the step's own scale on the plain damage
                Assert.Equal(rate[step], sim.World.TowerRateScale(b), 3);              // the same for shots per second
                Assert.Equal(k.Range * reach[step] + add, sim.World.TowerReach(b), 3); // and for reach
                Assert.Equal(lifeSoFar, b.MaxHp, 2);                                   // life: what it had, times the step's hpScale
                Assert.Equal(b.MaxHp, b.Hp, 2);                                        // a whole tower stays whole
            }
            Assert.Equal(plainHp * 1.25f * 1.6f * 2f, sim.World.Buildings.items[slot].MaxHp, 2);   // 200 becomes 800
            Assert.Equal(Reasons.TopTier, sim.Apply(new UpgradeBuilding(r.Id)).Reason);
        }

        [Fact]
        public void A_kind_with_no_level_3_row_stops_at_stone()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var c = G.Content();
            c.Buildings["arrow_tower"]["tiers"] = JArray.Parse(@"[{""name"": ""Stone"", ""material"": ""stone"", ""price"": {""block"": 4}}]");   // a ladder that stops at stone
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
            c.Buildings["arrow_tower"]["tiers"] = JArray.Parse(@"[{""name"": ""Stone"", ""material"": ""stone"", ""price"": {""block"": 4}}, {""name"": ""Iron"", ""material"": ""iron"", ""price"": {""iron"": 4}}]");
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
