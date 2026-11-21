#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 21 Nov (the end screen, feed-the-towers-screens): the run hands out its whole result when the fire goes out, so the screens work
    /// nothing out. Lost on a night: the kind whose hit put the fire out, the enemies killed, the buildings he finished, the seconds played.
    /// </summary>
    public class RunScoreTests
    {
        [Fact]
        public void A_run_lost_on_a_night_names_the_kind_that_hit_last_and_counts_the_run()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 2000)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var h = sim.State.Hearthfire.Pos;
            int built0 = sim.World.Stats.BuildingsBuilt;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0) { ByPlayer = true });
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new PlaceWall(h + new Vec2(-12, 12), h + new Vec2(-10, 12), "stone")).Ok);   // a wall is not a building
            G.Run(sim, 20 * 30);                                                                                    // the frames stand up
            Assert.Equal(built0 + 1, sim.World.Stats.BuildingsBuilt);

            for (int n = 0; n < 2; n++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); Assert.Equal(Outcome.Running, sim.Outcome); }
            int survived = sim.State.NightsSurvived;
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.Equal(-1, sim.World.GoalLastHitKind);

            // one runner killed far off, one that cannot die beside the fire
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(-30, -30), 1, 1f)).Ok);
            for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s)) sim.World.Enemies.hp[s] = 0f;
            G.Run(sim, 2);
            int killed = sim.World.Stats.EnemiesKilled;
            Assert.True(killed >= 1);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(0, -4), 1, 1f)).Ok);
            for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s)) sim.World.Enemies.hp[s] = sim.World.Enemies.maxHp[s] = 1e7f;
            sim.World.GoalRef.Hp = 1;

            for (int t = 0; t < 20 * 60 && sim.Outcome == Outcome.Running; t++) sim.Tick();
            Assert.Equal(Outcome.Lost, sim.Outcome);
            var score = sim.State.Score;
            Assert.NotNull(score);
            Assert.False(score.Won);
            Assert.Equal(survived, score.NightsSurvived);
            Assert.Equal("runner", score.CauseKind);
            Assert.Equal(sim.World.Stats.EnemiesKilled, score.EnemiesKilled);
            Assert.True(score.EnemiesKilled >= killed);
            Assert.Equal(built0 + 1, score.BuildingsBuilt);
            Assert.Equal(sim.TickCount * SimTime.Dt, score.SecondsPlayed, 3);
            Assert.True(score.SecondsPlayed > 30f);
        }
    }
}
