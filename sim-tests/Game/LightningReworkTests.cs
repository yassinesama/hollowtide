#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 134 (card lightning-rework, his orders on FTT-140): the lightning tower's copper gives a short jolt, a stun never holds a
    /// boss, and a tower with "interceptsShots" zaps an enemy's stone or meteor out of the air, then waits before it can zap again.
    /// </summary>
    public class LightningReworkTests
    {
        readonly ITestOutputHelper output;
        public LightningReworkTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        static Hollowtide.Game.Sim Make(ContentSet c, int rules = World.RulesNow)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 20; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            foreach (var name in sim.Content.Tables.Items.Names) sim.Apply(new DebugGive(name, 9000));
            return sim;
        }

        static int PlaceTower(Hollowtide.Game.Sim sim, string tower, Vec2 off)
        {
            var kind = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(tower)];
            var placed = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(sim.State.Hearthfire.Pos + off, kind.Size), 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, 20 * Ticks);   // built
            return placed.Id;
        }

        [Fact]
        public void Copper_gives_a_runner_a_short_jolt_on_the_live_content()
        {
            var sim = Make(ContentSet.FromDirectory(Fixtures.LiveContentDir));
            int tower = PlaceTower(sim, "tesla_tower", new Vec2(0, 10));
            Assert.True(sim.Apply(new DebugKeepHoppers("copper")).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", sim.State.Hearthfire.Pos + new Vec2(0, 18), 1, 1f)).Ok);
            float stun = -1f;
            for (int tick = 0; tick < 20 * Ticks && stun < 0; tick++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.Hit && ev.Other == tower && ev.Kind == (int)DamageKind.Lightning && sim.World.Enemies.TryResolve(ev.Id, out int s)) { stun = sim.World.Enemies.stunLeft[s]; break; }
            output.WriteLine($"copper jolt: stunned {stun} s");
            Assert.True(stun > 0f, "the copper arc stuns");
            Assert.True(stun <= 0.25f, "only a jolt, about 0.2 s");
        }

        /// <summary>A stun shot on a fresh enemy of this kind: the stun it is left with.</summary>
        static float StunOf(Hollowtide.Game.Sim sim, string enemy)
        {
            var w = sim.World;
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy(enemy), sim.State.Hearthfire.Pos + new Vec2(0, 30), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.DamageEnemy(s, 1f, new ShotKind { DamageKind = DamageKind.Lightning, Damage = 1, Effect = OnHit.Stun, EffectSeconds = 1f }, new EventBuffer(16));
            return w.Enemies.stunLeft[s];
        }

        static ContentSet BossContent()
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["runner"]!.DeepClone();
            row["boss"] = true;
            row["hp"] = 5000;
            c.Enemies["test_boss"] = row;
            return c;
        }

        [Fact]
        public void A_stun_never_holds_a_boss()
        {
            var sim = Make(BossContent());
            float runner = StunOf(sim, "runner"), boss = StunOf(sim, "test_boss");
            output.WriteLine($"runner stunned {runner} s, boss {boss} s");
            Assert.Equal(1f, runner);
            Assert.Equal(0f, boss);
            var before = Make(BossContent(), World.RulesLightning - 1);
            Assert.Equal(1f, StunOf(before, "test_boss"));   // before rules 134 the boss was stunned too
        }

        /// <summary>
        /// The test content: "test_slinger" (the bone archer's row, plain stones at towers once a second, no fire arrow, very hard to kill) and
        /// the lightning tower zapping its stone ("testStone") with a 4 s wait.
        /// </summary>
        static ContentSet SlingerContent(float waitSeconds = 4f)
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["bone_archer"]!.DeepClone();
            foreach (var f in new[] { "fireArrowEverySeconds", "fireArrowDamage", "fireArrowDrawSeconds" }) row.Remove(f);
            row["projectile"] = "testStone";
            row["attacksPerSecond"] = 1;
            row["windupSeconds"] = 0;
            row["hp"] = 100000;
            c.Enemies["test_slinger"] = row;
            var tesla = (JObject)c.Buildings["tesla_tower"]!;
            tesla["interceptsShots"] = new JObject { ["projectiles"] = new JArray("testStone"), ["waitSeconds"] = waitSeconds };
            return c;
        }

        [Fact]
        public void A_stone_in_reach_is_zapped_and_the_next_one_during_the_wait_lands()
        {
            var sim = Make(SlingerContent());
            int tower = PlaceTower(sim, "tesla_tower", new Vec2(0, 10));
            Assert.True(sim.Apply(new DebugKeepHoppers("copper")).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("test_slinger", sim.State.Hearthfire.Pos + new Vec2(0, 20), 1, 1f)).Ok);
            int stone = sim.Content.Tables.Projectiles.Find("testStone");
            var zaps = new List<int>(); var landed = new List<int>();
            for (int tick = 0; tick < 30 * Ticks && landed.Count == 0; tick++)
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.ShotZapped && ev.Id == tower) { Assert.Equal(stone, ev.Kind); zaps.Add(sim.World.Tick); }
                    if (ev.Type == CoreEvents.ProjectileLanded && ev.Kind == stone) landed.Add(sim.World.Tick);
                }
            output.WriteLine($"zapped at ticks {string.Join(", ", zaps)}; first stone landed at tick {(landed.Count > 0 ? landed[0] : -1)}");
            Assert.NotEmpty(zaps);
            Assert.NotEmpty(landed);
            Assert.True(landed[0] > zaps[0] && landed[0] < zaps[0] + 4 * Ticks, "the stone that landed flew during the wait after the first zap");
        }

        [Fact]
        public void Before_rules_134_no_stone_is_zapped()
        {
            var sim = Make(SlingerContent(), World.RulesLightning - 1);
            PlaceTower(sim, "tesla_tower", new Vec2(0, 10));
            Assert.True(sim.Apply(new DebugKeepHoppers("copper")).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("test_slinger", sim.State.Hearthfire.Pos + new Vec2(0, 20), 1, 1f)).Ok);
            for (int tick = 0; tick < 10 * Ticks; tick++)
                foreach (var ev in sim.Tick().ToArray()) Assert.NotEqual(CoreEvents.ShotZapped, ev.Type);
        }
    }
}
