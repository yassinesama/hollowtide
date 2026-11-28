using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 79 (Yassine: "the catapult never reaches the tower, they attack from so far, we get stale like this. Even if they
    /// destroy everything, they can't win the game"): a siege engine rolls on after siegeHoldSeconds lobbing from one spot, and rolls straight in
    /// once the rest of the wave is gone, shooting the fire when it gets there.
    /// </summary>
    public class SiegePushTests
    {
        readonly ITestOutputHelper output;
        public SiegePushTests(ITestOutputHelper o) { output = o; }

        /// <summary>A catapult 40 m north of the fire lobbing a stone wall that will not fall, an arrow tower 5 m north of the fire (18 m reach).</summary>
        (float startD, float endD, float towerHits, bool firedAtFire) Run(int rules, bool runnerToo, int seconds)
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.Rules = rules; so.FireCannotGoOut = true; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "arrow" }) Assert.True(sim.Apply(new DebugGive(item, 2000)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugGive("stone", 2000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 5), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new DebugKeepHoppers("arrow")).Ok);
            var wall = sim.Apply(new PlaceWall(h + new Vec2(-1, 26), h + new Vec2(1, 26), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            G.Run(sim, 20);
            for (int w = 0; w < sim.World.Walls.High; w++) if (sim.World.Walls.IsAlive(w)) sim.World.Walls.items[w].Hp = sim.World.Walls.items[w].MaxHp = 1e7f;   // it never falls
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("skeleton_catapult", h + new Vec2(3, 40), 1, 1f)).Ok);
            // a runner of the same wave: alive all along (runnerToo), or one that dies at once, so the catapult is what is left of a wave
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(-30, -30), 1, 1f)).Ok);
            int cat = sim.Content.Tables.FindEnemy("skeleton_catapult"), run = sim.Content.Tables.FindEnemy("runner");
            int cs = -1;
            for (int s = 0; s < sim.World.Enemies.High; s++)
            {
                if (!sim.World.Enemies.IsAlive(s)) continue;
                if (sim.World.Enemies.kind[s] == cat) cs = s;
                if (sim.World.Enemies.kind[s] == cat || runnerToo) sim.World.Enemies.hp[s] = sim.World.Enemies.maxHp[s] = 1e7f;   // the test is where it goes
                else sim.World.Enemies.hp[s] = 0.01f;
            }
            int catId = sim.World.Enemies.IdOf(cs);
            float start = Vec2.Dist(new Vec2(sim.World.Enemies.x[cs], sim.World.Enemies.y[cs]), h), end = start, towerHits = 0;
            bool firedAtFire = false;
            int fireId = sim.State.Hearthfire.Id;
            for (int t = 0; t < seconds; t++)
            {
                foreach (var ev in G.Run(sim, 20))
                {
                    if (ev.Type == CoreEvents.Hit && ev.Other == tower.Id && ev.Id == catId) towerHits += ev.Amount;
                    if ((ev.Type == CoreEvents.EnemyShot || ev.Type == CoreEvents.EnemyStruck) && ev.Id == catId && ev.Other == fireId) firedAtFire = true;
                }
                if (!sim.World.Enemies.TryResolve(catId, out cs)) break;
                end = Vec2.Dist(new Vec2(sim.World.Enemies.x[cs], sim.World.Enemies.y[cs]), h);
            }
            output.WriteLine($"rules {rules}{(runnerToo ? ", a runner still out" : ", the catapult alone")}: from {start:0} m to {end:0} m off the fire; tower shots on it {towerHits:0}; shot the fire {firedAtFire}");
            return (start, end, towerHits, firedAtFire);
        }

        [Fact]
        public void A_catapult_rolls_on_after_its_hold_and_comes_into_the_towers_reach()
        {
            var old = Run(GameRules.RulesSiegePush - 1, true, 180);
            Assert.True(old.endD > 30f, "before, it lobbed at the wall from out of reach all along");
            var now = Run(World.RulesNow, true, 180);
            Assert.True(now.endD <= 23f, $"it rolled into the tower's reach ({now.endD:0} m off the fire)");
        }

        [Fact]
        public void The_last_catapults_roll_in_and_shoot_the_fire()
        {
            var old = Run(GameRules.RulesSiegePush - 1, false, 180);
            Assert.False(old.firedAtFire);
            var now = Run(World.RulesNow, false, 180);
            Assert.True(now.firedAtFire, $"it shot the fire (ended {now.endD:0} m off)");
            Assert.True(now.towerHits > 0, "it came within the tower's reach and was shot");
        }
    }
}
