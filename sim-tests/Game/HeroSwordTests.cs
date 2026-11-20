using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 13 Nov, Yassine's sword: facing them and swinging, the hero hits first; a sword hit stops the blow of the enemies it hits (a stagger), a
    // runner dies to one swing; he is hit from behind, outside the arc, or between swings, so he kites: swing, step back, swing.
    public class HeroSwordTests
    {
        readonly ITestOutputHelper output;
        public HeroSwordTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Night()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.WithElementals(G.ShortestWalk(ContentSet.FromDirectory(Fixtures.ContentDir))), 1, new SimOptions { CrowdSpacingScale = 1f, IgnoreFog = true });
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);                                   // no wave of its own: only the test's runners
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugKillAllEnemies());
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            sim.Tick();
            Assert.Equal(Weapon.Sword, sim.State.Hero.Weapon);
            return sim;
        }

        /// <summary>The test's runners still alive: runners within 30 m of the hero (the map's own guards and roamers stand far off).</summary>
        static int Alive(Hollowtide.Game.Sim sim)
        {
            int n = 0;
            var e = sim.State.Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && sim.State.EnemyKindName(e.Kind[s]) == "runner" && Vec2.Dist(new Vec2(e.X[s], e.Y[s]), sim.State.Hero.Pos) < 30f) n++;
            return n;
        }

        [Fact]
        public void Facing_a_runner_the_hero_swings_first_takes_nothing_and_it_dies()
        {
            var sim = Night();
            var h = sim.Map.Hearthfire;
            var stand = h + new Vec2(12, 2.5f);   // on the road east of the fire (6 by 6 since content fd9a7de)
            sim.Apply(new HeroMove(stand));
            for (int t = 0; t < 40; t++) sim.Tick();
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", stand + new Vec2(8, 0), 1, 1f)).Ok);   // it walks to the fire, through him
            float hp = sim.State.Hero.Hp;
            bool staggered = false;
            for (int t = 0; t < 20 * 6 && Alive(sim) > 0; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.Staggered) staggered = true;
            output.WriteLine($"hero hp {hp} to {sim.State.Hero.Hp}, runners left {Alive(sim)}, staggered {staggered}");
            Assert.Equal(0, Alive(sim));
            Assert.Equal(hp, sim.State.Hero.Hp);
        }

        [Fact]
        public void A_ring_of_runners_round_him_hits_him_from_behind_and_between_swings()
        {
            var sim = Night();
            var h = sim.Map.Hearthfire;
            var stand = h + new Vec2(12, 0);
            sim.Apply(new HeroMove(stand));
            for (int t = 0; t < 40; t++) sim.Tick();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 3.14159265f / 4f;
                sim.Apply(new DebugSpawnEnemyAt("runner", stand + new Vec2((float)System.Math.Cos(a), (float)System.Math.Sin(a)) * 1.6f, 1, 1f));
            }
            float hp = sim.State.Hero.Hp;
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            output.WriteLine($"hero hp {hp} to {sim.State.Hero.Hp}, runners left {Alive(sim)}");
            Assert.True(sim.State.Hero.Hp < hp, "a ring round him never hit him");
        }

        /// <summary>Hit points the hero loses facing one enemy of this kind 2 m off for 8 s, with this stagger.</summary>
        static float LostFacing(string kind, float stagger, ITestOutputHelper output)
        {
            var sim = Night();
            sim.World.SwordStaggerSeconds = stagger;
            var stand = sim.Map.Hearthfire + new Vec2(12, 2.5f);   // on the road east of the fire (content fd9a7de: with the 6 by 6 fire it runs 2.5 m north of its centre)
            sim.Apply(new HeroMove(stand));
            for (int t = 0; t < 40; t++) sim.Tick();
            Assert.True(sim.Apply(new DebugSpawnEnemyAt(kind, stand + new Vec2(2f, 0), 1, 1f)).Ok);
            float hp = sim.State.Hero.Hp;
            int staggers = 0;
            for (int t = 0; t < 20 * 8; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.Staggered) staggers++;
            output.WriteLine($"{kind}, stagger {stagger} s: hero lost {hp - sim.State.Hero.Hp:0.0}, {staggers} staggers");
            return hp - sim.State.Hero.Hp;
        }

        [Fact]
        public void Facing_a_tougher_walker_the_stagger_keeps_its_blows_off_him()
        {
            // An ice elemental (80 hp, a 0.6 s wind-up, a blow a second) takes several swings: each one stops its blow, so he takes nothing;
            // with the stagger off the same fight costs him hit points.
            float with = LostFacing("ice_elemental", 0.5f, output), without = LostFacing("ice_elemental", 0f, output);
            Assert.True(without > 0, "without the stagger it never hit him: the test proves nothing");
            Assert.True(with <= without * 0.5f, $"the stagger keeps most of its blows off him ({with:0.0} with, {without:0.0} without)");   // 19 Nov night: its 160 life (was 80) lasts more swings
        }

        [Fact]
        public void Kiting_ten_runners_swing_then_step_back_takes_no_damage()
        {
            var sim = Night();
            var h = sim.Map.Hearthfire;
            var stand = h + new Vec2(14, 2.5f);   // on the road east of the fire (content fd9a7de: with the 6 by 6 fire it runs 2.5 m north of its centre)
            sim.Apply(new HeroMove(stand));
            for (int t = 0; t < 40; t++) sim.Tick();
            // Ten runners coming at him in a file, 2 m apart, from the east; they walk to the fire through him.
            for (int i = 0; i < 10; i++) sim.Apply(new DebugSpawnEnemyAt("runner", stand + new Vec2(6 + 2 * i, 0), 1, 1f));
            float hp = sim.State.Hero.Hp;
            float back = 0;
            int lastSwing = -100;
            for (int t = 0; t < 20 * 40 && Alive(sim) > 0; t++)
            {
                foreach (var e in sim.Tick()) if (e.Type == CoreEvents.MeleeSwing && e.Id == sim.State.Hero.Id) lastSwing = t;
                // Right after a swing, while his blade comes back, he steps back a metre toward the fire; then he stands and faces them.
                if (t == lastSwing + 1) { back += 1.2f; sim.Apply(new HeroMove(stand - new Vec2(back, 0))); }
            }
            output.WriteLine($"hero hp {hp} to {sim.State.Hero.Hp}, runners left {Alive(sim)}, stepped back {back:0.0} m");
            Assert.Equal(0, Alive(sim));
            Assert.Equal(hp, sim.State.Hero.Hp);
        }
    }
}
