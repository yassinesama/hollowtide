#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-097, rules 127 (his words: "I dont like the mesh that are kind of oblique, because we should never be able to build on
    /// them"): a building whose footprint covers a sloped ramp tile is refused, reason "slope", placed or moved, on every map and for every
    /// kind; the stone slope extra of rules 92 is gone. Before rules 127 the same spot took the building at a price.
    /// </summary>
    public class SlopeRefuseTests
    {
        readonly ITestOutputHelper output;
        public SlopeRefuseTests(ITestOutputHelper o) { output = o; }

        public static IEnumerable<object[]> Maps() => RampBuildTests.Maps();

        static Hollowtide.Game.Sim Make(string file, int rules) => Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(G.RealContent()), 1,
            new SimOptions { IgnoreFog = true, StartLevel = 9, Rules = rules });

        static bool CoversSlope(World w, int kind, Vec2 pos) => w.FootprintOnSlope(kind, pos);

        [Theory]
        [MemberData(nameof(Maps))]
        public void No_building_of_any_kind_stands_on_a_sloped_tile(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var now = Make(file, World.RulesNow);
            var before = Make(file, World.RulesNoSlope - 1);
            var w = now.World;
            var g = w.Grid;
            var t = w.Tables;
            Assert.True(World.RulesNow >= World.RulesNoSlope);
            int sloped = 0, checkedSpots = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!g.Sloped(c)) continue;
                sloped++;
                for (int kind = 0; kind < t.Buildings.Count; kind++)
                {
                    var k = t.Buildings[kind];
                    if (kind == now.Content.HearthfireKind || k.Size <= 0) continue;
                    var spot = now.SnapBuilding(g.CellCentre(c), (int)System.Math.Round(k.Size));
                    if (!CoversSlope(w, kind, spot)) continue;
                    if (before.World.CheckBuilding(kind, spot, out _) != null) continue;   // refused for another reason already: not the slope's doing
                    checkedSpots++;
                    string? why = w.CheckBuilding(kind, spot, out _);
                    Assert.True(why == World.SlopeReason, $"{mapFile}: {k.Name} at ({spot.x}, {spot.y}) over a sloped tile: '{why}', want {World.SlopeReason}");
                    Assert.True(w.SlopeExtra(kind, spot).IsFree, $"{mapFile}: {k.Name} still has a slope price");
                }
            }
            output.WriteLine($"{mapFile}: {sloped} sloped tiles, {checkedSpots} spots that took a building before rules {World.RulesNoSlope}, all refused now");
            if (sloped > 0) Assert.True(checkedSpots > 0, $"{mapFile}: no spot checked");
        }

        /// <summary>The player's orders say it too: placing on a slope and moving a finished building onto one are refused with "slope".</summary>
        [Fact]
        public void Placing_and_moving_onto_a_slope_are_refused_on_the_abbey()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var sim = Make(file, World.RulesNow);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            var w = sim.World;
            var g = w.Grid;
            var kk = w.Tables.Buildings.First(b => b.Name == "storehouse");
            int kind = w.Tables.FindBuilding(kk.Name);
            Vec2? slope = null, flat = null;
            var before = Make(file, World.RulesNoSlope - 1);
            foreach (var item in before.World.Tables.Items.Names) before.Apply(new DebugGive(item, 5000));
            for (int c = 0; c < g.CellCount && (slope == null || flat == null); c++)
            {
                var at = sim.SnapBuilding(g.CellCentre(c), (int)System.Math.Round(kk.Size));
                if (!sim.State.InBuildCircle(at)) continue;
                if (CoversSlope(w, kind, at)) { if (before.Check(new PlaceBuilding(kk.Name, at, 0) { ByPlayer = true }).Ok) slope ??= at; }
                else if (!w.FootprintOnRamp(kind, at) && sim.Check(new PlaceBuilding(kk.Name, at, 0) { ByPlayer = true }).Ok) flat ??= at;
            }
            Assert.True(slope.HasValue && flat.HasValue, "no sloped spot that took a storehouse before, or no flat spot, in the build circle");
            var p = sim.Check(new PlaceBuilding(kk.Name, slope!.Value, 0) { ByPlayer = true });
            Assert.True(!p.Ok && p.Reason == World.SlopeReason, $"placing on a slope: '{p.Reason}'");
            var f = sim.Apply(new PlaceBuilding(kk.Name, flat!.Value, 0) { ByPlayer = true });
            Assert.True(f.Ok, $"placing on flat ground: {f.Reason}");
            for (int s = 0; s < 20 * 120 && w.OnSite(f.Id); s++) sim.Tick();
            var m = sim.Check(new MoveBuilding(f.Id, slope.Value, 0));
            Assert.True(!m.Ok && m.Reason == World.SlopeReason, $"moving onto a slope: '{m.Reason}'");
        }
    }
}
