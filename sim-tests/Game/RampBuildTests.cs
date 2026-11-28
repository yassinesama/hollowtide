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
    /// 20 Nov, rules 92 (Yassine: a building may stand on ramp tiles, like a villa on a slope; his pick B: the slope is paid in stone only).
    /// Over a ramp a building pays its own price plus a slope extra in stone (a fifth of its whole price's count, rounded up, at least 2),
    /// and it is refused before stone's level (slope_needs_stone_2). Belts on ramps stay allowed at every level. Rules 127 to 129 refused
    /// a building on a sloped tile (SlopeRefuseTests); from rules 130 (FTT slope-price-back, his decision of 20 Nov restored) the price is
    /// back, over a tile that leans only: a level ramp tile is plain ground and a belt piece pays nothing. These tests play the rules now.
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

        static Hollowtide.Game.Sim Make(string file, int startLevel, int rules = World.RulesNow)
        {
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true, StartLevel = startLevel, Rules = rules });
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        /// <summary>The smallest plain building open at level 1: no node, no store beside it, not a junction (laid in a belt line), not a pier.</summary>
        static int PlainKind(Hollowtide.Game.Sim sim)
        {
            var t = sim.World.Tables;
            int kind = -1;
            for (int k = 0; k < t.Buildings.Count; k++)
            {
                var bk = t.Buildings[k];
                if (k == sim.Content.HearthfireKind || bk.Level > 1 || bk.Role == BuildingRole.Extractor || bk.Role == BuildingRole.Merge || bk.Role == BuildingRole.Unloader || bk.ShorePlacement || bk.Size <= 0 || (bk.Depth > 0 && bk.Depth != bk.Size)) continue;   // FTT-420: square only, this test snaps and measures a square footprint (the refiners are 1 by 2 now)
                if (kind < 0 || bk.Size < t.Buildings[kind].Size) kind = k;
            }
            Assert.True(kind >= 0, "no plain building kind open at level 1");
            return kind;
        }

        /// <summary>What the slope extra should be, worked out here apart from the rules: stone, a fifth of the whole price's count, rounded up, at least 2.</summary>
        static int StoneExtra(BuildingKind k) => Math.Max(2, (int)Math.Ceiling(k.Cost.Counts.Sum() * 0.2f - 1e-4f));

        /// <summary>The building's own price per item, plus the stone extra, each times scale and rounded up the way prices are.</summary>
        static int[] Expected(Tables t, BuildingKind k, int stone, bool slope, float scale)
        {
            var whole = new float[t.Items.Count];
            for (int i = 0; i < k.Cost.Items.Length; i++) whole[k.Cost.Items[i]] += k.Cost.Counts[i];
            if (slope) whole[stone] += StoneExtra(k);
            return whole.Select(n => n > 0 ? Cost.Charge(n, scale) : 0).ToArray();
        }

        [Theory]
        [MemberData(nameof(Maps))]
        public void On_every_ramp_tile_a_building_needs_stone_and_pays_its_extra_in_stone_and_belts_go_at_every_level(string mapFile)
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var early = Make(file, 1);
            var late = Make(file, 9);
            var before = Make(file, 9, World.RulesRampBuild - 1);
            var w = late.World;
            var g = w.Grid;
            var t = w.Tables;
            Assert.Equal(World.RulesNow, w.Rules);
            Assert.Equal(World.RulesRampBuild - 1, before.World.Rules);
            int stone = t.Items.Find("stone");
            Assert.True(stone >= 0 && t.RampSurchargeItem == stone, "the slope item is stone");
            string needs = "slope_needs_stone_" + t.ItemLevel[stone];
            Assert.Equal("slope_needs_stone_2", needs);
            int kind = PlainKind(late);
            var kk = t.Buildings[kind];
            var view = new MapView();
            MapFill.Fill(view, late, MapData.FromFile(file), File.ReadAllText(file));

            int ramps = 0, open = 0, placed = 0, beltOnly = 0, groundRefuses = 0, level = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!g.ramp[c]) continue;
                ramps++;
                var at = g.CellCentre(c);
                // Belts: the same answer as before rules 92, at level 1 and once stone is open.
                string belt = w.CheckBeltTile(c);
                Assert.Equal(before.World.CheckBeltTile(c), belt);
                Assert.Equal(before.World.CheckBeltTile(c), early.World.CheckBeltTile(c));
                if (belt != null) continue;
                open++;
                // The building snapped as the game snaps it, its footprint over this ramp tile; judged where the ground takes it.
                var spot = late.SnapBuilding(at, (int)Math.Round(kk.Size));
                if (!w.FootprintOnSlope(kind, spot)) { level++; Assert.True(w.SlopeExtra(kind, spot).IsFree, $"{mapFile}: a level ramp tile priced"); continue; }   // from rules 130 only a tile that leans takes the price
                string ground = w.CheckBuilding(kind, spot, out _);
                if (ground == World.BeltOnlyReason) { beltOnly++; continue; }   // a map's belt only zone keeps its own rule
                if (ground != null) { groundRefuses++; continue; }               // rock, a tree, the map's edge beside the ramp: not the slope's doing
                at = spot;
                var place = new PlaceBuilding(kk.Name, at, 0) { ByPlayer = true };
                // Level 1: refused, the slope needs stone.
                var r1 = early.CheckAsIfInRange(place);
                Assert.True(!r1.Ok && r1.Reason == needs && r1.OnSlope, $"{mapFile} ({at.x}, {at.y}) at level 1: '{r1.Reason}', want {needs}");
                // Stone open: accepted, its own price plus the stone extra.
                var r2 = late.CheckAsIfInRange(place);
                Assert.True(r2.Ok && r2.OnSlope, $"{mapFile} ({at.x}, {at.y}) with stone open: '{r2.Reason}'");
                var want = Expected(t, kk, stone, true, 1f);
                for (int i = 0; i < want.Length; i++)
                    Assert.True((r2.Pays.TryGetValue(t.Items[i], out int n) ? n : 0) == want[i], $"{mapFile}: pays {t.Items[i]} {n}, want {want[i]}");
                placed++;
                // Its floor: the highest ground under its footprint, as high as the highest of its corners.
                float half = kk.Size * 0.5f, floor = view.HeightUnder(at.x, at.y, half);
                float r = half * 0.95f, highest = view.HeightAt(at.x, at.y);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        highest = Math.Max(highest, view.HeightAt(at.x + i * r, at.y + j * r));
                Assert.Equal(highest, floor, 4);
            }
            output.WriteLine($"{mapFile}: {ramps} ramp tiles, {open} take a belt, {placed} checked for a {kk.Name} (stone extra {StoneExtra(kk)}), {beltOnly} in a belt only zone, {groundRefuses} where the ground beside refuses it, {level} level (free)");
            if (ramps == 0 || beltOnly + level == open) return;
            Assert.True(placed > 0, $"{mapFile}: no ramp tile checked");
        }

        /// <summary>
        /// On the abbey: placed on a ramp it pays its price and the stone extra, and taking it down gives it all back; moved from flat ground
        /// onto a ramp it pays the stone extra (refused at level 1), moved back it gets it back; a ruin over a ramp is rebuilt at half of both,
        /// and the ruin cleared gives back half of both.
        /// </summary>
        [Fact]
        public void The_stone_extra_is_paid_moving_in_and_rebuilding_and_given_back_taking_down()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var sim = Make(file, 9);
            var w = sim.World;
            var g = w.Grid;
            var t = w.Tables;
            int stone = t.Items.Find("stone");
            int kind = PlainKind(sim);
            var kk = t.Buildings[kind];
            // A ramp tile and a flat tile, both in the build circle and open.
            Vec2? ramp = null, flat = null;
            for (int c = 0; c < g.CellCount && (ramp == null || flat == null); c++)
            {
                var at = g.CellCentre(c);
                if (!sim.State.InBuildCircle(at) || !sim.Check(new PlaceBuilding(kk.Name, at, 0) { ByPlayer = true }).Ok) continue;
                if (w.FootprintOnSlope(kind, at)) ramp ??= at;
                else if (w.SlopeExtra(kind, at).IsFree) flat ??= at;
            }
            Assert.True(ramp.HasValue && flat.HasValue, "no open ramp tile or flat tile in the build circle");
            int[] Pile() => w.Pile.ToArray();
            void Paid(int[] before, int[] price, string what) { var now = w.Pile; for (int i = 0; i < now.Length; i++) Assert.True(before[i] - now[i] == price[i], $"{what}: {t.Items[i]} paid {before[i] - now[i]}, want {price[i]}"); }
            int[] Back(int[] price) => price.Select(n => -n).ToArray();
            int[] StoneOnly(int n) { var p = new int[t.Items.Count]; p[stone] = n; return p; }
            void Settle(int id) { for (int s = 0; s < 20 * 120 && w.OnSite(id); s++) sim.Tick(); Assert.False(w.OnSite(id), "still on its site"); }

            // Placed on the ramp: its price and the stone extra; taken down while still a frame: all of it back.
            var p0 = Pile();
            var r = sim.Apply(new PlaceBuilding(kk.Name, ramp.Value, 0) { ByPlayer = true });
            Assert.True(r.Ok && r.OnSlope, $"placing on the ramp: {r.Reason}");
            Paid(p0, Expected(t, kk, stone, true, 1f), "placed on the ramp");
            Assert.True(sim.Apply(new Remove(r.Id)).Ok);
            Paid(p0, new int[p0.Length], "placed and taken down");

            // Placed on flat ground and finished; moved onto the ramp: the stone extra; moved back: the stone extra back.
            var f = sim.Apply(new PlaceBuilding(kk.Name, flat.Value, 0) { ByPlayer = true });
            Assert.True(f.Ok && !f.OnSlope, $"placing on flat ground: {f.Reason}");
            Settle(f.Id);
            var p1 = Pile();
            var m = sim.Apply(new MoveBuilding(f.Id, ramp.Value, 0));
            Assert.True(m.Ok && m.OnSlope, $"moving onto the ramp: {m.Reason}");
            Paid(p1, StoneOnly(StoneExtra(kk)), "moved onto the ramp");
            var p2 = Pile();
            Assert.True(sim.Apply(new MoveBuilding(f.Id, flat.Value, 0)).Ok, "moving back");
            Paid(p2, Back(StoneOnly(StoneExtra(kk))), "moved back off the ramp");

            // Back on the ramp, made a ruin: rebuilt at half of both; the ruin cleared gives back half of both.
            Assert.True(sim.Apply(new MoveBuilding(f.Id, ramp.Value, 0)).Ok);
            Assert.True(w.ForceHit(f.Id, 0, true, new EventBuffer(64)));
            for (int s = 0; s < 40; s++) sim.Tick();
            Assert.True(w.Buildings.TryResolve(f.Id, out int rs) && w.Buildings.items[rs].Wrecked, "not a ruin");
            var p3 = Pile();
            var rb = sim.Apply(new Rebuild(f.Id));
            Assert.True(rb.Ok && rb.OnSlope, $"rebuild: {rb.Reason}");
            Paid(p3, Expected(t, kk, stone, true, 0.5f), "ruin rebuilt on the ramp");
            Settle(f.Id);
            Assert.True(w.ForceHit(f.Id, 0, true, new EventBuffer(64)));
            for (int s = 0; s < 20 * 4; s++) sim.Tick();   // a ruin hit in the last 3 s is under attack and cannot be cleared
            var p4 = Pile();
            var cleared = sim.Apply(new Remove(f.Id));
            Assert.True(cleared.Ok, $"clearing the ruin: {cleared.Reason}");
            for (int s = 0; s < 20 * 60 && w.Buildings.TryResolve(f.Id, out _); s++) sim.Tick();
            Paid(p4, Back(Expected(t, kk, stone, true, 0.5f)), "ruin cleared");

            // At level 1 a move onto a ramp is refused: the slope needs stone.
            var early = Make(file, 1);
            var e = early.Apply(new PlaceBuilding(kk.Name, flat.Value, 0) { ByPlayer = true });
            Assert.True(e.Ok, $"placing on flat ground at level 1: {e.Reason}");
            for (int s = 0; s < 20 * 120 && early.World.OnSite(e.Id); s++) early.Tick();
            var em = early.Check(new MoveBuilding(e.Id, ramp.Value, 0));
            Assert.True(!em.Ok && em.Reason == "slope_needs_stone_2", $"moving onto the ramp at level 1: '{em.Reason}'");
        }
    }
}
