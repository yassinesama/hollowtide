using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov, rules 96 (board hollowtide/runner-escort, Yassine: "the runners should be part with the tank and ox, not running in front always ...
    /// once it attacks, it should run wild ... once we are close to the base", then "the rush runner wave could even be after you've already
    /// sent the ox"): a wave row's "leaves" says when its members set off: at once, with the kind it follows (at that one's pace), or after it.
    /// </summary>
    public class WavePaceTests
    {
        readonly ITestOutputHelper output;
        public WavePaceTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>A slow walker that hunts only the base: the pace setter of these tests (a copy of the runner at 2 metres a second).</summary>
        sealed class Scene
        {
            public Hollowtide.Game.Sim Sim = null!;
            public World W = null!;
            public int Tank, TankKind, RunnerKind;
            public readonly List<int> Runners = new List<int>();
            public Vec2 Pos(int id) => W.Enemies.TryResolve(id, out int s) ? new Vec2(W.Enemies.x[s], W.Enemies.y[s]) : default;
            public float ToBase(int id) => Vec2.Dist(Pos(id), W.GoalPos);
            public bool Alive(int id) => W.Enemies.TryResolve(id, out int s) && W.Enemies.hp[s] > 0;
            public void Run(int ticks) { for (int i = 0; i < ticks; i++) Sim.Tick(); }
        }

        Scene Make(int rules, float paceBreakOff, float tankAt = 40f, string? setter = null)
        {
            var c = G.Content();
            var tank = (JObject)c.Enemies["runner"].DeepClone();
            tank["speed"] = 2; tank["hp"] = 100000;
            c.Enemies["test_tank"] = tank;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sc = new Scene { Sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o) };
            sc.W = sc.Sim.World;
            var t = sc.Sim.Content.Tables;
            Assert.True(sc.Sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sc.Sim.Apply(new DebugSetPhase("night")).Ok);
            sc.TankKind = t.FindEnemy(setter ?? "test_tank"); sc.RunnerKind = t.FindEnemy("runner");
            var h = sc.Sim.State.Hearthfire.Pos;
            sc.Tank = sc.W.SpawnEnemy(sc.TankKind, h + new Vec2(0, tankAt), -1);
            for (int i = 0; i < 4; i++)
            {
                int r = sc.W.SpawnEnemy(sc.RunnerKind, h + new Vec2(-1.5f + i, tankAt + 1.5f), -1);
                sc.W.Follows(r, sc.TankKind);
                if (paceBreakOff != 0f) sc.W.Paces(r, paceBreakOff);
                sc.Runners.Add(r);
            }
            return sc;
        }

        /// <summary>How far the farthest runner is ahead of the tank toward the base, in metres (below 0: all behind it).</summary>
        static float Lead(Scene sc) => sc.Runners.Where(sc.Alive).Select(r => sc.ToBase(sc.Tank) - sc.ToBase(r)).DefaultIfEmpty(float.MinValue).Max();

        [Fact]
        public void Runners_that_leave_with_a_tank_march_at_its_pace()
        {
            var before = Make(World.RulesPace - 1, 5f);
            before.Run(8 * Ticks);
            var now = Make(World.RulesNow, 5f);
            float most = 0f;
            for (int i = 0; i < 8 * Ticks; i++) { now.Run(1); if (i > Ticks) most = Math.Max(most, Lead(now)); }
            output.WriteLine($"after 8 s: before rules 96 the runners lead the tank by {Lead(before):0.0} m; now by {Lead(now):0.0} m (at most {most:0.0} m)");
            Assert.True(Lead(before) > 15f, "before, they ran ahead");
            Assert.True(most <= 3f, $"they kept with it: {most:0.0} m ahead at most");
            Assert.True(now.ToBase(now.Tank) < 40f - 10f, "the group walked on");
            Assert.All(now.Runners, r => Assert.True(now.W.KeepsPace(r)));
        }

        [Fact]
        public void Close_to_the_base_they_break_off_and_run()
        {
            var sc = Make(World.RulesNow, 0f);
            float start = sc.ToBase(sc.Tank);
            foreach (int r in sc.Runners) sc.W.Paces(r, start - 8f);   // 8 metres of march, then the rush
            sc.Run(3 * Ticks);
            Assert.True(Lead(sc) <= 3f, "still together on the march");
            Assert.All(sc.Runners, r => Assert.True(sc.W.KeepsPace(r)));
            sc.Run(9 * Ticks);
            output.WriteLine($"break-off {start - 8f:0} m from the base: 12 s in the runners lead by {Lead(sc):0.0} m");
            Assert.All(sc.Runners, r => Assert.False(sc.W.KeepsPace(r)));
            Assert.True(Lead(sc) > 8f, $"they ran on at their own speed: {Lead(sc):0.0} m ahead");
        }

        [Fact]
        public void When_the_pace_setter_dies_they_go_at_their_own_speed()
        {
            var sc = Make(World.RulesNow, 5f, tankAt: 50f);
            sc.Run(3 * Ticks);
            Assert.True(Lead(sc) <= 3f);
            sc.W.Enemies.TryResolve(sc.Tank, out int ts);
            var tankAt = sc.Pos(sc.Tank);
            sc.W.Enemies.hp[ts] = 0;
            sc.Run(5 * Ticks);
            float ahead = sc.Runners.Max(r => Vec2.Dist(tankAt, sc.W.GoalPos) - sc.ToBase(r));
            output.WriteLine($"tank killed 3 s in; 5 s later the runners are {ahead:0.0} m past where it fell");
            Assert.All(sc.Runners, r => Assert.False(sc.W.KeepsPace(r)));
            Assert.True(ahead > 12f, $"{ahead:0.0} m: at the runner's speed, not the tank's");
        }

        [Fact]
        public void Runners_that_leave_after_wait_until_the_tank_attacks()
        {
            var sc = Make(World.RulesNow, World.WaitsForIt, tankAt: 30f);
            var starts = sc.Runners.Select(sc.Pos).ToList();
            int attackedAt = -1;
            for (int i = 0; i < 40 * Ticks && attackedAt < 0; i++)
            {
                sc.Run(1);
                if (sc.W.Enemies.TryResolve(sc.Tank, out int ts) && sc.W.Enemies.state[ts] == (byte)EnemyState.Attacking) attackedAt = i;
            }
            Assert.True(attackedAt > 0, "the tank reached the base and struck");
            float moved = sc.Runners.Select((r, i) => Vec2.Dist(sc.Pos(r), starts[i])).Max();
            Assert.True(moved < 1.5f, $"they waited where they stood until it struck: moved {moved:0.0} m");
            sc.Run(4 * Ticks);
            float rushed = sc.Runners.Select((r, i) => Vec2.Dist(sc.Pos(r), starts[i])).Max();
            output.WriteLine($"tank struck at {attackedAt / (float)Ticks:0.0} s; the runners had moved {moved:0.0} m, 4 s later {rushed:0.0} m");
            Assert.True(rushed > 10f, "then they rushed");
            Assert.All(sc.Runners, r => Assert.False(sc.W.KeepsPace(r)));
        }

        [Fact]
        public void A_row_that_leaves_with_waits_at_the_portal_for_its_pace_setter()
        {
            var sc = Make(World.RulesNow, 0f);
            foreach (int id in sc.Runners.Append(sc.Tank)) { sc.W.Enemies.TryResolve(id, out int s); sc.W.Enemies.hp[s] = 0; }   // only the spawn jobs' ones here
            sc.Run(Ticks);
            var h = sc.Sim.State.Hearthfire.Pos;
            var at = h + new Vec2(10, 40);
            sc.W.AddSpawnGroups(at, sc.TankKind, 1, 1, 0f, 7, startDelay: 3f);
            sc.W.AddSpawnGroups(at, sc.RunnerKind, 3, 1, 0f, 7, follows: sc.TankKind, paceBreakOff: 5f);
            sc.Run(Ticks / 2);
            var mine = new List<int>();
            for (int s = 0; s < sc.W.Enemies.High; s++)
                if (sc.W.Enemies.IsAlive(s) && sc.W.Enemies.tag[s] == 7) mine.Add(sc.W.Enemies.IdOf(s));
            Assert.Equal(3, mine.Count);
            var starts = mine.Select(sc.Pos).ToList();
            sc.Run(2 * Ticks);
            Assert.All(mine, r => Assert.True(sc.W.KeepsPace(r)));
            Assert.True(mine.Select((r, i) => Vec2.Dist(sc.Pos(r), starts[i])).Max() < 1f, "they waited for the tank still to come out");
            sc.Run(6 * Ticks);
            int tank = -1;
            for (int s = 0; s < sc.W.Enemies.High; s++) if (sc.W.Enemies.IsAlive(s) && sc.W.Enemies.tag[s] == 7 && sc.W.Enemies.kind[s] == sc.TankKind) tank = sc.W.Enemies.IdOf(s);
            Assert.True(tank > 0);
            float lead = mine.Max(r => sc.ToBase(tank) - sc.ToBase(r));
            Assert.True(lead <= 3f, $"then they walked with it: {lead:0.0} m ahead");
            Assert.True(mine.All(r => Vec2.Dist(sc.Pos(r), at) > 3f), "and they did walk");
        }

        /// <summary>
        /// Runners that keep pace with a shield husk also shelter in its dome; once they break off they rush ahead, and the dome lets them go.
        /// 27 Nov, rules 143 (FTT-327): with the giant of FTT-294 (a dome 8 tiles round) the dome kept them: rules 66 lets one go only once the
        /// holder is two tiles behind it on its road, and a step past the rim is refused, so under so wide a dome none ever got there and all four
        /// walked in with the giant (0.9 m behind it after 16 s). From 143 one that broke off is out of any dome at once. Those straight behind
        /// the giant may still queue at its back (its body, not its dome: a big walker with no dome holds them the same), so the rush is the
        /// most any of them got ahead over the run.
        /// </summary>
        [Fact]
        public void Broken_off_from_a_shield_husk_they_leave_its_dome_and_rush()
        {
            var before = BrokenOff(World.RulesRushOut - 1);
            var now = BrokenOff(World.RulesNow);
            output.WriteLine($"16 s in: before rules 143 {before.Sheltered} of 4 still under the dome, the most ahead {before.Most:0.0} m; now {now.Sheltered}, {now.Most:0.0} m");
            Assert.True(before.Sheltered > 0, "before, the dome kept some of them: the test proves nothing");
            Assert.Equal(0, now.Sheltered);
            Assert.True(now.Most > 10f, $"out of the dome and rushing: {now.Most:0.0} m ahead at most");
        }

        (int Sheltered, float Most) BrokenOff(int rules)
        {
            var sc = Make(rules, 0f, tankAt: 60f, setter: "shield_husk");   // FTT-327: 60 m out (was 40), room for a rusher to get 10 m ahead of the faster giant (2.1 m/s, was 1.4) before the base
            sc.W.Enemies.TryResolve(sc.Tank, out int ts); sc.W.Enemies.hp[ts] = sc.W.Enemies.maxHp[ts] = 1e6f;
            float start = sc.ToBase(sc.Tank);
            foreach (int r in sc.Runners) sc.W.Paces(r, start - 6f);
            sc.Run(2 * Ticks);
            Assert.True(Lead(sc) <= 3f, "with the husk on the march");
            Assert.All(sc.Runners, r => Assert.NotEqual(0, sc.Sim.Hooks.ShelterOf(r)));
            float most = float.MinValue;
            for (int i = 0; i < 14 * Ticks; i++) { sc.Run(1); most = Math.Max(most, Lead(sc)); }
            Assert.All(sc.Runners, r => Assert.False(sc.W.KeepsPace(r)));
            return (sc.Runners.Count(r => sc.Alive(r) && sc.Sim.Hooks.ShelterOf(r) != 0), most);
        }

        [Fact]
        public void The_row_says_when_it_leaves()
        {
            var sim = G.New();
            WaveEntry Row(string extra) => sim.Content.ReadNightRow("{\"perRift\": [{\"enemy\": \"runner\", \"count\": 4" + extra + "}]}", 1).PerRift[0];
            var plain = Row("");
            Assert.Equal(0f, plain.BreakOffTiles); Assert.False(plain.LeavesAfter);
            var with = Row(", \"follows\": \"rift_ox\", \"leaves\": \"with\"");
            Assert.Equal(WaveEntry.DefaultBreakOffTiles, with.BreakOffTiles);
            Assert.Equal(sim.Content.Tables.FindEnemy("rift_ox"), with.Follows);
            Assert.Equal(14f, Row(", \"follows\": \"rift_ox\", \"leaves\": \"with\", \"breakOffTiles\": 14").BreakOffTiles);
            var after = Row(", \"follows\": \"rift_ox\", \"leaves\": \"after\"");
            Assert.True(after.LeavesAfter); Assert.Equal(0f, after.BreakOffTiles);
            Assert.Throws<ContentException>(() => Row(", \"leaves\": \"with\""));                                  // with whom?
            Assert.Throws<ContentException>(() => Row(", \"follows\": \"rift_ox\", \"leaves\": \"soon\""));       // not a word it knows
            Assert.Throws<ContentException>(() => Row(", \"follows\": \"rift_ox\", \"breakOffTiles\": 5"));      // only "with" reads it
        }
    }
}
