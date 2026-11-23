using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov, rules 97 (board hollowtide/enemy-stuck, his abbey film night 9: archers stood in a line shooting and held the ram and its group
    /// below the gate all night): one walking a clear road is never pushed back by one standing to fight; it passes it.
    /// </summary>
    public class PassFightersTests
    {
        readonly ITestOutputHelper output;
        public PassFightersTests(ITestOutputHelper o) { output = o; }

        /// <summary>Seconds until the ram strikes the palisade ring round the fire, behind a line of archers shooting it; -1 never in 60 s. stuck: the stuck watch caught it.</summary>
        (float struck, bool stuck) RamBehindArchers(int rules, int archers = 8)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            // A closed palisade square round the fire, 14 m out: the only way in is through it.
            float r = 14f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], "palisade")); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, 20 * 5);
            var w = sim.World; var t = sim.Content.Tables;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp = 1e6f;   // it stands all test
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            // Eight archers in a line across the way, at their range from the palisade, and the ram right behind them.
            int archer = t.FindEnemy("bone_archer");
            float line = r + t.Enemies[archer].AttackRange - 1f;
            for (int i = 0; i < archers; i++) { int a = w.SpawnEnemy(archer, h + new Vec2(-3.5f + i, line), -1); w.Enemies.TryResolve(a, out int s); w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f; }
            G.Run(sim, 20 * 3);   // they stop and shoot
            int ram = w.SpawnEnemy(t.FindEnemy("ram_carrier"), h + new Vec2(0, line + 4f), -1);
            w.Enemies.TryResolve(ram, out int rs); w.Enemies.hp[rs] = w.Enemies.maxHp[rs] = 1e6f;
            try
            {
                for (int tick = 0; tick < 20 * 60; tick++)
                {
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == CoreEvents.Hit && ev.Other == ram) return (tick / 20f, false);
                }
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith("stuck watch")) { output.WriteLine(ex.Message); return (-1f, true); }
            return (-1f, false);
        }

        /// <summary>The stuck watch: a runner held on one spot with its road open is written down with its tick and spot after StuckSeconds, and the tests fail on it.</summary>
        [Fact]
        public void The_stuck_watch_writes_down_one_held_on_an_open_road_and_fails_the_test()
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            var at = sim.State.Hearthfire.Pos + new Vec2(0, 40);
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), at, -1);
            int ticks = 0;
            var ex = Assert.Throws<InvalidOperationException>(() =>
            {
                for (; ticks < 20 * 30; ticks++) { w.Enemies.TryResolve(id, out int s); w.Enemies.x[s] = at.x; w.Enemies.y[s] = at.y; sim.Tick(); }   // something holds it there
            });
            output.WriteLine(ex.Message);
            Assert.StartsWith("stuck watch", ex.Message);
            Assert.InRange(ticks / 20f, World.StuckSeconds - 1f, World.StuckSeconds + 1f);
            var r = Assert.Single(w.Stuck);
            Assert.Equal(id, r.EnemyId);
            Assert.True(Vec2.Dist(at, r.Pos) < 0.5f);
        }

        [Fact]
        public void A_ram_behind_archers_shooting_the_wall_gets_through_to_it()
        {
            var alone = RamBehindArchers(World.RulesNow, 0);
            output.WriteLine($"alone: {alone.struck:0.0} s");
            var before = RamBehindArchers(World.RulesPassFighters - 1);
            var now = RamBehindArchers(World.RulesNow);
            output.WriteLine($"the ram struck the palisade: before rules 97 at {before.struck:0.0} s (stuck {before.stuck}), now at {now.struck:0.0} s");
            Assert.True(alone.struck > 0, "alone it reaches the wall");
            Assert.True(before.struck < 0, "before, the archers held it back all the minute");
            Assert.False(now.stuck);
            Assert.True(now.struck > 0, "now it reaches the wall");
        }

        /// <summary>
        /// 23 Nov (map's abbey NightTrials run on rules 106: fifteen runners packed behind four breaking a wall, the road of the ones behind
        /// round the wall's end): the stuck watch counts one in a crowd that reaches, body to body, an enemy striking something as queued.
        /// A chain of packed walkers behind a runner striking a wall: each is queued; one standing alone 10 m off is not.
        /// </summary>
        [Fact]
        public void A_walker_packed_behind_a_crowd_breaking_a_wall_is_queued_not_stuck()
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 900)).Ok);
            var h = sim.State.Hearthfire.Pos;
            Assert.True(sim.Apply(new PlaceWall(h + new Vec2(-6, 12), h + new Vec2(6, 12), "palisade")).Ok);
            G.Run(sim, 20 * 3);
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            float r = sim.Content.Tables.Enemies[runner].Radius;
            int wall = 0; for (int i = 0; i < w.Walls.High; i++) if (w.Walls.IsAlive(i)) { wall = w.Walls.items[i].Id; break; }
            var ids = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 6; i++) ids.Add(w.SpawnEnemy(runner, h + new Vec2(0, 12.6f + i * (2 * r + 0.3f)), -1));   // a file north of the wall, touching
            w.Enemies.TryResolve(ids[0], out int front);
            w.Enemies.state[front] = (byte)EnemyState.Attacking; w.Enemies.targetId[front] = wall;
            int alone = w.SpawnEnemy(runner, h + new Vec2(10, 30), -1);
            w.Enemies.TryResolve(ids[5], out int last);
            w.Enemies.TryResolve(alone, out int al);
            Assert.True(w.QueuedAtAFight(last, new Vec2(w.Enemies.x[last], w.Enemies.y[last])), "the last of the file waits its turn");
            Assert.False(w.QueuedAtAFight(al, new Vec2(w.Enemies.x[al], w.Enemies.y[al])), "one standing alone is not queued");
            w.Enemies.state[front] = (byte)EnemyState.Walking; w.Enemies.targetId[front] = 0;
            Assert.False(w.QueuedAtAFight(last, new Vec2(w.Enemies.x[last], w.Enemies.y[last])), "nobody strikes: no queue");
        }
    }
}
