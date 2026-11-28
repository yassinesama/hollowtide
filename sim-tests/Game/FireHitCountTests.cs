#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-351 (found by the bots 27 Nov: a lost abbey night with FireDamageBy runner_baby 495, ReachedFire empty, DamageTakenFire 0). A blow
    /// on the fire raises EnemyStruck (a shot EnemyShot), not Hit, so the night count must read those: the monsters that reached the fire are
    /// named and the fire's damage taken is what they dealt.
    /// </summary>
    public class FireHitCountTests
    {
        readonly ITestOutputHelper output;
        public FireHitCountTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void Monsters_that_hit_the_fire_are_named_in_ReachedFire_and_their_damage_is_the_fires_damage_taken()
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = false; so.CrowdSpacingScale = 1f; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            for (int t = 0; t < 20 * 600 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            var w = sim.World; var h = sim.State.Hearthfire.Pos;
            for (int i = 0; i < 3; i++) w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(-1 + i, 4), -1);
            w.GoalRef.Hp = 60;
            for (int t = 0; t < 20 * 60 && !sim.State.WaitingRetry; t++) sim.Tick();
            var r = sim.State.NightResult;
            Assert.NotNull(r);
            float dealt = r!.FireDamageBy.Values.Sum();
            output.WriteLine($"fire damage by: {string.Join(", ", r.FireDamageBy.Select(kv => $"{kv.Key} {kv.Value:0.0}"))}; damage taken {r.DamageTakenFire:0.0}; reached: {string.Join(", ", r.ReachedFire.Select(kv => $"{kv.Key} {kv.Value}"))}");
            Assert.True(dealt > 0);
            Assert.True(r.ReachedFire.TryGetValue("runner", out int n) && n >= 1, "the runners that struck the fire are named");
            Assert.True(n <= 3, "each counted once");
            Assert.Equal(dealt, r.DamageTakenFire, 2);
        }
    }
}
