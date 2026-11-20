using System;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov (his words: "enemies can walk a little more towards the center too instead of the shortest road so it looks a little more tower
    /// defense"): a walker's step onto a map track tile costs limits.json "trackStepPct" percent of a step elsewhere. On the flat arena, rift
    /// at (26, 26), fire at (0, 0), one track bent in an L through (26, 0): at 100 (the default) the road goes straight across, at 50 it
    /// follows the track round its corner. The drawing reads the same tracks (MapData.Tracks).
    /// </summary>
    public class TrackRoadTests
    {
        readonly ITestOutputHelper output;
        public TrackRoadTests(ITestOutputHelper output) { this.output = output; }

        static MapData ArenaWithTrack()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["tracks"] = JArray.Parse("[{\"id\": \"road_rift_1\", \"points\": [[26, 26], [26, 0], [0, 0]], \"width\": 2}]");
            return MapData.FromJson(j.ToString(), "maps/test-flat-arena");
        }

        /// <summary>How near the monsters' road (State.EnemyRoad) passes to a point, in metres.</summary>
        static float RoadNear(Hollowtide.Game.Sim sim, Vec2 p) => sim.State.EnemyRoad.SelectMany(r => r.Points).Select(q => Vec2.Dist(q, p)).DefaultIfEmpty(float.MaxValue).Min();

        static Hollowtide.Game.Sim Make(int trackStepPct)
        {
            var gc = GameContent.Build(G.RealContent());
            gc.Tables.TrackStepPct = trackStepPct;
            var sim = Hollowtide.Game.Sim.Create(ArenaWithTrack(), gc, 1, new SimOptions { IgnoreFog = true });
            for (int i = 0; i < 20; i++) sim.Tick();   // the road is traced on the first ticks
            return sim;
        }

        /// <summary>20 Nov (found running the live content at 60): a game saved and loaded back keeps its roads and its road price.</summary>
        [Fact]
        public void A_game_loaded_back_walks_the_same_roads()
        {
            ContentSet Content() { var c = G.RealContent(); c.Limits["trackStepPct"] = 50; return c; }
            var o = new SimOptions { IgnoreFog = true };
            var sim = Hollowtide.Game.Sim.Create(ArenaWithTrack(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            for (int i = 0; i < 20; i++) sim.Tick();
            var back = Hollowtide.Game.Sim.ResumeState(ArenaWithTrack(), Content(), sim.SaveState(), new SimOptions { IgnoreFog = true });
            Assert.Equal(50, back.World.Grid.TrackStepPct);
            for (int c = 0; c < sim.World.Grid.CellCount; c++) Assert.Equal(sim.World.Grid.OnTrack(c), back.World.Grid.OnTrack(c));
            for (int i = 0; i < 40; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.True(RoadNear(back, new Vec2(26f, 13f)) <= 1.5f, "loaded back, the road should still follow the track");
        }

        /// <summary>
        /// 20 Nov (shift-game-design: the shortcut over a frozen lake must stay a threat while it is frozen): a frozen lake tile takes the road's
        /// price while the lakes are frozen, and not otherwise.
        /// </summary>
        [Fact]
        public void A_frozen_lake_tile_takes_the_road_price_only_while_frozen()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true });
            var g = sim.World.Grid;
            int ice = -1;
            for (int c = 0; c < g.CellCount && ice < 0; c++) if (g.terrain[c] == Grid.FreezingWater && !g.OnTrack(c)) ice = c;
            Assert.True(ice >= 0, "the first map has a lake that freezes");
            Assert.True(g.RoadStep(ice, true), "frozen, the lake tile takes the road price");
            Assert.False(g.RoadStep(ice, false), "open water is no road");
        }

        [Fact]
        public void The_map_reads_its_tracks_once_for_the_rules_and_the_drawing()
        {
            var map = ArenaWithTrack();
            Assert.Single(map.Tracks);
            Assert.Equal(3, map.Tracks[0].Points.Length);
            Assert.Equal(2f, map.Tracks[0].Width, 3);
        }

        [Fact]
        public void At_full_price_the_road_goes_straight_and_cheaper_tracks_bend_it_round_the_track()
        {
            var corner = new Vec2(26f, 0f);
            var mid = new Vec2(26f, 13f);
            var plain = Make(100);
            var cheap = Make(50);
            Assert.Equal(100, plain.World.Grid.TrackStepPct);
            Assert.Equal(50, cheap.World.Grid.TrackStepPct);
            float plainMid = RoadNear(plain, mid), cheapMid = RoadNear(cheap, mid), cheapCorner = RoadNear(cheap, corner);
            output.WriteLine($"road to (26, 13): {plainMid:0.0} m at 100, {cheapMid:0.0} m at 50; to the corner (26, 0): {cheapCorner:0.0} m at 50");
            Assert.True(plainMid > 6f, $"at 100 the road should go straight across, it passes {plainMid:0.0} m from the track's middle");
            Assert.True(cheapMid <= 1.5f, $"at 50 the road should follow the track, it passes {cheapMid:0.0} m from its middle");
            Assert.True(cheapCorner <= 2f, $"at 50 the road should turn at the track's corner, it passes {cheapCorner:0.0} m from it");
        }
    }
}
