using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (content, design: a skeleton catapult dies in exactly two blows of the hero's axe, through a vs on the siege class, and the
    /// bow is not changed): hero.json "swordVs" is the sword's own vs; with none the sword takes "vs" as before.
    /// </summary>
    public class SwordVsTests
    {
        [Fact]
        public void The_sword_reads_its_own_vs_and_the_bow_keeps_vs()
        {
            var c = G.Content();
            c.Hero["vs"] = JObject.Parse("{\"giant\": 1.5}");
            c.Hero["swordVs"] = JObject.Parse("{\"giant\": 1, \"siege\": 11.5}");
            var g = GameContent.Build(c, 3);
            int siege = g.Tables.EnemyClasses.IndexOf("siege"), giant = g.Tables.EnemyClasses.IndexOf("giant");
            Assert.True(siege >= 0 && giant >= 0);
            Assert.Equal(11.5f, g.SwordShot.Vs[siege]);
            Assert.Equal(1f, g.SwordShot.Vs[giant]);
            Assert.Equal(1f, g.BowShot.Vs[siege]);
            Assert.Equal(1.5f, g.BowShot.Vs[giant]);

            var plain = G.Content();
            plain.Hero["vs"] = JObject.Parse("{\"giant\": 1.5}");
            plain.Hero.Remove("swordVs");
            var p = GameContent.Build(plain, 3);
            Assert.Equal(1.5f, p.SwordShot.Vs[giant]);   // no swordVs: the sword takes vs
        }
    }
}
