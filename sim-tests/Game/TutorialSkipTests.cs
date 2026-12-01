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
    /// 1 Dec (his words: "always have a button next ... sometimes I pass the thing but the game don't notice. For example the turret is full
    /// with a lumber jack attached to it but step 20 doesn't go away"): a game with "skipButton" shows that button on every step without one
    /// of its own, and pressing it passes the step. A step's own button (Ready) stays its own and is not a skip.
    /// </summary>
    public class TutorialSkipTests
    {
        readonly ITestOutputHelper output;
        public TutorialSkipTests(ITestOutputHelper o) { output = o; }

        const string Game = @"{
  ""start"": ""t"",
  ""games"": [
    {
      ""id"": ""t"", ""name"": ""Skip"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 100}, SKIP
      ""rules"": {""coreCanDie"": false},
      ""places"": {""spawn"": {""pos"": [24.5, 16.5]}},
      ""steps"": [
        {""id"": ""camp"", ""allow"": [""none""], ""text"": ""Build a camp."", ""doneSeconds"": 0,
         ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""count"": 5}},
        {""id"": ""ready"", ""allow"": [""none""], ""text"": ""Press Ready."", ""button"": ""Ready"",
         ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Ready""}}
      ]
    }
  ]
}";

        static Hollowtide.Game.Sim Start(bool skip)
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Game.Replace("SKIP", skip ? "\"skipButton\": \"Next\"," : ""));
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            return Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.GuidedGame = 0; }));
        }

        static void Run(Hollowtide.Game.Sim sim, int ticks) { for (int i = 0; i < ticks; i++) sim.Tick(); }

        [Fact]
        public void Next_skips_a_step_the_game_did_not_see_passed()
        {
            var sim = Start(skip: true);
            Run(sim, 5);
            output.WriteLine($"step {sim.State.Tutorial.Step}, button \"{sim.State.Tutorial.Button}\", skips {sim.State.Tutorial.ButtonSkips}");
            Assert.Equal(0, sim.State.Tutorial.Step);
            Assert.Equal("Next", sim.State.Tutorial.Button);
            Assert.True(sim.State.Tutorial.ButtonSkips);
            Assert.True(sim.Apply(new TutorialButton("Next")).Ok);
            Run(sim, 5);
            Assert.Equal(1, sim.State.Tutorial.Step);
            // The Ready step keeps its own button, which is not a skip, and Next is refused there.
            Assert.Equal("Ready", sim.State.Tutorial.Button);
            Assert.False(sim.State.Tutorial.ButtonSkips);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new TutorialButton("Next")).Reason);
        }

        [Fact]
        public void Without_a_skip_button_the_step_has_no_button_and_Next_is_refused()
        {
            var sim = Start(skip: false);
            Run(sim, 5);
            Assert.Equal("", sim.State.Tutorial.Button);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new TutorialButton("Next")).Reason);
            Run(sim, 5);
            Assert.Equal(0, sim.State.Tutorial.Step);
        }
    }
}
