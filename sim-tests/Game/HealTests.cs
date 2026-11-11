using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov: the hero and the units heal near the Hearthfire, nowhere else.
    public class HealTests
    {
        [Fact]
        public void Near_the_core_the_hero_heals_three_a_second_and_a_unit_two_and_far_away_nothing()
        {
            var sim = G.New();
            var core = sim.Map.Hearthfire;
            var c = sim.Content;
            Assert.Equal(10f, c.HealRadius, 2);
            sim.Apply(new DebugSpawnUnit("archer", core + new Vec2(3, 3), 1));
            sim.Apply(new DebugSpawnUnit("archer", core + new Vec2(40, 40), 1));
            G.Run(sim, 1);
            var u = sim.World.Units;
            int near = -1, far = -1;
            for (int s = 0; s < u.High; s++)
                if (u.IsAlive(s) && !u.Special[s]) { if (Vec2.Dist(new Vec2(u.X[s], u.Y[s]), core) < 10f) near = s; else far = s; }
            Assert.True(near >= 0 && far >= 0);
            u.TryResolve(sim.State.Hero.Id, out int hs);
            foreach (int s in new[] { near, far, hs }) u.hp[s] = u.maxHp[s] - 30f;
            G.Run(sim, 20 * 5);
            Assert.Equal(u.maxHp[hs] - 30f + 5 * 3f, u.hp[hs], 1);                             // the hero stands by the core at the start
            Assert.Equal(u.maxHp[near] - 30f + 5 * 2f, u.hp[near], 1);
            Assert.Equal(u.maxHp[far] - 30f, u.hp[far], 1);
            Assert.True(sim.State.Hero.Healing);
            Assert.True(u.Healing[near]);
            Assert.False(u.Healing[far]);
            G.Run(sim, 20 * 20);
            Assert.Equal(u.maxHp[hs], u.hp[hs], 1);                                            // never above his most
            Assert.False(sim.State.Hero.Healing);                                              // full: no plus
        }
    }
}
