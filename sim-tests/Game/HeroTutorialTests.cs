using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 16 Nov, content's hero tutorial (T0, T1): steps that pass on the hero's weapon, his recall, calling and releasing units, a focus, and walls
    /// let through by kind; a step met before the player did anything says so.
    /// </summary>
    public class HeroTutorialTests
    {
        const string Json = @"{""games"": [{
  ""name"": ""Hero"", ""map"": ""first"", ""ring"": 2, ""startPile"": {""wood"": 400}, ""rules"": {""coreCanDie"": false}, ""stepShowSeconds"": 0,
  ""places"": {""post"": {""pos"": [8, -8], ""radius"": 3}},
  ""steps"": [
    {""id"": ""sword"", ""allow"": [""hero:weapon""], ""pass"": {""trigger"": ""heroWeapon"", ""weapon"": ""sword""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""recall"", ""allow"": [""hero:recall"", ""hero:move""], ""pass"": {""trigger"": ""heroRecalled""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""call"", ""allow"": [""units:call""], ""pass"": {""trigger"": ""unitsCalled""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""release"", ""allow"": [""units:release""], ""pass"": {""trigger"": ""unitsReleased""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""focus"", ""allow"": [""focus""], ""pass"": {""trigger"": ""focusSet"", ""focus"": ""flyers""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""move"", ""allow"": [""unit:move""], ""helper"": {""kind"": ""arrowToUnit"", ""unit"": ""archer""}, ""pass"": {""trigger"": ""unitNear"", ""kind"": ""archer"", ""place"": ""post""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""wall"", ""allow"": [""wall:palisade""], ""pass"": {""trigger"": ""wallEdges"", ""kind"": ""palisade"", ""count"": 3}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""met"", ""allow"": [""none""], ""pass"": {""trigger"": ""wallEdges"", ""kind"": ""palisade"", ""count"": 3}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""mend"", ""allow"": [""wall:repair""], ""pass"": {""trigger"": ""wallMended""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";

        static void Run(Hollowtide.Game.Sim sim, int ticks) { for (int t = 0; t < ticks; t++) sim.Tick(); }

        [Fact]
        public void Each_hero_step_passes_on_the_players_own_command_and_a_step_already_met_says_so()
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, new SimOptions { Tutorial = true, IgnoreFog = true, CrowdSpacingScale = 1f });
            var v = sim.State.Tutorial;
            Run(sim, 3);
            Assert.Equal("sword", v.Id);
            Assert.False(v.MetAtStart);                                                       // the hero holds his bow: not met until he switches
            Assert.Equal("guided_step", sim.Apply(new RecallHero()).Reason);                  // not allowed on this step
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            Run(sim, 3);
            Assert.Equal("recall", v.Id);
            Assert.True(sim.Apply(new RecallHero()).Ok);
            Run(sim, 3);
            Assert.Equal("call", v.Id);
            var spawn = sim.Apply(new DebugSpawnUnit("archer", new Vec2(4, -4), 2));
            Assert.True(spawn.Ok, spawn.ToString());
            var archers = Enumerable.Range(0, sim.World.Units.High).Where(s => sim.World.Units.IsAlive(s) && sim.World.Units.IdOf(s) != sim.State.Hero.Id).Select(s => sim.World.Units.IdOf(s)).ToList();
            Assert.True(sim.Apply(new HeroCallUnits(30f)).Ok);
            Run(sim, 3);
            Assert.Equal("release", v.Id);
            Assert.True(sim.Apply(new HeroReleaseUnits()).Ok);
            Run(sim, 3);
            Assert.Equal("focus", v.Id);
            Assert.True(sim.Apply(new SetFocus(archers, "boss")).Ok);
            Run(sim, 3);
            Assert.Equal("focus", v.Id);                                                      // not the focus asked
            Assert.True(sim.Apply(new SetFocus(archers, "flyers")).Ok);
            Run(sim, 3);
            Assert.Equal("move", v.Id);                                                       // 16 Nov: the mage step, an archer here
            Assert.True(v.HasSpot, "the arrow points at an archer");
            Assert.True(archers.Any(id => sim.World.Units.TryResolve(id, out int us) && Vec2.Dist(new Vec2(sim.World.Units.x[us], sim.World.Units.y[us]), v.Spot) < 0.01f));
            Assert.True(sim.Apply(new MoveUnits(archers, new Vec2(8, -8))).Ok);
            for (int t = 0; t < 20 * 20 && v.Id == "move"; t++) sim.Tick();
            Run(sim, 3);
            Assert.Equal("wall", v.Id);
            Assert.Equal("guided_step", sim.Apply(new PlaceWall(new Vec2(-3, 6), new Vec2(0, 6), "stone")).Reason);   // only the wooden wall is let through
            var wall = sim.Apply(new PlaceWall(new Vec2(-3, 6), new Vec2(0, 6), "palisade"));
            Assert.True(wall.Ok, wall.ToString());
            int hurt = -1;
            for (int s = 0; s < sim.World.Walls.High && hurt < 0; s++) if (sim.World.Walls.IsAlive(s)) { sim.World.Walls.items[s].Hp *= 0.5f; hurt = sim.World.Walls.items[s].Id; }
            Assert.Equal("guided_step", sim.Apply(new RepairWall(hurt)).Reason);              // 17 Nov: not on a step without "wall:repair"
            bool said = false, sawMet = false;                                                // "met" asks the same count as "wall": met at once
            for (int t = 0; t < 10; t++) { foreach (var e in sim.Tick()) said |= e.Type == (int)EventType.TutorialStepMetAtStart; sawMet |= v.Id == "met"; }
            Assert.True(sawMet);
            Assert.True(said, "the step met before the player did anything says so");
            for (int t = 0; t < 20 * 5 && v.Id != "mend"; t++) sim.Tick();
            Assert.Equal("mend", v.Id);                                                       // a hurt wall: not met at once
            var mend = sim.Apply(new RepairWall(hurt));                                        // 17 Nov, content's repair step: "wall:repair" lets the Y tool through
            Assert.True(mend.Ok, mend.ToString());
            Run(sim, 5);
            Assert.Equal("end", v.Id);
        }

        const string DawnJson = @"{""games"": [{
  ""name"": ""Dawn"", ""map"": ""first"", ""ring"": 2, ""startPile"": {""wood"": 400}, ""rules"": {""coreCanDie"": false}, ""stepShowSeconds"": 0, ""clock"": {""dawnSeconds"": 3},
  ""steps"": [
    {""id"": ""wall"", ""allow"": [""wall:palisade""], ""pass"": {""trigger"": ""wallEdges"", ""kind"": ""palisade"", ""count"": 3}, ""then"": {""do"": ""dawn""}, ""doneSeconds"": 0},
    {""id"": ""mend"", ""allow"": [""wall:repair""], ""pass"": {""trigger"": ""wallMended""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";

        [Fact]
        public void A_wall_mended_during_the_dawn_wait_is_the_players_doing_not_met_at_start()
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(DawnJson);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, new SimOptions { Tutorial = true, IgnoreFog = true, CrowdSpacingScale = 1f });
            var v = sim.State.Tutorial;
            Run(sim, 3);
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-3, 6), new Vec2(0, 6), "palisade")).Ok);
            for (int t = 0; t < 20 * 5 && v.Id != "mend"; t++) sim.Tick();
            Assert.Equal("mend", v.Id);
            int hurt = -1;
            for (int s = 0; s < sim.World.Walls.High && hurt < 0; s++) if (sim.World.Walls.IsAlive(s)) { sim.World.Walls.items[s].Hp *= 0.5f; hurt = sim.World.Walls.items[s].Id; }
            bool said = false;
            foreach (var e in sim.Tick()) said |= e.Type == (int)EventType.TutorialStepMetAtStart;
            var mend = sim.Apply(new RepairWall(hurt));                                        // inside the 3 s dawn wait, as ui's bench does
            Assert.True(mend.Ok, mend.ToString());
            for (int t = 0; t < 20 * 6 && v.Id == "mend"; t++) { foreach (var e in sim.Tick()) said |= e.Type == (int)EventType.TutorialStepMetAtStart; if (v.Id == "mend") Assert.False(v.MetAtStart); }
            Assert.Equal("end", v.Id);
            Assert.False(said, "the mend was the player's");
        }
    }
}
