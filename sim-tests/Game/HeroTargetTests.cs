#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (card hero-target, his answer: "Yes: the monster nearest the fire first"), rules 110: with no order and no "Focus first" of the
    /// player's, the hero's shot and blow go to the monster nearest the fire among those in his reach, not the one nearest him.
    /// </summary>
    public class HeroTargetTests
    {
        readonly ITestOutputHelper output;
        public HeroTargetTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>The hero stands 10 m out from the fire; one monster beside him on the far side, one farther from him but nearer the fire, both held in his reach. Which one he hits first: 'b' (by him), 'f' (by the fire) or '-'.</summary>
        char FirstHit(int rules, string monster)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var w = sim.World; var t = sim.Content.Tables;
            var h = sim.State.Hearthfire.Pos;
            int hero = sim.State.Hero.Id;
            var stand = h + new Vec2(0, 10);
            Assert.True(sim.Apply(new HeroMove(stand)).Ok);
            G.Run(sim, Ticks * 8);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            w.Units.TryResolve(hero, out int hs);
            var at = new Vec2(w.Units.x[hs], w.Units.y[hs]);
            float r = w.Units.range[hs] * 0.85f;
            var byHim = at + new Vec2(0, 0.4f * r);                 // nearest him, farther from the fire than he is
            var byFire = at + new Vec2(0.8f * r, -0.45f * r);       // farther from him, nearer the fire
            Assert.True(Vec2.Dist(byHim, at) < Vec2.Dist(byFire, at) && Vec2.Dist(byFire, h) < Vec2.Dist(byHim, h));
            int kind = t.FindEnemy(monster);
            int a = w.SpawnEnemy(kind, byHim, -1), b = w.SpawnEnemy(kind, byFire, -1);
            foreach (int id in new[] { a, b }) { w.Enemies.TryResolve(id, out int es); w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; }
            for (int tick = 0; tick < Ticks * 6; tick++)
            {
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.Hit && ev.Other == hero && (ev.Id == a || ev.Id == b))
                    {
                        char got = ev.Id == a ? 'b' : 'f';
                        output.WriteLine($"rules {rules}, {monster}, reach {w.Units.range[hs]:0.0} m: he hits the one {(got == 'b' ? "by him" : "by the fire")} first");
                        return got;
                    }
                // both held where they were put
                foreach (var (id, p) in new[] { (a, byHim), (b, byFire) }) if (w.Enemies.TryResolve(id, out int es)) { w.Enemies.x[es] = p.x; w.Enemies.y[es] = p.y; }
                w.Units.TryResolve(hero, out hs);
                w.Units.x[hs] = at.x; w.Units.y[hs] = at.y;
            }
            output.WriteLine($"rules {rules}, {monster}: no hit");
            return '-';
        }

        [Fact]
        public void With_no_order_he_takes_the_monster_nearest_the_fire()
        {
            Assert.Equal('f', FirstHit(World.RulesNow, "runner"));
        }

        [Fact]
        public void Before_rules_110_he_took_the_one_nearest_him()
        {
            Assert.Equal('b', FirstHit(World.RulesSteeredGoalFirst - 1, "runner"));
        }
    }
}
