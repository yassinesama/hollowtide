using System.Linq;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class MapWavesTests
    {
        static string HoldText() => File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));

        static MapData Hold(System.Action<JObject> change = null)
        {
            var j = JObject.Parse(HoldText());
            change?.Invoke(j);
            return MapData.FromJson(j.ToString(), "maps/mountain-hold");
        }

        static Hollowtide.Game.Sim Start(MapData map) => Hollowtide.Game.Sim.Create(map, G.Content(), 1);

        static List<WaveEntry> Night(Hollowtide.Game.Sim sim, int night)
        {
            var rows = new List<WaveEntry>();
            sim.WaveFor(night, rows, out _, out _);
            return rows;
        }

        [Fact]
        public void A_map_with_its_own_waves_replaces_the_rings()
        {
            var sim = Start(Hold());
            Assert.NotSame(sim.Content.Waves, sim.Waves);
            var one = Assert.Single(Night(sim, 1));
            var first = JObject.Parse(HoldText())["waves"]["nights"].First(n => (int)n["night"] == 1)["perRift"].First(r => (string)r["enemy"] == "runner");   // 15 Nov: read from the map (runners x3, content 5972bb6)
            Assert.Equal(("runner", (int)first["count"], (int)first["groups"], (float)first["secondsApart"]), (sim.Content.Tables.Enemies[one.Enemy].Name, one.Count, one.Groups, one.SecondsApart));
            var six = Night(sim, 6).First(e => sim.Content.Tables.Enemies[e.Enemy].Name == "runner");   // night 6 brings the second wave's kinds beside the runners
            var row = JObject.Parse(HoldText())["waves"]["nights"].First(n => (int)n["night"] == 6)["perRift"].First(r => (string)r["enemy"] == "runner");
            Assert.Equal(((int)row["count"], (int)row["groups"]), (six.Count, six.Groups));         // as the map's file says
        }

        [Fact]
        public void A_map_without_waves_keeps_the_rings()
        {
            var sim = Start(Hold(j => j.Remove("waves")));
            Assert.Same(sim.Content.Waves, sim.Waves);
            Assert.Equal(sim.Content.Waves.Nights.Find(n => n.Night == 1).PerRift[0].Count, Night(sim, 1)[0].Count);
        }

        [Fact]
        public void A_night_past_the_maps_last_grows_from_its_last_row()
        {
            var sim = Start(Hold());
            Assert.Equal((int)System.Math.Round(Night(sim, 12)[0].Count * sim.Waves.NightlyGrowth), Night(sim, 13)[0].Count); // Mountain hold has twelve nights (content 2d94646)
        }

        [Fact]
        public void Map_waves_naming_an_enemy_not_in_the_build_are_refused()
        {
            var ex = Assert.Throws<ContentException>(() => Start(Hold(j => j["waves"]["nights"][0]["perRift"][0]["enemy"] = "nobody")));
            Assert.Contains("nobody", ex.Message);
        }

        [Fact]
        public void The_core_watches_out_to_26_past_its_sight_of_16()
        {
            var map = Hold();
            var sim = Start(map);
            var fog = sim.World.Fog;
            float tile = GameContent.TileSize;
            Assert.Equal(26 * tile, sim.HearthfireRevealRadius);
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(28 * tile, 0)));
            sim.Apply(new HeroMove(map.Hearthfire + new Vec2(-40 * tile, 0)));
            G.Run(sim, 20 * 20);
            Assert.True(fog.InSight(map.Hearthfire + new Vec2(25f * tile, 0)));                  // live: still watched with the hero gone
        }

        [Fact]
        public void A_level_that_sees_further_than_the_map_still_wins()
        {
            var sim = Hollowtide.Game.Sim.Create(Hold(), G.Content(), 1, new SimOptions { StartLevel = 5 });
            Assert.Equal(32 * GameContent.TileSize, sim.HearthfireRevealRadius);
        }

        [Fact]
        public void A_map_with_no_start_reveal_shows_only_what_sees()
        {
            var map = Hold(j => { j.Remove("startRevealRadius"); j.Remove("prebuilt"); });
            var fog = Start(map).World.Fog;
            Assert.Equal(0, map.StartRevealRadius);
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(15f * GameContent.TileSize, 0)));
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(23f * GameContent.TileSize, 0)));   // the hero sees 20 tiles from beside the core
        }

        [Fact]
        public void A_start_reveal_smaller_than_sight_changes_nothing()
        {
            var map = Hold(j => { j["startRevealRadius"] = 6; j.Remove("prebuilt"); });
            var fog = Start(map).World.Fog;
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(15f * GameContent.TileSize, 0)));
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(23f * GameContent.TileSize, 0)));
        }

        [Fact]
        public void A_total_night_is_shared_over_the_rifts_the_remainder_to_the_first()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            j["waves"] = JObject.Parse("{\"nights\": [{\"night\": 1, \"total\": [{\"enemy\": \"runner\", \"count\": 33, \"groups\": 1}]}]}");
            var sim = Start(MapData.FromJson(j.ToString(), "maps/first"));
            Assert.Equal(2, sim.State.Rifts.Count);
            var first = new List<WaveEntry>(); var second = new List<WaveEntry>();
            sim.WaveFor(1, first, out _, out _, 0);
            sim.WaveFor(1, second, out _, out _, 1);
            Assert.Equal(17, first.Single().Count);
            Assert.Equal(16, second.Single().Count);
            Assert.Equal(33, sim.ComingWave(1, out _).Single().Count);
            Assert.ThrowsAny<System.Exception>(() =>
            {
                j["waves"] = JObject.Parse("{\"nights\": [{\"night\": 1, \"total\": [], \"perRift\": []}]}");
                Start(MapData.FromJson(j.ToString(), "maps/first"));
            });
        }
    }
}
