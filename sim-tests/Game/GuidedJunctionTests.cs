using System.IO;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov (found by the guided play bot, seeds 9 to 11: stuck three minutes on the guided wood game's "junction" step). The step says
    /// "a junction on the volley's belt, then a belt to the ballista mast". The plain move puts the junction on the belt's last tile,
    /// right beside the volley tower: one way out goes straight into the tower, the other is one tile of belt into the ballista, which
    /// takes each item the tick it comes. The step's test counted only belts that held an item when looked at, so it passed only once
    /// a tower was full, some 156 s later. This replays the bot's own orders up to that move (the fixture is its recorded game): the
    /// step must pass as soon as the junction and its belt stand.
    /// </summary>
    public class GuidedJunctionTests
    {
        readonly ITestOutputHelper output;
        public GuidedJunctionTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void A_junction_beside_the_tower_and_a_belt_to_the_other_tower_passes_the_junction_step()
        {
            string content = Fixtures.FrozenContentDir;
            var map = MapData.FromFile(Path.Combine(content, "maps", "guided-wood.json"));
            string log = File.ReadAllText(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "guided-wood-junction-beside-the-tower.jsonl"));
            var sim = Hollowtide.Game.Sim.Resume(map, ContentSet.FromDirectory(content), log, TestGame.Options(so => so.CrowdSpacingScale = 1f));
            Assert.True(sim.State.Tutorial.Active, "the guided game is on");
            Assert.Equal("junction", sim.State.Tutorial.Id);   // his orders end on the junction and the belt to the ballista
            // 20 Nov (Yassine via design): the step passes when what it asks is built and connected, not when goods have flowed. (The wood
            // only reaches the junction 48 s on: the ballista beside the belt takes from it first. A new player must not wait for that.)
            int ticks = 0;
            for (; ticks < 20 * 90 && sim.State.Tutorial.Id == "junction"; ticks++) sim.Tick();
            output.WriteLine($"the step after {ticks / 20f:0.0} s: {sim.State.Tutorial.Id}");
            Assert.NotEqual("junction", sim.State.Tutorial.Id);
            Assert.True(ticks <= 20 * 5, $"the step passed only after {ticks / 20} s: built and connected is enough");
        }
    }
}
