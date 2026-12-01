using System.IO;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (design, his words: "the night shouldn't start until they have things in place"; "don't have that [the day's timer] for
    /// the very first one"): a map with "opening" plays that guided game's steps over the plain game. It opens by day; with nothing built no
    /// night ever starts and the clock is held; once the last step passes, the day runs out, dusk, then night 1. A step with "spots" proposes up
    /// to 3 places for its kind.
    /// </summary>
    public class OpeningTests
    {
        readonly ITestOutputHelper output;
        public OpeningTests(ITestOutputHelper o) { output = o; }

        const string Steps = @"{""id"": ""test_opening"", ""name"": ""First day"", ""map"": ""abbey"", ""steps"": [
            {""id"": ""camps"", ""text"": ""Build two lumber camps."", ""spots"": ""lumber_camp"", ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""count"": 3}, ""then"": {""do"": ""next""}},
            {""id"": ""card"", ""text"": ""Open a camp's card."", ""pass"": {""trigger"": ""selected"", ""kind"": ""lumber_camp""}, ""then"": {""do"": ""next""}}
        ]}";

        Hollowtide.Game.Sim New(string steps = Steps)
        {
            var raw = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")));
            raw["opening"] = "test_opening";
            raw["opensAtNight"] = true;   // the opening opens by day all the same
            string path = Path.Combine(Path.GetTempPath(), "opening-abbey-" + System.Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, raw.ToString());
            try
            {
                var map = MapData.FromFile(path);
                map.Key = "abbey.json";
                var c = G.RealContent();
                var tut = (JObject)c.Tutorial;
                ((JArray)tut["games"]).Add(JObject.Parse(steps));
                var sim = Hollowtide.Game.Sim.Create(map, c, 1, TestGame.Options(so => so.FireCannotGoOut = true));
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                Assert.True(sim.Apply(new DebugGive("wood", 2000)).Ok);
                return sim;
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void The_first_night_waits_for_the_opening_and_comes_after_it()
        {
            var sim = New();
            sim.Tick();
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
            Assert.True(sim.State.Tutorial.Active);
            Assert.True(sim.State.Tutorial.Opening);
            Assert.Equal("test_opening", sim.State.Tutorial.GameId);
            Assert.Equal("camps", sim.State.Tutorial.Id);
            Assert.Empty(sim.State.DayChecklist);   // the opening's steps show instead

            // nothing built: the day holds, however long
            float left = sim.State.Clock.SecondsLeftInPhase;
            G.Run(sim, 20 * 600);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.True(sim.State.Clock.DayHeld);
            Assert.Equal(left, sim.State.Clock.SecondsLeftInPhase);
            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            Assert.True(snap.DayHeld && snap.TutOpening);

            // the step proposes spots; camps placed there pass it
            var spots = sim.State.Tutorial.Spots.ToList();
            output.WriteLine("spots: " + string.Join(" ", spots));
            Assert.InRange(spots.Count, 1, 3);
            Assert.Equal(spots, snap.TutSpots);
            int placed = 0;
            foreach (var at in spots) if (sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Ok) placed++;
            Assert.Equal(spots.Count, placed);
            for (int g = 0; g < 20 * 60 && sim.State.Tutorial.Id == "camps"; g++)
            {
                sim.Tick();
                if (g % 40 == 0 && sim.State.Tutorial.Id == "camps")
                    foreach (var at in sim.State.Tutorial.Spots.ToList()) if (sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Ok) break;
            }
            Assert.Equal("card", sim.State.Tutorial.Id);
            int camp = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.Content.Tables.Buildings[sim.World.Buildings.items[s].Kind].Name == "lumber_camp") camp = sim.World.Buildings.items[s].Id;
            Assert.True(sim.Apply(new SelectBuilding(camp)).Ok);
            G.Run(sim, 20 * 5);
            Assert.False(sim.State.Tutorial.Active);   // done: off the screen
            Assert.False(sim.State.Clock.DayHeld);

            // then the day runs out: dusk, then night 1
            for (int g = 0; g < 20 * 900 && sim.State.Clock.Phase != Phase.Night; g++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
        }

        // 1 Dec (his words: "let the nights go ... don't check if they are ready. Let the tutorial go. But once the night land, say it's too late
        // to build, you have to defend with the hero and show him the walls"): "holdsDay": false lets the day run under the steps, and the first
        // night jumps the steps to "nightStep", whatever step he was on.
        const string RunningDay = @"{""id"": ""test_opening"", ""name"": ""Tour"", ""map"": ""abbey"", ""holdsDay"": false, ""nightStep"": ""night"", ""steps"": [
            {""id"": ""look"", ""text"": ""Look around."", ""button"": ""Next"", ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Next""}, ""then"": {""do"": ""next""}},
            {""id"": ""more"", ""text"": ""More."", ""button"": ""Next"", ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Next""}, ""then"": {""do"": ""next""}},
            {""id"": ""night"", ""text"": ""Too late to build."", ""pass"": {""trigger"": ""nightOver""}, ""then"": {""do"": ""next""}},
            {""id"": ""after"", ""text"": ""Day two."", ""button"": ""Next"", ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Next""}, ""then"": {""do"": ""next""}}
        ]}";

        [Fact]
        public void An_opening_that_does_not_hold_the_day_jumps_to_its_night_step_when_night_falls()
        {
            var sim = New(RunningDay);
            sim.Tick();
            Assert.Equal("look", sim.State.Tutorial.Id);
            float left = sim.State.Clock.SecondsLeftInPhase;
            G.Run(sim, 20 * 10);
            Assert.False(sim.State.Clock.DayHeld);
            Assert.True(sim.State.Clock.SecondsLeftInPhase < left, "the day's clock did not run under the steps");
            Assert.Equal("look", sim.State.Tutorial.Id);   // nothing done: still on the first step
            // 1 Dec (his words: "don't display the other help while the quest is ongoing ... Wait for the tutorial to be over"): no advice
            // card (the guide's hints, what comes tonight) while the opening's steps run.
            var advice = new System.Collections.Generic.List<string>();
            for (int g = 0; g < 20 * 900 && sim.State.Clock.Phase != Phase.Night; g++)
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == (int)EventType.AdviceFired) advice.Add(sim.AdviceIdList[ev.Id]);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Empty(advice);
            G.Run(sim, 2);
            Assert.Equal("night", sim.State.Tutorial.Id);
            Assert.True(sim.State.Tutorial.Active);
        }

        // 1 Dec (his screenshot: "Dawn. You held the night" with 65 monsters left): the game's skip button never skips the night step (a
        // Next pressed on the step before as night fell landed on it), and the night step passes at the dawn after the night.
        [Fact]
        public void The_night_step_is_not_skipped_by_next_and_passes_at_dawn()
        {
            var sim = New(RunningDay.Replace(@"""nightStep"": ""night"",", @"""nightStep"": ""night"", ""skipButton"": ""Next"","));
            sim.Tick();
            for (int g = 0; g < 20 * 900 && sim.State.Clock.Phase != Phase.Night; g++) sim.Tick();
            G.Run(sim, 2);
            Assert.Equal("night", sim.State.Tutorial.Id);
            Assert.False(sim.Apply(new TutorialButton("Next")).Ok);
            G.Run(sim, 20 * 2);
            Assert.Equal("night", sim.State.Tutorial.Id);
            Assert.True(sim.Apply(new DebugSetPhase("Day")).Ok);
            G.Run(sim, 20 * 3);
            Assert.Equal("after", sim.State.Tutorial.Id);
        }

        // 1 Dec (his words: the night step showed "Long before the night comes. So please don't mention this until the real night comes"):
        // the day's steps done, the night's step stays off screen until the night falls.
        [Fact]
        public void The_night_step_waits_off_screen_until_the_night()
        {
            var sim = New(RunningDay);
            sim.Tick();
            Assert.True(sim.Apply(new TutorialButton("Next")).Ok);
            G.Run(sim, 20 * 2);
            Assert.True(sim.Apply(new TutorialButton("Next")).Ok);
            G.Run(sim, 20 * 2);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal("night", sim.State.Tutorial.Id);
            Assert.False(sim.State.Tutorial.Active);
            for (int g = 0; g < 20 * 900 && sim.State.Clock.Phase != Phase.Night; g++) sim.Tick();
            G.Run(sim, 2);
            Assert.Equal("night", sim.State.Tutorial.Id);
            Assert.True(sim.State.Tutorial.Active);
        }
    }
}
