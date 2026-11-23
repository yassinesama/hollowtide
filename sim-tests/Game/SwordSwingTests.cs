using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, Yassine: the hero "should have an axe or sword and hit zone with it". The sword swings through an arc in front of him and hits
    // every enemy on his floor inside it; MeleeSwing says the arc and the aim so the swing can be drawn. The bow is unchanged.
    public class SwordSwingTests
    {
        [Fact]
        public void One_swing_hits_every_enemy_in_the_arc_in_front_and_none_behind()
        {
            var sim = G.New();
            sim.Apply(new DebugSetPhase("night"));
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            var h = sim.State.Hero.Pos;
            float reach = sim.Content.Hero.SwordRange;
            Assert.Equal(120f, sim.Content.Hero.SwordArcDegrees, 1);
            // Three in front (east), within reach and within 60 degrees of the aim; one behind him.
            var front = new[] { h + new Vec2(reach * 0.6f, 0), h + new Vec2(reach * 0.5f, reach * 0.4f), h + new Vec2(reach * 0.5f, -reach * 0.4f) };
            foreach (var p in front) Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", p, 1, 1f)).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", h + new Vec2(-reach * 0.9f, 0), 1, 1f)).Ok);
            var e = sim.World.Enemies;
            var all = Enumerable.Range(0, e.High).Where(s => e.IsAlive(s)).ToArray();
            var start = all.ToDictionary(s => s, s => e.hp[s]);
            // 23 Nov, rules 110: alone he aims at the one nearest the fire (HeroTargetTests); here an order aims the swing at the middle one
            int middle = all.OrderBy(s => Vec2.Dist(new Vec2(e.x[s], e.y[s]), front[0])).First();
            Assert.True(sim.Apply(new AttackTarget(new System.Collections.Generic.List<int> { sim.State.Hero.Id }, e.IdOf(middle))).Ok);
            SimEvent swing = default;
            bool swung = false;
            for (int t = 0; t < 20 * 2 && !swung; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.MeleeSwing && ev.Id == sim.State.Hero.Id) { swing = ev; swung = true; }
            Assert.True(swung, "he swung");
            Assert.Equal(120, swing.Kind);
            int hurt = all.Count(s => !e.IsAlive(s) || e.hp[s] < start[s]);
            int behind = all.Single(s => e.IsAlive(s) && e.x[s] < h.x);
            Assert.Equal(start[behind], e.hp[behind]);                                           // the one behind him is untouched
            Assert.Equal(3, hurt);                                                               // all three in front, from one swing
        }
    }
}
