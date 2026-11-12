using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, Yassine's guided start (DESIGN.md "12 Nov 2026: the guided start"): steps from content, each showing and accepting one thing,
    // passed when it works, no day timer, the night on the last step; game 2 from a ready made base; a wave too big breaks nothing that ends
    // the game. These two small games stand in for content's: they use every new piece (allow, look, the new triggers, wave, nextGame).
    public class GuidedStartTests
    {
        readonly ITestOutputHelper output;
        public GuidedStartTests(ITestOutputHelper output) { this.output = output; }

        const string Guided = @"{
  ""games"": [
    {
      ""name"": ""Guided 1"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 400},
      ""clock"": {""nightMaxSeconds"": 30, ""dawnSeconds"": 1},
      ""rules"": {""coreCanDie"": false, ""stallSeconds"": 20},
      ""alwaysAllow"": [""hero:move""],
      ""places"": {
        ""campSpot"": {""pos"": [-7, 9], ""radius"": 2},
        ""campOut"": {""pos"": [-7.5, 7.5], ""radius"": 1},
        ""coreIn"": {""pos"": [-1.5, 2.5], ""radius"": 1},
        ""spawn"": {""pos"": [24.5, 16.5]},
        ""left"": {""pos"": [-24.5, 16.5]}
      },
      ""steps"": [
        {""id"": ""camp"", ""allow"": [""bar:lumber_camp"", ""place:lumber_camp""], ""text"": ""Build a lumber camp among the trees."",
         ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""place"": ""campSpot""}, ""then"": {""do"": ""next""}},
        {""id"": ""stall"", ""allow"": [""none""], ""look"": ""lumber_camp"", ""text"": ""It cuts, then stops: nowhere to send its wood."",
         ""pass"": {""trigger"": ""buildingStalled"", ""kind"": ""lumber_camp"", ""stall"": ""output_full""}, ""then"": {""do"": ""next""}},
        {""id"": ""belt"", ""allow"": [""belt""], ""text"": ""Draw a belt from the camp to the core."",
         ""pass"": {""trigger"": ""itemsArrived"", ""kind"": ""hearthfire"", ""item"": ""wood"", ""count"": 3}, ""then"": {""do"": ""next""},
         ""helper"": {""kind"": ""line"", ""from"": ""campOut"", ""to"": ""coreIn""}},
        {""id"": ""grow"", ""allow"": [""core:grow""], ""text"": ""Feed the core to raise its level."",
         ""pass"": {""trigger"": ""coreLevel"", ""count"": 2},
         ""then"": {""do"": ""night"", ""enemy"": ""runner"", ""count"": 2, ""from"": ""spawn""}},
        {""id"": ""surprise"", ""allow"": [""none""], ""text"": ""Hold."",
         ""pass"": {""trigger"": ""enemiesDead""}, ""then"": {""do"": ""wave"", ""enemy"": ""runner"", ""count"": 1, ""from"": ""left""}},
        {""id"": ""dawn"", ""allow"": [""none""], ""text"": ""Hold until dawn."",
         ""pass"": {""trigger"": ""nightOver""}, ""then"": {""do"": ""nextGame""}}
      ]
    },
    {
      ""name"": ""Guided 2"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 100},
      ""clock"": {""nightMaxSeconds"": 20, ""dawnSeconds"": 1},
      ""rules"": {""coreCanDie"": false},
      ""prebuilt"": {
        ""buildings"": [{""kind"": ""lumber_camp"", ""pos"": [-7, 9], ""rotation"": 0}],
        ""belts"": [[[-7.5, 7.5], [-7.5, 3.5], [-1.5, 3.5], [-1.5, 2.5]]]
      },
      ""places"": {""spawn"": {""pos"": [24.5, 16.5]}},
      ""steps"": [
        {""id"": ""watch"", ""allow"": [""none""], ""look"": ""lumber_camp"", ""text"": ""Your base from before."",
         ""pass"": {""trigger"": ""itemsArrived"", ""kind"": ""hearthfire"", ""item"": ""wood"", ""count"": 2},
         ""then"": {""do"": ""night"", ""enemy"": ""runner"", ""count"": 40, ""from"": ""spawn""}},
        {""id"": ""dawn"", ""allow"": [""none""], ""text"": ""Hold until dawn."",
         ""pass"": {""trigger"": ""nightOver""}, ""then"": {""do"": ""openRealGame""}}
      ]
    }
  ]
}";

        static Hollowtide.Game.Sim Start(int game)
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Guided);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            return Hollowtide.Game.Sim.Create(map, c, 3, new SimOptions { Tutorial = true, GuidedGame = game, IgnoreFog = true, CrowdSpacingScale = 1f });
        }

        static void Until(Hollowtide.Game.Sim sim, string stepId, int seconds)
        {
            for (int t = 0; t < seconds * 20 && sim.State.Tutorial.Id != stepId && !sim.State.Tutorial.Finished; t++) sim.Tick();
        }

        [Fact]
        public void A_scripted_player_completes_both_guided_games()
        {
            var sim = Start(0);
            var v = sim.State.Tutorial;
            sim.Tick();
            Assert.Equal("camp", v.Id);
            Assert.Equal(0, v.Game); Assert.Equal(2, v.Games);
            Assert.Contains("place:lumber_camp", v.Allow);
            Assert.Contains("hero:move", v.Allow);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            Until(sim, "stall", 10);
            Assert.Equal("stall", v.Id);
            Assert.NotEqual(0, v.LookAt);
            Until(sim, "belt", 120);
            Assert.Equal("belt", v.Id);
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-7.5f, 3.5f), new Vec2(-1.5f, 3.5f), new Vec2(-1.5f, 2.5f) }));
            Assert.True(belt.Ok, belt.Reason);
            Until(sim, "grow", 120);
            Assert.Equal("grow", v.Id);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);                                     // no day timer: still day after minutes
            var grow = sim.Apply(new GrowHearthfire());
            Assert.True(grow.Ok, grow.Reason);
            Until(sim, "surprise", 10);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Until(sim, "dawn", 60);
            Assert.Equal("dawn", v.Id);
            for (int t = 0; t < 20 * 60 && !v.Finished; t++) sim.Tick();
            output.WriteLine($"game 1 done at {sim.TickCount / 20} s, next {v.NextGame} on {v.NextMap}");
            Assert.True(v.Finished);
            Assert.Equal(1, v.NextGame);
            Assert.Equal("first", v.NextMap);
            Assert.False(v.WantsRealGame);

            var two = Start(v.NextGame);
            var w = two.State.Tutorial;
            two.Tick();
            Assert.Equal(1, w.Game);
            Assert.Equal("watch", w.Id);
            Assert.NotEqual(0, w.LookAt);                                                       // the ready made camp stands
            for (int t = 0; t < 20 * 240 && !w.Finished; t++) two.Tick();
            output.WriteLine($"game 2 done at {two.TickCount / 20} s, outcome {two.Outcome}, core hp {two.State.Hearthfire.Hp}");
            Assert.True(w.Finished, $"stuck on {w.Id}");
            Assert.True(w.WantsRealGame);
            Assert.Equal(Outcome.Running, two.Outcome);                                         // forty runners: the night was lost, not the game
        }

        [Fact]
        public void Anything_the_step_does_not_show_is_refused_with_a_reason_the_screen_can_word()
        {
            var sim = Start(0);
            sim.Tick();
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-7, 9), 0)).Reason);
            Assert.Equal(Reasons.GuidedSpot, sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(9, 11), 0)).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new GrowHearthfire()).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-7.5f, 3.5f) })).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new HeroGather(1)).Reason);
            Assert.True(sim.Apply(new HeroMove(new Vec2(2, 2))).Ok);                             // alwaysAllow
            Assert.True(sim.Apply(new DebugGive("wood", 1)).Ok);                                 // tools are never refused
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            // A belt step: only a belt from the camp's mark to the core's.
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            Until(sim, "belt", 120);
            Assert.Equal(Reasons.GuidedSpot, sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-12.5f, 7.5f) })).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 13), 0)).Reason);
        }

        [Fact]
        public void A_file_without_games_is_still_one_tutorial()
        {
            var c = G.Content();
            c.Tutorial = (JObject)((JArray)c.Tutorial["games"]).First(g => (string)g["id"] == "first-night");   // the file as it was before 12 Nov
            Assert.Single(GameContent.Build(c).Guided);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            var sim = Hollowtide.Game.Sim.Create(map, c, 1, new SimOptions { Tutorial = true });
            sim.Tick();
            Assert.Empty(sim.State.Tutorial.Allow);                                             // no allow list: nothing gated
            Assert.True(sim.Apply(new HeroMove(new Vec2(2, 2))).Ok);
        }

        [Fact]
        public void A_guided_game_saves_and_resumes_as_the_same_game()
        {
            var sim = Start(1);
            G.Run(sim, 20 * 5);
            var back = Hollowtide.Game.Sim.Resume(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), Content(), sim.SaveText(), new SimOptions { IgnoreFog = true, CrowdSpacingScale = 1f });
            Assert.Equal(1, back.State.Tutorial.Game);
            Assert.Equal(sim.Hash(), back.Hash());
            var st = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), Content(), sim.SaveState(), new SimOptions { IgnoreFog = true, CrowdSpacingScale = 1f });
            Assert.Equal(1, st.State.Tutorial.Game);
        }

        // ----- content's real guided games (113f489): guided-wood then guided-stone, played by a script that does what each step asks -----

        static Hollowtide.Game.Sim Real(string id)
        {
            var c = G.Content();
            // Until content's join step lets the junction be placed (its pass waits for a belt_junction; a belt alone makes none).
            foreach (JObject s in ((JArray)c.Tutorial["games"]).SelectMany(g => (JArray)g["steps"]))
                if (new[] { "join", "feed", "plankBelt", "towers" }.Contains((string)s["id"]) && !s["allow"].Any(t => (string)t == "place:belt_junction")) { ((JArray)s["allow"]).Add("bar:belt_junction"); ((JArray)s["allow"]).Add("place:belt_junction"); }
            var game = TutorialPlan.ReadAll(c.Tutorial).Find(x => x.Id == id);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", game.Map + ".json"));
            return Hollowtide.Game.Sim.Create(map, c, 5, new SimOptions { Tutorial = true, GuidedId = id, CrowdSpacingScale = 1f });
        }

        static List<Vec2> L(params float[] xy) { var r = new List<Vec2>(); for (int i = 0; i < xy.Length; i += 2) r.Add(new Vec2(xy[i], xy[i + 1])); return r; }

        /// <summary>Does the step's command once it is the current step, then runs until the step changes; the step it ends on.</summary>
        string Do(Hollowtide.Game.Sim sim, string step, Command cmd, int seconds)
        {
            var v = sim.State.Tutorial;
            for (int t = 0; t < 20 * 60 && v.Id != step && !v.Finished; t++) sim.Tick();
            Assert.Equal(step, v.Id);
            if (cmd != null)
            {
                var r = sim.Apply(cmd);
                output.WriteLine($"{v.GameId} {step}: {cmd.GetType().Name} {(r.Ok ? "ok" : r.Reason)}");
                Assert.True(r.Ok, $"{step}: {cmd} refused {r.Reason}");
            }
            for (int t = 0; t < seconds * 20 && v.Id == step && !v.Finished; t++) sim.Tick();
            output.WriteLine($"  {step} passed: {v.Id != step || v.Finished} at {sim.TickCount / 20} s");
            return v.Finished ? "finished" : v.Id;
        }

        [Fact]
        public void The_scripted_player_completes_content_guided_wood_and_guided_stone()
        {
            var sim = Real("guided-wood");
            var v = sim.State.Tutorial;
            sim.Tick();
            Assert.Equal("guided-wood", v.GameId);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(12, 2), 0)).Reason);
            Do(sim, "camp", new PlaceBuilding("lumber_camp", new Vec2(5, 11), 0), 10);
            Do(sim, "stops", null, 120);
            Do(sim, "belt", new PlaceBelt(L(5.5f, 10.5f, 5.5f, 2.5f, 1.5f, 2.5f, 1.5f, 1.5f)), 60);
            Do(sim, "camp2", new PlaceBuilding("lumber_camp", new Vec2(-5, 11), 0), 10);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(5.5f, 7.5f), 0)).Ok);
            Do(sim, "join", new PlaceBelt(L(-4.5f, 10.5f, -4.5f, 7.5f, 4.5f, 7.5f)), 30);
            Do(sim, "sawmill", new PlaceBuilding("sawmill", new Vec2(5.5f, 4.5f), 0), 120);
            Assert.Equal("Got it", sim.State.Tutorial.Button);
            Do(sim, "lights", new TutorialButton("Got it"), 10);
            Do(sim, "tower", new PlaceBuilding("arrow_tower", new Vec2(12, 2), 0), 10);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(5.5f, 2.5f), 0)).Ok);
            Do(sim, "feed", new PlaceBelt(L(6.5f, 2.5f, 11.5f, 2.5f)), 120);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Do(sim, "right", null, 120);
            Do(sim, "hero", new HeroMove(new Vec2(-14, 0)), 60);
            Do(sim, "fight", null, 150);
            Assert.Equal("finished", Do(sim, "dawn1", null, 160));
            Assert.Equal(1, v.NextGame);
            Assert.Equal("guided-stone", v.NextGameId);

            var two = Real(v.NextGameId);
            var w = two.State.Tutorial;
            two.Tick();
            Do(two, "grow", new GrowHearthfire(), 10);
            Do(two, "mine", new PlaceBuilding("mine", new Vec2(13, -5), 0), 10);
            Do(two, "combiner", new PlaceBuilding("combiner", new Vec2(9.5f, -2.5f), 0), 10);
            Do(two, "stoneBelt", new PlaceBelt(L(12.5f, -4.5f, 12.5f, -3.5f, 10.5f, -3.5f)), 60);
            Assert.True(two.Apply(new PlaceBuilding("belt_junction", new Vec2(9.5f, 2.5f), 0)).Ok);
            Do(two, "plankBelt", new PlaceBelt(L(9.5f, 1.5f, 9.5f, -0.5f)), 90);
            Assert.Equal("towers", w.Id);
            foreach (var cmd in new Command[] {
                new PlaceBelt(L(9.5f, -3.5f, 9.5f, -4.5f, 11.5f, -4.5f, 11.5f, -9.5f, 12.5f, -9.5f)),
                new PlaceBuilding("belt_junction", new Vec2(13.5f, -9.5f), 0),
                new PlaceBelt(L(14.5f, -9.5f, 16.5f, -9.5f)),
                new PlaceBuilding("belt_junction", new Vec2(17.5f, -9.5f), 0),
                new PlaceBuilding("arrow_tower", new Vec2(13, -8), 0),
                new PlaceBuilding("arrow_tower", new Vec2(13, -11), 0),
                new PlaceBuilding("arrow_tower", new Vec2(17, -8), 0),
                new PlaceBuilding("arrow_tower", new Vec2(17, -11), 0) })
            {
                var r = two.Apply(cmd);
                output.WriteLine($"  towers: {cmd.GetType().Name} {(r.Ok ? "ok" : r.Reason)}");
            }
            for (int t = 0; t < 20 * 400 && !w.Finished; t++) two.Tick();
            output.WriteLine($"guided-stone ends on {w.Id} at {two.TickCount / 20} s, outcome {two.Outcome}");
            var bs = two.World.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly Building b = ref bs.Items[i];
                var held = new List<string>();
                for (int it = 0; it < two.State.ItemCount; it++)
                {
                    int n = (b.Stock?[it] ?? 0) + (b.Out?[it] ?? 0), sh = b.Shots?[it] ?? 0;
                    if (n > 0 || sh > 0) held.Add($"{two.State.ItemName(it)} {n}/{sh}");
                }
                output.WriteLine($"  {two.State.BuildingKindName(b.Kind)} at {b.Pos}: stall {b.Stall}, idle {b.Idle}, ammo {(b.Ammo >= 0 ? two.State.ItemName(b.Ammo) : "-")}, {string.Join(", ", held)}");
            }
            Assert.True(w.Finished, $"stuck on {w.Id}");
            Assert.True(w.WantsRealGame);
            Assert.Equal(Outcome.Running, two.Outcome);
        }

        static ContentSet Content() { var c = G.Content(); c.Tutorial = JObject.Parse(Guided); return c; }
    }
}
