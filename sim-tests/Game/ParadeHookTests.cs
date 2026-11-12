using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, DESIGN.md "audit": the parade check walks every kind through get hit and die. DebugHit and DebugKill do it on any id, by the normal path.
    public class ParadeHookTests
    {
        [Fact]
        public void Debug_hit_and_kill_work_on_an_enemy_a_unit_and_a_building_through_the_normal_events()
        {
            var sim = G.Rich();
            sim.Apply(new DebugSetPhase("night"));
            var core = sim.Map.Hearthfire;
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", core + new Vec2(12, 12), 1, 1f)).Ok);
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", core + new Vec2(-6, -6), 1)).Ok);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 10);
            var w = sim.World;
            int enemy = 0, unit = 0;
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) enemy = w.Enemies.IdOf(s);
            for (int s = 0; s < w.Units.High; s++) if (w.Units.IsAlive(s) && !w.Units.Special[s]) unit = w.Units.IdOf(s);
            Assert.True(enemy != 0 && unit != 0);

            foreach (int id in new[] { enemy, unit, tower.Id })
            {
                var r = sim.Apply(new DebugHit(id, 3f));
                Assert.True(r.Ok, r.ToString());
            }
            var hits = G.Run(sim, 1);
            w.Enemies.TryResolve(enemy, out int es);
            Assert.True(w.Enemies.Hp[es] < w.Enemies.MaxHp[es]);
            w.Buildings.TryResolve(tower.Id, out int ts);
            Assert.True(w.Buildings.Items[ts].Hp < w.Buildings.Items[ts].MaxHp);

            Assert.True(sim.Apply(new DebugKill(enemy)).Ok);
            Assert.True(sim.Apply(new DebugKill(unit)).Ok);
            var after = G.Run(sim, 2);
            Assert.Contains(after, e => e.Type == CoreEvents.Died && e.Id == enemy);
            Assert.Contains(after, e => e.Type == CoreEvents.Died && e.Id == unit);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new DebugKill(enemy)).Reason);           // gone: refused
            Assert.Equal(Reasons.BadShape, sim.Apply(new DebugHit(tower.Id, 0f)).Reason);
        }
    }
}
