using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 82 (content: the day's bats late in the day as night 1's scout; "one runner every N seconds for the whole day"): a day
    /// row's delaySeconds starts its groups that far into the day; everySeconds makes it a steady trickle, one spawn job for the whole day.
    /// </summary>
    public class DayRowsTests
    {
        readonly ITestOutputHelper output;
        public DayRowsTests(ITestOutputHelper o) { output = o; }

        List<(Vec2 pos, int kind, int count, float seconds, int tag)> AtDawn(int rules)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, TestGame.Options(so => { so.FireCannotGoOut = true; so.Rules = rules; }));
            var t = sim.Content.Tables;
            var night1 = sim.Waves.Nights.First(n => n.Night == 1);
            night1.Day = new List<(string rift, WaveEntry row)>
            {
                ("rift_b", new WaveEntry { Enemy = t.FindEnemy("bat"), Count = 3, Groups = 3, DelaySeconds = 60 }),
                ("rift_b", new WaveEntry { Enemy = t.FindEnemy("runner"), Count = 1, EverySeconds = 20 }),
            };
            for (int g = 0; g < 20 * 300 && !(sim.State.Clock.Day == 1 && sim.State.Clock.Phase == Phase.Day); g++) sim.Tick();
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            sim.World.ClearSpawnJobs();   // the abbey may open by day (content's opening): its day 1 was scheduled before the rows above
            sim.ScheduleDayWave();
            var jobs = new List<(Vec2 pos, int kind, int count, float seconds, int tag)>();
            sim.World.PendingJobs(jobs);
            output.WriteLine($"rules {rules}, day {sim.State.Clock.Day} ({sim.State.Clock.SecondsLeftInPhase:0} s left): " + string.Join("; ", jobs.Select(j => $"{t.Enemies[j.kind].Name} x{j.count} in {j.seconds:0} s")));
            return jobs.Where(j => t.Enemies[j.kind].Name == "bat" || t.Enemies[j.kind].Name == "runner").ToList();
        }

        [Fact]
        public void A_day_row_waits_its_delay_and_a_trickle_comes_all_day()
        {
            var old = AtDawn(World.RulesDayRows - 1);
            Assert.Contains(old, j => j.count == 1 && j.seconds < 59f);   // the bats spread from a quarter of the day, the delay unread
            var now = AtDawn(World.RulesNow);
            var bats = now.Where(j => j.count == 1 && j.seconds >= 59f).ToList();
            Assert.True(now.Count(j => j.seconds >= 59f && j.count == 1) >= 3, "three bat groups, the first a minute in");
            var trickle = now.Where(j => j.count > 3).ToList();
            Assert.Single(trickle);   // the runners: one job
            Assert.InRange(trickle[0].seconds, 19f, 21f);
        }
    }
}
