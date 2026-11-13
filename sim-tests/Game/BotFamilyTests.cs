using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 13 Nov, the bot family: every named personality plays day 1 and night 1 of valley without a crash, builds, and plays the same twice.
    public class BotFamilyTests
    {
        readonly ITestOutputHelper output;
        public BotFamilyTests(ITestOutputHelper output) { this.output = output; }

        static (ulong hash, int buildings, Bot bot) Play(string name, ulong seed)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), seed);
            var bot = new Bot(sim, personality: Personality.Named(name), jitterSeed: seed);
            while (sim.Outcome == Outcome.Running && sim.State.Clock.Day < 2) { bot.Step(); sim.Tick(); }
            int n = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s)) n++;
            return (sim.Hash(), n, bot);
        }

        [Theory]
        [InlineData("optimiser")]
        [InlineData("newcomer")]
        [InlineData("turtle")]
        [InlineData("greedy")]
        [InlineData("hero_carry")]
        [InlineData("many_towers")]
        [InlineData("few_strong")]
        [InlineData("combiner")]
        [InlineData("upgrader")]
        public void Each_personality_plays_night_one_and_replays_the_same(string name)
        {
            var a = Play(name, 3);
            var b = Play(name, 3);
            output.WriteLine($"{name}: {a.buildings} buildings standing at dawn 2, hash {a.hash:x16}");
            foreach (var l in a.bot.Log) output.WriteLine("  " + l);
            Assert.True(a.buildings > 1, "it built nothing");
            Assert.Equal(a.hash, b.hash);
        }
    }
}
