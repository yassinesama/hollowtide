using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// The guided wood game's repair step ("card:repair", passed when nothing is hurt) must let a hurt tower or building be mended with R, as it
    /// lets a wall. The gate once knew RepairWall only, so after a night that hurt a tower the step could never be passed (seeds 8 and 9 of the
    /// tutorial player stalled at step 15).
    /// </summary>
    public class GuidedRepairBuildingTests
    {
        const string Json = @"{""games"": [{
  ""name"": ""Repair"", ""map"": ""first"", ""ring"": 2, ""startPile"": {""wood"": 400}, ""rules"": {""coreCanDie"": false}, ""stepShowSeconds"": 0,
  ""steps"": [
    {""id"": ""tower"", ""allow"": [""place:arrow_tower""], ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""arrow_tower""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""wait"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""repair"", ""allow"": [""card:repair""], ""pass"": {""trigger"": ""nothingHurt""}, ""then"": {""do"": ""next""}, ""doneSeconds"": 0},
    {""id"": ""end"", ""allow"": [""none""], ""pass"": {""trigger"": ""buttonPressed""}, ""then"": {""do"": ""openRealGame""}}
  ]}]}";

        [Fact]
        public void The_repair_step_lets_a_hurt_tower_be_mended()
        {
            var c = G.Content();
            c.Tutorial = JObject.Parse(Json);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), c, 3, new SimOptions { Tutorial = true, IgnoreFog = true, CrowdSpacingScale = 1f });
            var v = sim.State.Tutorial;
            for (int t = 0; t < 3; t++) sim.Tick();
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire));
            var placed = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(6.5f, 6.5f), 0));
            Assert.True(placed.Ok, placed.ToString());
            for (int t = 0; t < 20 * 15 && v.Id != "wait"; t++) sim.Tick();
            Assert.Equal("wait", v.Id);
            Assert.True(sim.Apply(new TutorialButton("Next")).Ok);
            for (int t = 0; t < 20 * 3 && v.Id != "repair"; t++) sim.Tick();
            Assert.Equal("repair", v.Id);
            Assert.True(sim.World.Buildings.TryResolve(placed.Id, out int s));
            sim.World.Buildings.items[s].Hp = sim.World.Buildings.items[s].MaxHp * 0.5f;
            var mend = sim.Apply(new RepairBuilding(placed.Id));
            Assert.True(mend.Ok, mend.ToString());
        }
    }
}
