#nullable enable
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 1 Dec (his words: "the runner in the tutorial are burning ... in the game, they come during the day and don't burn"): a runner a
    /// tutorial step sends by day walks by day as in the real game; a tutorial night still ends on a dawn that burns what is left.
    /// </summary>
    public class TutorialDayWaveTests
    {
        readonly ITestOutputHelper output;
        public TutorialDayWaveTests(ITestOutputHelper o) { output = o; }

        const string Game = @"{
  ""start"": ""t"",
  ""games"": [
    {
      ""id"": ""t"", ""name"": ""Day wave"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 100},
      ""clock"": {""nightMaxSeconds"": 4, ""dawnSeconds"": 1},
      ""rules"": {""coreCanDie"": false},
      ""places"": {""spawn"": {""pos"": [24.5, 16.5]}},
      ""steps"": [
        {""id"": ""ready"", ""allow"": [""none""], ""text"": ""Press Ready."", ""button"": ""Ready"",
         ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Ready""}, ""then"": {""do"": ""DO"", ""enemy"": ""runner"", ""count"": 1, ""groups"": 1, ""from"": ""spawn""}},
        {""id"": ""wait"", ""allow"": [""none""], ""text"": ""Wait."", ""button"": ""Never"",
         ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Never""}}
      ]
    }
  ]
}";

        static Hollowtide.Game.Sim Start(string act)
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Game.Replace("\"DO\"", "\"" + act + "\""));
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            return Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.GuidedGame = 0; }));
        }

        /// <summary>Burns started over seconds of play after Ready.</summary>
        static int BurnsAfterReady(Hollowtide.Game.Sim sim, int seconds, out int walkedOut)
        {
            Assert.True(sim.Apply(new TutorialButton("Ready")).Ok);
            int burns = 0; walkedOut = 0;
            for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++)
            {
                foreach (var e in sim.Tick()) if (e.Type == (int)EventType.SunburnStarted) burns++;
                walkedOut = System.Math.Max(walkedOut, sim.World.Enemies.Count);
            }
            return burns;
        }

        [Fact]
        public void A_runner_a_tutorial_step_sends_by_day_does_not_burn()
        {
            var sim = Start("wave");
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int burns = BurnsAfterReady(sim, 8, out int walked);
            output.WriteLine($"by day: {walked} runner out, {burns} burns in 8 s");
            Assert.Equal(1, walked);
            Assert.Equal(0, burns);
        }

        [Fact]
        public void A_tutorial_night_still_ends_on_a_dawn_that_burns_what_is_left()
        {
            var sim = Start("night");
            int burns = BurnsAfterReady(sim, 12, out int walked);
            output.WriteLine($"night then dawn: {walked} runner out, {burns} burns in 12 s");
            Assert.Equal(1, walked);
            Assert.Equal(1, burns);
        }
    }
}
