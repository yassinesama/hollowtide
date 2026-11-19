using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (world: the start menu froze while it built a whole second game only to learn a save was old): Sim.StateRefusal says what
    /// ResumeState would say about the save's content and map, from the content and map alone.
    /// </summary>
    public class StateRefusalTests
    {
        static string ResumeWhy(MapData map, ContentSet c, byte[] state)
        {
            try { Hollowtide.Game.Sim.ResumeState(map, c, state); return null; }
            catch (SnapshotRefused e) { return e.Message; }
        }

        [Fact]
        public void A_matching_save_passes_and_an_old_one_gets_the_loaders_own_words()
        {
            var c = G.Content();
            var sim = Hollowtide.Game.Sim.Create(G.Map(), c, 1, new SimOptions { IgnoreFog = true });
            G.Run(sim, 20 * 5);
            var state = sim.SaveState();
            Assert.Null(Hollowtide.Game.Sim.StateRefusal(G.Map(), c, state));
            Assert.Null(ResumeWhy(G.Map(), c, state));

            var changed = G.Content();
            changed.Enemies["test_extra"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 10, \"speed\": 1, \"size\": 0.8, \"range\": 0.75, \"damage\": 1, \"attacksPerSecond\": 1}");
            string why = Hollowtide.Game.Sim.StateRefusal(G.Map(), changed, state);
            Assert.NotNull(why);
            Assert.Equal(ResumeWhy(G.Map(), changed, state), why);

            Assert.StartsWith("old_save: the save is of", Hollowtide.Game.Sim.StateRefusal(MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), c, state));
            Assert.Equal("old_save: the save is empty", Hollowtide.Game.Sim.StateRefusal(G.Map(), c, new byte[0]));
        }

        [Fact]
        public void A_guided_save_is_checked_against_its_own_game()
        {
            var c = G.Content();
            var sim = Hollowtide.Game.Sim.Create(G.Map(), c, 3, new SimOptions { Tutorial = true, IgnoreFog = true });
            G.Run(sim, 20 * 3);
            var state = sim.SaveState();
            var map = sim.Map;
            Assert.Equal(ResumeWhy(G.Map(), c, state), Hollowtide.Game.Sim.StateRefusal(G.Map(), c, state));
        }
    }
}
