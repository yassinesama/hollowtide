using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md section 11c: the equilibrium map. A small one is written here so the rules are tested before content's map lands.
    public class EquilibriumTests
    {
        /// <summary>The first map plus a prebuilt arrow chain, a very strong lane wall, the endless block and a ring override.</summary>
        static JObject MapJson(int perMinute = 60)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            j["maxRing"] = 3;
            // Clear ground for the belts and the tower below; the camp keeps the trees north and west of it.
            foreach (var n in ((JArray)j["nodes"]).OfType<JObject>().Where(n => (string)n["kind"] == "woods" && (float)n["pos"][0] >= -10 && (float)n["pos"][0] <= -4 && (float)n["pos"][1] >= -6 && (float)n["pos"][1] < 12).ToList()) n.Remove();
            // FTT-371: the camp stands on its own tree (a gatherer stands on its node from rules 146)
            var camp = (JObject)((JArray)j["nodes"]).First(n => (string)n["kind"] == "woods").DeepClone();
            camp["pos"] = new JArray(-8, 11); if (camp["id"] != null) camp["id"] = "woods_equilibrium_camp";
            ((JArray)j["nodes"]).Add(camp);
            j["prebuilt"] = JObject.Parse(@"{
                ""buildings"": [
                    {""kind"": ""lumber_camp"", ""pos"": [-8, 11]},
                    {""kind"": ""arrow_tower"", ""pos"": [-8, -3]}
                ],
                ""belts"": [ [[-8, 10], [-8, 5]], [[-8, 5], [-6, 5], [-6, -3], [-7, -3]] ],
                ""walls"": [ {""from"": [-30, -16], ""to"": [-30, 10], ""kind"": ""stone"", ""hp"": 100000, ""unbreakable"": true} ]
            }");
            j["endless"] = JObject.Parse($@"{{ ""perMinute"": {perMinute}, ""mix"": {{""runner"": 3, ""husk"": 1}}, ""breakerShare"": 0.25 }}");
            return j;
        }

        static Hollowtide.Game.Sim Make(JObject map, SimOptions o = null) => Hollowtide.Game.Sim.Create(MapData.FromJson(map.ToString(), "maps/first"), G.Content(), 1, o);

        [Fact]
        public void The_prebuilt_list_stands_at_tick_zero_for_free_and_feeds_the_tower()
        {
            var sim = Make(MapJson());
            int towers = Enumerable.Range(0, sim.State.Buildings.High).Count(s => sim.State.Buildings.IsAlive(s) && sim.State.IsTower(sim.State.Buildings.Items[s]));
            Assert.Equal(1, towers);
            Assert.Equal(16, sim.State.Belts.Count); // one piece per tile: 5 down from the camp's edge, 2 east, 8 south, 1 into the tower
            Assert.Equal(sim.Map.StartPile["wood"], sim.State.Pile["wood"]); // nothing was charged
            G.Run(sim, 20 * 30);
            var tower = Enumerable.Range(0, sim.State.Buildings.High).First(s => sim.State.Buildings.IsAlive(s) && sim.State.IsTower(sim.State.Buildings.Items[s]));
            Assert.True(sim.State.Arrows(sim.State.Buildings.Items[tower]) > 0, "wood reaches the prebuilt tower");
        }

        [Fact]
        public void A_prebuilt_entry_that_cannot_go_is_named()
        {
            var j = MapJson();
            ((JArray)j["prebuilt"]["buildings"]).Add(JObject.Parse(@"{""kind"": ""arrow_tower"", ""pos"": [-8, -3]}"));
            var ex = Assert.Throws<ContentException>(() => Make(j));
            Assert.Contains("prebuilt buildings[2] arrow_tower", ex.Message); // the third entry, after the drill and the tower
            Assert.Contains("blocked", ex.Message);
        }

        [Fact]
        public void Endless_spawns_come_evenly_day_and_night_across_the_rifts_and_never_burn()
        {
            var sim = Make(MapJson(60));
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);   // 22 Nov, rules 97: nobody stuck on the way, the fire fell before the minute was out; the spawns are the point here
            var ev = G.Run(sim, 20 * 60); // one minute of day
            Assert.Equal(Outcome.Running, sim.Outcome);
            Assert.InRange(sim.State.Stats["endlessSpawned"], 58, 61);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.SunburnStarted);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.WaveStarted);
            // Both rifts get their share.
            var nearRifts = sim.State.Rifts.Select(r => Enumerable.Range(0, sim.State.Enemies.High).Count(s => sim.State.Enemies.IsAlive(s) && sim.State.Enemies.X[s] * r.Pos.x > 0)).ToList();
            Assert.All(nearRifts, n => Assert.True(n > 5));
        }

        [Fact]
        public void There_is_no_win_on_an_endless_map_and_the_seasons_keep_turning()
        {
            var j = MapJson(1);
            var gc = GameContent.Build(G.Content(), 3);
            gc.Calendar.DaySecondsByNight.Clear(); gc.Calendar.DaySeconds = 0.5f; gc.Calendar.DuskSeconds = 0.5f; gc.Calendar.NightSeconds = 0.5f; gc.NightCapSeconds = 0.5f;
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), gc, 1, new SimOptions { FireCannotGoOut = true });
            G.Run(sim, 30 * 13 + 10); // a day is 1.5 s (30 ticks): into day 14
            Assert.Equal(Outcome.Running, sim.State.Outcome);  // the twelfth night passed without a win
            Assert.Equal(14, sim.State.Clock.Day);
            Assert.Equal("summer", sim.State.Clock.Season);    // summer 1 to 3, autumn, winter, spring to 12, summer again from 13
        }

        [Fact]
        public void A_prebuilt_wall_takes_its_own_health_and_there_is_no_unbreakable_wall()
        {
            var sim = Make(MapJson(120));
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            sim.Apply(new DebugFireImmortal(true));
            G.Run(sim, 20 * 90);
            var w = sim.State.Walls;
            int slot = Enumerable.Range(0, w.High).First(s => w.IsAlive(s));
            Assert.Equal(100000f, w.Items[slot].MaxHp);                  // and the old key is read as nothing
            Assert.InRange(w.Items[slot].Hp, 1f, 100000f);
            Assert.Equal(0, sim.State.Stats["wallsLost"]);
        }

        [Fact]
        public void The_map_sets_its_own_ring()
        {
            var j = MapJson();
            var sim = Make(j, new SimOptions { MaxRing = 0 }); // the build says ring 0, the map says 3
            Assert.True(sim.Content.Tables.FindBuilding("tesla_tower") >= 0);
        }
    
        [Fact]
        public void The_endless_block_becomes_starting_rates_split_by_weight_and_breaker_share()
        {
            var sim = Make(MapJson(60)); // runner 3, husk 1 (a breaker), breakerShare 0.25
            Assert.Equal(45f, sim.State.SpawnRate("runner"), 3);
            Assert.Equal(15f, sim.State.SpawnRate("husk"), 3);
        }

        [Fact]
        public void A_spawn_rate_slider_sets_one_kind_live_day_and_night()
        {
            var sim = G.New();
            sim.Apply(new DebugFireImmortal(true));                                             // 12 Nov: a minute of bats by day puts the fire out now (it could not die by day before); this test counts spawns
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            Assert.Equal("unknown_kind", sim.Apply(new DebugSetSpawnRate("dragon", 10)).Reason);
            Assert.Equal("bad_shape", sim.Apply(new DebugSetSpawnRate("runner", 121)).Reason);
            Assert.True(sim.Apply(new DebugSetSpawnRate("bat", 30)).Ok);
            Assert.Equal(30f, sim.State.SpawnRate("bat"));
            var ev = G.Run(sim, 20 * 60); // a minute of day
            int bat = sim.Content.Tables.FindEnemy("bat");
            Assert.InRange(sim.State.Stats["endlessSpawned"], 29, 31);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.SunburnStarted && e.Kind == bat); // rate spawns come by day too
            sim.Apply(new DebugSetSpawnRate("bat", 0));
            int before = sim.State.Stats["endlessSpawned"];
            G.Run(sim, 20 * 10);
            Assert.Equal(before, sim.State.Stats["endlessSpawned"]);
        }
    }

    public class TwoColumnTests
    {
        [Fact]
        public void The_hero_carries_two_kinds_and_each_target_takes_the_one_it_accepts()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "stone", "iron", "arrow", "coal" }) sim.Apply(new DebugGive(item, 100));
            sim.Apply(new DebugGive("wood", 300));                                          // a storehouse costs 160 wood (one wood, 15 Nov)
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5.5f, -5.5f), 0));
            Assert.True(sim.Apply(new HeroLoad(store.Id, "arrow")).Ok);
            G.Run(sim, 20 * 4);
            Assert.True(sim.Apply(new HeroLoad(store.Id, "coal")).Ok);
            G.Run(sim, 20 * 4);
            var h = sim.State.Hero;
            Assert.Equal(new[] { "arrow", "coal" }, h.StackItems.Select(i => sim.State.ItemName(i)));
            Assert.Equal(new[] { 10, 10 }, h.StackCounts);
            Assert.Equal("stack_full", sim.Apply(new HeroLoad(store.Id, "wood")).Reason); // both columns hold other items

            sim.Apply(new DebugGive("block", 20));
            sim.Apply(new DebugGive("iron", 20));
            var flame = sim.Apply(new PlaceBuilding("forge", new Vec2(6, -6), 0));   // 17 Nov: the flame tower is gone; the forge takes coal
            Assert.True(flame.Ok, flame.ToString());
            Assert.True(sim.Apply(new HeroUnload(flame.Id)).Ok);   // the forge takes the coal column
            G.Run(sim, 20 * 4);
            Assert.Equal(0, sim.State.Hero.StackCounts[1]);
            Assert.Equal(10, sim.State.Hero.StackCounts[0]);         // the arrows stay on his back
            Assert.Equal("wrong_item", sim.Apply(new HeroUnload(flame.Id)).Reason);
        }
    }
}
