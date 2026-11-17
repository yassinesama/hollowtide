using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "The ground itself, and the dead soil as the enemy's home, 10 Nov 2026".
    public class DeadSoilTests
    {
        static Hollowtide.Game.Sim Hold(System.Action<ContentSet> change = null, bool deadSoil = true)
        {
            var c = G.Content();
            change?.Invoke(c);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            if (!deadSoil) map.DeadSoil.Clear();
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.World.Rules = World.RulesGroups - 1;   // 15 Nov: the gathering by day is the rule of games begun before level 12 (EnemyGroupTests has today's)
            return sim;
        }

        static IEnumerable<int> Wave(Hollowtide.Game.Sim sim)
        {
            var e = sim.World.Enemies;
            return Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.tag[s] >= 1 && e.tag[s] <= sim.State.Rifts.Count && !sim.Content.Tables.Enemies[e.kind[s]].Stationary); // not the rift wardens
        }

        [Fact]
        public void By_day_an_enemy_on_dead_soil_lives_and_one_off_it_burns()
        {
            var sim = Hold(c => c.Enemies["runner"]["speed"] = 0.01, deadSoil: true);
            Assert.True(sim.Map.DeadSoil.Count > 0);
            G.Run(sim, 2);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int runner = sim.Content.Tables.FindEnemy("runner");
            var rift = sim.State.Rifts[0].Pos;
            Assert.True(sim.World.OnDeadSoil(rift));
            int onSoil = sim.World.SpawnEnemy(runner, rift, 0);
            int offSoil = sim.World.SpawnEnemy(runner, sim.Map.Hearthfire + new Vec2(6, 6), 0);
            Assert.False(sim.World.OnDeadSoil(sim.Map.Hearthfire + new Vec2(6, 6)));
            G.Run(sim, 20 * 20);
            Assert.True(sim.World.Enemies.TryResolve(onSoil, out _), "on the dead soil it lives through the day");
            Assert.False(sim.World.Enemies.TryResolve(offSoil, out _), "off it the light burns it");
        }

        [Fact]
        public void Tonights_wave_gathers_on_the_dead_soil_by_day_and_leaves_on_the_nights_own_schedule()
        {
            var sim = Hold();
            int expected = 0;
            var rows = new List<WaveEntry>();
            for (int i = 0; i < sim.State.Rifts.Count; i++)
            {
                if (!sim.RiftSends(i)) continue;
                sim.WaveFor(1, rows, out int boss, out int bossRift, i);
                expected += rows.Sum(r => r.Count) + (boss >= 0 && bossRift == i ? 1 : 0);
            }
            Assert.True(expected > 0);
            var dayEvents = G.Run(sim, 20 * 30);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.DoesNotContain(dayEvents, x => x.Type == (int)EventType.WaveStarted || x.Type == (int)EventType.RiftChosen); // told at dusk and night, as before
            var early = Wave(sim).ToList();
            Assert.NotEmpty(early);                                                                // it is coming out already
            var e = sim.World.Enemies;
            Assert.All(early, s => Assert.True(e.Gathering[s] && e.HomeRadius[s] > 0, "leashed on the dead soil"));
            int ticks = 0;
            while (sim.State.Clock.Phase == Phase.Day && ticks++ < 20 * 900) sim.Tick();
            Assert.Equal(Phase.Dusk, sim.State.Clock.Phase);
            var gathered = Wave(sim).ToList();
            Assert.All(gathered, s => Assert.True(e.Gathering[s], "still waiting at dusk"));
            Assert.Equal(expected, gathered.Count + sim.World.PendingSpawns);                      // the night's total, no more, no less
            var night = new List<SimEvent>();
            while (sim.State.Clock.Phase != Phase.Night && ticks++ < 20 * 900) night.AddRange(sim.Tick().ToArray());
            night.AddRange(G.Run(sim, 1));
            Assert.Contains(night, x => x.Type == (int)EventType.WaveStarted);
            int before = Wave(sim).Count() + sim.World.PendingSpawns;
            var start = Wave(sim).ToDictionary(s => e.IdOf(s), s => Vec2.Dist(new Vec2(e.X[s], e.Y[s]), sim.Map.Hearthfire));
            G.Run(sim, 20 * 40);
            Assert.True(Wave(sim).Count() + sim.World.PendingSpawns <= before, "night does not send the wave a second time");
            Assert.All(Wave(sim), s => Assert.False(e.Gathering[s] && e.releaseIn[s] <= 0, "released when its turn came"));
            int closer = start.Count(kv => e.TryResolve(kv.Key, out int s) && Vec2.Dist(new Vec2(e.X[s], e.Y[s]), sim.Map.Hearthfire) < kv.Value - 3f);
            Assert.True(closer > 0, "the gathered wave marches on the core");
        }

        [Fact]
        public void A_gathering_enemy_fights_a_unit_that_comes_close()
        {
            var sim = Hold();
            G.Run(sim, 20 * 60);
            var e = sim.World.Enemies;
            int s0 = Wave(sim).First();
            var at = new Vec2(e.X[s0], e.Y[s0]);
            sim.Apply(new DebugSpawnUnit("knight", at + new Vec2(4, 0), 1));
            var ev = G.Run(sim, 20 * 10);
            Assert.Contains(ev, x => x.Type == CoreEvents.Hit && Ids.Kind(x.Id) == Ids.KindUnit);
        }

        [Fact]
        public void On_the_valley_day_one_gathers_on_the_dead_soil_of_the_one_rift_picked()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            Assert.True(map.DeadSoil.Count > 0);
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.World.Rules = World.RulesGroups - 1;   // 15 Nov: the gathering by day, before level 12
            G.Run(sim, 20 * 100);                                                                 // well into day 1 (a 2 minute day since content 169880c)
            Assert.Equal(1, sim.State.Clock.Day);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int active = sim.State.Clock.ActiveRift;
            Assert.InRange(active, 0, 1);
            var e = sim.World.Enemies;
            var gathered = Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.Gathering[s]).ToList();
            var near = new int[2];
            foreach (int s in gathered)
                for (int r = 0; r < 2; r++)
                    if (Vec2.Dist(new Vec2(e.X[s], e.Y[s]), sim.State.Rifts[r].Pos) < 40f) near[r]++;
            Assert.True(near[active] > 10, $"rift {active} picked, {gathered.Count} gathering, west {near[0]}, east {near[1]}, day lasts {sim.State.Clock.SecondsLeftInPhase + 152:0} s");
            Assert.Equal(0, near[1 - active]);
        }

        [Theory]
        [InlineData("Night", 0)]
        [InlineData("Dusk", 0)]
        [InlineData("Night", 20 * 30)]
        [InlineData("Dusk", 20 * 30)]
        public void A_forced_dusk_or_night_on_the_valley_picks_one_rift_and_says_so(string phase, int ticksFirst)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            G.Run(sim, ticksFirst);
            sim.Apply(new DebugSetPhase("Day"));
            sim.Apply(new DebugSetPhase(phase));
            var ev = G.Run(sim, 1);
            Assert.InRange(sim.State.Clock.ActiveRift, 0, 1);
            Assert.Contains(ev, x => x.Type == (int)EventType.RiftChosen && x.Id == sim.State.Clock.ActiveRift);
        }

        [Fact]
        public void A_map_without_dead_soil_sends_its_wave_at_night_as_before()
        {
            var sim = Hold(deadSoil: false);
            G.Run(sim, 20 * 60);
            Assert.Empty(Wave(sim));
            Assert.Equal(0, sim.gatheredNight);
        }
    }
}
