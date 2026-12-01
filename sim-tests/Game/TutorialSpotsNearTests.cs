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
    /// 1 Dec (his words: "the first lumberjack should be more to the right, not so close from the main. More to the right closer to the cluster
    /// of trees so that the belt we build is long and nice"): a step's "spotsNear" names a place, and its gold spots are the good ones nearest
    /// that place instead of the fire.
    /// </summary>
    public class TutorialSpotsNearTests
    {
        readonly ITestOutputHelper output;
        public TutorialSpotsNearTests(ITestOutputHelper o) { output = o; }

        const string Game = @"{
  ""start"": ""t"",
  ""games"": [
    {
      ""id"": ""t"", ""name"": ""Spots"", ""map"": ""first"", ""ring"": 0, ""sightTiles"": 40, ""startPile"": {""wood"": 100},
      ""rules"": {""coreCanDie"": false},
      ""places"": {""far"": {""pos"": [FARX, FARY]}},
      ""steps"": [
        {""id"": ""camp"", ""allow"": [""bar:lumber_camp"", ""place:lumber_camp""], ""text"": ""Build a camp."", ""spots"": ""lumber_camp"" NEAR,
         ""pass"": {""trigger"": ""buildingPlaced"", ""kind"": ""lumber_camp"", ""count"": 5}}
      ]
    }
  ]
}";

        static (Hollowtide.Game.Sim sim, Vec2 far) Start(bool near)
        {
            var c = G.Content();
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            // The far place: the nearest wood node over 12 m from the fire, so the spots near it differ from the fire's.
            var fire = map.Hearthfire; Vec2 far = fire; float best = float.MaxValue;
            var probe = Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options());
            for (int i = 0; i < probe.World.Nodes.High; i++)
            {
                if (!probe.World.Nodes.IsAlive(i)) continue;
                var p = probe.World.Nodes.items[i].Pos; float d = Vec2.Dist(p, fire);
                if (d > 12f && d < best) { best = d; far = p; }
            }
            float tile = GameContent.TileSize;
            c.Tutorial = JObject.Parse(Game.Replace("FARX", (far.x / tile).ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace("FARY", (far.y / tile).ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace(" NEAR", near ? @", ""spotsNear"": ""far""" : ""));
            var sim = Hollowtide.Game.Sim.Create(map, c, 3, TestGame.Options(so => { so.Tutorial = true; so.GuidedGame = 0; }));
            for (int t = 0; t < 5; t++) sim.Tick();
            return (sim, far);
        }

        [Fact]
        public void A_step_with_spotsNear_offers_the_spots_nearest_that_place()
        {
            var (plain, far) = Start(near: false);
            var (pulled, _) = Start(near: true);
            Assert.NotEmpty(plain.State.Tutorial.Spots);
            Assert.NotEmpty(pulled.State.Tutorial.Spots);
            float before = Vec2.Dist(plain.State.Tutorial.Spots[0], far), after = Vec2.Dist(pulled.State.Tutorial.Spots[0], far);
            output.WriteLine($"far place {far.x:0.#} {far.y:0.#}: first spot {before:0.#} m from it by the fire's rule, {after:0.#} m with spotsNear");
            Assert.True(after < before, "the first spot did not move towards the place");
        }
    }
}
