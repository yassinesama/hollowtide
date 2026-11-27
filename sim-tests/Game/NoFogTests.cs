#nullable enable
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-365 (his word, 27 Nov: "There shouldn't be any fog anymore"): a fresh game, with no option to lift the fog, shows the whole map
    /// from the first tick: a spot far from the fire takes a building (never "out_of_fog"), the picture calls every spot seen and in sight,
    /// and every rift and ruin is known.
    /// </summary>
    public class NoFogTests
    {
        readonly ITestOutputHelper output;
        public NoFogTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void A_fresh_map_has_no_fog_the_whole_map_is_shown_and_a_far_spot_takes_a_building()
        {
            var sim = G.New();
            var far = new Vec2(80, 0);   // far past the fire's old circle of sight: fog until FTT-365
            var r = sim.Check(new PlaceBuilding("arrow_tower", far, 0));
            output.WriteLine($"a tower at {far}: {r}");
            Assert.NotEqual("out_of_fog", r.Reason);

            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            foreach (var p in new[] { new Vec2(0, 0), new Vec2(88, 6), new Vec2(-90, 70), far })
            {
                output.WriteLine($"{p}: known {snap.Known(p.x, p.y)}, in sight {snap.Visible(p.x, p.y)}");
                Assert.True(snap.Known(p.x, p.y));
                Assert.True(snap.Visible(p.x, p.y));
            }
            Assert.All(sim.State.Rifts, rift => Assert.True(rift.Known));
            Assert.All(sim.State.Ruins, ruin => Assert.True(ruin.Known));
        }
    }
}
