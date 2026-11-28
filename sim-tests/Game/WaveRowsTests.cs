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
    /// 19 Nov, rules 52 (his wave method: a wave is a composed attack; content's asks): a row's "delaySeconds" after the wave starts, a row that
    /// "follows" a dome holder kind and keeps under its dome, and a shooter's "prefers" (the archers and the ballista, the only dome piercer).
    /// </summary>
    public class WaveRowsTests
    {
        readonly ITestOutputHelper output;
        public WaveRowsTests(ITestOutputHelper o) { output = o; }

        static MapData Abbey() => MapData.FromFile(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "maps", "abbey-17nov.json"));

        static void ToNight(Hollowtide.Game.Sim sim, int night)
        {
            while (sim.State.Clock.Day < night) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            for (int t = 0; t < 20 * 300 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
        }

        /// <summary>Seconds into the night when the first of each kind is out and marching (no longer gathering), by kind name.</summary>
        Dictionary<string, float> FirstOut(int rules, string wave, System.Action<GameContent> tweak = null, System.Action<Hollowtide.Game.Sim, int> each = null)
        {
            var sim = G.New(map: Abbey(), o: TestGame.Options(so => { so.StartLevel = 2; so.Rules = rules; so.FireCannotGoOut = true; }), tweak: tweak);
            Assert.True(sim.Apply(new SetNightWave(1, wave)).Ok);
            ToNight(sim, 1);
            var t = sim.Content.Tables; var e = sim.World.Enemies;
            var first = new Dictionary<string, float>();
            for (int tick = 0; tick < 20 * 60; tick++)
            {
                sim.Tick();
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.gatherer[s]) continue;
                    string n = t.Enemies[e.kind[s]].Name;
                    if (!first.ContainsKey(n)) first[n] = tick / 20f;
                }
                each?.Invoke(sim, tick);
            }
            output.WriteLine($"rules {rules}: first out " + string.Join(", ", first.Select(kv => $"{kv.Key} {kv.Value:0.0} s")));
            return first;
        }

        [Fact]
        public void A_row_with_a_delay_comes_out_that_much_later()
        {
            const string wave = "{\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 3}, {\"enemy\": \"bone_hound\", \"count\": 3, \"delaySeconds\": 20}], \"rift_b\": []}}";
            var before = FirstOut(World.RulesWaveRows - 1, wave);
            Assert.True(before["bone_hound"] - before["runner"] < 10f);
            var now = FirstOut(World.RulesNow, wave);
            Assert.True(now["bone_hound"] - now["runner"] >= 19f, $"hounds {now["bone_hound"]} s, runners {now["runner"]} s");
        }

        [Fact]
        public void A_row_that_follows_a_shield_husk_keeps_under_its_dome()
        {
            const string wave = "{\"byRift\": {\"rift_a\": [{\"enemy\": \"shield_husk\", \"count\": 1}, {\"enemy\": \"runner\", \"count\": 3, \"follows\": \"shield_husk\", \"delaySeconds\": 4}], \"rift_b\": []}}";
            void Dome(GameContent gc)
            {
                var hk = gc.Tables.Enemy(gc.Tables.FindEnemy("shield_husk"));
                hk.DomeRadius = 4f; hk.DomeCapacity = 5; hk.DomeGather = 0.1f;   // nobody joins by walking near: only a follower
            }
            int most = 0;
            void Count(Hollowtide.Game.Sim sim, int tick)
            {
                int n = 0;
                for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s) && sim.Hooks.ShelterOf(sim.World.Enemies.IdOf(s)) != 0) n++;
                most = System.Math.Max(most, n);
            }
            FirstOut(World.RulesWaveRows - 1, wave, Dome, Count);
            Assert.Equal(0, most);
            most = 0;
            FirstOut(World.RulesNow, wave, Dome, Count);
            output.WriteLine($"most sheltered at once {most}");
            Assert.Equal(3, most);
        }

        [Fact]
        public void An_archer_that_prefers_the_ballista_shoots_it_before_a_nearer_tower()
        {
            int Shots(int rules)
            {
                var sim = G.New(o: TestGame.Options(so => { so.StartLevel = 5; so.Rules = rules; so.FireCannotGoOut = true; }), tweak: gc =>
                {
                    var a = gc.Tables.Enemies[gc.Tables.FindEnemy("bone_archer")];
                    a.Prefers = new[] { gc.Tables.FindBuilding("ballista_mast") };
                });
                foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
                var h = sim.State.Hearthfire.Pos;
                var arrow = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(10, 6), 2), 0));
                var ballista = sim.Apply(new PlaceBuilding("ballista_mast", sim.SnapBuilding(h + new Vec2(4, 6), 2), 0));
                Assert.True(arrow.Ok, arrow.ToString()); Assert.True(ballista.Ok, ballista.ToString());
                G.Run(sim, 20 * 10);
                foreach (var id in new[] { arrow.Id, ballista.Id }) { sim.World.Buildings.TryResolve(id, out int b); sim.World.Buildings.items[b].Protected = true; }
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                int archer = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bone_archer"), h + new Vec2(10, 13), -1);   // the arrow tower nearer, both in reach
                Assert.True(sim.World.Enemies.TryResolve(archer, out int asl));
                sim.World.Enemies.hp[asl] = sim.World.Enemies.maxHp[asl] = 1e6f;   // it lives long enough to choose
                int atBallista = 0, atArrow = 0;
                for (int k = 0; k < 20 * 15; k++)
                {
                    sim.Tick();   // the ticks it aims at each (its arrows fly as projectiles)
                    if (!sim.World.Enemies.TryResolve(archer, out int a1) || sim.World.Enemies.state[a1] != (byte)EnemyState.Attacking) continue;
                    if (sim.World.Enemies.targetId[a1] == ballista.Id) atBallista++;
                    if (sim.World.Enemies.targetId[a1] == arrow.Id) atArrow++;
                }
                string st = sim.World.Enemies.TryResolve(archer, out int af) ? $"archer at ({sim.World.Enemies.x[af] - h.x:0.0}, {sim.World.Enemies.y[af] - h.y:0.0}) state {sim.World.Enemies.state[af]} target {sim.World.Enemies.targetId[af]}" : "archer gone";
                output.WriteLine($"rules {rules}: ticks aiming at the ballista {atBallista}, at the nearer arrow tower {atArrow}; tick {sim.TickCount}, {st}, towers {arrow.Id} {ballista.Id}");
                return atBallista - atArrow;
            }
            Assert.True(Shots(World.RulesWaveRows - 1) < 0, "before, the nearer tower first");
            Assert.True(Shots(World.RulesNow) > 0, "now the ballista first");
        }
    }
}
