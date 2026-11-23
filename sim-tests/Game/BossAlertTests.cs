using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 75 (Yassine accepted design's pick, "&lt;Boss name&gt; is coming, get ready"): at the dusk before a boss night the sim tells
    /// which boss is coming (BossComing, Clock.BossComing, the snapshot's BossComing and BossComingName), and BossArrived when it comes onto the map.
    /// </summary>
    public class BossAlertTests
    {
        readonly ITestOutputHelper output;
        public BossAlertTests(ITestOutputHelper o) { output = o; }

        (List<SimEvent> ev, Hollowtide.Game.Sim sim, int bossNight, int boss) RunToBossNight(int rules)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true, Rules = rules },
                tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 2; c.Calendar.DuskSeconds = 2; c.Calendar.NightSeconds = 60; c.NightCapSeconds = 60; });
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);   // the boss stays one
            int bossNight = -1, boss = -1;
            for (int n = 1; n <= 12 && bossNight < 0; n++)
            {
                sim.ComingWave(n, out int b);
                if (b >= 0) { bossNight = n; boss = b; }
            }
            Assert.True(bossNight > 0, "the first map has a boss night");
            var all = new List<SimEvent>();
            for (int g = 0; g < 20 * 200; g++)
            {
                all.AddRange(sim.Tick().ToArray());
                if (sim.State.Clock.Day > bossNight) break;
                if (sim.State.Clock.Day == bossNight && sim.State.Clock.Phase == Phase.Night && all.Any(e => e.Type == (int)EventType.BossArrived)) { all.AddRange(G.Run(sim, 2)); break; }
            }
            return (all, sim, bossNight, boss);
        }

        [Fact]
        public void The_boss_is_told_at_dusk_and_when_it_appears()
        {
            var (old, _, _, _) = RunToBossNight(GameRules.RulesBossAlert - 1);
            Assert.DoesNotContain(old, e => e.Type == (int)EventType.BossComing || e.Type == (int)EventType.BossArrived);

            var (ev, sim, night, boss) = RunToBossNight(World.RulesNow);
            var coming = ev.Where(e => e.Type == (int)EventType.BossComing).ToList();
            output.WriteLine($"boss night {night}, boss {sim.Content.Tables.Enemies[boss].Name}; told {coming.Count} time(s)");
            Assert.Single(coming);
            Assert.Equal(boss, coming[0].Kind);
            Assert.Equal(night, coming[0].Other);
            // told at that night's dusk, not before
            int at = ev.FindIndex(e => e.Type == (int)EventType.BossComing);
            var lastPhase = ev.Take(at + 1).Last(e => e.Type == (int)EventType.PhaseChanged);
            Assert.Equal((int)Phase.Dusk, lastPhase.Kind);
            Assert.Equal(night, lastPhase.Other);
            var arrived = ev.Where(e => e.Type == (int)EventType.BossArrived).ToList();
            Assert.NotEmpty(arrived);
            Assert.Equal(boss, arrived[0].Kind);
            Assert.Equal(1, arrived[0].Other);   // with its wave's release, at night
            Assert.True(sim.World.Enemies.TryResolve(arrived[0].Id, out _));
            // the clock and the snapshot hold it through the night
            Assert.Equal(boss, sim.State.Clock.BossComing);
            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            Assert.Equal(boss, snap.BossComing);
            Assert.Equal(sim.Content.Tables.Enemies[boss].Name, snap.BossComingName);
        }

        [Fact]
        public void No_boss_no_alert_and_dawn_clears_it()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true },
                tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 2; c.Calendar.DuskSeconds = 2; c.Calendar.NightSeconds = 4; c.NightCapSeconds = 4; });
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            sim.ComingWave(1, out int b1);
            Assert.True(b1 < 0, "night 1 has no boss");
            var ev = new List<SimEvent>();
            while (sim.State.Clock.Day == 1) ev.AddRange(sim.Tick().ToArray());
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.BossComing);
            Assert.Equal(-1, sim.State.Clock.BossComing);
        }

        /// <summary>World's scene (19 Nov night): a boss put in the night's rows by DebugSetNextNight, then DebugSetPhase dusk, is told too.</summary>
        [Fact]
        public void A_boss_in_the_nights_rows_is_told_at_a_debug_dusk()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true });
            Assert.True(sim.Apply(new DebugSetNextNight("bone_hound", 1)).Ok);
            var ev = new List<SimEvent>();
            ev.AddRange(G.Run(sim, 2));
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            ev.AddRange(G.Run(sim, 2));
            var told = ev.Where(e => e.Type == (int)EventType.BossComing).ToList();
            Assert.Single(told);
            Assert.Equal(sim.Content.Tables.FindEnemy("bone_hound"), told[0].Kind);
            Assert.Equal(told[0].Kind, sim.State.Clock.BossComing);
        }
    }
}
