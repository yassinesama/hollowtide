using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (his abbey night 5, run 2026-11-17-175412): the ember drake stood behind runners queueing at his wall, the ox stood at the rift
    /// mouth. Right of way: the bigger rank goes first, the smaller step aside.
    /// </summary>
    public class RightOfWayTests
    {
        readonly ITestOutputHelper output;
        public RightOfWayTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        internal static Hollowtide.Game.Sim HisNight5(int rules = -1)
        {
            var content = Path.Combine(Replays, "2026-11-17-175412-abbey-content");   // the content he played it on (content's folder that afternoon): his state loads only with it
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-17-175412-abbey.18977.state")), new SimOptions { CrowdSpacingScale = 1f, KeepSavedWaves = true });   // the night he played, not the fixture map's
            return sim;
        }

        internal static System.Collections.Generic.List<(int tick, Command cmd)> HisCommands() => CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-17-175412-abbey.jsonl"))).Commands;

        void Probe()
        {
            var sim = HisNight5();
            var cmds = HisCommands();
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            output.WriteLine($"tick {sim.TickCount} day {sim.State.Clock.Day} phase {sim.State.Clock.Phase} rules {sim.World.Rules}");
            var e = sim.World.Enemies;
            var t = sim.Content.Tables;
            for (int k = 0; k < 20 * 200; k++)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                sim.Tick();
                if (k % (20 * 5) != 0) continue;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || !t.Enemies[e.kind[s]].Boss) continue;
                    int near = 0;
                    for (int j = 0; j < e.High; j++) if (j != s && e.IsAlive(j) && (e.x[j] - e.x[s]) * (e.x[j] - e.x[s]) + (e.y[j] - e.y[s]) * (e.y[j] - e.y[s]) < 9) near++;
                    output.WriteLine($"t+{k / 20}s {sim.State.Clock.Phase} {t.Enemies[e.kind[s]].Name} hp {e.hp[s]:0} at ({e.x[s]:0.0},{e.y[s]:0.0}) state {(EnemyState)e.state[s]} target {e.targetId[s]} still {e.stillFor[s]:0.0} nopath {sim.World.NoPath(s)} within3m {near} charge {e.chargeLeft[s]:0.0}");
                }
            }
        }

        /// <summary>His run: where the ox stands 70 s into night 5 (it stood at the rift mouth, 37 -27.5, from 50 s to 85 s under rules 27).</summary>
        internal static Vec2 OxAt70(int rules)
        {
            var sim = HisNight5();
            sim.World.Rules = rules;
            var cmds = HisCommands();
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            for (int k = 0; k < 20 * 70; k++)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                sim.Tick();
            }
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && sim.Content.Tables.Enemies[e.kind[s]].Name == "rift_ox") return new Vec2(e.x[s], e.y[s]);
            return new Vec2(float.NaN, float.NaN);
        }

        /// <summary>A walled square round the fire, the pack of runners at its north side, the boss behind them: how near the wall the boss gets in 30 s.</summary>
        internal static float BossToWall(string boss, int rules, ITestOutputHelper output = null)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var c = new[] { h + new Vec2(-8, -8), h + new Vec2(8, -8), h + new Vec2(8, 8), h + new Vec2(-8, 8) };
            for (int i = 0; i < 4; i++) { var r = sim.Apply(new PlaceWall(c[i], c[(i + 1) % 4], "palisade")); Assert.True(r.Ok, r.ToString()); }
            G.Run(sim, 20 * 10);
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) { sim.World.Walls.items[s].MaxHp = 1e7f; sim.World.Walls.items[s].Hp = 1e7f; }
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(0, 12), 30, 1f)).Ok);
            G.Run(sim, 20 * 6);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt(boss, h + new Vec2(0, 20), 1, 1f)).Ok);
            var e = sim.World.Enemies;
            int bk = sim.Content.Tables.FindEnemy(boss);
            float best = float.MaxValue;
            for (int k = 0; k < 20 * 30; k++)
            {
                sim.Tick();
                for (int s = 0; s < e.High; s++)
                    if (e.IsAlive(s) && e.kind[s] == bk) best = System.Math.Min(best, e.y[s] - (h.y + 8) - sim.Content.Tables.Enemies[bk].Radius);
            }
            output?.WriteLine($"{boss} rules {rules}: nearest {best:0.00} m off the wall");
            return best;
        }

        [Theory]
        [InlineData("bone_dragon")]   // 19 Nov night: the ember drake is dropped (design); the bone dragon is the walking boss left
        [InlineData("shield_husk")]
        public void A_boss_or_a_shield_behind_a_pack_at_the_wall_reaches_the_wall(string kind)
        {
            float old = BossToWall(kind, World.RulesRightOfWay - 1, output), now = BossToWall(kind, World.RulesRightOfWay, output);
            Assert.True(now < 0.6f, $"{kind} reaches the wall under right of way ({now:0.00} m off)");
            if (kind == "shield_husk") Assert.True(old > 0.8f, $"before, the pack held it off ({old:0.00} m)");   // the bone dragon is too big to be held off either way
        }

        [Fact]
        public void His_night_5_ox_leaves_the_rift_mouth_through_the_pack()
        {
            var mouth = new Vec2(37f, -27.5f);
            var old = OxAt70(World.RulesRightOfWay - 1);
            var now = OxAt70(World.RulesRightOfWay);
            output.WriteLine($"ox at 70 s: before {old}, now {now}");
            Assert.True(Vec2.Dist(old, mouth) < 3f, "under rules 27 the pack held it at the rift mouth");
            Assert.True(Vec2.Dist(now, mouth) > 10f, "with right of way it is on its way");
        }

        /// <summary>The probe of his run (left for the next look): every boss every 5 s, where, doing what, how crowded.</summary>
        [Fact(Skip = "a probe: run by hand")]
        public void Probe_bosses() => Probe();
    }
}
