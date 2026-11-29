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
        ""belts"": [[[-7.5, 7.5], [-7.5, 3.5], [-2.5, 3.5], [-2.5, 2.5]]]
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
            return Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.GuidedGame = game; so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; })   /* FTT-371: this scripted tutorial puts its camp beside the trees, the circle camp before rules 146 */);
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
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-7.5f, 3.5f), new Vec2(-2.5f, 3.5f), new Vec2(-2.5f, 2.5f) }));
            Assert.True(belt.Ok, belt.Reason);
            Until(sim, "grow", 120);
            Assert.Equal("grow", v.Id);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);                                     // no day timer: still day after minutes
            foreach (var line in sim.State.Hearthfire.Bill)                                     // the fire's own bill, whatever content asks (23 Nov: 500 wood + 300 planks)
                sim.Apply(new DebugGive(sim.State.ItemName(line.Item), line.Count));            // this file's game gathers for the scripted steps, not for the bill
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
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-7, 13), 0)).Ok);                       // the step's kind, any trees (no spot)
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new GrowHearthfire()).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-7.5f, 3.5f) })).Reason);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new HeroGather(1)).Reason);
            Assert.True(sim.Apply(new HeroMove(new Vec2(2, 2))).Ok);                             // alwaysAllow
            Assert.True(sim.Apply(new DebugGive("wood", 1)).Ok);                                 // tools are never refused
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            // A belt step: any belt, any route; still nothing else.
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            Until(sim, "belt", 120);
            Assert.True(sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-7.5f, 7.5f), new Vec2(-12.5f, 7.5f) })).Ok);
            Assert.Equal(Reasons.GuidedStep, sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 13), 0)).Reason);
        }

        [Fact]
        public void A_file_without_games_is_still_one_tutorial()
        {
            var c = G.Content();
            c.Tutorial = Fixtures.FirstNightGame();   // the file as it was before 12 Nov (one game, no "games"), frozen in sim-tests/fixtures
            Assert.Single(GameContent.Build(c).Guided);
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            var sim = Hollowtide.Game.Sim.Create(map, c, 1, TestGame.Options(so => so.Tutorial = true));
            sim.Tick();
            Assert.Empty(sim.State.Tutorial.Allow);                                             // no allow list: nothing gated
            Assert.True(sim.Apply(new HeroMove(new Vec2(2, 2))).Ok);
        }

        [Fact]
        public void A_guided_game_saves_and_resumes_as_the_same_game()
        {
            var sim = Start(1);
            G.Run(sim, 20 * 5);
            var back = Hollowtide.Game.Sim.Resume(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), Content(), sim.SaveText(), TestGame.Options(so => so.CrowdSpacingScale = 1f));
            Assert.Equal(1, back.State.Tutorial.Game);
            Assert.Equal(sim.Hash(), back.Hash());
            var st = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), Content(), sim.SaveState(), TestGame.Options(so => { so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; }));   // FTT-371: a state carries no rules in its header; begun under 145
            Assert.Equal(1, st.State.Tutorial.Game);
        }

        // ----- content's real guided games (113f489): guided-wood then guided-stone, played by a script that does what each step asks -----

        /// <summary>
        /// The guided games and their maps as they stood on 19 Nov before content's Tutorial chapters (56a49c82), frozen in
        /// sim-tests/fixtures/guided-19nov: these walks were written step by step on them. Content's chapters change by the hour.
        /// </summary>
        static string Frozen => Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "guided-19nov");

        static Hollowtide.Game.Sim Real(string id)
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(File.ReadAllText(Path.Combine(Frozen, "tutorial.json")));
            var game = TutorialPlan.ReadAll(c.Tutorial).Find(x => x.Id == id);
            var map = MapData.FromFile(Path.Combine(Frozen, "maps", game.Map + ".json"));
            var sim = Hollowtide.Game.Sim.Create(map, c, 5, TestGame.Options(so => { so.Tutorial = true; so.GuidedId = id; so.CrowdSpacingScale = 1f; }));
            foreach (var item in new[] { "plank", "iron" }) Assert.True(sim.Apply(new DebugGive(item, 500)).Ok);   // 19 Nov night: content's material ladder prices junctions, gates and towers in planks; the frozen chapters had none
            return sim;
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

        /// <summary>A belt step played as a player drags it: the step's glowing line, From to To, routed by RouteBeltPoints; Check must be Ok.</summary>
        string Belt(Hollowtide.Game.Sim sim, string step, int seconds)
        {
            var v = sim.State.Tutorial;
            for (int t = 0; t < 20 * 60 && v.Id != step && !v.Finished; t++) sim.Tick();
            Assert.Equal(step, v.Id);
            Assert.True(v.IsLine, $"{step}: no From and To on the screen");
            Assert.True(v.BeltLine.Length >= 2, $"{step}: no fixed line");
            output.WriteLine($"{v.GameId} {step}: line {v.From} to {v.To}: {string.Join(" ", v.BeltLine)}");
            var cmd = new PlaceBelt(new List<Vec2>(v.BeltLine));                                // the shown line, at the pile the step starts with
            var check = sim.Check(cmd);
            Assert.True(check.Ok, $"{step}: the dragged belt is refused {check.Reason}");
            return Do(sim, step, cmd, seconds);
        }

        static int FirstOf(Hollowtide.Game.Sim sim, string kind)
        {
            var b = sim.World.Buildings;
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i) && sim.State.BuildingKindName(b.Items[i].Kind) == kind) return b.Items[i].Id;
            return 0;
        }

        [Fact]
        public void A_guided_belt_step_takes_any_route_and_passes_on_the_wood_that_arrives()
        {
            var drags = new[]
            {
                // Content fd9a7de (17 Nov): the fire is 6 by 6 (tiles -3 to 2 each way), its north side's belt ends at y 3.5, its south side's at -3.5; 18 Nov: on a door (north x -2.5, -0.5, 1.5; south x 2.5, 0.5, -1.5).
                L(-7.5f, 8.5f, -7.5f, 4.5f, -2.5f, 4.5f, -2.5f, 3.5f),                               // from inside the camp: down, then across
                L(-6.5f, 8.5f, -6.5f, 7.5f, -2.5f, 7.5f, -2.5f, 3.5f),                               // out, across, then down
                L(-6.5f, 9.5f, 3.5f, 9.5f, 3.5f, -5.5f, 0.5f, -5.5f, 0.5f, -3.5f),                   // the long way round, into the core from below
            };
            foreach (var drag in drags)
            {
                var sim = Start(0);
                sim.Tick();
                Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
                Until(sim, "belt", 120);
                Assert.Equal("belt", sim.State.Tutorial.Id);
                var r = sim.Apply(new PlaceBelt(drag));
                Assert.True(r.Ok, r.Reason);
                Until(sim, "grow", 180);
                output.WriteLine($"laid {string.Join(" ", r.Points)}, now {sim.State.Tutorial.Id}");
                output.WriteLine($"{string.Join(" ", drag)}: grow at {sim.TickCount / 20} s");
                Assert.Equal("grow", sim.State.Tutorial.Id);
            }
        }

        [Fact]
        public void A_camp_says_trees_in_reach_and_how_many_keep_it_cutting_and_fewer_is_placed_with_a_warning()
        {
            var sim = Start(0);
            sim.Tick();
            var good = sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0));
            output.WriteLine($"camp at the grove: {good.InReach} in reach, {good.Needed} needed, warning {good.Warning}");
            Assert.True(good.Ok);
            Assert.Equal(4, good.Needed);                                                       // 1 wood every 2 s over 0.125 a second a tree
            // Leave fewer than four trees in its reach (taken away, not cut bare): still placed, with the warning.
            var n = sim.World.Nodes;
            int woods = sim.World.Nodes.Items.Length > 0 ? sim.Content.Tables.NodeKinds.Find("woods") : -1;
            int kept = 0;
            for (int s = 0; s < n.High; s++)
                if (n.IsAlive(s) && n.Items[s].Kind == woods && Vec2.Dist(n.Items[s].Pos, new Vec2(-7, 9)) < 12f && kept++ >= 2) n.slots.Free(s);   // 29 Nov, rules 160: cut down and gone; a bare tree still counts, it grows back
            var few = sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0));
            output.WriteLine($"thinned: {few.InReach} in reach, {few.Needed} needed, warning {few.Warning}, {few.Reason}");
            Assert.True(few.Ok, few.Reason);
            Assert.True(few.InReach > 0 && few.InReach < 4);
            Assert.Equal(Reasons.FewTrees, few.Warning);
            Assert.Equal(0, sim.Check(new PlaceBuilding("sawmill", new Vec2(-1.5f, 8.5f), 0)).Needed);
        }

        [Fact]
        public void A_pass_can_count_only_what_was_built_on_a_named_step()
        {
            const string json = @"{""games"": [{
  ""name"": ""Two camps"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 400}, ""rules"": {""coreCanDie"": false},
  ""places"": {},
  ""steps"": [
    {""id"": ""camp"", ""allow"": [""place:lumber_camp""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp""}, ""then"": {""do"": ""next""}},
    {""id"": ""camp2"", ""allow"": [""place:lumber_camp"", ""belt""], ""pass"": {""trigger"": ""itemsOut"", ""kind"": ""lumber_camp"", ""built"": ""camp2"", ""count"": 3}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; }));   // FTT-371: its camp beside the trees
            sim.Tick();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            Until(sim, "camp2", 10);
            Assert.True(sim.Apply(new PlaceBelt(L(-7.5f, 7.5f, -7.5f, 3.5f, -2.5f, 3.5f, -2.5f, 2.5f))).Ok);   // the first camp's wood flows: not counted
            for (int t = 0; t < 20 * 60; t++) sim.Tick();
            Assert.Equal("camp2", sim.State.Tutorial.Id);
            int second = PlaceNear(sim, "lumber_camp", new Vec2(-7, 15), r => r.Warning == null);
            BeltFrom(sim, second, FirstOf(sim, "hearthfire"), false, false, "second camp to the fire");
            Until(sim, "end", 120);
            Assert.Equal("end", sim.State.Tutorial.Id);
        }

        // ----- free building (12 Nov, Yassine: "let me build whatever I want"): a player who picks his own spots and routes -----

        /// <summary>One way to play: which trees, which belt shape (the long way round or not), where the buildings go.</summary>
        public sealed class Layout
        {
            public string Name;
            public Vec2 Grove1, Grove2, Sawmill, Tower, Quarry, Combiner, Hub;
            public Vec2[] Towers;
            public bool LongBelt, YFirst;
        }

        public static readonly Layout[] Layouts =
        {
            new Layout { Name = "north groves, short belts", Grove1 = new Vec2(5, 13), Grove2 = new Vec2(-6, 9), Sawmill = new Vec2(-5.5f, 3.5f), Tower = new Vec2(10, 4),
                Quarry = new Vec2(13, -5), Combiner = new Vec2(6.5f, -3.5f), Hub = new Vec2(6.5f, -7.5f), Towers = new[] { new Vec2(10, -10), new Vec2(3, -10), new Vec2(6, -13) } },
            new Layout { Name = "far south grove, the long way round", Grove1 = new Vec2(1, -16), Grove2 = new Vec2(5, 9), Sawmill = new Vec2(-6.5f, -4.5f), Tower = new Vec2(-10, 2),
                Quarry = new Vec2(9, -7), Combiner = new Vec2(4.5f, -4.5f), Hub = new Vec2(-0.5f, -6.5f), Towers = new[] { new Vec2(-4, -10), new Vec2(-6, -5), new Vec2(2, -10) }, LongBelt = true },
            new Layout { Name = "west grove, belts turning the other way", Grove1 = new Vec2(-7, 13), Grove2 = new Vec2(5, 9), Sawmill = new Vec2(6.5f, 5.5f), Tower = new Vec2(4, -6),
                Quarry = new Vec2(13, -1), Combiner = new Vec2(9.5f, -4.5f), Hub = new Vec2(9.5f, -9.5f), Towers = new[] { new Vec2(13, -11), new Vec2(6, -12), new Vec2(9, -14) }, YFirst = true },
        };

        public static IEnumerable<object[]> LayoutIndex() { for (int i = 0; i < Layouts.Length; i++) yield return new object[] { i }; }

        Hollowtide.Game.Sim Pass(Hollowtide.Game.Sim sim, string step, int seconds)
        {
            var v = sim.State.Tutorial;
            for (int t = 0; t < seconds * 20 && v.Id == step && !v.Finished; t++) sim.Tick();
            output.WriteLine($"  {step} passed: {v.Id != step || v.Finished} at {sim.TickCount / 20} s, now {v.Id}");
            Assert.True(v.Id != step || v.Finished, $"stuck on {step}");
            return sim;
        }

        void At(Hollowtide.Game.Sim sim, string step)
        {
            var v = sim.State.Tutorial;
            for (int t = 0; t < 20 * 10 && v.Id != step && !v.Finished; t++) sim.Tick();
            Assert.Equal(step, v.Id);
        }

        static Building B(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return sim.World.Buildings.Items[s]; }

        static IEnumerable<Vec2> Cells(Hollowtide.Game.Sim sim, int id)
        {
            var b = B(sim, id);
            float h = sim.Content.Tables.Buildings[b.Kind].Size * 0.5f;
            for (float x = b.Pos.x - h + 0.5f; x < b.Pos.x + h; x += 1) for (float y = b.Pos.y - h + 0.5f; y < b.Pos.y + h; y += 1) yield return new Vec2(x, y);
        }

        static List<Vec2> PathOf(params Vec2[] corners)
        {
            var r = new List<Vec2>();
            foreach (var c in corners) if (r.Count == 0 || Vec2.Dist(r[r.Count - 1], c) > 0.01f) r.Add(c);
            for (int i = r.Count - 2; i >= 1; i--)
                if ((System.Math.Abs(r[i - 1].x - r[i].x) < 0.01f && System.Math.Abs(r[i].x - r[i + 1].x) < 0.01f) || (System.Math.Abs(r[i - 1].y - r[i].y) < 0.01f && System.Math.Abs(r[i].y - r[i + 1].y) < 0.01f)) r.RemoveAt(i);
            return r;
        }

        static float Length(List<Vec2> p) { float n = 0; for (int i = 1; i < p.Count; i++) n += System.Math.Abs(p[i].x - p[i - 1].x) + System.Math.Abs(p[i].y - p[i - 1].y); return n; }

        static IEnumerable<List<Vec2>> Routes(Vec2 a, Vec2 e, bool longWay, bool yFirst)
        {
            if (!longWay)
            {
                if (yFirst) { yield return PathOf(a, new Vec2(a.x, e.y), e); yield return PathOf(a, new Vec2(e.x, a.y), e); }
                else { yield return PathOf(a, new Vec2(e.x, a.y), e); yield return PathOf(a, new Vec2(a.x, e.y), e); }
                // A step out first, the way a player leaves a grove by its open side, then the corner.
                for (int k = 1; k <= 6; k++)
                    foreach (var dir in new[] { new Vec2(0, 1), new Vec2(1, 0), new Vec2(0, -1), new Vec2(-1, 0) })
                    {
                        var p = a + dir * k;
                        yield return PathOf(a, p, new Vec2(e.x, p.y), e);
                        yield return PathOf(a, p, new Vec2(p.x, e.y), e);
                    }
                yield break;
            }
            for (int d = 3; d <= 9; d += 2)                                                     // around: out past both ends, across, back in
            {
                float top = System.Math.Max(a.y, e.y) + d, bottom = System.Math.Min(a.y, e.y) - d, right = System.Math.Max(a.x, e.x) + d, left = System.Math.Min(a.x, e.x) - d;
                yield return PathOf(a, new Vec2(a.x, top), new Vec2(e.x, top), e);
                yield return PathOf(a, new Vec2(a.x, bottom), new Vec2(e.x, bottom), e);
                yield return PathOf(a, new Vec2(right, a.y), new Vec2(right, e.y), e);
                yield return PathOf(a, new Vec2(left, a.y), new Vec2(left, e.y), e);
                yield return PathOf(a, new Vec2(right, a.y), new Vec2(right, top), new Vec2(e.x, top), e);    // round and in from above
                yield return PathOf(a, new Vec2(left, a.y), new Vec2(left, top), new Vec2(e.x, top), e);
            }
        }

        /// <summary>A belt from one building to another as a player drags it: the shortest that Check takes, or the shortest of the long ways round.</summary>
        List<Vec2> BeltFrom(Hollowtide.Game.Sim sim, int from, int to, bool longWay, bool yFirst, string what, System.Func<List<Vec2>, bool> want = null)
        {
            List<Vec2> best = null; float bestLen = float.MaxValue;
            foreach (var a in Cells(sim, from))
                foreach (var e in Cells(sim, to))
                    foreach (var r in Routes(a, e, longWay, yFirst))
                    {
                        float len = Length(r);
                        if (len >= bestLen || (want != null && !want(r))) continue;
                        var c = sim.Check(new PlaceBelt(r));
                        if (c.Ok && !c.EndsBesideBelt) { best = r; bestLen = len; }
                    }
            if (best == null && longWay) return BeltFrom(sim, from, to, false, yFirst, what + " (no long way fits)", want);
            if (best == null)
            {
                var why = new Dictionary<string, int>();
                foreach (var a in Cells(sim, from)) foreach (var e in Cells(sim, to)) foreach (var r in Routes(a, e, false, yFirst)) { var c = sim.Check(new PlaceBelt(r)); string k = c.Ok ? "ends beside a belt" : c.Reason; why[k] = why.TryGetValue(k, out int n) ? n + 1 : 1; }
                Assert.Fail($"{what}: no belt fits ({string.Join(", ", why.Select(x => x.Key + " " + x.Value))})");
            }
            var done = sim.Apply(new PlaceBelt(best));
            Assert.True(done.Ok, $"{what}: {done.Reason}");
            output.WriteLine($"  {what}: belt {string.Join(" ", done.Points)}");
            return new List<Vec2>(done.Points);
        }

        /// <summary>A building of the kind at the free spot nearest the wish that Check takes (and the extra test, when given); its id.</summary>
        int PlaceNear(Hollowtide.Game.Sim sim, string kind, Vec2 wish, System.Func<Result, bool> good = null, int rotation = 0)
        {
            float size = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(kind)].Size;
            float off = ((int)size % 2 == 1) ? 0.5f : 0f;
            var spots = new List<Vec2>();
            for (int dx = -8; dx <= 8; dx++) for (int dy = -8; dy <= 8; dy++) spots.Add(new Vec2((float)System.Math.Floor(wish.x) + off + dx, (float)System.Math.Floor(wish.y) + off + dy));
            spots.Sort((p, q) => Vec2.Dist(p, wish).CompareTo(Vec2.Dist(q, wish)));
            foreach (var at in spots)
            {
                var c = sim.Check(new PlaceBuilding(kind, at, rotation));
                if (!c.Ok || (good != null && !good(c))) continue;
                var r = sim.Apply(new PlaceBuilding(kind, at, rotation));
                Assert.True(r.Ok, r.Reason);
                output.WriteLine($"  {kind} at {at}: in reach {c.InReach}, needed {c.Needed}, warning {c.Warning ?? "-"}");
                return r.Id;
            }
            Assert.Fail($"no spot for {kind} near {wish}");
            return 0;
        }

        static List<Vec2> TilesOf(List<Vec2> belt)
        {
            var tiles = new List<Vec2>();
            for (int i = 0; i + 1 < belt.Count; i++)
            {
                var d = belt[i + 1] - belt[i];
                int n = (int)System.Math.Round(System.Math.Abs(d.x) + System.Math.Abs(d.y));
                for (int k = 0; k < n; k++) tiles.Add(belt[i] + d * (k / (float)n));
            }
            tiles.Add(belt[belt.Count - 1]);
            return tiles;
        }

        /// <summary>A sawmill dropped across a laid belt (the belt runs in at its back and out at its front); its id and the tile it stands on.</summary>
        int SawmillOn(Hollowtide.Game.Sim sim, List<Vec2> belt, out int at)
        {
            var tiles = TilesOf(belt);
            for (int i = tiles.Count - 5; i >= 2; i--)                                           // the stretch nearest the fire: room for a junction before it
            {
                var d1 = tiles[i] - tiles[i - 1]; var d2 = tiles[i + 1] - tiles[i];
                if (Vec2.Dist(d1, d2) > 0.01f || Vec2.Dist(tiles[i - 1] - tiles[i - 2], d1) > 0.01f || Vec2.Dist(tiles[i + 2] - tiles[i + 1], d1) > 0.01f) continue;   // straight through and a tile beyond
                for (int rot = 0; rot < 4; rot++)
                {
                    var c = sim.Check(new PlaceBuilding("sawmill", tiles[i], rot));
                    if (!c.Ok || c.Warning != null || c.Links == null || !c.Links.Any(l => l.Out) || !c.Links.Any(l => !l.Out)) continue;
                    var r = sim.Apply(new PlaceBuilding("sawmill", tiles[i], rot));
                    Assert.True(r.Ok, r.Reason);
                    output.WriteLine($"  sawmill across the belt at {tiles[i]}, rotation {rot}");
                    at = i;
                    return r.Id;
                }
            }
            var whyNot = new List<string>();
            for (int i = 2; i + 3 < tiles.Count; i++) for (int rot = 0; rot < 4; rot++) { var c = sim.Check(new PlaceBuilding("sawmill", tiles[i], rot)); whyNot.Add($"{tiles[i]} r{rot} {(c.Ok ? "ok" : c.Reason)} {c.Warning} links {c.Links?.Count(l => l.Out)}/{c.Links?.Count(l => !l.Out)}"); }
            Assert.Fail("no straight stretch of the belt takes a sawmill: " + string.Join("; ", whyNot.Take(24)));
            at = 0;
            return 0;
        }

        /// <summary>A junction dropped on a laid belt (between tiles lo and hi), on the tile nearest the given point that takes one.</summary>
        int JunctionOn(Hollowtide.Game.Sim sim, List<Vec2> belt, Vec2 near, int lo = 1, int hi = -1)
        {
            var tiles = TilesOf(belt);
            if (hi < 0) hi = tiles.Count - 2;
            var order = Enumerable.Range(lo, System.Math.Max(0, hi - lo + 1)).OrderBy(i => Vec2.Dist(tiles[i], near));
            foreach (int i in order)
            {
                var c = sim.Check(new PlaceBuilding("belt_junction", tiles[i], 0));
                if (!c.Ok) continue;
                var r = sim.Apply(new PlaceBuilding("belt_junction", tiles[i], 0));
                output.WriteLine($"  junction on the belt at {tiles[i]}");
                return r.Id;
            }
            Assert.Fail($"no tile of the belt takes a junction ({string.Join(", ", Enumerable.Range(lo, System.Math.Max(0, hi - lo + 1)).Select(i => sim.Check(new PlaceBuilding("belt_junction", tiles[i], 0)).Reason).Distinct())})");
            return 0;
        }

        /// <summary>A straight north-south line of this wall kind, length edges long, on the first free stretch east of the fire (x 14 to 30).</summary>
        static Hollowtide.Game.Result WallSomewhere(Hollowtide.Game.Sim sim, string kind, int length)
        {
            for (int x = 14; x <= 30; x += 2)
                for (int y = -14; y <= 10; y += 4)
                {
                    var r = sim.Apply(new PlaceWall(new Vec2(x, y), new Vec2(x, y + length), kind));
                    if (r.Ok) return r;
                }
            Assert.Fail($"no room for a {kind} line");
            return null;
        }

        static Vec2 FirstOfPos(Hollowtide.Game.Sim sim, string kind) => B(sim, FirstOf(sim, kind)).Pos;

        static object WaitFor(Hollowtide.Game.Sim sim, System.Func<bool> until, int seconds)
        {
            for (int t = 0; t < seconds * 20 && !until(); t++) sim.Tick();
            return sim.State.Clock.Phase;
        }

        /// <summary>A belt with a straight run of eight tiles going south, where a sawmill can be dropped across it.</summary>
        static bool SouthStretch(List<Vec2> p)
        {
            for (int i = 0; i + 1 < p.Count; i++)
            {
                if (System.Math.Abs(p[i].x - p[i + 1].x) > 0.01f || p[i].y - System.Math.Max(p[i + 1].y, 2f) < 8) continue;   // above the fire (its top edge at 2)
                bool clear = true;                                                              // no other run alongside, where the sawmill's width goes
                for (int k = 0; k + 1 < p.Count; k++) if (k != i && System.Math.Abs(p[k].x - p[k + 1].x) < 0.01f && System.Math.Abs(p[k].x - p[i].x) < 2.5f) clear = false;
                if (clear) return true;
            }
            return false;
        }

        [Theory]
        [MemberData(nameof(LayoutIndex))]
        public void Guided_wood_finishes_whatever_trees_and_routes_the_player_picks(int layout)
        {
            var lay = Layouts[layout];
            output.WriteLine($"layout: {lay.Name}");
            var sim = Real("guided-wood");
            var v = sim.State.Tutorial;
            sim.Tick();
            At(sim, "camp");
            int camp = PlaceNear(sim, "lumber_camp", lay.Grove1, c => c.Warning == null && c.InReach >= c.Needed);
            Pass(sim, "camp", 10);
            At(sim, "belt");
            Assert.Equal((0, 3, "wood"), (v.MissionCount, v.MissionTotal, v.MissionItem));       // 16 Nov: "0 / 3 wood" from the step's own pass; FTT-475 its item for the bar
            var woodLine = BeltFrom(sim, camp, FirstOf(sim, "hearthfire"), lay.LongBelt, lay.YFirst, "camp to the fire");
            Pass(sim, "belt", 90);
            // One wood (content 7ad756c, 15 Nov): no sawmill steps; the camp's light is read instead, and the tower eats the wood itself.
            At(sim, "readCamp");
            Assert.True(sim.Apply(new SelectBuilding(camp)).Ok);
            Pass(sim, "readCamp", 10);
            At(sim, "camp2");
            int camp2 = PlaceNear(sim, "lumber_camp", lay.Grove2, c => c.Warning == null && c.InReach >= c.Needed);
            Pass(sim, "camp2", 10);
            int split = JunctionOn(sim, woodLine, B(sim, camp2).Pos, 1, TilesOf(woodLine).Count / 2);           // on the wood line's first half
            BeltFrom(sim, camp2, split, false, lay.YFirst, "second camp to the junction");
            // Content eb48de77 (19 Nov night, the new opening): four camps in all, counted standing.
            var moreCamps = new List<int>();
            foreach (var (stepId, place) in new[] { ("camp3", "camp3"), ("camp4", "camp4") })
            {
                At(sim, stepId);
                moreCamps.Add(PlaceNear(sim, "lumber_camp", sim.tutorial.Places.TryGetValue(place, out var cp) ? cp.Pos : lay.Grove2, c => c.Warning == null && c.InReach >= c.Needed));
                Pass(sim, stepId, 10);
            }
            // Content 77b3db4 (17 Nov): planks back, a sawmill fed off the wood line, its planks to the fire.
            At(sim, "sawmill");
            // It takes wood on three sides since rules 78: the player turns it until the game's own route from a junction on the wood line reaches it.
            int mill = 0, millJ = 0;
            Hollowtide.Game.Sim.BeltRoute toMill = null;
            var millAt = sim.tutorial.Places.TryGetValue("sawmillSpot", out var msp) ? msp.Pos : lay.Sawmill;
            int face = 0;   // as placed (front south), then a quarter turn at a time
            bool touching = false;
            for (int k = 0; k < 4 && (toMill == null || !toMill.Ok) && !touching; k++)
            {
                int rot = (face / 90 + k) % 4;
                if (mill != 0)
                {
                    // rules 78: turned in place, as the card's turn does (MoveBuilding to its own spot)
                    var turn = sim.Apply(new MoveBuilding(mill, B(sim, mill).Pos, rot * 90));   // rot counts quarter turns
                    if (!turn.Ok) { output.WriteLine($"  the sawmill cannot turn to {rot}: {turn.Reason}"); toMill = null; continue; }   // a belt of the base lies where it would turn
                    G.Run(sim, 20 * 2);
                }
                else mill = PlaceNear(sim, "sawmill", millAt, null, rot * 90);
                if (millJ == 0) millJ = JunctionOn(sim, woodLine, B(sim, mill).Pos + new Vec2(0, -4), TilesOf(woodLine).Count / 2 + 2);   // clear of its sides: a belt of its own
                G.Run(sim, 20);   // a second for the links to settle
                touching = sim.BuildingLinks(mill).Any(l => !l.Out);   // the junction already touches a side that takes: fed with no belt
                toMill = touching ? null : sim.RouteBelt(millJ, mill);
                // rules 150: one entry and one exit, so the turn must leave a way out to the fire as well as a way in
                if (touching || (toMill != null && toMill.Ok))
                {
                    var way = sim.RouteBelt(mill, FirstOf(sim, "hearthfire"));
                    // and the belt in must not lie over the exit's own tile (the route's first point), or the exit is taken once it is laid
                    bool exitTaken = way.Ok && !touching && TilesOf(toMill.Points.ToList()).Any(t => Vec2.Dist(t, way.Points[0]) < 0.5f);
                    // a tile beside the mill's middle at the end of either axis is a port: the belt in may cover only its own (the junction counts too)
                    var mc = B(sim, mill).Pos; var ends = new[] { new Vec2(0, 1.5f), new Vec2(0, -1.5f), new Vec2(1.5f, 0), new Vec2(-1.5f, 0) };
                    var mine = new List<Vec2> { B(sim, millJ).Pos }; if (!touching) { mine.AddRange(TilesOf(toMill.Points.ToList())); mine.Add(toMill.Points[toMill.Points.Count - 1]); }
                    if (ends.Count(e => mine.Any(t => Vec2.Dist(t, mc + e) < 0.7f)) > 1) exitTaken = true;
                    if (!way.Ok || exitTaken) { touching = false; toMill = null; }
                }
            }
            Assert.True(touching || toMill.Ok, "wood to the sawmill: " + toMill?.Reason);
            Pass(sim, "sawmill", 10);
            At(sim, "planks");
            if (!touching)
            {
                var laid = sim.Apply(new PlaceBelt(toMill.Points.ToList()) { PressedOn = millJ, ReleasedOn = mill });
                Assert.True(laid.Ok, "wood to the sawmill: " + laid.Reason);
            }
            Pass(sim, "planks", 120);
            At(sim, "plankFire");
            var toFire = sim.RouteBelt(mill, FirstOf(sim, "hearthfire"));
            if (!toFire.Ok)
            {
                var mp = B(sim, mill).Pos; var fp = B(sim, FirstOf(sim, "hearthfire")).Pos;
                output.WriteLine($"  PROBE sawmill at {mp} turn {B(sim, mill).Rotation}, fire at {fp}, route {toFire.Reason}");
                foreach (var l in sim.BuildingLinks(mill)) output.WriteLine($"  PROBE link {(l.Out ? "out" : "in")} side {l.Side} other kind {l.OtherKind} id {l.OtherId}");
                var wr = sim.World;
                for (int i = 0; i < wr.Buildings.High; i++)
                    if (wr.Buildings.IsAlive(i) && Vec2.Dist(wr.Buildings.Items[i].Pos, mp) < 7 && wr.Buildings.Items[i].Id != mill) output.WriteLine($"  PROBE building {sim.State.BuildingKindName(wr.Buildings.Items[i].Kind)} at {wr.Buildings.Items[i].Pos}");
                for (int i = 0; i < wr.BeltPieces.High; i++)
                    if (wr.BeltPieces.IsAlive(i) && Vec2.Dist(wr.BeltPieces.Items[i].Pos, mp) < 7) output.WriteLine($"  PROBE belt at {wr.BeltPieces.Items[i].Pos} in {wr.BeltPieces.Items[i].In} out {wr.BeltPieces.Items[i].Out}");
            }
            Assert.True(toFire.Ok, "planks to the fire: " + toFire.Reason);
            Assert.True(sim.Apply(new PlaceBelt(toFire.Points.ToList()) { PressedOn = mill, ReleasedOn = FirstOf(sim, "hearthfire") }).Ok);
            Pass(sim, "plankFire", 120);
            // Content cce6d25 (16 Nov): a wall of 6 edges and a gate before the night, which comes from the right.
            At(sim, "wall");
            var wall = WallSomewhere(sim, "palisade", 6);
            Pass(sim, "wall", 10);
            At(sim, "gate");
            var made = sim.Apply(new MakeGate(wall.Id)); Assert.True(made.Ok, "a gate made of the wall: " + made);   // 19 Nov night: gates are made from a wall (rules 62)
            Pass(sim, "gate", 10);
            // Content eb48de77: wood saved, then a volley tower and a ballista that cover the road, each fed wood by a belt; the night after.
            At(sim, "save");
            Pass(sim, "save", 240);
            Assert.True(sim.Apply(new DebugGive("plank", 500)).Ok);   // 19 Nov night: today's volley and ballista cost planks and more wood (content), the frozen chapter's pile did not
            Assert.True(sim.Apply(new DebugGive("wood", 500)).Ok);
            int which = 0;
            foreach (var (kind, spot, place, feed) in new[] { ("volley_tower", "volleySpot", "volley", "feedVolley"), ("ballista_mast", "ballistaSpot", "ballista", "feedBallista") })
            {
                int own = moreCamps[which++];   // camps 3 and 4 each feed a tower: the wood line already feeds the fire and the sawmill
                At(sim, place);
                int tw = PlaceNear(sim, kind, sim.tutorial.Places[spot].Pos, r => r.Warning == null);
                Pass(sim, place, 10);
                At(sim, feed);
                var route = sim.RouteBelt(own, tw);                                                 // the game's own route first, as the player's drag
                if (route.Ok) Assert.True(sim.Apply(new PlaceBelt(route.Points.ToList()) { PressedOn = own, ReleasedOn = tw }).Ok, "wood to the " + kind);
                else BeltFrom(sim, own, tw, false, lay.YFirst, "wood to the " + kind);
                Pass(sim, feed, 180);   // the ballista's feed starts the night
            }
            Assert.Equal(Phase.Night, (Phase)WaitFor(sim, () => sim.State.Clock.Phase == Phase.Night, 60));
            Pass(sim, "hold", 180);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            if (sim.tutorial.Steps.Exists(x => x.Id == "repair"))                               // content (17 Nov): mend the wall the night hurt; 19 Nov night: never skipped, the night's break guarantees it
            {
                int hurt = 0;
                for (int i = 0; i < sim.World.Walls.High; i++) if (sim.World.Walls.IsAlive(i) && sim.World.Walls.Items[i].Hp < sim.World.Walls.Items[i].MaxHp) hurt = sim.World.Walls.Items[i].Id;
                Assert.Equal("repair", v.Id);
                Assert.False(v.MetAtStart, "the repair step had something to mend");
                Assert.NotEqual(0, hurt);
                var mend = sim.Apply(new RepairWall(hurt));
                Assert.True(mend.Ok, mend.ToString());
                Pass(sim, "repair", 60);
            }
            At(sim, "dawn1");
            Assert.True(sim.Apply(new TutorialButton("Next")).Ok);
            for (int t = 0; t < 20 * 20 && !v.Finished; t++) sim.Tick();
            Assert.True(v.Finished);
            Assert.Equal("guided-stone", v.NextGameId);
            output.WriteLine($"guided-wood done at {sim.TickCount / 20} s");
            CheckMatchesApplyTests.RoutesHold(sim, new System.Random(layout), 200, output);       // every pair of his pieces: a route offered is a route laid
        }

        [OffTheory]   // 29 Nov: the tutorial is killed (his call, FTT-505); its chapters no longer reach the player
        [MemberData(nameof(LayoutIndex))]
        public void Guided_stone_finishes_whatever_quarry_and_routes_the_player_picks(int layout)
        {
            var lay = Layouts[layout];
            output.WriteLine($"layout: {lay.Name}");
            var sim = Real("guided-stone");
            var v = sim.State.Tutorial;
            sim.Tick();
            At(sim, "grow");
            var grow = sim.Apply(new GrowHearthfire());
            Assert.True(grow.Ok, grow.Reason);
            Pass(sim, "grow", 10);
            At(sim, "mine");
            int mine = PlaceNear(sim, "mine", lay.Quarry, c => c.InReach > 0 && c.Warning != Reasons.BoxedIn);
            Pass(sim, "mine", 10);
            At(sim, "combiner");
            int comb = PlaceNear(sim, "combiner", lay.Combiner);
            Pass(sim, "combiner", 10);
            At(sim, "stoneBelt");
            var stoneLine = BeltFrom(sim, mine, comb, lay.LongBelt, lay.YFirst, "stone to the combiner");
            Pass(sim, "stoneBelt", 120);
            At(sim, "woodBelt");
            int plankJ = 0;                                                                      // the base's junction on the wood line by the fire
            var bs = sim.World.Buildings;
            for (int i = 0; i < bs.High; i++)
                if (bs.IsAlive(i) && sim.State.BuildingKindName(bs.Items[i].Kind) == "belt_junction" && bs.Items[i].Pos.y < 4) plankJ = bs.Items[i].Id;
            Assert.NotEqual(0, plankJ);
            // rules 150: a one-entry combiner whose entry the stone belt holds takes the wood through a junction on the stone belt's last tiles; older content takes a belt to the building
            try { BeltFrom(sim, plankJ, comb, false, lay.YFirst, "wood to the combiner"); }
            catch (Xunit.Sdk.XunitException)
            {
                int entryJ = JunctionOn(sim, stoneLine, stoneLine[stoneLine.Count - 1], TilesOf(stoneLine).Count - 3, TilesOf(stoneLine).Count - 1);
                BeltFrom(sim, plankJ, entryJ, false, lay.YFirst, "wood to the combiner's entry");
            }
            Pass(sim, "woodBelt", 120);
            At(sim, "tower1");
            int hub = PlaceNear(sim, "belt_junction", lay.Hub);
            BeltFrom(sim, comb, hub, false, lay.YFirst, "arrows to the hub");
            for (int k = 0; k < 3; k++)
            {
                At(sim, "tower" + (k + 1));
                int t = PlaceNear(sim, "arrow_tower", lay.Towers[k]);
                BeltFrom(sim, hub, t, k == 2 && lay.LongBelt, lay.YFirst, $"hub to tower {k + 1}");
                Pass(sim, "tower" + (k + 1), 180);
            }
            if (v.Id == "ballista")                                                             // content (16 Nov): a ballista mast for the bats, belted wood
            {
                // A camp of its own beside the base's woods, and the mast touching it: a camp gives into a taker it touches.
                int ownCamp = PlaceNear(sim, "lumber_camp", new Vec2(-5, 15), c => c.Warning == null && c.InReach > 0);
                var cp = B(sim, ownCamp).Pos;
                Hollowtide.Game.Result placed = null;
                foreach (var off in new[] { new Vec2(2, 0), new Vec2(-2, 0), new Vec2(0, -2), new Vec2(0, 2) })
                    if ((placed = sim.Apply(new PlaceBuilding("ballista_mast", cp + off, 0) { ByPlayer = true })).Ok) break;
                Assert.True(placed.Ok, placed.ToString());
                Pass(sim, "ballista", 10);
                At(sim, "ballistaFeed");
                Pass(sim, "ballistaFeed", 120);
            }
            if (v.Id == "towerFocus")                                                           // content (17 Nov): a tower told to shoot the archers first
            {
                var towers = new System.Collections.Generic.List<int>();
                for (int i = 0; i < bs.High; i++) if (bs.IsAlive(i) && sim.State.BuildingKindName(bs.Items[i].Kind) == "arrow_tower") towers.Add(bs.Items[i].Id);
                var f = sim.Apply(new SetFocus(towers.GetRange(0, 1), "ranged"));
                Assert.True(f.Ok, f.ToString());
                for (int t = 0; t < 20 * 20 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            }
            Assert.True(sim.State.Clock.Phase == Phase.Night, $"night by now; the step is {v.Id}");
            Assert.True(sim.Apply(new HeroMove(sim.Map.Hearthfire + new Vec2(8, 0))).Ok);             // the hero stands by the fire on the right, where they come
            Pass(sim, "hold", 300);
            if (v.Id == "holdArchers")
            {
                // Content (17 Nov): the archers stop out of the towers' reach; the step's helper says "Walk your hero near them to help".
                var en = sim.World.Enemies;
                for (int t = 0; t < 20 * 150 && v.Id == "holdArchers"; t++)
                {
                    if (t % 40 == 0)
                        for (int i = 0; i < en.High; i++)
                            if (en.IsAlive(i)) { sim.Apply(new HeroMove(new Vec2(en.x[i], en.y[i]))); break; }
                    sim.Tick();
                }
                Pass(sim, "holdArchers", 1);
            }   // content (17 Nov): the archers come after the runners
            if (v.Id == "holdBats") Pass(sim, "holdBats", 150);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            At(sim, "dawn2");
            Assert.True(sim.Apply(new TutorialButton("Play")).Ok);
            for (int t = 0; t < 20 * 20 && !v.Finished; t++) sim.Tick();
            Assert.True(v.Finished);
            Assert.True(v.WantsRealGame);
            Assert.Equal(Outcome.Running, sim.Outcome);
            output.WriteLine($"guided-stone done at {sim.TickCount / 20} s");
            CheckMatchesApplyTests.RoutesHold(sim, new System.Random(layout), 200, output);
        }

        /// <summary>
        /// 19 Nov night (design: "the volley must be there, they have to build it" before night 1, the ballista suggested): a towerHolding step on
        /// volley_tower passes only once one stands and holds ammo; a step with a "button" (the ballista) passes on its own check or on that button.
        /// </summary>
        [Fact]
        public void A_volley_step_waits_for_a_fed_volley_and_a_suggested_step_can_be_skipped()
        {
            const string json = @"{""games"": [{
  ""name"": ""Volley"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 2000, ""stone"": 2000, ""plank"": 2000, ""block"": 2000}, ""rules"": {""coreCanDie"": false},
  ""steps"": [
    {""id"": ""volley"", ""allow"": [""place:volley_tower""], ""pass"": {""trigger"": ""towerHolding"", ""kind"": ""volley_tower""}, ""then"": {""do"": ""next""}},
    {""id"": ""ballista"", ""allow"": [""place:ballista_mast""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""ballista_mast"", ""button"": ""Skip""}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; }));
            sim.Tick();
            Assert.Equal("", sim.State.Tutorial.Button);                                          // no skip on the volley step
            Assert.False(sim.Apply(new TutorialButton("Skip")).Ok);
            int volley = PlaceNear(sim, "volley_tower", new Vec2(6, -6), r => r.Warning == null);
            for (int t = 0; t < 20 * 5; t++) sim.Tick();
            Assert.Equal("volley", sim.State.Tutorial.Id);                                      // standing, empty: not yet
            Assert.True(sim.World.Buildings.TryResolve(volley, out int vs));
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Until(sim, "ballista", 10);
            Assert.Equal("Skip", sim.State.Tutorial.Button);                                      // the suggested step shows its skip
            Assert.True(sim.Apply(new TutorialButton("Skip")).Ok);
            Until(sim, "end", 10);
        }

        /// <summary>
        /// 19 Nov night (design's guided opening): "pileReached" passes once the pile holds the items; "towerCovers" once a tower of the kind reaches
        /// a wall piece or the monsters' road (and says "too_far_from_road" while one stands that does not); "towerLinked" once a belt feeds one.
        /// </summary>
        [Fact]
        public void The_opening_checks_pile_cover_and_belt()
        {
            const string json = @"{""games"": [{
  ""name"": ""Opening"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 100}, ""rules"": {""coreCanDie"": false},
  ""places"": {""east"": {""pos"": [89, 7], ""radius"": 3}},
  ""steps"": [
    {""id"": ""pile"", ""allow"": [""place:lumber_camp""], ""pass"": {""trigger"": ""pileReached"", ""items"": {""wood"": 160}}, ""then"": {""do"": ""next""}},
    {""id"": ""cover"", ""allow"": [""place:arrow_tower"", ""move""], ""pass"": {""trigger"": ""towerCovers"", ""kind"": ""arrow_tower""}, ""then"": {""do"": ""next""}},
    {""id"": ""fed"", ""allow"": [""belt""], ""pass"": {""trigger"": ""towerLinked"", ""kind"": ""arrow_tower""}, ""then"": {""do"": ""next""}},
    {""id"": ""go"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Go""}, ""then"": {""do"": ""night"", ""enemy"": ""runner"", ""from"": ""east"", ""count"": 1}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; }));
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            Assert.Equal("pile", sim.State.Tutorial.Id);
            Assert.True(sim.Apply(new DebugGive("wood", 400)).Ok);
            Until(sim, "cover", 10);
            var h = sim.State.Hearthfire.Pos;
            var far = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, -34), 2), 0));
            Assert.True(far.Ok, far.ToString());
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            Assert.Equal("cover", sim.State.Tutorial.Id);
            Assert.Equal("too_far_from_road", sim.State.Tutorial.Why);
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal("too_far_from_road", snap.TutWhy);   // the bridge reads it from the snapshot
            var near = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(12, 6), 2), 0));
            Assert.True(near.Ok, near.ToString());
            Until(sim, "fed", 10);
            output.WriteLine($"fire {h.x},{h.y}; roads {sim.State.EnemyRoad.Count}, points {sim.State.EnemyRoad.Sum(r => r.Points.Count)}, first {(sim.State.EnemyRoad.Count > 0 && sim.State.EnemyRoad[0].Points.Count > 0 ? sim.State.EnemyRoad[0].Points[0].ToString() : "-")}; why {sim.State.Tutorial.Why}");
            Assert.Equal("fed", sim.State.Tutorial.Id);
            Assert.True(sim.World.Buildings.TryResolve(near.Id, out int ns));
            var tp = sim.World.Buildings.items[ns].Pos;
            var belt = sim.Apply(new PlaceBelt(L(tp.x - 6.5f, tp.y + 0.5f, tp.x - 1f, tp.y + 0.5f)));
            Assert.True(belt.Ok, belt.ToString() + " on step " + sim.State.Tutorial.Id);
            Until(sim, "go", 10);
        }

        /// <summary>
        /// 19 Nov night (content, the repair lesson): a "nothingHurt" step passes when every wall, tower and building is whole and no ruin stands;
        /// passing on its first look it shows its "skippedText" instead of its text.
        /// </summary>
        [Fact]
        public void A_nothing_hurt_step_waits_for_the_mend_or_skips_with_its_own_line()
        {
            Hollowtide.Game.Sim Run(bool hurt)
            {
                const string json = @"{""games"": [{
  ""name"": ""Mend"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 500}, ""rules"": {""coreCanDie"": false},
  ""steps"": [
    {""id"": ""wall"", ""allow"": [""wall:palisade""], ""pass"": {""trigger"": ""wallEdges"", ""kind"": ""palisade"", ""count"": 4}, ""then"": {""do"": ""next""}},
    {""id"": ""mend"", ""text"": ""Mend what the night broke."", ""skippedText"": ""Nothing was hurt tonight."", ""allow"": [""wall:repair""], ""pass"": {""trigger"": ""nothingHurt""}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
                var c = G.Content();
                c.Tutorial = JObject.Parse(json);
                var sim = Hollowtide.Game.Sim.Create(G.Treeless(), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; }));
                sim.Tick();
                var h = sim.State.Hearthfire.Pos;
                var wall = sim.Apply(new PlaceWall(h + new Vec2(8, -2), h + new Vec2(8, 2), "palisade"));
                Assert.True(wall.Ok, wall.ToString());
                if (hurt)
                {
                    Assert.True(sim.World.Walls.TryResolve(wall.Id, out int ws));
                    sim.World.Walls.items[ws].Hp *= 0.5f;
                }
                Until(sim, "mend", 10);
                return sim;
            }
            var whole = Run(false);
            Until(whole, "end", 10);
            Assert.Equal("end", whole.State.Tutorial.Id);
            var skipped = Run(false);
            skipped.Tick();                                                                     // its first look
            Assert.Equal("Nothing was hurt tonight.", skipped.State.Tutorial.Text);   // on the mend step, met at its first look

            var hurt = Run(true);
            Assert.Equal("Mend what the night broke.", hurt.State.Tutorial.Text);
            for (int t = 0; t < 20 * 5; t++) hurt.Tick();
            Assert.Equal("mend", hurt.State.Tutorial.Id);
            int hurtId = 0;
            for (int i = 0; i < hurt.World.Walls.High; i++) if (hurt.World.Walls.IsAlive(i) && hurt.World.Walls.items[i].Hp < hurt.World.Walls.items[i].MaxHp) hurtId = hurt.World.Walls.items[i].Id;
            Assert.True(hurt.Apply(new RepairWall(hurtId)).Ok);
            Until(hurt, "end", 30);
            Assert.Equal("end", hurt.State.Tutorial.Id);
        }

        /// <summary>19 Nov night (ui: a gold ghost draws the belt being laid): a step's "demo": "belt" gives the line the belt drag lays from the camp to the base, a belt the game accepts.</summary>
        [Fact]
        public void A_belt_demo_step_gives_the_drags_own_line_from_the_camp_to_the_base()
        {
            const string json = @"{""games"": [{
  ""name"": ""Demo"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 500}, ""rules"": {""coreCanDie"": false},
  ""steps"": [
    {""id"": ""camp"", ""allow"": [""place:lumber_camp""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp""}, ""then"": {""do"": ""next""}},
    {""id"": ""belt"", ""demo"": ""belt"", ""allow"": [""belt""], ""pass"": {""trigger"": ""itemsArrived"", ""item"": ""wood"", ""count"": 3}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; }));   // FTT-371: its camp beside the trees
            sim.Tick();
            Assert.Null(sim.State.Tutorial.DemoKind);
            int camp = PlaceNear(sim, "lumber_camp", new Vec2(-7, 13), r => r.Warning == null);
            Until(sim, "belt", 10);
            sim.Tick();
            var v = sim.State.Tutorial;
            Assert.Equal("belt", v.DemoKind);
            var line = v.DemoLine.ToList();
            output.WriteLine("demo line: " + string.Join(" ", line));
            Assert.True(line.Count >= 2);
            Assert.True(sim.Check(new PlaceBelt(line) { PressedOn = camp, ReleasedOn = FirstOf(sim, "hearthfire") }).Ok, "the demo line is a belt the game lays");
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal("belt", snap.TutDemoKind);
            Assert.Equal(line, snap.TutDemoLine);
        }

        /// <summary>19 Nov night (the tutorial, design): junctionSplit (a junction giving onto two belts, both carrying), ammoChanged (a tower now shoots another ammo), a belt demo to a named building.</summary>
        [Fact]
        public void A_junction_step_passes_when_the_junction_is_built_and_gives_two_ways_before_any_item_comes()
        {
            // 20 Nov (Yassine via design, after the guided play bot stood stuck on this step): a step passes when what it asks is built
            // and connected, not when goods have flowed. Before (rules 85): each way out counted once it had carried an item.
            const string json = @"{""games"": [{
  ""name"": ""Tutorial"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 2000, ""plank"": 2000, ""iron"": 2000}, ""rules"": {""coreCanDie"": false},
  ""steps"": [
    {""id"": ""split"", ""allow"": [""belt"", ""place:belt_junction"", ""place:arrow_tower""], ""pass"": {""trigger"": ""junctionSplit"", ""kind"": ""belt_junction""}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; }));
            sim.Tick();
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", G.T(6, 4), 0)).Ok);
            var west = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(2f, 5f), 2), 0));
            var east = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(11f, 5f), 2), 0));
            Assert.True(west.Ok && east.Ok, $"{west} {east}");
            var input = sim.Apply(new PlaceBelt(L(6.5f, 9.5f, 6.5f, 5.5f)));
            Assert.True(input.Ok, input.ToString());
            var wb = sim.Apply(new PlaceBelt(L(5.5f, 4.5f, 3.5f, 4.5f)));
            Assert.True(wb.Ok, wb.ToString());
            G.Run(sim, 20 * 3);
            Assert.Equal("split", sim.State.Tutorial.Id);                                   // one way out: not a split yet
            var eb = sim.Apply(new PlaceBelt(L(7.5f, 4.5f, 9.5f, 4.5f)));
            Assert.True(eb.Ok, eb.ToString());
            G.Run(sim, 20 * 6);   // the step's own short pause between passed and the next step
            int took(int id) { sim.World.Buildings.TryResolve(id, out int s0); var b = sim.World.Buildings.items[s0]; return b.StockTotal + b.Shots.Sum(); }
            Assert.True(took(west.Id) == 0 && took(east.Id) == 0, "no item has come yet");
            Assert.NotEqual("split", sim.State.Tutorial.Id);                                // two ways out, each running into a tower: passed
        }

        [Fact]
                public void Junction_split_ammo_change_and_a_demo_to_a_tower()
        {
            const string json = @"{""games"": [{
  ""name"": ""Tutorial"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 2000, ""plank"": 2000, ""iron"": 2000}, ""rules"": {""coreCanDie"": false},
  ""steps"": [
    {""id"": ""split"", ""allow"": [""belt"", ""place:belt_junction"", ""place:belt_overflow""], ""pass"": {""trigger"": ""junctionSplit"", ""kind"": ""belt_junction""}, ""then"": {""do"": ""next""}},
    {""id"": ""tower"", ""allow"": [""place:arrow_tower""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""arrow_tower""}, ""then"": {""do"": ""next""}},
    {""id"": ""demo"", ""demo"": ""belt"", ""demoTo"": ""arrow_tower"", ""allow"": [""place:lumber_camp""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Go""}, ""then"": {""do"": ""next""}},
    {""id"": ""ammo"", ""allow"": [""belt"", ""place:belt_junction""], ""pass"": {""trigger"": ""ammoChanged"", ""kind"": ""arrow_tower""}, ""then"": {""do"": ""next""}},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed"", ""button"": ""Play""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; }));
            sim.Tick();
            // "kind": an overflow splitting first does not pass a junction step
            Assert.True(sim.Apply(new PlaceBuilding("belt_overflow", G.T(6, -6), 0)).Ok);
            var oin = sim.Apply(new PlaceBelt(L(6.5f, -1.5f, 6.5f, -4.5f)));
            Assert.True(oin.Ok, oin.ToString());
            Assert.True(sim.Apply(new PlaceBelt(L(5.5f, -5.5f, 1.5f, -5.5f))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(7.5f, -5.5f, 11.5f, -5.5f))).Ok);
            G.Run(sim, 20);
            for (int i = 0; i < 8; i++) { Assert.True(sim.World.BeltPieces.TryResolve(oin.Id, out int op)); sim.World.AppendItem(op, sim.State.ItemIndex("wood"), 0f); G.Run(sim, 20); }
            Assert.Equal("split", sim.State.Tutorial.Id);
            // a junction with a belt in and two out
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", G.T(6, 4), 0)).Ok);
            var input = sim.Apply(new PlaceBelt(L(6.5f, 9.5f, 6.5f, 5.5f)));
            Assert.True(input.Ok, input.ToString());
            Assert.True(sim.Apply(new PlaceBelt(L(5.5f, 4.5f, 1.5f, 4.5f))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(7.5f, 4.5f, 11.5f, 4.5f))).Ok);
            G.Run(sim, 20 * 2);
            Assert.Equal("split", sim.State.Tutorial.Id);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 8 && sim.State.Tutorial.Id == "split"; i++)
            {
                Assert.True(sim.World.BeltPieces.TryResolve(input.Id, out int ip)); sim.World.AppendItem(ip, wood, 0f);
                G.Run(sim, 20);
            }
            Until(sim, "tower", 10);
            Assert.Equal("tower", sim.State.Tutorial.Id);
            int tower = PlaceNear(sim, "arrow_tower", new Vec2(-10, -6), r => r.Warning == null);
            Until(sim, "demo", 10);
            PlaceNear(sim, "lumber_camp", new Vec2(-7, 13), r => r.Warning == null);
            G.Run(sim, 20 * 3);
            var line = sim.State.Tutorial.DemoLine.ToList();
            output.WriteLine("demo to the tower: " + string.Join(" ", line));
            Assert.True(line.Count >= 2);
            Assert.True(Vec2.Dist(line[line.Count - 1], B(sim, tower).Pos) < 2.5f, "it ends on the tower");
            Assert.True(sim.Apply(new TutorialButton("Go")).Ok);
            Until(sim, "ammo", 10);
            // a demo from the junction just placed ("look": its kind) to the tower: the newest junction is the start
            var step = sim.tutorial.Steps.First(x => x.Id == "ammo");
            step.Demo = "belt"; step.DemoTo = "arrow_tower"; step.Look = "belt_junction";
            int newJ = PlaceNear(sim, "belt_junction", new Vec2(-4, -2), r => r.Warning == null);
            G.Run(sim, 2);
            var fromJ = sim.State.Tutorial.DemoLine.ToList();
            output.WriteLine("demo from the new junction: " + string.Join(" ", fromJ));
            Assert.True(fromJ.Count >= 2);
            Assert.True(Vec2.Dist(fromJ[0], B(sim, newJ).Pos) < 1.5f, "it starts at the junction just placed");
            step.Demo = null;
            G.Run(sim, 20);
            Assert.Equal("ammo", sim.State.Tutorial.Id);
            Assert.True(sim.Apply(new DebugKeepHoppers("wood")).Ok);   // now it shoots wood
            Until(sim, "end", 10);
            Assert.Equal("end", sim.State.Tutorial.Id);
            // damage per ammo: every feed of the kind, with a shot's damage
            var lines = new List<TowerAmmoLine>();
            sim.State.AmmoOfKind("arrow_tower", lines);
            Assert.NotEmpty(lines);
            Assert.All(lines, l => Assert.True(l.Damage > 0));
            sim.State.TowerAmmo(B(sim, tower), lines);
            Assert.Contains(lines, l => l.Item == wood && l.Damage > 0 && l.Shots > 0);
        }

        [Fact]
        public void A_pile_floor_keeps_the_steps_own_action_paid_for()
        {
            const string json = @"{""games"": [{
  ""name"": ""Floor"", ""map"": ""first"", ""ring"": 0, ""startPile"": {""wood"": 0}, ""pileFloor"": {""wood"": 100}, ""rules"": {""coreCanDie"": false},
  ""steps"": [{""id"": ""camp"", ""allow"": [""place:lumber_camp""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""count"": 3}, ""then"": {""do"": ""openRealGame""}}]}]}";
            var c = G.Content();
            c.Tutorial = JObject.Parse(json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; }));   // FTT-371: its camp beside the trees
            sim.Tick();
            int wood = sim.State.ItemIndex("wood");
            Assert.Equal(100, sim.World.PileOf(wood));
            PlaceNear(sim, "lumber_camp", new Vec2(-7, 13), r => r.Warning == null);           // a camp's wood taken, back to 100 next tick
            sim.Tick();
            Assert.Equal(100, sim.World.PileOf(wood));
        }

        [Fact]
        public void A_passed_step_stays_on_screen_for_the_games_show_time()
        {
            var sim = Real("guided-wood");
            var v = sim.State.Tutorial;
            sim.Tick();
            int camp = PlaceNear(sim, "lumber_camp", new Vec2(5, 13), c => c.Warning == null);
            int ticks = 0;
            for (; ticks < 20 * 10 && v.Id == "camp"; ticks++) sim.Tick();
            output.WriteLine($"camp shown {ticks} ticks after it passed");
            Assert.InRange(ticks, 3 * 20 - 2, 3 * 20 + 3);                                       // stepShowSeconds 3
        }

        const string Missions = @"{
  ""name"": ""Missions"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 400},
  ""clock"": {""nightMaxSeconds"": 30, ""dawnSeconds"": 1}, ""rules"": {""coreCanDie"": false},
  ""places"": {""campSpot"": {""pos"": [-7, 9], ""radius"": 2}, ""campSpot2"": {""pos"": [9, 11], ""radius"": 2}},
  ""steps"": [
    {""id"": ""camp1"", ""mission"": ""Build 2 camps"", ""missionCounts"": true, ""allow"": [""place:lumber_camp""], ""text"": ""One."",
     ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""place"": ""campSpot""}, ""then"": {""do"": ""next""}},
    {""id"": ""look"", ""mission"": ""Build 2 camps"", ""allow"": [""none""], ""text"": ""Its light."",
     ""pass"": {""trigger"": ""buildingLight"", ""kind"": ""lumber_camp"", ""light"": ""red""}, ""then"": {""do"": ""next""}},
    {""id"": ""camp2"", ""mission"": ""Build 2 camps"", ""missionCounts"": true, ""allow"": [""place:lumber_camp""], ""text"": ""Two."",
     ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""place"": ""campSpot2""}, ""then"": {""do"": ""next""}},
    {""id"": ""click"", ""allow"": [""select:lumber_camp""], ""text"": ""Click a stopped camp."",
     ""pass"": {""trigger"": ""selected"", ""kind"": ""lumber_camp"", ""light"": ""red""}, ""then"": {""do"": ""openRealGame""}}
  ]
}";

        [Fact]
        public void The_quest_log_counts_the_marked_steps_and_a_click_on_a_red_camp_passes_its_step()
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Missions);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, TestGame.Options(so => { so.Tutorial = true; so.CrowdSpacingScale = 1f; so.Rules = World.RulesOnNode - 1; }));   // FTT-371: its camp beside the trees
            var v = sim.State.Tutorial;
            sim.Tick();
            Assert.Equal(("Build 2 camps", 0, 2, 0, (string)null), (v.MissionText, v.MissionCount, v.MissionTotal, v.Mission, v.MissionItem));   // FTT-475: counted steps, no item
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 9), 0)).Ok);
            Until(sim, "look", 10);
            Assert.Equal((1, 2), (v.MissionCount, v.MissionTotal));
            Until(sim, "camp2", 120);                                                            // a camp with nowhere to send its wood goes red
            Assert.Equal("camp2", v.Id);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(9, 11), 0)).Ok);
            bool sawDone = false;
            for (int t = 0; t < 20 * 5 && v.Id == "camp2"; t++) { sim.Tick(); sawDone |= v.MissionDone && v.MissionCount == 2; }
            Assert.True(sawDone, "the tick at 2/2");
            Assert.Equal("click", v.Id);
            Assert.Equal(1, v.Mission);                                                         // a step with no mission is one of its own
            Assert.Equal(("Click a stopped camp.", 0), (v.MissionText, v.MissionTotal));
            int camp = 0;
            for (int i = 0; i < sim.World.Buildings.High; i++)
                if (sim.World.Buildings.IsAlive(i) && sim.State.BuildingKindName(sim.World.Buildings.Items[i].Kind) == "lumber_camp" && sim.World.Buildings.Items[i].Pos.x < 0) camp = sim.World.Buildings.Items[i].Id;
            Assert.Equal(BuildingLight.Red, sim.World.Buildings.Items[sim.World.Buildings.TryResolve(camp, out int cs) ? cs : 0].Light);
            Assert.True(sim.Apply(new SelectBuilding(camp)).Ok);
            for (int t = 0; t < 20 * 6 && !v.Finished; t++) sim.Tick();
            Assert.True(v.Finished);
        }

        static ContentSet Content() { var c = G.Content(); c.Tutorial = JObject.Parse(Guided); return c; }
    
        /// <summary>
        /// 19 Nov night (gates are made from walls, rules 62; the wooden walls game stuck at its gate step): jump to guided-wood's "gate" step
        /// (DebugTutorialStep), lay a wall, MakeGate on it: the step passes.
        /// </summary>
        [Fact]
        public void Guided_wood_passes_its_gate_step_by_making_a_gate()
        {
            var sim = Real("guided-wood");
            Assert.True(sim.Apply(new DebugTutorialStep("gate")).Ok);
            sim.Tick();
            Assert.Equal("gate", sim.State.Tutorial.Id);
            Assert.True(sim.Apply(new DebugGive("wood", 900)).Ok);
            var wall = WallSomewhere(sim, "palisade", 6);
            G.Run(sim, 20 * 10);
            var made = sim.Apply(new MakeGate(wall.Id));
            Assert.True(made.Ok, "make gate: " + made);
            for (int t = 0; t < 20 * 15 && sim.State.Tutorial.Id == "gate"; t++) sim.Tick();
            Assert.NotEqual("gate", sim.State.Tutorial.Id);
        }
    }
}
