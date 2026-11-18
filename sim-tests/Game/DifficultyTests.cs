using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov (Yassine): the difficulty picked at the start. Easy: a rift whose map row says "easy": false sleeps all game; normal: as before.</summary>
    public class DifficultyTests
    {
        static (int near0, int near1, Hollowtide.Game.Sim sim) Night(string difficulty)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
            Assert.True(map.Rifts.Count >= 2);
            map.Rifts[0].ClosedInEasy = true;   // the one that sends on night 1
            var o = new SimOptions { IgnoreFog = true, Difficulty = difficulty };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            int n0 = 0, n1 = 0;
            for (int night = 0; night < 3; night++)
            {
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                G.Run(sim, 20 * 30);
                var e = sim.World.Enemies;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s)) continue;
                    var at = new Vec2(e.x[s], e.y[s]);
                    if (Vec2.Dist(at, map.Rifts[0].Pos) < Vec2.Dist(at, map.Rifts[1].Pos)) n0++; else n1++;
                }
                if (n0 > 0) break;
            }
            return (n0, n1, sim);
        }

        [Fact]
        public void In_easy_the_sleeping_rift_sends_nothing_in_normal_both_send()
        {
            var easy = Night("easy");
            Assert.Equal("easy", easy.sim.Difficulty);
            Assert.True(easy.sim.Dormant(0));
            Assert.False(easy.sim.Dormant(1));
            Assert.Equal(0, easy.near0);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(easy.sim).Fill(s);
            Assert.True(s.RiftDormant[0]);
            Assert.Equal("easy", s.Difficulty);

            var normal = Night("normal");
            Assert.False(normal.sim.Dormant(0));
            Assert.True(normal.near0 > 0, "in normal it sends");
        }

        [Fact]
        public void The_run_log_header_keeps_easy()
        {
            var log = CommandLog.Read(new[] { CommandLog.Header(1, "abbey.json", 2, difficulty: "easy") });
            Assert.Equal("easy", log.Difficulty);
        }
    
        [Fact]
        public void In_easy_a_rift_opens_on_its_easy_night_and_a_night_plays_its_easy_rows()
        {
            Hollowtide.Game.Sim Make(string d)
            {
                var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
                map.Rifts[1].EasyOpensNight = 0;
                var o = new SimOptions { IgnoreFog = true, Difficulty = d };
                return Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            }
            Assert.True(Make("easy").Live(1));                                                  // easy: from night 0
            Assert.False(Make("normal").Live(1));                                               // normal: its opensNight 2
            var nw = new NightWaves { ByRift = new System.Collections.Generic.List<(string, WaveEntry)>(), EasyByRift = new System.Collections.Generic.List<(string, WaveEntry)>() };
            Assert.Same(nw.EasyByRift, nw.RiftRows(true));
            Assert.Same(nw.ByRift, nw.RiftRows(false));
        }
    }
}
