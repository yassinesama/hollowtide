using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class EnemyRoadTests
    {
        static MapData Hold() => MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));

        [Fact]
        public void The_road_runs_tile_by_tile_from_the_rift_to_the_core()
        {
            foreach (var map in new[] { Hold(), G.Map() })
            {
                var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1);
                sim.Tick();
                var state = sim.State;
                Assert.Equal(state.Rifts.Count, state.EnemyRoad.Count);
                for (int r = 0; r < state.Rifts.Count; r++)
                {
                    var road = state.EnemyRoad[r];
                    Assert.Equal(state.Rifts[r].Id, road.RiftId);
                    Assert.NotEmpty(road.Points);
                    Assert.True(Vec2.Dist(road.Points[0], state.Rifts[r].Pos) <= 2);
                    Assert.True(Vec2.Dist(road.Points[road.Points.Count - 1], state.Hearthfire.Pos) <= 4.3f);   // at the 6 by 6 core's edge (content fd9a7de: 4 by 4 before)
                    for (int i = 1; i < road.Points.Count; i++)
                    {
                        Assert.True(Vec2.Dist(road.Points[i - 1], road.Points[i]) < 1.5f);             // one tile, or one across a corner
                        Assert.Equal(0.5f, System.Math.Abs(road.Points[i].x) % 1);                     // tile centres are halves
                        Assert.Equal(0.5f, System.Math.Abs(road.Points[i].y) % 1);
                    }
                }
            }
        }

        [Fact]
        public void The_road_is_worked_out_again_only_when_the_field_changes()
        {
            var sim = G.New(o: TestGame.Options());
            sim.Tick();
            int version = sim.State.EnemyRoadVersion;
            G.Run(sim, 20);
            Assert.Equal(version, sim.State.EnemyRoadVersion);

            sim.Apply(new DebugGive("wood", 500));
            sim.Apply(new DebugGive("stone", 500));
            var road = sim.State.EnemyRoad[0].Points;
            var spot = road[road.Count / 2];
            var put = sim.Apply(new PlaceBuilding("belt_junction", spot, 0));                          // one tile, right on the road
            Assert.True(put.Ok, put.ToString());
            G.Run(sim, 2);
            Assert.True(sim.State.EnemyRoadVersion > version);
            Assert.Contains(spot, sim.State.EnemyRoad[0].Points);                                       // no walking round it: they break it and walk on
        }

        static Hollowtide.Game.Sim Short(MapData map)
        {
            var gc = GameContent.Build(G.Content());
            gc.Calendar.DaySecondsByNight.Clear(); gc.Calendar.DaySeconds = 1; gc.Calendar.DuskSeconds = 1; gc.Calendar.NightSeconds = 200; gc.NightCapSeconds = 200;
            return Hollowtide.Game.Sim.Create(map, gc, 1, TestGame.Options(so => so.FireCannotGoOut = true));
        }

        [Fact]
        public void The_next_night_lists_tonight_then_tomorrow_once_it_has_started()
        {
            var sim = Short(Hold());
            var s = sim.State;
            Assert.Equal(1, s.NextNightNumber);
            var line = Assert.Single(s.NextNight);
            var first = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json")))["waves"]["nights"].First(n => (int)n["night"] == 1)["perRift"].First(r => (string)r["enemy"] == "runner");   // 15 Nov: read from the map (runners x3, content 5972bb6)
            Assert.Equal(("runner", (int)first["count"], (int)first["groups"], (float)first["secondsApart"], false), (line.Kind, line.Count, line.Groups, line.SecondsApart, line.Boss));
            for (int i = 0; i < 20 * 5 && s.Clock.Phase != Phase.Night; i++) sim.Tick();
            Assert.Equal(Phase.Night, s.Clock.Phase);
            Assert.Equal(2, s.NextNightNumber);
            var second = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json")))["waves"]["nights"].First(n => (int)n["night"] == 2)["perRift"].First(r => (string)r["enemy"] == "runner");
            Assert.Equal(((int)second["count"], (int)second["groups"]), (s.NextNight[0].Count, s.NextNight[0].Groups));
        }

        [Fact]
        public void The_next_night_counts_every_open_rift_and_the_ring_waves_on_a_map_without_its_own()
        {
            var sim = G.New();
            var night = sim.Waves.Nights.Find(n => n.Night == 1);
            int expected = night.Total ? night.PerRift[0].Count : night.PerRift[0].Count * sim.State.Rifts.Count; // a total night counts once, a per rift one per rift
            Assert.Equal(expected, sim.State.NextNight[0].Count);
        }

        [Fact]
        public void The_tutorial_has_no_next_night()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.ContentWithFirstNight(), 1, TestGame.Options(so => { so.Tutorial = true; so.GuidedId = "first-night"; }));
            Assert.Equal(0, sim.State.NextNightNumber);
            Assert.Empty(sim.State.NextNight);
        }
    }
}
