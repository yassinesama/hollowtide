using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 16 Nov (Yassine): monsters no longer burn at dawn. By day a day form, a bit slower and softer; at night and always on their dead soil the
    /// night form; on a full or blood moon night a stronger one (limits.json "enemyForms", the map's "moons"). Rules level 17.
    /// </summary>
    public class FormsTests
    {
        static Hollowtide.Game.Sim Real()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            return Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.RealContent(), 3), 1, o);
        }

        static MapData Abbey() => MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));

        [Fact]
        public void The_abbeys_moons_follow_its_lists_then_every_few_nights()
        {
            var m = Abbey();
            Assert.Equal(Forms.FullMoon, m.MoonOf(4));
            Assert.Equal(Forms.FullMoon, m.MoonOf(8));
            Assert.Equal(Forms.FullMoon, m.MoonOf(12));
            Assert.Equal(Forms.BloodMoon, m.MoonOf(9));   // 19 Nov night (content, his call): the blood moon is night 9, the last night of winter
            Assert.Equal(Forms.Night, m.MoonOf(6));
            Assert.Equal(Forms.FullMoon, m.MoonOf(16));
            Assert.Equal(Forms.FullMoon, m.MoonOf(20));
            Assert.Equal(Forms.FullMoon, m.MoonOf(24));                                    // bloodEvery 0 (content, 19 Nov night): no blood moon after the list
        }

        [Theory]
        [InlineData(World.RulesLineBegins, true)]
        [InlineData(World.RulesNow, false)]
        public void By_day_a_monster_keeps_its_day_form_and_no_longer_burns(int rules, bool burns)
        {
            var sim = Real();
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(30, 30), 1);   // a wave's (a negative tag is spared by day anyway)
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            Assert.Equal(Forms.Day, sim.World.FormOf(s));
            if (!burns) Assert.Equal(sim.Content.Tables.DaySpeed, sim.World.FormMul(s, 0), 3);
            for (int t = 0; t < 3; t++) sim.Tick();
            Assert.True(sim.World.Enemies.TryResolve(id, out s));
            Assert.Equal(burns, sim.World.Enemies.doomLeft[s] > 0);                             // 16 and before: the light burns it at once
        }

        [Fact]
        public void A_moon_night_makes_its_monsters_the_moons_form_and_tougher_as_they_come_out()
        {
            var sim = Real();
            var t = sim.Content.Tables;
            sim.Apply(new DebugSetPhase("Night"));
            sim.World.MoonTonight = Forms.BloodMoon;
            int k = t.FindEnemy("runner");
            int id = sim.World.SpawnEnemy(k, new Vec2(30, 30), -1);
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            Assert.Equal(Forms.BloodMoon, sim.World.FormOf(s));
            Assert.Equal(t.BloodMoonSpeed, sim.World.FormMul(s, 0), 3);
            Assert.Equal(t.Enemies[k].Hp * sim.World.SpawnStrength * t.BloodMoonHp, sim.World.Enemies.MaxHp[s], 2);
            Assert.True(t.BloodMoonSize > t.NightSize && t.NightSize > t.DaySize - 0.001f, "drawn bigger at night, bigger still under a blood moon");
        }
    }
}
