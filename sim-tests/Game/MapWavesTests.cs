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
            Assert.Equal(("runner", 20, 2, 20f), (sim.Content.Tables.Enemies[one.Enemy].Name, one.Count, one.Groups, one.SecondsApart));
            var six = Assert.Single(Night(sim, 6));
            Assert.Equal((70, 7), (six.Count, six.Groups));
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
            Assert.Equal((int)System.Math.Round(70 * sim.Waves.NightlyGrowth), Night(sim, 7)[0].Count);
        }

        [Fact]
        public void Map_waves_naming_an_enemy_not_in_the_build_are_refused()
        {
            var ex = Assert.Throws<ContentException>(() => Start(Hold(j => j["waves"]["nights"][0]["perRift"][0]["enemy"] = "nobody")));
            Assert.Contains("nobody", ex.Message);
        }

        [Fact]
        public void The_start_reveal_of_13_beats_the_sight_of_8()
        {
            var map = Hold();
            var sim = Start(map);
            var fog = sim.World.Fog;
            float tile = GameContent.TileSize;
            Assert.Equal(8 * tile, sim.HearthfireRevealRadius);
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(12.5f * tile, 0)));
            Assert.False(fog.InSight(map.Hearthfire + new Vec2(12.5f * tile, 0)));                 // seen once, not watched
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(14 * tile, 0)));
            G.Run(sim, 20);
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(12.5f * tile, 0)));               // sight passes do not take it back
        }

        [Fact]
        public void A_map_with_no_start_reveal_shows_only_what_sees()
        {
            var map = Hold(j => j.Remove("startRevealRadius"));
            var fog = Start(map).World.Fog;
            Assert.Equal(0, map.StartRevealRadius);
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(7.5f * GameContent.TileSize, 0)));
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(11.5f * GameContent.TileSize, 0)));   // the hero sees 10 tiles from beside the core
        }

        [Fact]
        public void A_start_reveal_smaller_than_sight_changes_nothing()
        {
            var map = Hold(j => j["startRevealRadius"] = 3);
            var fog = Start(map).World.Fog;
            Assert.True(fog.IsRevealed(map.Hearthfire + new Vec2(7.5f * GameContent.TileSize, 0)));
            Assert.False(fog.IsRevealed(map.Hearthfire + new Vec2(11.5f * GameContent.TileSize, 0)));
        }
    }
}
