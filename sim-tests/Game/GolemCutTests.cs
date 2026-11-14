using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, his night 7 golems ("too tanky": immune to physical and pierce, so his stone and iron arrows did nothing). The option waiting for
    // his call needs no sim change: enemies.json "resist" is a damage cut per type (0.75 takes 75% off), "immune" a full stop that wins over it.
    public class GolemCutTests
    {
        static Tables Golem(System.Action<JObject> edit)
        {
            var c = G.RealContent();
            edit((JObject)c.Enemies["golem"]);
            return GameContent.Build(c).Tables;
        }

        static float M(Tables t, DamageKind k) => t.Enemies[t.FindEnemy("golem")].DamageMultiplier[(int)k];

        [Fact]
        public void Today_the_golem_shrugs_off_arrows()
        {
            var t = Golem(_ => { });
            Assert.Equal(0f, M(t, DamageKind.Physical));
            Assert.Equal(0f, M(t, DamageKind.Pierce));
            Assert.Equal(2f, M(t, DamageKind.Rock));
        }

        [Fact]
        public void A_cut_in_place_of_the_immunity_lets_a_quarter_of_an_arrow_through()
        {
            var t = Golem(g =>
            {
                g["immune"] = new JArray("fire", "frost");
                ((JObject)g["resist"])["physical"] = 0.75;
                ((JObject)g["resist"])["pierce"] = 0.75;
            });
            Assert.Equal(0.25f, M(t, DamageKind.Physical), 3);
            Assert.Equal(0.25f, M(t, DamageKind.Pierce), 3);
            Assert.Equal(0f, M(t, DamageKind.Fire));
            Assert.Equal(0.5f, M(t, DamageKind.Holy), 3);
            Assert.Equal(2f, M(t, DamageKind.Rock));
        }
    }
}
