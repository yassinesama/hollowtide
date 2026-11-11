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
            return Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true });
        }

        [Fact]
        public void The_next_night_counts_the_one_rift_that_sends_not_both()
        {
            var sim = Valley();
            G.Run(sim, 2);
            var line = sim.State.NextNight.Single(l => l.Kind == "runner");
            var rows = new List<WaveEntry>();
            sim.WaveFor(1, rows, out _, out _);
            Assert.Equal(rows.Single(r => sim.Content.Tables.Enemies[r.Enemy].Name == "runner").Count, line.Count); // 11 Nov: was twice that, both rifts counted
        }

        [Fact]
        public void One_rift_sends_each_night_never_three_running_and_boss_nights_open_both()
        {
            var sim = Valley();
            Assert.True(sim.Waves.OneRiftPerNight);
            var picks = new List<int>();
            var bossNights = new HashSet<int>();                                                // the nights content gives a boss
            var scratch = new List<WaveEntry>();
            for (int n = 1; n <= 12; n++) { sim.WaveFor(n, scratch, out int b, out _); if (b >= 0) bossNights.Add(n); }
            Assert.NotEmpty(bossNights);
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
                // The valley has dead soil: tomorrow night's side is picked at dawn (ActiveRift shows it), told at dusk.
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
    
        [Fact]
        public void The_valley_floor_takes_belts_but_no_building()
        {
            var sim = Valley();
            sim.Apply(new DebugBuildRadius(0));
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            var g = sim.World.Grid;
            int found = -1;
            for (int c = 0; c < g.Width * g.Height && found < 0; c++)
            {
                int x = c % g.Width, y = c / g.Width;
                if (x < 3 || y < 3 || x >= g.Width - 3 || y >= g.Height - 3) continue;
                bool all = true;
                for (int dy = -2; dy <= 2 && all; dy++) for (int dx = -2; dx <= 2 && all; dx++) all = g.beltOnly[(y + dy) * g.Width + x + dx] && !g.Solid((y + dy) * g.Width + x + dx, false);
                if (all) found = c;
            }
            Assert.True(found >= 0, "the valley has a belt only floor");
            var at = g.CellCentre(found);
            var tower = sim.Check(new PlaceBuilding("arrow_tower", sim.SnapBuilding(at, 2), 0));
            Assert.Equal("belt_only", tower.Reason);
            var belt = sim.Check(new PlaceBelt(new List<Vec2> { at + new Vec2(-4, 0), at + new Vec2(4, 0) }));
            Assert.True(belt.Ok, belt.ToString());
            var home = sim.Check(new PlaceBuilding("arrow_tower", sim.SnapBuilding(sim.Map.Hearthfire + new Vec2(8, 8), 2), 0));
            Assert.NotEqual("belt_only", home.Reason);
        }

        [Fact]
        public void Day_roamers_are_kept_near_their_rift_and_go_for_a_unit_that_comes_close()
        {
            var sim = Valley();
            var groups = sim.Waves.Roamers;
            Assert.Equal(4, groups.Count);
            G.Run(sim, 20 * 3);
            var e = sim.World.Enemies;
            var roamers = Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.HomeRadius[s] > 0 && e.tag[s] < 0).ToList();
            Assert.Equal(groups.Sum(g => g.Count), roamers.Count);
            G.Run(sim, 20 * 30);
            var rifts = sim.State.Rifts;
            foreach (int s in Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.HomeRadius[s] > 0 && e.tag[s] < 0))
            {
                var p = new Vec2(e.X[s], e.Y[s]);
                Assert.True(rifts.Any(r => Vec2.Dist(r.Pos, p) <= e.HomeRadius[s] + 2f), $"a roamer at {p} strayed from its rift");
            }
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            // A knight walks up to the first rift: the roamers there go for it.
            var riftPos = rifts[0].Pos;
            sim.Apply(new DebugSpawnUnit("knight", riftPos + new Vec2(3, 0), 1));
            var ev = G.Run(sim, 20 * 15);
            Assert.Contains(ev, x => x.Type == CoreEvents.Hit && Ids.Kind(x.Id) == Ids.KindUnit);
            // Killed, they come back by day.
            foreach (int s in Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.HomeRadius[s] > 0 && e.tag[s] < 0)) sim.World.Enemies.hp[s] = 0;
            G.Run(sim, 20 * 3);
            Assert.Equal(groups.Sum(g => g.Count), Enumerable.Range(0, e.High).Count(s => e.IsAlive(s) && e.HomeRadius[s] > 0 && e.tag[s] < 0));
        }
}
}
