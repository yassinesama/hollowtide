using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 10 Nov: the valley map. One side per night, day roamers, belt only floor.
    public class ValleyTests
    {
        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            map.Prebuilt = null; // these tests are about the waves, not the starting base
            return Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true });
        }

        [Fact]
        public void One_rift_sends_each_night_never_three_running_and_boss_nights_open_both()
        {
            var sim = Valley();
            Assert.True(sim.Waves.OneRiftPerNight);
            var picks = new List<int>();
            var bossNights = new HashSet<int> { 3, 5, 7, 8, 9, 12 };
            for (int night = 1; night <= 12; night++)
            {
                Assert.Equal(night, sim.State.Clock.Day);
                Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
                var dusk = G.Run(sim, 1);
                int chosen = sim.State.Clock.ActiveRift;
                picks.Add(chosen);
                if (bossNights.Contains(night)) Assert.Equal(-1, chosen);
                else Assert.InRange(chosen, 0, 1);
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                var started = G.Run(sim, 1).Where(e => e.Type == (int)EventType.WaveStarted).ToList();
                Assert.Equal(chosen < 0 ? 2 : 1, started.Count);
                Assert.True(sim.Apply(new DebugSkipNight()).Ok);
                G.Run(sim, 2);
                if (night == 12) break;
                Assert.Equal(-1, sim.State.Clock.ActiveRift);
            }
            for (int i = 2; i < picks.Count; i++)
                Assert.False(picks[i] >= 0 && picks[i] == picks[i - 1] && picks[i] == picks[i - 2], "three nights running on one side: " + string.Join(",", picks));
        }

        [Fact]
        public void The_rift_chosen_event_comes_at_dusk_and_a_map_without_the_key_never_chooses()
        {
            var sim = Valley();
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            var ev = G.Run(sim, 1);
            // The admin phase jump raises its events on the next tick.
            Assert.Contains(ev, e => e.Type == (int)EventType.RiftChosen && e.Id == sim.State.Clock.ActiveRift && e.Other == 1);
            var plain = G.New();
            Assert.True(plain.Apply(new DebugSetPhase("dusk")).Ok);
            Assert.DoesNotContain(G.Run(plain, 1), e => e.Type == (int)EventType.RiftChosen);
            Assert.Equal(-1, plain.State.Clock.ActiveRift);
        }
    }
}
