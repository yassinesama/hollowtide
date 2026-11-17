using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 16 Nov, rules 19 (Yassine): a night ends when its wave is cleared, at most a cap; reaching the cap is a finding ("I'd rather spot bugs and
    /// blocked char"): who is left, where, doing what. And waves come by day too, from the map's "day" rows.
    /// </summary>
    public class NightClearTests
    {
        [Fact]
        public void An_empty_night_ends_at_once_and_a_night_at_its_cap_lists_who_is_left()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, tweak: c => c.NightCapSeconds = 10);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugFireImmortal(true));
            Assert.True(sim.Apply(new DebugSetPhase("Night")).Ok);
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            Assert.NotEqual(Phase.Night, sim.State.Clock.Phase);                                // cleared: nobody alive, nobody to come

            Assert.True(sim.Apply(new DebugSetPhase("Night")).Ok);
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(60, 60), 1);   // far: still walking at the cap
            Assert.True(sim.State.NightEnemiesLeft >= 1);
            Assert.InRange(sim.State.NightCapSecondsLeft, 0.1f, 10f);
            bool capped = false;
            for (int t = 0; t < 20 * 12 && !capped; t++) foreach (var e in sim.Tick()) capped |= e.Type == (int)EventType.NightCapped;
            Assert.True(capped, "the cap is said");
            Assert.Contains(sim.State.CapSurvivors, s => s.Id == id && s.Kind == "runner");
            Assert.Equal(-1, sim.State.NightEnemiesLeft);                                       // by day
            Assert.True(sim.World.Enemies.TryResolve(id, out _), "it goes on by day");
        }

        [Fact]
        public void The_abbeys_day_brings_its_own_wave_in_the_day_form()
        {
            var sim = G.New(map: MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), o: new SimOptions { StartLevel = 2 });
            sim.Apply(new DebugFireImmortal(true));
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);                                    // night 0 over: day 1
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int runner = sim.Content.Tables.FindEnemy("runner");
            int coming = sim.State.ToCome.Where(c => c.kind == runner).Sum(c => c.count);
            Assert.True(coming > 0, "the day's runners are on their way");
            Assert.True(sim.State.ToCome.All(c => c.seconds > 0), "none comes out at once: from a quarter of the day");
            bool spawnedByDay = false;
            for (int t = 0; t < 20 * 150 && sim.State.Clock.Phase == Phase.Day && !spawnedByDay; t++)
            {
                sim.Tick();
                var e = sim.World.Enemies;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && e.kind[s] == runner && sim.World.FormOf(s) == Forms.Day) spawnedByDay = true;
            }
            Assert.True(spawnedByDay, "a runner of the day's wave walks in its day form");
        }
    }
}
