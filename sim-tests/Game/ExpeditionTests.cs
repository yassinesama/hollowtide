using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class ExpeditionTests
    {
        readonly Xunit.Abstractions.ITestOutputHelper output;
        public ExpeditionTests(Xunit.Abstractions.ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void A_closed_rift_sends_no_more_waves()
        {
            var sim = G.New();
            var west = sim.State.Rifts[0];
            sim.CloseRift(0);                                                           // 10 Nov: no warden in content; the rule itself stays
            G.Run(sim, 2);
            Assert.False(west.Open);
            sim.Apply(new DebugSetPhase("Night"));
            var ev = G.Run(sim, 2);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.WaveStarted && e.Id == west.Id);
            Assert.Contains(ev, e => e.Type == (int)EventType.WaveStarted && e.Id == sim.State.Rifts[1].Id);
        }
    }

    public class OutpostTests
    {
        [Fact]
        public void An_outpost_lights_its_circle_and_shows_the_rift_wave_at_dusk()
        {
            var sim = G.New();
            // Night 1 is always shown (JOURNEYS 2026-11-04); the outpost rule starts with night 2.
            sim.Apply(new DebugSetPhase("Night"));
            sim.Apply(new DebugSkipNight());
            G.Run(sim, 2);
            Assert.Equal(2, sim.State.Clock.Day);
            var east = sim.State.Rifts[1];
            sim.Apply(new DebugGive("wood", 100));
            sim.Apply(new DebugGive("stone", 100));
            sim.Apply(new DebugGive("plank", 100));
            sim.Apply(new DebugGive("block", 100));
            var spot = east.Pos + new Vec2(-10, 0);
            Assert.Equal("out_of_fog", sim.Check(new PlaceBuilding("outpost", spot, 0)).Reason);
            sim.Apply(new DebugRevealAll(true));
            var r = sim.Apply(new PlaceBuilding("outpost", spot, 0));
            Assert.True(r.Ok, r.ToString());
            sim.Apply(new DebugRevealAll(false));
            Assert.True(sim.State.Fog.IsRevealed(spot + new Vec2(-12, 0)), "the outpost lights a circle round itself");
            Assert.True(sim.State.Fog.IsRevealed(east.Pos));

            sim.Apply(new DebugSetPhase("Dusk"));
            var ev = G.Run(sim, 2);
            Assert.True(east.Visible);
            Assert.Contains(ev, e => e.Type == (int)EventType.WavePreview && e.Id == east.Id);
            // The preview is exactly tonight's wave for that rift (whatever the numbers in waves.json are today).
            var expected = new System.Collections.Generic.List<WaveEntry>();
            sim.WaveFor(sim.State.Clock.Day, expected, out _, out _);
            Assert.True(expected.Sum(w => w.Count) > 0);
            Assert.Equal(expected.Select(w => (w.Enemy, w.Count)), east.NextWave.Select(w => (w.Enemy, w.Count)));
            Assert.False(sim.State.Rifts[0].Visible, "nobody watches the west rift");
            Assert.Empty(sim.State.Rifts[0].NextWave);
        }

        [Fact]
        public void On_a_map_with_rifts_always_visible_every_rift_shows_its_wave_at_dusk_without_an_outpost()
        {
            var map = G.Map();
            map.RiftsAlwaysVisible = true;
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1);
            sim.Apply(new DebugSetPhase("Dusk"));
            var ev = G.Run(sim, 2);
            Assert.All(sim.State.Rifts, r => Assert.True(r.Visible));
            Assert.All(sim.State.Rifts, r => Assert.NotEmpty(r.NextWave));
            Assert.Equal(sim.State.Rifts.Count, ev.Count(e => e.Type == (int)EventType.WavePreview));
            // The field is read from the map file, and ring patches may set it.
            var json = System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json"));
            var j = Newtonsoft.Json.Linq.JObject.Parse(json);
            j["riftsAlwaysVisible"] = true;
            Assert.True(MapData.FromJson(j.ToString(), "maps/first").RiftsAlwaysVisible);
        }

        [Fact]
        public void An_outpost_is_a_storehouse_too()
        {
            var sim = G.New();
            sim.Apply(new DebugGive("wood", 100));
            sim.Apply(new DebugGive("stone", 100));
            sim.Apply(new DebugGive("plank", 100));
            sim.Apply(new DebugGive("block", 100));
            var r = sim.Apply(new PlaceBuilding("outpost", new Vec2(-2, -8), 0)); // clear of the south west grove
            Assert.True(r.Ok, r.ToString());
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_n")));
            G.Run(sim, 20 * 14);
            int wood = sim.State.Pile["wood"];
            Assert.True(sim.Apply(new HeroUnload(r.Id)).Ok);
            G.Run(sim, 20 * 8);
            Assert.Equal(wood + 10, sim.State.Pile["wood"]);
            Assert.True(sim.Apply(new HeroLoad(r.Id, "wood")).Ok);
        }
    }
}
