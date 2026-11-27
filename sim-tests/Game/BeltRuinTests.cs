#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 142 (FTT-304, his words: "when things get destroyed, belts should stay in ruins like other things, so it is easy to rebuild;
    /// otherwise we have to remember the complex layout"). A line with a turn, a stepped tile, a junction, a filter and a splitter is destroyed
    /// whole: every piece leaves a ruin that keeps what it was, Rebuild puts them all back by the building ruins' rule (half the price), and the
    /// items run exactly as they ran before. World.BeltRuins.cs.
    /// </summary>
    public class BeltRuinTests
    {
        readonly ITestOutputHelper output;
        public BeltRuinTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim New()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var c = G.Content();
            ((Newtonsoft.Json.Linq.JObject)c.Buildings["belt"]!)["tiers"] = BeltTierTests.Tiers();   // the belt's ladder as content writes it
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        sealed class Line { public int Junction, Filter, Splitter, Stepped; }

        /// <summary>
        /// East from (8,10) to (16,10) with a junction on (11,10) and a splitter on (13,10), turning north to (16,16), with a filter on (16,13) set to stone;
        /// the tile at (9,10) stepped up to plank.
        /// </summary>
        static Line Lay(Hollowtide.Game.Sim sim)
        {
            var l = new Line();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 10), G.T(16, 10), G.T(16, 16) })).Ok);
            G.Run(sim, 2);
            var j = sim.Apply(new PlaceBuilding("belt_junction", G.T(11, 10), 0)); Assert.True(j.Ok, j.ToString()); l.Junction = j.Id;
            var f = sim.Apply(new PlaceBuilding("belt_filter", G.T(16, 13), 0)); Assert.True(f.Ok, f.ToString()); l.Filter = f.Id;
            var w = sim.World;
            l.Splitter = w.AddSplitter(G.T(13, 10), 90);   // the content offers no splitter now; a map may still hold one (Sim.cs)
            Assert.True(sim.Apply(new SetFilter(l.Filter, "stone")).Ok);
            int p = Piece(w, G.T(9, 10));
            l.Stepped = w.BeltPieces.Items[p].Id;
            w.StepBelts(new[] { l.Stepped }, 1);
            G.Run(sim, 2);
            return l;
        }

        /// <summary>Every belt tile as (cell, in, out, drawn from, step, bridge), then every belt building and splitter as (cell, kind, turn), in cell order.</summary>
        static List<string> Layout(World w)
        {
            var rows = new List<string>();
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p)) { var q = w.BeltPieces.Items[p]; rows.Add($"belt {q.Cell} in {q.In} out {q.Out} drawn {q.DrawnInPlus1} tier {q.Tier} bridge {q.Bridge} hp {q.Hp}/{q.MaxHp}"); }
            for (int b = 0; b < w.Buildings.High; b++)
                if (w.Buildings.IsAlive(b) && w.Tables.Buildings[w.Buildings.Items[b].Kind].Name.StartsWith("belt_")) { var x = w.Buildings.Items[b]; rows.Add($"{w.Tables.Buildings[x.Kind].Name} {w.Grid.CellOf(x.Pos)} turn {x.Rotation} wrecked {x.Wrecked} filter {w.FilterOf(x.Id)}"); }
            for (int s = 0; s < w.Splitters.High; s++)
                if (w.Splitters.IsAlive(s)) rows.Add($"splitter {w.Splitters.Items[s].Cell} turn {w.Splitters.Items[s].Rotation}");
            rows.Sort(System.StringComparer.Ordinal);
            return rows;
        }

        /// <summary>Eight items, wood and stone in turn, onto the first tile; then where they all are once the line has settled.</summary>
        static List<string> Flow(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            int first = Piece(w, G.T(8, 10));
            int wood = sim.State.ItemIndex("wood"), stone = sim.State.ItemIndex("stone");
            for (int t = 0; t < 20 * 40; t++) { if (t % 20 == 0 && t < 20 * 8) w.AppendItem(first, (t / 20) % 2 == 0 ? wood : stone, 0f); sim.Tick(); }
            var at = new List<string>();
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].ItemCount > 0) at.Add($"{w.BeltPieces.Items[p].Cell}: {w.BeltPieces.Items[p].ItemCount}");
            at.Sort(System.StringComparer.Ordinal);
            return at;
        }

        /// <summary>Takes every belt tile, splitter and belt building of the line down to nothing, as the Hollow would.</summary>
        static void Destroy(Hollowtide.Game.Sim sim, Line l)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) w.BeltPieces.items[p].Hp = 0;
            for (int s = 0; s < w.Splitters.High; s++) if (w.Splitters.IsAlive(s)) w.Splitters.items[s].Hp = 0;
            foreach (int id in new[] { l.Junction, l.Filter }) { Assert.True(w.Buildings.TryResolve(id, out int b)); w.Buildings.items[b].Hp = 0; }
            G.Run(sim, 2);
        }

        static List<int> BeltIds(World w)
        {
            var ids = new List<int>();
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) ids.Add(w.BeltPieces.Items[p].Id);
            for (int s = 0; s < w.Splitters.High; s++) if (w.Splitters.IsAlive(s)) ids.Add(w.Splitters.Items[s].Id);
            return ids;
        }

        [Fact]
        public void A_destroyed_line_stays_in_ruins_and_comes_back_as_it_was()
        {
            var sim = New();
            var l = Lay(sim);
            var w = sim.World;
            var layout = Layout(w);
            var ids = BeltIds(w);
            var flow = Flow(sim);
            output.WriteLine("before: " + string.Join(" | ", layout));
            output.WriteLine("flow before: " + string.Join(" ", flow));
            Assert.Contains(flow, f => f.StartsWith(w.Grid.CellOf(G.T(16, 16)) + ":"));   // stone and wood both reach the line's end, past the filter

            Destroy(sim, l);
            Assert.Empty(BeltIds(w));
            Assert.Equal(ids.Count, w.BeltGaps.Count);                                     // a ruin for every tile and the splitter
            Assert.True(w.Buildings.TryResolve(l.Filter, out int fb) && w.Buildings.Items[fb].Wrecked);
            Assert.Equal(sim.State.ItemIndex("stone"), w.FilterOf(l.Filter));             // the filter's ruin keeps its item

            // Rebuild the whole selection, ruined tiles, the splitter and the two belt buildings, as one box would.
            var all = new List<int>(ids) { l.Junction, l.Filter };
            var r = sim.Apply(new RebuildAll(all));
            Assert.True(r.Ok, r.ToString());
            Assert.All(r.PerUnit!, u => Assert.Null(u.Reason));
            G.Run(sim, 2);
            Assert.Empty(w.BeltGaps);
            output.WriteLine("after:  " + string.Join(" | ", Layout(w)));
            Assert.Equal(layout, Layout(w));                                                // same shape, sides, step and settings
            Assert.Equal(flow, Flow(sim));                                                  // and the items run exactly as before
        }

        /// <summary>The building ruins' price: rebuilding costs half what the piece was worth (its step counted), clearing gives half back.</summary>
        [Fact]
        public void A_belt_ruin_costs_half_to_rebuild_and_gives_half_back_when_cleared()
        {
            var sim = New();
            var w = sim.World;
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 12), G.T(15, 12) })).Ok);   // 8 tiles: 2 wood
            G.Run(sim, 2);
            var u = sim.Apply(new UpgradeBeltRun(w.BeltPieces.Items[Piece(w, G.T(8, 12))].Id));    // 8 plank steps: 2 planks
            Assert.True(u.Ok, u.ToString());
            G.Run(sim, 2);
            var ids = BeltIds(w);
            Assert.Equal(8, ids.Count);
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) w.BeltPieces.items[p].Hp = 0;
            G.Run(sim, 2);
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            int w0 = w.Pile[wood], p0 = w.Pile[plank];
            var r = sim.Apply(new RebuildAll(ids.Take(4).ToList()));                                // half of 4 tiles: half a wood and half a plank
            Assert.True(r.Ok, r.ToString());
            r = sim.Apply(new RebuildAll(ids.Skip(4).Take(4).ToList()));
            Assert.True(r.Ok, r.ToString());
            output.WriteLine($"rebuilt 8: wood {w0 - w.Pile[wood]}, plank {p0 - w.Pile[plank]}");
            Assert.Equal((1, 1), (w0 - w.Pile[wood], p0 - w.Pile[plank]));
            Assert.All(BeltIds(w), id => { w.BeltPieces.TryResolve(id, out int s); Assert.Equal(1, w.BeltPieces.Items[s].Tier); });

            // Down again: clearing the eight ruins gives back half, a wood and a plank.
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) w.BeltPieces.items[p].Hp = 0;
            G.Run(sim, 2);
            w0 = w.Pile[wood]; p0 = w.Pile[plank];
            foreach (var g in w.BeltGaps.Select(x => x.Id).ToList()) Assert.True(sim.Apply(new Remove(g)).Ok);
            Assert.Empty(w.BeltGaps);
            Assert.Equal((1, 1), (w.Pile[wood] - w0, w.Pile[plank] - p0));
        }

        /// <summary>A ruin blocks nothing: a building put over it takes its place; a belt laid on it fills it; an enemy on it stops its rebuilding.</summary>
        [Fact]
        public void A_belt_ruin_blocks_nothing_and_is_not_rebuilt_under_an_enemy()
        {
            var sim = New();
            var w = sim.World;
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 14), G.T(11, 14) })).Ok);
            G.Run(sim, 2);
            var ids = BeltIds(w);
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) w.BeltPieces.items[p].Hp = 0;
            G.Run(sim, 2);
            Assert.Equal(4, w.BeltGaps.Count);
            var wall = sim.Apply(new PlaceBuilding("belt_junction", G.T(8, 14), 0));
            Assert.True(wall.Ok, wall.ToString());
            Assert.Equal(3, w.BeltGaps.Count);                                                       // the junction took the first ruin's place
            Assert.Equal(Reasons.NoTarget, sim.Apply(new Rebuild(ids[0])).Reason);
            int enemy = w.SpawnEnemy(0, G.T(10, 14));
            Assert.True(enemy != 0);
            int ruinUnder = w.BeltGaps.First(g => w.Grid.CellOf(g.Pos) == w.Grid.CellOf(G.T(10, 14))).Id;
            Assert.Equal("under_attack", sim.Check(new Rebuild(ruinUnder)).Reason);
        }

        /// <summary>The snapshot says what each ruin was, for the world to draw it and the player to pick it.</summary>
        [Fact]
        public void The_snapshot_carries_each_ruin()
        {
            var sim = New();
            var l = Lay(sim);
            var w = sim.World;
            Destroy(sim, l);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.Equal(w.BeltGaps.Count, s.GapCount);
            for (int i = 0; i < s.GapCount; i++)
            {
                var g = w.BeltGaps[i];
                Assert.Equal((g.Id, g.In, (byte)g.Out, g.Tier, g.Splitter, g.Rotation), (s.GapId[i], s.GapIn[i], s.GapOut[i], s.GapTier[i], s.GapSplitter[i], s.GapRotation[i]));
            }
            Assert.Contains(Enumerable.Range(0, s.GapCount), i => s.GapSplitter[i]);
            Assert.Contains(Enumerable.Range(0, s.GapCount), i => s.GapTier[i] == 1);
            Assert.Contains(Enumerable.Range(0, s.GapCount), i => !s.GapSplitter[i] && s.GapIn[i] != (s.GapOut[i] + 2) % 4);   // the turn's ruin says it turns
        }

        static int Piece(World w, Vec2 at)
        {
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }
    }
}
