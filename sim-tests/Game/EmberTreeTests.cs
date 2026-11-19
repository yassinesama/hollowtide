using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The ember tree (DESIGN.md, 8 Nov evening): one ember per Hearthfire level from level 2, Research(id), a tier at a time per column.
    public class EmberTreeTests
    {
        static Hollowtide.Game.Sim Sim(int level = 1)
        {
            var c = G.Content();
            c.Tech = JObject.Parse(@"{""embersFromLevel"": 2, ""techs"": [
                {""id"": ""sharp_arrows"", ""column"": ""towers"", ""tier"": 1, ""effect"": ""arrowDamagePct"", ""amount"": 25},
                {""id"": ""long_sight"", ""column"": ""towers"", ""tier"": 2, ""effect"": ""towerRangeAdd"", ""amount"": 2},
                {""id"": ""big_pack"", ""column"": ""hero"", ""tier"": 1, ""effect"": ""heroCarry"", ""amount"": 15},
                {""id"": ""quick_belts"", ""column"": ""works"", ""tier"": 1, ""effect"": ""beltSpeedPct"", ""amount"": 25}]}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = level };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        [Fact]
        public void One_ember_per_level_from_two_a_tier_at_a_time_and_each_bought_once()
        {
            var sim = Sim(1);
            Assert.Equal(0, sim.Embers);
            Assert.Equal(Reasons.NoEmber, sim.Check(new Research("sharp_arrows")).Reason);
            Assert.Equal(Reasons.UnknownKind, sim.Check(new Research("laser_eyes")).Reason);
            sim.Apply(new DebugSetCoreLevel(3));
            Assert.Equal(2, sim.Embers);
            Assert.Equal(Reasons.Locked, sim.Check(new Research("long_sight")).Reason);    // tier 2 before tier 1 of its column
            var bought = sim.Apply(new Research("sharp_arrows"));
            Assert.True(bought.Ok, bought.ToString());
            Assert.Equal(Reasons.Already, sim.Check(new Research("sharp_arrows")).Reason);
            Assert.True(sim.Apply(new Research("long_sight")).Ok);
            Assert.Equal(0, sim.Embers);
            Assert.Equal(Reasons.NoEmber, sim.Check(new Research("big_pack")).Reason);
            Assert.Equal(new[] { "sharp_arrows", "long_sight" }, sim.Researched.ToArray());
        }

        [Fact]
        public void Sharp_arrows_hit_a_quarter_harder_and_long_sight_reaches_two_tiles_further()
        {
            float Hit(bool buy)
            {
                var sim = Sim(3);
                if (buy) { Assert.True(sim.Apply(new Research("sharp_arrows")).Ok); Assert.True(sim.Apply(new Research("long_sight")).Ok); }
                var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
                Assert.True(tower.Ok, tower.ToString());
                G.Run(sim, 20 * 10);
                sim.World.FillTower(tower.Id, 1f);
                float range = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("arrow_tower")].Range;
                int post = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(10, 2 + range + 1f), -1); // just out of plain reach
                sim.World.Enemies.TryResolve(post, out int ps);
                var ev = new System.Collections.Generic.List<SimEvent>();
                for (int t = 0; t < 20 * 3; t++) { sim.World.Enemies.x[ps] = 10; sim.World.Enemies.y[ps] = 2 + range + 1f; ev.AddRange(G.Run(sim, 1)); }
                var hit = ev.FirstOrDefault(e => e.Type == CoreEvents.Hit && e.Id == post);
                return hit.Type == CoreEvents.Hit ? hit.Amount : 0f;
            }
            Assert.Equal(0f, Hit(false));                                                          // out of reach without long sight
            float with = Hit(true);
            var sim0 = Sim(3);
            var t = sim0.Content.Tables;
            var feed = t.Buildings[t.FindBuilding("arrow_tower")].FeedByItem[sim0.State.ItemIndex("wood")];
            float plain = feed.Damage * World.Mult(t.Enemies[t.FindEnemy("runner")], feed, World.RulesNow);   // 19 Nov: the class numbers (rules 60)
            Assert.Equal(plain * 1.25f, with, 2);
        }

        [Fact]
        public void A_big_pack_carries_fifteen_and_quick_belts_run_a_quarter_faster()
        {
            var sim = Sim(3);
            Assert.Equal(10, sim.State.Hero.StackMax);
            float belt = sim.World.BeltSpeedScale;
            Assert.True(sim.Apply(new Research("big_pack")).Ok);
            Assert.True(sim.Apply(new Research("quick_belts")).Ok);
            G.Run(sim, 1);
            Assert.Equal(15, sim.State.Hero.StackMax);
            Assert.Equal(belt * 1.25f, sim.World.BeltSpeedScale, 3);
        }
    }
}
