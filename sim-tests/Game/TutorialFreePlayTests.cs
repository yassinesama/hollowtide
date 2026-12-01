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
    /// 30 Nov, FTT-520 (his words: "Let them the 3 first time decide when the night comes ... After that, the normal night picks up. Start from
    /// normal game night 2"): a tutorial step's "freePlay" ends the steps on the same base and the plain game's clock runs from the morning of
    /// the night it names. Before it the day waits for the player; after it the day ends by itself and dusk comes.
    /// </summary>
    public class TutorialFreePlayTests
    {
        readonly ITestOutputHelper output;
        public TutorialFreePlayTests(ITestOutputHelper o) { output = o; }

        const string Game = @"{
  ""start"": ""t"",
  ""games"": [
    {
      ""id"": ""t"", ""name"": ""Free play"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 100},
      ""clock"": {""nightMaxSeconds"": 20, ""dawnSeconds"": 1},
      ""rules"": {""coreCanDie"": false},
      ""places"": {""spawn"": {""pos"": [24.5, 16.5]}},
      ""steps"": [
        {""id"": ""free"", ""allow"": [""none""], ""text"": ""Play on."", ""button"": ""Play"",
         ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""freePlay"", ""count"": 2}}
      ]
    }
  ]
}";

        static Hollowtide.Game.Sim Start(string allow = "none")
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Game.Replace("\"allow\": [\"none\"]", "\"allow\": [\"" + allow + "\"]"));
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            return Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.GuidedGame = 0; }));
        }

        /// <summary>Seconds until the first dusk, at most limit.</summary>
        static int SecondsToDusk(Hollowtide.Game.Sim sim, int limit)
        {
            int t = 0;
            for (; t < limit * 20 && sim.State.Clock.Phase == Phase.Day; t++) sim.Tick();
            return t / 20;
        }

        /// <summary>30 Nov (FTT-521, the tutorial bot stalled at "unloader": the step said "click it, pick wood" and the rules refused the pick
        /// as not this step, with no token able to open it): "card:unload" lets the unloader's pick through; without it the step refuses it.</summary>
        [Fact]
        public void The_unloader_pick_needs_card_unload_on_the_step()
        {
            var shut = Start().Apply(new SetUnloaderItem(1, 0));
            var open = Start("card:unload").Apply(new SetUnloaderItem(1, 0));
            output.WriteLine($"without the token: {shut.Reason}; with it: {open.Reason}");
            Assert.Equal(Reasons.GuidedStep, shut.Reason);
            Assert.NotEqual(Reasons.GuidedStep, open.Reason);   // let through; the rules then answer for the building itself
        }

        [Fact]
        public void Free_play_ends_the_steps_and_the_plain_nights_start_from_the_one_it_names()
        {
            var held = Start();
            Assert.True(held.State.Tutorial.Active, "the tutorial is on");
            int waited = SecondsToDusk(held, 400);
            output.WriteLine($"without the button: still day after {waited} s");
            Assert.Equal(Phase.Day, held.State.Clock.Phase);   // the tutorial's day waits for the player

            var sim = Start();
            Assert.True(sim.Apply(new TutorialButton("Play")).Ok);
            for (int i = 0; i < 20 * 5; i++) sim.Tick();
            Assert.False(sim.State.Tutorial.Active, "the steps are over");
            Assert.Equal(2, sim.State.Clock.Day);
            int toDusk = SecondsToDusk(sim, 400);
            output.WriteLine($"after Play: day {sim.State.Clock.Day}, dusk after {toDusk} s");
            Assert.NotEqual(Phase.Day, sim.State.Clock.Phase);   // the plain clock runs: the day ends by itself
            Assert.Equal(2, sim.State.Clock.Day);
        }
    }
}
