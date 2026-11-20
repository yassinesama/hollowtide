using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Bridge;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope, at a price). On every playable map (the frozen
    /// content's maps but the test-* and design files), on every ramp tile: where a belt tile can go (open ground, nothing on it) a building
    /// of one tile is accepted too (but in a map's belt only zone, which keeps its own rule), and its price is the slope price (1 plus the content's surcharge, 20 percent); its floor, MapView.HeightUnder,
    /// is the highest ground under its footprint; and a belt tile there gets the same answer as before rules 92. On one ramp tile in the build
    /// circle, the whole placing check says OnSlope and asks the slope price, each material rounded up.
    /// </summary>
    public class RampBuildTests
    {
        readonly ITestOutputHelper output;
        public RampBuildTests(ITestOutputHelper output) { this.output = output; }

        public static IEnumerable<object[]> Maps()
        {
            foreach (var f in Directory.GetFiles(Path.Combine(Fixtures.ContentDir, "maps"), "*.json").OrderBy(f => f))
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("test-") || name.EndsWith("-design.json")) continue;
                yield return new object[] { name };
            }
        }

        [Theory]
        [MemberData(nameof(Maps))]
        public void A_building_stands_on_a_ramp_at_the_slope_price_on_its_highest_corner(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var map = MapData.FromFile(file);
            var content = GameContent.Build(G.RealContent());
            var sim = Hollowtide.Game.Sim.Create(map, content, 1, new SimOptions { IgnoreFog = true, StartLevel = 9 });   // every kind open
            var before = Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true, Rules = World.RulesRampBuild - 1 });
            var w = sim.World;
            var g = w.Grid;
            Assert.Equal(World.RulesNow, w.Rules);
            Assert.Equal(World.RulesRampBuild - 1, before.World.Rules);
            var view = new MapView();
            MapFill.Fill(view, sim, map, File.ReadAllText(file));
            // The smallest plain building: no node, no store beside it, not a junction (laid in a belt line), not a pier.
            int kind = -1;
            for (int k = 0; k < w.Tables.Buildings.Count; k++)
            {
                var bk = w.Tables.Buildings[k];
                if (k == content.HearthfireKind || bk.Role == BuildingRole.Extractor || bk.Role == BuildingRole.Merge || bk.Role == BuildingRole.Unloader || bk.ShorePlacement || bk.Size <= 0) continue;
                if (kind < 0 || bk.Size < w.Tables.Buildings[kind].Size) kind = k;
            }
            Assert.True(kind >= 0, "no plain building kind");
            var kk = w.Tables.Buildings[kind];
            float slope = 1f + content.RampSurchargePct / 100f;
            Assert.Equal(1.2f, slope, 3);

            int ramps = 0, open = 0, placed = 0, beltOnly = 0;
            int checkedInCircle = -1;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!g.ramp[c]) continue;
                ramps++;
                var at = g.CellCentre(c);
                string belt = w.CheckBeltTile(c);
                Assert.Equal(before.World.CheckBeltTile(c), belt);   // belts unchanged
                if (belt != null) continue;
                open++;
                string why = w.CheckBuilding(kind, at, out _);
                if (why == World.BeltOnlyReason) { beltOnly++; continue; }   // the map's belt only zones keep their own rule, ramp or not
                Assert.True(why == null, $"{mapFile}: {kk.Name} refused '{why}' on the open ramp tile at ({at.x}, {at.y})");
                placed++;
                Assert.Equal(slope, sim.PriceScale(kind, at), 3);
                // Its floor: the highest ground under its footprint, at least as high as each of its corners, and as high as one of them.
                float half = kk.Size * 0.5f, floor = view.HeightUnder(at.x, at.y, half);
                float r = half * 0.95f, highest = view.HeightAt(at.x, at.y);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        highest = Math.Max(highest, view.HeightAt(at.x + i * r, at.y + j * r));
                Assert.Equal(highest, floor, 4);
                if (checkedInCircle < 0 && sim.State.InBuildCircle(at)) checkedInCircle = c;   // a tile that took one
            }
            output.WriteLine($"{mapFile}: {ramps} ramp tiles, {open} open, {placed} take a {kk.Name}, {beltOnly} in a belt only zone; whole check on tile {checkedInCircle}");
            if (ramps == 0) return;
            Assert.True(open > 0, $"{mapFile}: no open ramp tile");
            Assert.True(placed > 0, $"{mapFile}: no ramp tile took a building");

            // The whole placing check on a ramp tile in the build circle: OnSlope, and the price asked is the slope price, each material rounded up.
            if (checkedInCircle < 0) return;
            foreach (var item in w.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            var spot = g.CellCentre(checkedInCircle);
            var res = sim.Check(new PlaceBuilding(kk.Name, spot, 0) { ByPlayer = true });
            Assert.True(res.Ok, $"{mapFile}: the placing check refused '{res.Reason}' at ({spot.x}, {spot.y})");
            Assert.True(res.OnSlope, $"{mapFile}: OnSlope not set on a ramp tile");
            int total = res.Pays.Values.Sum(), want = 0;
            for (int i = 0; i < kk.Cost.Items.Length; i++) want += (int)Math.Ceiling(kk.Cost.Counts[i] * slope - 1e-4);
            Assert.Equal(want, total);
        }
    }
}
