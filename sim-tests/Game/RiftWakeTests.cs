using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov (Yassine: the west rift sleeps until the first winter is over): a rift asleep until its opensNight, drawn dormant, waking at that dawn.</summary>
    public class RiftWakeTests
    {
        [Fact]
        public void A_rift_sleeps_until_its_first_night_and_wakes_at_that_dawn()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "maps", "abbey-17nov.json"));
            map.Rifts[1].OpensNight = 2;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Dormant(1));
            Assert.False(sim.Dormant(0));
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.True(s.RiftDormant[1]);
            bool woke = false;
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            for (int i = 0; i < 20 * 400 && !woke; i++)
            {
                if (i % 20 == 0) sim.Apply(new DebugKillAllEnemies());
                woke |= sim.Tick().ToArray().Any(e => e.Type == (int)EventType.RiftWoke && e.Other == 2);
            }
            Assert.True(woke, "it woke at the dawn of night 2");
            Assert.False(sim.Dormant(1));
        }
    
        [Fact]
        public void Past_the_last_listed_night_a_rift_grows_from_its_own_last_rows()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "maps", "abbey-17nov.json"));
            var o = new SimOptions { IgnoreFog = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            var nights = sim.Waves.Nights;
            Assert.NotNull(sim.Waves.AfterLast);
            var last = nights.OrderBy(n => n.Night).Last();
            Assert.NotNull(last.ByRift);
            string name = map.Rifts[0].Name;
            last.ByRift.RemoveAll(r => r.rift == name);                                        // the last night lists only the other rift
            var rows = new System.Collections.Generic.List<WaveEntry>();
            sim.WaveFor(last.Night + 1, rows, out _, out _, 0, 0);
            Assert.NotEmpty(rows);                                                              // before: nothing for it
        }
    }
}
