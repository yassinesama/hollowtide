#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (bot training, his pick: the concept learner trains "with the hero as an extra"): a tools-only option, SimOptions.HeroDoesNotAttack,
    /// off in the game. On, the hero starts no attack and deals no damage; he still walks, builds, repairs and carries, and can be hit.
    /// </summary>
    public class HeroDoesNotAttackTests
    {
        readonly ITestOutputHelper output;
        public HeroDoesNotAttackTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        sealed class Night { public float heroDamage; public int heroHits; public bool built, repaired; public float heroHurt; }

        /// <summary>Runners come at the fire for a minute of night while the hero stands among them, then builds a wall and repairs it.</summary>
        Night Play(bool off)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.HeroDoesNotAttack = off; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World; var t = sim.Content.Tables;
            var h = sim.State.Hearthfire.Pos;
            int hero = sim.State.Hero.Id;
            w.Units.TryResolve(hero, out int hs);
            w.Units.hp[hs] = w.Units.maxHp[hs] = 1e6f;
            for (int i = 0; i < 12; i++) w.SpawnEnemy(t.FindEnemy("runner"), h + new Vec2(-6 + i, 12), -1);
            var night = new Night();
            float heroHp = w.Units.hp[hs];
            for (int tick = 0; tick < Ticks * 30; tick++)
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.Hit && ev.Other == hero && Ids.Kind(ev.Id) == Ids.KindEnemy) { night.heroDamage += ev.Amount; night.heroHits++; }
                }
            Assert.True(w.ForceHit(hero, 50f, false, new EventBuffer(64)));   // a blow on him lands as on anyone
            w.Units.TryResolve(hero, out hs);
            night.heroHurt = heroHp - w.Units.hp[hs];
            // His other jobs at night: a wall laid, hurt and repaired.
            var lay = sim.Apply(new PlaceWall(h + new Vec2(-2, -8), h + new Vec2(2, -8), "stone"));
            night.built = lay.Ok;
            G.Run(sim, Ticks * 10);
            int wall = 0;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && Vec2.Dist((w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f, h + new Vec2(0, -8)) < 3f) { wall = w.Walls.items[s].Id; w.Walls.items[s].Hp *= 0.5f; break; }
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);   // rules 116: walls are mended by day only
            night.repaired = wall != 0 && sim.Apply(new RepairWall(wall)).Ok;
            output.WriteLine($"hero does not attack {off}: his damage {night.heroDamage:0}, his hits {night.heroHits}, he took {night.heroHurt:0}, built {night.built}, repaired {night.repaired}");
            return night;
        }

        [Fact]
        public void Off_the_hero_fights_as_today()
        {
            var n = Play(false);
            Assert.True(n.heroDamage > 0 && n.heroHits > 0, "he fights");
        }

        [Fact]
        public void On_the_hero_deals_no_damage_and_still_builds_repairs_and_is_hit()
        {
            var n = Play(true);
            Assert.Equal(0f, n.heroDamage);
            Assert.Equal(0, n.heroHits);
            Assert.True(n.heroHurt > 0, "he can be hit");
            Assert.True(n.built, "he builds at night");
            Assert.True(n.repaired, "he repairs at night");
        }

        [Fact]
        public void The_game_has_it_off()
        {
            Assert.False(TestGame.Options().HeroDoesNotAttack);
        }
    }
}
