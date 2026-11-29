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
    /// kind; the stone slope extra of rules 92 is gone. Before rules 127 the same spot took the building at a price. That was a misreading of
    /// his words (they were about the steep cliff faces): rules 130 brings the price back (RampBuildTests), so the refusal tests here play
    /// the last level that refused (Refusing). A footprint astride a cliff edge is refused at every level.
    /// </summary>
    public class SlopeRefuseTests
    {
        readonly ITestOutputHelper output;
        public SlopeRefuseTests(ITestOutputHelper o) { output = o; }

        public static IEnumerable<object[]> Maps() => RampBuildTests.Maps();

        static Hollowtide.Game.Sim Make(string file, int rules) => Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(G.RealContent()), 1,
            TestGame.Options(so => { so.StartLevel = 9; so.Rules = rules; }));

        static bool CoversSlope(World w, int kind, Vec2 pos) => w.FootprintOnSlope(kind, pos);

        /// <summary>The test map with one plateau and one ramp up it (x -3 to 3 at y 0), for the cases that need a ramp no player builds on.</summary>
        const string RampMap = "test-cliff-ramp.json";

        /// <summary>The last rules level that refused a building on a sloped tile.</summary>
        const int Refusing = World.RulesSlopePrice - 1;

        [Theory]
        [MemberData(nameof(Maps))]
        public void No_building_of_any_kind_stands_on_a_sloped_tile(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var now = Make(file, Refusing);
            var before = Make(file, World.RulesNoSlope - 1);
            var w = now.World;
            var g = w.Grid;
            var t = w.Tables;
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
                    if (k.Role == BuildingRole.Merge) { Assert.True(why != World.SlopeReason, $"{mapFile}: belt piece {k.Name} refused on a slope (rules {World.RulesRampPieces})"); continue; }
                    Assert.True(why == World.SlopeReason, $"{mapFile}: {k.Name} at ({spot.x}, {spot.y}) over a sloped tile: '{why}', want {World.SlopeReason}");
                    Assert.True(w.SlopeExtra(kind, spot).IsFree, $"{mapFile}: {k.Name} still has a slope price");
                }
            }
            output.WriteLine($"{mapFile}: {sloped} sloped tiles, {checkedSpots} spots that took a building before rules {World.RulesNoSlope}, all refused now");
            if (sloped > 0) Assert.True(checkedSpots > 0, $"{mapFile}: no spot checked");
        }

        /// <summary>
        /// 26 Nov, FTT junction-on-ramp, rules 128 (the lead's call: only buildings refuse a slope; he dropped junctions on his ramp belts
        /// three times on 25 Nov): a junction dropped on a belt over a sloped tile goes in; under rules 127 the same drop said "slope".
        /// </summary>
        // 29 Nov (FTT-513): the belt is laid by the test up test-cliff-ramp's ramp, so the case no longer rests on where the abbey's start
        // belt happens to run (his start turret moved and its belt left the slope).
        [Fact]
        public void A_junction_on_a_sloped_belt_goes_in()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", RampMap);
            var now = Make(file, World.RulesNow);
            var before = Make(file, World.RulesRampPieces - 1);
            foreach (var s in new[] { now, before })
            {
                foreach (var item in s.World.Tables.Items.Names) s.Apply(new DebugGive(item, 5000));
                Assert.True(s.Apply(new DebugBuildRadius(0)).Ok);
                var belt = s.Apply(new PlaceBelt(new List<Vec2> { new Vec2(0.5f, -8.5f), new Vec2(0.5f, 8.5f) }));   // straight up the ramp
                Assert.True(belt.Ok, $"belt up the ramp: {belt}");
            }
            var g = now.World.Grid;
            int tried = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!g.Sloped(c) || now.World.TileOut(c) < 0) continue;
                var at = g.CellCentre(c);
                var old = before.Check(new PlaceBuilding("belt_junction", at, 0) { ByPlayer = true });
                if (old.Ok || old.Reason != World.SlopeReason) continue;   // only the drops the slope alone refused
                tried++;
                var p = now.Check(new PlaceBuilding("belt_junction", at, 0) { ByPlayer = true });
                Assert.True(p.Ok, $"junction on the sloped belt at ({at.x}, {at.y}): '{p.Reason}'");
                Assert.True(now.World.SlopeExtra(now.World.Tables.FindBuilding("belt_junction"), at).IsFree, "a belt piece pays no slope price (rules 130)");
            }
            output.WriteLine($"{RampMap}: {tried} sloped belt tiles refused a junction under rules {World.RulesRampPieces - 1}, all take one now");
            Assert.True(tried > 0, "no sloped belt tile on the belt up the ramp");
        }

        /// <summary>
        /// 26 Nov, FTT ramp-top-level, rules 129 (Codex, build 6 review): the row a ramp marks past its top line stands at the plateau's
        /// height (rise 1) but keeps its uphill way, so rules 127 called it sloped. A building over such level tiles only goes in now;
        /// over a leaning tile it is still refused.
        /// </summary>
        [Theory]
        [InlineData(RampMap)]   // 29 Nov (FTT-513): was the abbey, whose ramp top his start turret now stands on
        [InlineData("valley.json")]
        public void A_level_tile_at_a_ramp_top_takes_a_building(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var now = Make(file, Refusing);
            var before = Make(file, World.RulesRampTopFlat - 1);
            var w = now.World;
            var g = w.Grid;
            int tops = 0, level = 0, leaning = 0, goesIn = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!g.Sloped(c)) continue;
                bool top = g.RampRise[c] >= 1f;
                if (top) tops++;
                for (int kind = 0; kind < w.Tables.Buildings.Count; kind++)
                {
                    var k = w.Tables.Buildings[kind];
                    if (kind == now.Content.HearthfireKind || k.Size <= 0 || k.Role == BuildingRole.Merge) continue;
                    var spot = now.SnapBuilding(g.CellCentre(c), (int)System.Math.Round(k.Size));
                    if (before.World.CheckBuilding(kind, spot, out _) != World.SlopeReason) continue;   // the slope was its only refusal
                    string? why = w.CheckBuilding(kind, spot, out _);
                    // Over a leaning tile: still refused (a rock tile met first in the same footprint may give its own reason now).
                    if (CoversSlope(w, kind, spot)) { leaning++; Assert.True(why != null, $"{mapFile}: {k.Name} over a leaning tile at ({spot.x}, {spot.y}) goes in"); }
                    else { level++; Assert.True(why != World.SlopeReason, $"{mapFile}: {k.Name} over level ramp top tiles at ({spot.x}, {spot.y}) still refused as slope"); if (why == null) goesIn++; }
                }
            }
            output.WriteLine($"{mapFile}: {tops} level ramp top tiles; {level} spots over them only, {goesIn} now take a building; {leaning} over a leaning tile stay refused");
            Assert.True(tops > 0 && goesIn > 0, $"{mapFile}: tops {tops}, level spots {level}, going in {goesIn}");
        }

        /// <summary>The player's orders say it too: placing on a slope and moving a finished building onto one are refused with "slope".</summary>
        [Fact]
        public void Placing_and_moving_onto_a_slope_are_refused_on_the_abbey()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var sim = Make(file, Refusing);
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

        /// <summary>
        /// FTT slope-price-back, rules 130: the cliff faces stay refused. On every map, a footprint over two floors with no ramp tile under
        /// its lower part says "cliff" now as it did under rules 129, for every kind; the slope price changes nothing there.
        /// </summary>
        [Theory]
        [MemberData(nameof(Maps))]
        public void A_footprint_astride_a_cliff_is_still_refused(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var now = Make(file, World.RulesNow);
            var before = Make(file, Refusing);
            var g = now.World.Grid;
            int cliffs = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (g.ramp[c]) continue;
                for (int kind = 0; kind < now.World.Tables.Buildings.Count; kind++)
                {
                    var k = now.World.Tables.Buildings[kind];
                    if (kind == now.Content.HearthfireKind || k.Size <= 1) continue;
                    var spot = now.SnapBuilding(g.CellCentre(c), (int)System.Math.Round(k.Size));
                    if (before.World.CheckBuilding(kind, spot, out _) != "cliff") continue;
                    cliffs++;
                    // FTT-371: from rules 146 a camp or mine off its node is refused for that first (not_a_node); refused all the same
                    string? why = now.World.CheckBuilding(kind, spot, out _);
                    if (now.World.OnNodeNow(k) && why != "cliff") Assert.NotNull(why);
                    else Assert.Equal("cliff", why);
                }
            }
            output.WriteLine($"{mapFile}: {cliffs} spots astride a cliff, all still refused");
            if (mapFile == "abbey.json") Assert.True(cliffs > 0, "the abbey has plateaus: some spot must be astride a cliff");
        }
    }
}
