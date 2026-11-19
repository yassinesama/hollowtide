using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (design: tune his next nights without restarting his game): limits.json enemyCountScale, enemyHpScale and enemyDamageScale, read
    /// fresh from content when his saved game is resumed.
    /// </summary>
    public class TuningKnobTests
    {
        readonly ITestOutputHelper output;
        public TuningKnobTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int spawned, float runnerHp, float hit) Night(float count, float hp, float damage)
        {
            string dir = Path.Combine(Replays, "2026-11-18-223021-abbey-content");
            var c = ContentSet.FromDirectory(dir);
            c.Limits["enemyCountScale"] = count; c.Limits["enemyHpScale"] = hp; c.Limits["enemyDamageScale"] = damage;
            var map = MapData.FromFile(Path.Combine(dir, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, c, File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-223021-abbey.11276.state")), new SimOptions { CrowdSpacingScale = 1f });
            var w = sim.World;
            var seen = new HashSet<int>();
            for (int e = 0; e < w.Enemies.High; e++) if (w.Enemies.IsAlive(e)) seen.Add(w.Enemies.IdOf(e));
            int before = seen.Count, survived = sim.State.NightsSurvived;
            float runnerHp = 0, hit = 0;
            for (int t = 0; t < 20 * 900 && sim.State.NightsSurvived == survived && sim.State.Outcome == Outcome.Running; t++)
            {
                int was = sim.TickCount;
                sim.Tick();
                for (int e = 0; e < w.Enemies.High; e++)
                {
                    if (!w.Enemies.IsAlive(e) || !seen.Add(w.Enemies.IdOf(e))) continue;
                    if (sim.Content.Tables.Enemies[w.Enemies.kind[e]].Name == "runner" && runnerHp == 0) { runnerHp = w.Enemies.maxHp[e] / w.Enemies.strength[e]; hit = w.EnemyDamage(e, 10f) / w.Enemies.strength[e]; }
                }
                if (sim.TickCount == was) break;
            }
            output.WriteLine($"count x{count}, hp x{hp}, damage x{damage}: {seen.Count - before} came out, a runner {runnerHp} hp, a 10 hit lands {hit:0.0}");
            return (seen.Count - before, runnerHp, hit);
        }

        [Fact]
        public void The_knobs_scale_his_resumed_night()
        {
            var plain = Night(1f, 1f, 1f);
            var tuned = Night(0.1f, 2f, 3f);
            Assert.True(tuned.spawned * 4 < plain.spawned, $"{tuned.spawned} with a tenth, {plain.spawned} as written");
            Assert.Equal(plain.runnerHp * 2f, tuned.runnerHp, 1);
            Assert.Equal(plain.hit * 3f, tuned.hit, 1);
        }
    }
}
