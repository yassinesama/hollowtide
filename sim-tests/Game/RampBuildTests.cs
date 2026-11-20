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
            float slope = 1f + w.Tables.RampSurchargePct / 100f;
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

        /// <summary>
        /// 20 Nov, rules 92, the slope price however a building gets there (shift-audit's ruling): on the abbey, placing on a ramp pays the
        /// slope price and taking it down gives it all back; a building moved from flat ground onto a ramp pays the difference and moved back
        /// gets it back; a ruin over a ramp is rebuilt at half the slope price; and the ruin cleared gives back half the slope price.
        /// </summary>
        [Fact]
        public void The_slope_price_is_paid_moving_in_and_rebuilding_and_given_back_taking_down()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var content = GameContent.Build(G.RealContent());
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), content, 1, new SimOptions { IgnoreFog = true, StartLevel = 9 });
            var w = sim.World;
            var g = w.Grid;
            foreach (var item in w.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            int kind = -1;
            for (int k = 0; k < w.Tables.Buildings.Count; k++)
            {
                var bk = w.Tables.Buildings[k];
                if (k == content.HearthfireKind || bk.Role == BuildingRole.Extractor || bk.Role == BuildingRole.Merge || bk.Role == BuildingRole.Unloader || bk.ShorePlacement || bk.Size <= 0) continue;
                if (kind < 0 || bk.Size < w.Tables.Buildings[kind].Size) kind = k;
            }
            var kk = w.Tables.Buildings[kind];
            float slope = 1f + w.Tables.RampSurchargePct / 100f;
            // A ramp tile and a flat tile beside the ramps, both in the build circle and open.
            Vec2? ramp = null, flat = null;
            for (int c = 0; c < g.CellCount && (ramp == null || flat == null); c++)
            {
                var at = g.CellCentre(c);
                if (!sim.State.InBuildCircle(at) || w.CheckBuilding(kind, at, out _) != null || !sim.Check(new PlaceBuilding(kk.Name, at, 0) { ByPlayer = true }).Ok) continue;
                if (g.ramp[c]) ramp ??= at;
                else if (w.SlopeScale(kind, at) == 1f) flat ??= at;
            }
            Assert.True(ramp.HasValue && flat.HasValue, "no open ramp tile or flat tile in the build circle");
            int[] Pile() => w.Pile.ToArray();
            int[] Price(float scale) { var p = new int[w.Pile.Length]; for (int i = 0; i < kk.Cost.Items.Length; i++) p[kk.Cost.Items[i]] += Cost.Charge(kk.Cost.Counts[i], scale); return p; }
            void Paid(int[] before, int[] price, string what) { var now = w.Pile; for (int i = 0; i < now.Length; i++) Assert.True(before[i] - now[i] == price[i], $"{what}: {w.Tables.Items[i]} paid {before[i] - now[i]}, want {price[i]}"); }
            int[] Back(int[] price) => price.Select(n => -n).ToArray();
            void Settle(int id) { for (int t = 0; t < 20 * 120 && w.OnSite(id); t++) sim.Tick(); Assert.False(w.OnSite(id), "still on its site"); }

            // Placed on the ramp: the slope price; taken down while still a frame: all of it back.
            var p0 = Pile();
            var r = sim.Apply(new PlaceBuilding(kk.Name, ramp.Value, 0) { ByPlayer = true });
            Assert.True(r.Ok && r.OnSlope, $"placing on the ramp: {r.Reason}");
            Paid(p0, Price(slope), "placed on the ramp");
            Assert.True(sim.Apply(new Remove(r.Id)).Ok);
            Paid(p0, new int[p0.Length], "placed and taken down");

            // Placed on flat ground and finished; moved onto the ramp: the difference; moved back: the difference back.
            var f = sim.Apply(new PlaceBuilding(kk.Name, flat.Value, 0) { ByPlayer = true });
            Assert.True(f.Ok && !f.OnSlope, $"placing on flat ground: {f.Reason}");
            Settle(f.Id);
            var p1 = Pile();
            var m = sim.Apply(new MoveBuilding(f.Id, ramp.Value, 0));
            Assert.True(m.Ok && m.OnSlope, $"moving onto the ramp: {m.Reason}");
            Paid(p1, Price(slope - 1f), "moved onto the ramp");
            var p2 = Pile();
            Assert.True(sim.Apply(new MoveBuilding(f.Id, flat.Value, 0)).Ok, "moving back");
            Paid(p2, Back(Price(slope - 1f)), "moved back off the ramp");

            // Back on the ramp, made a ruin: rebuilt at half the slope price; the ruin cleared gives back half the slope price.
            Assert.True(sim.Apply(new MoveBuilding(f.Id, ramp.Value, 0)).Ok);
            Assert.True(w.ForceHit(f.Id, 0, true, new EventBuffer(64)));
            for (int t = 0; t < 40; t++) sim.Tick();
            Assert.True(w.Buildings.TryResolve(f.Id, out int rs) && w.Buildings.items[rs].Wrecked, "not a ruin");
            var p3 = Pile();
            var rb = sim.Apply(new Rebuild(f.Id));
            Assert.True(rb.Ok, $"rebuild: {rb.Reason}");
            Paid(p3, Price(0.5f * slope), "ruin rebuilt on the ramp");
            Settle(f.Id);
            Assert.True(w.ForceHit(f.Id, 0, true, new EventBuffer(64)));
            for (int t = 0; t < 20 * 4; t++) sim.Tick();   // a ruin hit in the last 3 s is under attack and cannot be cleared
            var p4 = Pile();
            var cleared = sim.Apply(new Remove(f.Id));
            Assert.True(cleared.Ok, $"clearing the ruin: {cleared.Reason}");
            for (int t = 0; t < 20 * 60 && w.Buildings.TryResolve(f.Id, out _); t++) sim.Tick();
            Paid(p4, Back(Price(0.5f * slope)), "ruin cleared");
        }
    }
}
