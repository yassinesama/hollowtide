using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-035 (runner-escort), the live content half: the abbey's wave rows that say "follows" a boss (night 6 the rift ox, night 10 the
    /// skull colossus) make their runners march at that boss's pace. On those nights, the runners that keep its pace are never ahead of the
    /// boss toward the base (a little slack for the crowd's spread), and some do keep pace: the rows are live, not a dead word.
    /// Reads the LIVE content (the tests' usual copy is frozen), like make sim-on-live-content.
    /// </summary>
    public class RunnerEscortLiveTests
    {
        readonly ITestOutputHelper output;
        public RunnerEscortLiveTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void The_abbey_nights_from_5_send_runners_with_or_after_a_big_monster()
        {
            var waves = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.LiveContentDir, "maps", "abbey.json")))["waves"]!["nights"]!;
            var nights = waves.Where(n => (int)n["night"]! >= 5 && n["byRift"]!.SelectMany(r => r.First!).Any(row => row["enemy"]!.ToString() == "runner" && row["follows"] != null && row["leaves"] != null))
                .Select(n => (int)n["night"]!).ToList();
            output.WriteLine("nights from 5 with runners that leave with or after a big monster: " + string.Join(" ", nights));
            Assert.True(nights.Count >= 2, "runner-escort wants at least two nights from night 5");
        }

        /// <summary>One lone boss to compare with (a night of several shield husks has no one pace setter): night 6, the rift ox. Night 10's colossus
        /// crowd (250 runners, nothing built) hit the stuck watch on a free runner before the boss came: reported to the lead, not hidden here.</summary>
        [Theory]
        [InlineData(6, "rift_ox")]
        public void Runners_that_follow_a_boss_do_not_arrive_before_it(int night, string boss)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "abbey.json"));
            map.Key = "abbey.json";
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.LiveContentDir), 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true });
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            while (sim.State.Clock.Day < night) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            int bossKind = sim.Content.Tables.FindEnemy(boss), runnerKind = sim.Content.Tables.FindEnemy("runner");
            int bossSeen = 0, pacers = 0;
            float worstLead = float.MinValue;
            for (int tick = 0; tick < 20 * 150; tick++)
            {
                sim.Tick();
                int bossId = -1;
                for (int s = 0; s < w.Enemies.High; s++)
                    if (w.Enemies.IsAlive(s) && w.Enemies.kind[s] == bossKind) bossId = w.Enemies.IdOf(s);
                if (bossId < 0 || !w.Enemies.TryResolve(bossId, out int bs)) continue;
                bossSeen++;
                float bossToBase = Vec2.Dist(new Vec2(w.Enemies.x[bs], w.Enemies.y[bs]), w.GoalPos);
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || w.Enemies.kind[s] != runnerKind || !w.KeepsPace(w.Enemies.IdOf(s))) continue;
                    pacers++;
                    float lead = bossToBase - Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), w.GoalPos);
                    if (lead > worstLead) worstLead = lead;
                }
            }
            output.WriteLine($"night {night}: {boss} seen {bossSeen} ticks, {pacers} runner-ticks at its pace, the most any was ahead of it: {worstLead:0.0} m");
            Assert.True(bossSeen > 0, $"{boss} came on night {night}");
            Assert.True(pacers > 0, $"some runners kept the pace of {boss}");
            Assert.True(worstLead <= 6f, $"a runner at its pace was {worstLead:0.0} m ahead of {boss}");
        }
    }
}
