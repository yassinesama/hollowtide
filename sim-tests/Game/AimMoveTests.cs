using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, for the screen (the weapon faces the target, the legs the walk): AimId held between shots while walking, MoveX and MoveY, the enemy heading.
    public class AimMoveTests
    {
        [Fact]
        public void Walking_the_hero_keeps_his_aim_between_shots_and_says_which_way_he_walks()
        {
            var sim = G.New();
            sim.Apply(new DebugSetPhase("night"));
            var h = sim.State.Hero.Pos;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(0, 5), 1, 1f)).Ok);
            G.Run(sim, 2);
            Assert.True(sim.Apply(new HeroSteer(new Vec2(1, 0))).Ok);                          // walks east, the runner north of him
            var u = sim.World.Units;
            int aimedTicks = 0, shotTicks = 0, walkingTicks = 0;
            for (int t = 0; t < 20 * 2; t++)
            {
                var ev = sim.Tick().ToArray();
                Assert.True(u.TryResolve(sim.State.Hero.Id, out int hs));
                if (u.MoveX[hs] > 0.9f) walkingTicks++;
                if (u.AimId[hs] != 0) aimedTicks++;
                if (u.TargetId[hs] != 0) shotTicks++;
            }
            Assert.True(walkingTicks > 20, $"walking east {walkingTicks} ticks");
            Assert.True(aimedTicks > shotTicks, $"aim held {aimedTicks} ticks, target set on {shotTicks}");   // held between shots

            // The enemy's heading is readable and a unit vector while it walks.
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s)) Assert.InRange(e.HeadX[s] * e.HeadX[s] + e.HeadY[s] * e.HeadY[s], 0.98f, 1.02f);

            // Standing, no move; the aim drops when the enemy dies.
            Assert.True(sim.Apply(new HeroSteer(new Vec2(0, 0))).Ok);
            sim.Apply(new DebugKillAllEnemies());
            G.Run(sim, 4);
            Assert.True(u.TryResolve(sim.State.Hero.Id, out int hs2));
            Assert.Equal(0f, u.MoveX[hs2]);
            Assert.Equal(0, u.AimId[hs2]);
        }
    }
}
