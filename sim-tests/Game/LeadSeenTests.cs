using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 19 Nov night, rules 91 (him, on the Range: "it seems to aim at where the monster wants to go but if he is blocked by a wall, it seems to be
    // wrong"): a leading shot aims from what its target really does, and never past a wall it cannot cross.
    public class LeadSeenTests
    {
        readonly ITestOutputHelper output;
        public LeadSeenTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Range(int rules, string enemy, bool wall)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": [{""id"": ""lane"", ""enemy"": """ + enemy + @""", ""count"": 3, ""everySeconds"": 60, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 3}],
                ""endlessPile"": true, ""noNight"": true, ""noLose"": true, ""buildAnywhere"": true, ""endlessAmmo"": true, ""wallsHold"": true}");
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), G.Content(), 1, TestGame.Options(so => so.Rules = rules));
            if (wall) Assert.True(sim.Apply(new PlaceWall(new Vec2(-8, 14), new Vec2(-8, 26), "palisade")).Ok);
            return sim;
        }

        [Theory]
        [InlineData(World.RulesLeadSeen - 1, "volley_tower")]
        [InlineData(World.RulesLeadSeen, "volley_tower")]
        [InlineData(World.RulesLeadSeen - 1, "catapult")]
        [InlineData(World.RulesLeadSeen, "catapult")]
        public void A_walker_held_at_a_wall_is_hit_on_its_side_of_the_wall(int rules, string tower)
        {
            var sim = Range(rules, "runner", wall: true);   // fast: the old aim lands far past the wall
            G.Run(sim, 20 * 14);   // they walk up to the wall and stand there, then the tower goes up
            var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(tower)];
            var at = tower == "volley_tower" ? new Vec2(-13, 13) : new Vec2(-16, 9);   // inside its reach of the wall's west face
            var r = sim.Apply(new PlaceBuilding(tower, sim.SnapBuilding(at, (int)System.Math.Round(k.Size)), 0));
            Assert.True(r.Ok, r.ToString());
            int west = 0, east = 0; float dmg = 0;
            for (int t = 0; t < 20 * 25; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.ShotLanding && e.Id == r.Id) { if (e.Pos.x < -8f) west++; else east++; }
                    if (e.Type == CoreEvents.Hit && e.Other == r.Id) dmg += e.Amount;
                }
            output.WriteLine($"rules {rules} {tower}: {west} landed on their side, {east} past the wall, {dmg:0} damage");
            if (rules < World.RulesLeadSeen) Assert.True(east > 0, "none past the wall before either: the test proves nothing");
            else { Assert.Equal(0, east); Assert.True(west > 0 && dmg > 0, "it never hit the held walkers"); }
        }

        [Fact]
        public void A_walker_in_free_run_is_still_led()
        {
            var sim = Range(World.RulesLeadSeen, "runner", wall: false);
            var r = sim.Apply(new PlaceBuilding("catapult", sim.SnapBuilding(new Vec2(-4, 6), 3), 0));
            Assert.True(r.Ok, r.ToString());
            int led = 0, shots = 0; float dmg = 0;
            for (int t = 0; t < 20 * 15; t++)
            {
                var evs = sim.Tick().ToArray();
                foreach (var e in evs)
                {
                    if (e.Type == CoreEvents.ShotFired && e.Id == r.Id && sim.World.Enemies.TryResolve(e.Other, out int es))
                    {
                        shots++;
                        float x = sim.World.Enemies.x[es];
                        if (evs.Any(l => l.Type == CoreEvents.ShotLanding && l.Id == r.Id && l.Pos.x > x + 1f)) led++;
                    }
                    if (e.Type == CoreEvents.Hit && e.Other == r.Id) dmg += e.Amount;
                }
            }
            output.WriteLine($"{shots} rocks, {led} aimed ahead of the runner, {dmg:0} damage");
            Assert.True(led > 0, "never aimed ahead");
            Assert.True(dmg > 0);
        }
    }
}
