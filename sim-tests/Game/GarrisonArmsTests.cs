#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-330 (his answer on FTT-306: iron on the belt arms the next warriors). A barracks row with "ironArms" makes its next warrior as a
    /// knight when 2 iron are in its hopper as the warrior is done, taking the iron; without iron a plain warrior. The knight counts as one of
    /// the warriors and comes out again as a knight. It takes less damage by its row's "resist" word. The numbers are the proposal's
    /// (docs/design/barracks-garrison/proposal.json, barracks.ironArms and units.knight).
    /// </summary>
    public class GarrisonArmsTests
    {
        readonly ITestOutputHelper output;
        public GarrisonArmsTests(ITestOutputHelper o) { output = o; }

        /// <summary>The garrison content of GarrisonTests with the arms rule; the knight of this ring, taking half of a blow ("resist" physical 0.5).</summary>
        static ContentSet ArmsContent()
        {
            var c = GarrisonTests.Content();
            c.Buildings["barracks"]!["ironArms"] = JObject.Parse(@"{""unit"": ""knight"", ""instead"": ""warrior"", ""extra"": {""iron"": 2}}");
            c.Units["knight"]!["ring"] = 1;
            c.Units["knight"]!["resist"] = JObject.Parse(@"{""pierce"": 0.7, ""physical"": 0.5}");
            return c;
        }

        static void MakeWarriors(Hollowtide.Game.Sim sim, int id, int count)
        {
            for (int t = 0; t < 20 * 11 * count + 40; t++) sim.Tick();
        }

        [Fact]
        public void Two_iron_in_the_hopper_make_the_next_warrior_a_knight_and_with_no_iron_a_plain_warrior_comes()
        {
            var sim = GarrisonTests.Game(2, ArmsContent());
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int id = Barracks(sim, x, y);
            Assert.True(Want(sim, id, "warrior", 2).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            Assert.Equal(4, Feed(sim, id, "iron", 9));   // it takes iron only while warriors are missing: 2 for each of the 2
            Assert.Equal(0, Feed(sim, id, "iron", 1));
            Assert.Equal(20, Feed(sim, id, "wood", 20));
            MakeWarriors(sim, id, 2);
            Assert.Equal(0, Stock(sim, id, "iron"));   // both armed, the iron taken
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            output.WriteLine($"4 iron: knights {Soldiers(sim, id, "knight").Count}, warriors {Soldiers(sim, id, "warrior").Count}");
            Assert.Equal(2, Soldiers(sim, id, "knight").Count);
            Assert.Empty(Soldiers(sim, id, "warrior"));
            Assert.Equal(2, Made(sim, id, "warrior"));   // a knight is one of the warriors wanted
            Assert.Equal(2, Card(sim, id).Garrison[0].Alive);

            // Back inside by day, they come out again as knights.
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            G.Run(sim, 20 * 10);
            Assert.Equal(2, Card(sim, id).Garrison[0].Inside);
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            Assert.Equal(2, Soldiers(sim, id, "knight").Count);

            // One more wanted, no iron: a plain warrior.
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            Assert.True(Want(sim, id, "warrior", 3).Ok);
            Assert.Equal(10, Feed(sim, id, "wood", 10));
            MakeWarriors(sim, id, 1);
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            output.WriteLine($"no iron: knights {Soldiers(sim, id, "knight").Count}, warriors {Soldiers(sim, id, "warrior").Count}");
            Assert.Equal((2, 1), (Soldiers(sim, id, "knight").Count, Soldiers(sim, id, "warrior").Count));
        }

        [Fact]
        public void A_knight_takes_less_of_a_monsters_blow_by_its_rows_resist_word()
        {
            var sim = GarrisonTests.Game(2, ArmsContent());
            var at = sim.State.Hearthfire.Pos + new Vec2(10, 0);
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", at, 1)).Ok);
            Assert.True(sim.Apply(new DebugSpawnUnit("warrior", at, 1)).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", at + new Vec2(30, 0), 1, 1f)).Ok);
            var w = sim.World;
            int enemy = Enumerable.Range(0, w.Enemies.High).First(s => w.Enemies.IsAlive(s));
            int knight = w.Tables.Units.FindIndex(u => u.Name == "knight"), warrior = w.Tables.Units.FindIndex(u => u.Name == "warrior");
            int ks = Enumerable.Range(0, w.Units.High).First(s => w.Units.IsAlive(s) && w.Units.kind[s] == knight);
            int ws = Enumerable.Range(0, w.Units.High).First(s => w.Units.IsAlive(s) && w.Units.kind[s] == warrior);
            float onKnight = w.EnemyDamage(enemy, 10f, ks), onWarrior = w.EnemyDamage(enemy, 10f, ws);
            output.WriteLine($"a blow of 10: the knight takes {onKnight}, the warrior {onWarrior}");
            Assert.Equal(onWarrior * 0.5f, onKnight, 3);
        }
    }
}
