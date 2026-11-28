#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 139 (card necro-hp-summons, his words on FTT-261): the necromancer calls 2 hounds at 75% of his life, a drake at 50%, an ox
    /// at 25%, each once, and at 0 just dies; while none of his blows is ready he calls 2 runners and a blue archer every second; his raise
    /// brings back every dead monster but a boss. Each test writes the row words on the frozen copy, so the rules are proven on words.
    /// </summary>
    public class SummonAtLifeTests
    {
        static JObject Entry(string enemy, double life = 1) => new JObject { ["enemy"] = enemy, ["life"] = life, ["damage"] = 1, ["speed"] = 1 };

        static void ByLife(ContentSet c)
        {
            var n = (JObject)c.Enemies["necromancer"]!;
            n.Remove("summons"); n.Remove("summonEverySeconds");
            n["summonsAtLife"] = new JArray(
                new JObject { ["lifeBelow"] = 0.75, ["summons"] = new JArray(Entry("bone_hound"), Entry("bone_hound")) },
                new JObject { ["lifeBelow"] = 0.5, ["summons"] = new JArray(Entry("ember_drake")) },
                new JObject { ["lifeBelow"] = 0.25, ["summons"] = new JArray(Entry("rift_ox", 0.5)) });
        }

        static void WhenIdle(ContentSet c) =>
            c.Enemies["necromancer"]!["summonsWhenIdle"] = new JObject { ["everySeconds"] = 1, ["summons"] = new JArray(Entry("runner"), Entry("runner"), Entry("bone_archer")) };

        static Hollowtide.Game.Sim Make(System.Action<ContentSet> change, int rules = World.RulesNow)
        {
            var c = G.Content();
            c.Enemies["necromancer"]!["speed"] = 0.01; c.Enemies["necromancer"]!["damage"] = 0;
            change(c);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugWaveMultiplier(0f));                                         // no wave takes a freed slot first
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugHeroGodMode(true));
            G.Run(sim, 2);
            return sim;
        }

        static int Spawn(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        /// <summary>Sets his life to this share of full, runs a tick, and gives the kinds he called on it.</summary>
        static List<string> LifeTo(Hollowtide.Game.Sim sim, int necro, float share)
        {
            var e = sim.World.Enemies;
            Assert.True(e.TryResolve(necro, out int s));
            e.hp[s] = e.maxHp[s] * share;
            return sim.Tick().ToArray().Where(v => v.Type == CoreEvents.Summoned && v.Id == necro).Select(v => sim.Content.Tables.Enemies[v.Kind].Name).ToList();
        }

        [Fact]
        public void Hit_from_full_to_nothing_he_calls_two_hounds_at_75_a_drake_at_50_an_ox_at_25_each_once()
        {
            var sim = Make(ByLife);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("necromancer")];
            Assert.Equal(new[] { 0.75f, 0.75f, 0.5f, 0.25f }, k.SummonAtLife);
            Assert.Equal(0f, k.SummonEverySeconds);
            Assert.Empty(LifeTo(sim, necro, 0.9f));
            Assert.Empty(LifeTo(sim, necro, 0.76f));
            Assert.Equal(new[] { "bone_hound", "bone_hound" }, LifeTo(sim, necro, 0.75f));
            Assert.Empty(LifeTo(sim, necro, 0.6f));
            Assert.Empty(LifeTo(sim, necro, 0.74f));                                       // healed above and down again: never twice
            Assert.Equal(new[] { "ember_drake" }, LifeTo(sim, necro, 0.49f));
            Assert.Equal(new[] { "rift_ox" }, LifeTo(sim, necro, 0.2f));
            Assert.Empty(LifeTo(sim, necro, 0.05f));
            Assert.Empty(LifeTo(sim, necro, 0f));                                          // at 0 he just dies
            Assert.False(sim.World.Enemies.TryResolve(necro, out _));
        }

        [Fact]
        public void One_blow_past_two_shares_calls_both_steps_on_that_tick()
        {
            var sim = Make(ByLife);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            Assert.Equal(new[] { "bone_hound", "bone_hound", "ember_drake" }, LifeTo(sim, necro, 0.4f));
            Assert.Equal(new[] { "rift_ox" }, LifeTo(sim, necro, 0.1f));
        }

        [Fact]
        public void A_called_one_takes_its_own_row_times_its_entry()
        {
            var sim = Make(ByLife);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            var ev = new List<SimEvent>();
            sim.World.Enemies.TryResolve(necro, out int ns);
            sim.World.Enemies.hp[ns] = sim.World.Enemies.maxHp[ns] * 0.2f;
            ev.AddRange(sim.Tick().ToArray());
            int ox = ev.Single(v => v.Type == CoreEvents.Summoned && sim.Content.Tables.Enemies[v.Kind].Name == "rift_ox").Other;
            Assert.All(ev.Where(v => v.Type == CoreEvents.EnemySpawned && v.Other == necro), v => Assert.Equal(2f, v.Amount));
            Assert.True(sim.World.Enemies.TryResolve(ox, out int os));
            Assert.True(sim.World.Enemies.TryResolve(Spawn(sim, "rift_ox", new Vec2(10, 20)), out int wave));
            Assert.Equal(sim.World.Enemies.maxHp[wave] * 0.5f, sim.World.Enemies.maxHp[os], 2);
        }

        [Fact]
        public void Under_rules_138_his_life_calls_nobody()
        {
            var sim = Make(ByLife, World.RulesDayMend);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            Assert.Empty(LifeTo(sim, necro, 0.1f));
        }

        [Fact]
        public void With_no_blow_ready_he_calls_two_runners_and_a_blue_archer_every_second()
        {
            var sim = Make(c => { ByLife(c); WhenIdle(c); });
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            var called = new List<(int tick, string kind)>();
            for (int i = 0; i < 20 * 3 + 1; i++)
                foreach (var v in sim.Tick().ToArray())
                    if (v.Type == CoreEvents.EnemySpawned && v.Other == necro) { Assert.Equal(2f, v.Amount); called.Add((sim.TickCount, sim.Content.Tables.Enemies[v.Kind].Name)); }
            Assert.Equal(9, called.Count);                                                  // at 1 s, 2 s and 3 s
            Assert.Equal(new[] { "runner", "runner", "bone_archer" }, called.Take(3).Select(x => x.kind));
            Assert.Equal(3, called.Select(x => x.tick).Distinct().Count());
        }

        [Fact]
        public void While_he_winds_up_a_blow_he_calls_nobody_by_the_idle_list()
        {
            var sim = Make(WhenIdle);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            var e = sim.World.Enemies;
            int calls = 0;
            for (int i = 0; i < 20 * 3; i++)
            {
                e.TryResolve(necro, out int s);
                e.windup[s] = 1f;                                                            // his meteor on the way, all along
                calls += sim.Tick().ToArray().Count(v => v.Type == CoreEvents.EnemySpawned && v.Other == necro);
            }
            Assert.Equal(0, calls);
        }

        [Fact]
        public void A_full_monster_store_holds_his_call_back_and_it_comes_once_there_is_room()
        {
            var sim = Make(ByLife);
            int necro = Spawn(sim, "necromancer", new Vec2(10, 30));
            var w = sim.World;
            var fill = new List<int>();
            for (int id; (id = Spawn(sim, "runner", new Vec2(-20, 30))) != 0;) fill.Add(id);
            long delayed = w.Stats.SpawnsDelayed;
            Assert.Empty(LifeTo(sim, necro, 0.7f));
            Assert.True(w.Stats.SpawnsDelayed > delayed, "the held call is counted");
            foreach (int id in fill.Take(5)) { w.Enemies.TryResolve(id, out int s); w.Enemies.hp[s] = 0; }
            var called = G.Run(sim, 2).Where(v => v.Type == CoreEvents.Summoned && v.Id == necro).Select(v => sim.Content.Tables.Enemies[v.Kind].Name);
            Assert.Equal(new[] { "bone_hound", "bone_hound" }, called);
        }

        [Fact]
        public void His_raise_brings_back_a_runner_and_a_bat_but_never_a_boss()
        {
            var at = new Vec2(10, 30);
            var sim = Make(ByLife);
            int necro = Spawn(sim, "necromancer", at);
            foreach (var (kind, off) in new[] { ("runner", new Vec2(2, 0)), ("bat", new Vec2(-2, 0)), ("bone_hound", new Vec2(0, 3)) })
            {
                Assert.True(sim.World.Enemies.TryResolve(Spawn(sim, kind, at + off), out int s));
                sim.World.Enemies.hp[s] = 0;
            }
            var risen = G.Run(sim, 20 * 16).Where(v => v.Type == CoreEvents.EnemySpawned && v.Other == necro && v.Amount == 1f).Select(v => sim.Content.Tables.Enemies[v.Kind].Name).ToList();
            Assert.Contains("runner", risen);
            Assert.Contains("bat", risen);
            Assert.DoesNotContain("bone_hound", risen);
        }

        [Fact]
        public void A_boss_row_with_raisable_is_raised_too()
        {
            var at = new Vec2(10, 30);
            var sim = Make(c => { ByLife(c); c.Enemies["bone_hound"]!["raisable"] = true; });
            int necro = Spawn(sim, "necromancer", at);
            Assert.True(sim.World.Enemies.TryResolve(Spawn(sim, "bone_hound", at + new Vec2(0, 3)), out int s));
            sim.World.Enemies.hp[s] = 0;
            Assert.Contains(G.Run(sim, 20 * 16), v => v.Type == CoreEvents.EnemySpawned && v.Other == necro && v.Amount == 1f && sim.Content.Tables.Enemies[v.Kind].Name == "bone_hound");
        }

        [Fact]
        public void Under_rules_138_a_bat_leaves_no_body()
        {
            var at = new Vec2(10, 30);
            var sim = Make(c => { }, World.RulesDayMend);
            int necro = Spawn(sim, "necromancer", at);
            Assert.True(sim.World.Enemies.TryResolve(Spawn(sim, "bat", at + new Vec2(-2, 0)), out int s));
            sim.World.Enemies.hp[s] = 0;
            Assert.DoesNotContain(G.Run(sim, 20 * 16), v => v.Type == CoreEvents.EnemySpawned && v.Other == necro && v.Amount == 1f);
        }

        [Theory]
        [InlineData(0.5, 0.75)]
        [InlineData(1.0, 0.5)]
        [InlineData(0.75, 0.75)]
        public void Shares_not_highest_first_under_one_are_refused_at_load(double first, double second)
        {
            var c = G.Content();
            ByLife(c);
            var steps = (JArray)c.Enemies["necromancer"]!["summonsAtLife"]!;
            steps[0]!["lifeBelow"] = first; steps[1]!["lifeBelow"] = second;
            var ex = Assert.Throws<ContentException>(() => GameContent.Build(c, 3, "desktop"));
            Assert.Contains("summonsAtLife", ex.Message);
        }

        [Fact]
        public void Both_the_clock_and_the_life_list_on_one_row_is_refused()
        {
            var c = G.Content();
            ByLife(c);
            c.Enemies["necromancer"]!["summonEverySeconds"] = 60;
            Assert.Throws<ContentException>(() => GameContent.Build(c, 3, "desktop"));
        }

        [Fact]
        public void The_live_necromancer_calls_by_life_and_when_idle_from_its_row()
        {
            var t = GameContent.Build(ContentSet.FromDirectory(Fixtures.LiveContentDir), 3, "desktop").Tables;
            var k = t.Enemies[t.FindEnemy("necromancer")];
            Assert.NotNull(k.SummonAtLife);
            Assert.Equal(k.Summons.Length, k.SummonAtLife!.Length);
            Assert.NotNull(k.IdleSummons);
            Assert.True(k.IdleSummonEverySeconds > 0);
        }
    }
}
