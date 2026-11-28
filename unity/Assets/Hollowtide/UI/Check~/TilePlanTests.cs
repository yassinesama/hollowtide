using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // One belt click and one belt drag against the real sim: what the ghost says must be what lands.
    public class TilePlanTests
    {
        const int North = 0, East = 1, South = 2, West = 3;
        static Vec2 T(int x, int y) => ForkGhostSimTests.T(x, y);
        // The forge lies east to west on tiles -32 and -31 of row 1: one tile wide, two long, so its middle is the corner between them.
        static Vec2 ForgeAt() => new Vec2(-31f * GameContent.TileSize, 1.5f * GameContent.TileSize);
        static Vec2 Foot(int x, int y, int n) => ForkGhostSimTests.Foot(x, y, n);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        // What the placement tool reads from the state, here from the same tiles in the sim.
        static TileAround[] Around(Hollowtide.Game.Sim sim, Vec2 q)
        {
            var w = sim.World;
            var around = new TileAround[4];
            int cell = w.Grid.CellOf(q);
            for (int side = 0; side < 4; side++)
            {
                around[side] = TileAround.Empty;
                int n = w.Neighbour(cell, side);
                if (n < 0) continue;
                int o = w.TileOut(n);
                if (o >= 0)
                {
                    if (!w.TileHasNext(n, o)) around[side].openEndOut = o;
                    w.TileSays(n, out _, out bool takes);
                    around[side].openStart = takes;
                }
                int b = w.BuildingOn(n);
                if (b < 0) continue;
                around[side].gives = w.GivesOn(b, World.Opposite(side));
                around[side].takes = w.TakesOn(b, World.Opposite(side));
            }
            return around;
        }

        static int Click(Hollowtide.Game.Sim sim, Vec2 q, int facing)
        {
            int side = TilePlan.PieceSide(Around(sim, q), facing);
            var r = sim.Apply(new PlaceBeltPiece(q, side));
            Assert.True(r.Ok, r.ToString());
            sim.Tick();
            return sim.World.TileOut(sim.World.Grid.CellOf(q));
        }

        [Fact]
        public void On_open_ground_it_runs_the_way_R_turned_it()
        {
            Assert.Equal(South, Click(ForkGhostSimTests.Rich(), T(-29, 4), South));
        }

        [Fact]
        public void Next_to_an_open_end_it_carries_the_belt_on()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(-31, 1), T(-29, 1)))).Ok);
            Assert.Equal(East, Click(sim, T(-28, 1), North));
            Assert.True(sim.World.TileHasNext(sim.World.Grid.CellOf(T(-29, 1)), East));
        }

        [Fact]
        public void Round_a_corner_the_open_end_turns_and_feeds_the_new_tile()
        {
            var sim = ForkGhostSimTests.Rich();
            var end = T(-29, 1); var q = T(-29, 2);
            Assert.True(sim.Apply(new PlaceBelt(L(T(-31, 1), end))).Ok);
            Assert.Equal(North, TilePlan.PieceSide(Around(sim, q), West, out int endSide));
            Assert.Equal(South, endSide);
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { end, q }));
            Assert.True(r.Ok, r.ToString());
            sim.Tick();
            Assert.Equal(North, sim.World.TileOut(sim.World.Grid.CellOf(end)));
            Assert.True(sim.World.TileHasNext(sim.World.Grid.CellOf(end), North));
        }

        [Fact]
        public void Behind_a_first_tile_it_feeds_the_belt()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(-31, 1), T(-29, 1)))).Ok);
            Assert.Equal(East, Click(sim, T(-32, 1), North));
        }

        [Fact]
        public void Beside_a_giving_side_it_leaves_the_building()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBuilding("forge", ForgeAt(), 270)).Ok);   // one tile wide, two along (since FTT-396), on tiles -32 and -31; turned 270 so its front (out) faces east at x -31
            Assert.Equal(East, Click(sim, T(-30, 1), North));
        }

        [Fact]
        public void Beside_a_taking_side_it_feeds_the_building()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", Foot(-32, 1, 2), 0)).Ok);   // 2 by 2, its east column at x -31
            Assert.Equal(West, Click(sim, T(-30, 1), North));
            Assert.True(sim.World.TileHasNext(sim.World.Grid.CellOf(T(-30, 1)), West));
        }

        // The ghost finds wall corners through SnapBuilding at two tiles: it must be the sim's corner.
        [Theory]
        [InlineData(-5.3f, 7.9f)]
        [InlineData(0.4f, -0.4f)]
        [InlineData(13.1f, 2.2f)]
        public void A_wall_corner_is_where_a_two_tile_building_centres(float x, float y)
        {
            var sim = ForkGhostSimTests.Rich();
            var p = new Vec2(x, y);
            var two = sim.SnapBuilding(p, GameContent.TileSize * 2f);
            var corner = sim.World.Grid.SnapCorner(p);
            Assert.Equal(corner.x, two.x);
            Assert.Equal(corner.y, two.y);
        }

        // A gate is made from a wall, never placed (19 Nov, Yassine, "like in Age of Mythology"; sim c1a1efcd): placing one is
        // refused with the way to do it, and the bar never offers one.
        [Fact]
        public void A_gate_is_not_placed_any_more()
        {
            var sim = ForkGhostSimTests.Rich();
            var r = sim.Check(new PlaceWall(new Vec2(-28f, -25f), new Vec2(-28f, -28f), "gate"));
            Assert.False(r.Ok);
            Assert.Equal("make_gate_instead", r.Reason);
        }

        static void OnTileCentre(float x, float y)
        {
            float half = GameContent.TileSize / 2f;
            Assert.Equal(half, Math.Abs(x % GameContent.TileSize));
            Assert.Equal(half, Math.Abs(y % GameContent.TileSize));
        }

        // Any cursor at all: everything planned from it lies on tile centres, legs run north, south,
        // east or west and step by whole tiles (Yassine: a belt half a tile over another).
        [Fact]
        public void Every_cursor_lands_on_tile_centres()
        {
            var sim = ForkGhostSimTests.Rich();
            const float Tile = GameContent.TileSize;
            var random = new Random(12345);
            float Spot() => random.Next(0, 3) == 0 ? random.Next(-60, 60) : (float)(random.NextDouble() * 120 - 60);   // whole numbers too: tile edges
            for (int i = 0; i < 600; i++)
            {
                float ax = Spot(), ay = Spot(), bx = Spot(), by = Spot();
                var a = sim.SnapTile(new Vec2(ax, ay)); var b = sim.SnapTile(new Vec2(bx, by));
                OnTileCentre(a.x, a.y);
                Assert.Equal(a.x, TilePlan.Centre(ax, Tile));    // the stand-in rule is the sim's rule
                Assert.Equal(a.y, TilePlan.Centre(ay, Tile));
                var building = sim.SnapBuilding(new Vec2(ax, ay), Tile);
                OnTileCentre(building.x, building.y);
                var corner = sim.SnapBuilding(new Vec2(ax, ay), Tile * 2f);
                var simCorner = sim.World.Grid.SnapCorner(new Vec2(ax, ay));   // where a wall end really lands
                Assert.Equal(simCorner.x, corner.x);
                Assert.Equal(simCorner.y, corner.y);
                Assert.Equal(0f, corner.x % Tile);
                Assert.Equal(0f, corner.y % Tile);
                Assert.True(Math.Abs(TilePlan.Corner(ax, Tile) - corner.x) <= Tile && Math.Abs(TilePlan.Corner(ay, Tile) - corner.y) <= Tile);   // a cursor dead on a tile centre is a tie
                foreach (var flip in new[] { false, true })
                {
                    var line = TilePlan.Line(a.x, a.y, b.x, b.y, flip, Tile);
                    for (int k = 0; k < line.Count; k++)
                    {
                        OnTileCentre(line[k].x, line[k].y);
                        if (k == 0) continue;
                        float dx = Math.Abs(line[k].x - line[k - 1].x), dy = Math.Abs(line[k].y - line[k - 1].y);
                        Assert.True(dx == 0f || dy == 0f);
                        Assert.Equal(0f, (dx + dy) % Tile);
                    }
                }
                OnTileCentre(TilePlan.Elbow(a.x, b.x, Tile), TilePlan.Elbow(a.y, b.y, Tile));
                foreach (var (x, y) in RowPlan.Dragged(a.x, a.y, ax, ay, bx, by, Tile)) OnTileCentre(x, y);
                if (i >= 40) continue;   // the game's own road costs a search: forty are enough
                var road = sim.RouteBeltPoints(a, b);
                if (road.Ok) foreach (var q in road.Points) OnTileCentre(q.x, q.y);
            }
        }

        // The wall ghost's rule, read from the sim's answer: what the pile covers is Ok and priced, the
        // rest is marked, and the line is still laid.
        [Fact]
        public void A_wall_line_short_of_wood_lays_what_it_can()
        {
            var sim = ForkGhostSimTests.Rich();
            sim.Apply(new DebugGive("wood", 40 - sim.World.PileOf(sim.Content.Tables.Items.Find("wood"))));
            var cmd = new PlaceWall(new Vec2(-28, 8), new Vec2(-8, 8), "palisade");
            var r = sim.Check(cmd);
            Assert.True(r.Ok, r.ToString());
            int laid = r.Plan.Count(p => p.Status == WallPieceStatus.Ok);
            Assert.Equal(4, laid);   // 10 wood a piece (content, 18 Nov evening; was 4)
            Assert.Contains(r.Plan, p => p.Status == WallPieceStatus.Blocked && p.Reason == "not_enough_wood");
            Assert.Equal(40, r.Cost["wood"]);
        }

        [Fact]
        public void A_belt_ending_against_a_belt_side_joins_it()
        {
            // Side joins (sim 839a70d, 9 Nov): a belt ending on another belt's side joins it, so the
            // sim no longer flags it as stopping there, and the ghost has no merge words for it.
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(-31, 1), T(-26, 1)))).Ok);
            var r = sim.Check(new PlaceBelt(L(T(-29, 4), T(-29, 2))));
            Assert.True(r.Ok, r.ToString());
            Assert.False(r.EndsBesideBelt);
        }

        // A drag from inside the forge (two tiles long, FTT-396): the ghost's line starts on its east edge tile, and
        // the sim lays the same belt from the trimmed line as from the raw one.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_drag_from_inside_a_big_building_starts_on_its_edge_tile(bool backwards)
        {
            Hollowtide.Game.Sim Forge()
            {
                var s = ForkGhostSimTests.Rich();
                // tiles -32..-31, row 1. A maker gives only at its front and takes only at its
                // back: out of it faces east at 270, into it (backwards) faces east at 90.
                Assert.True(s.Apply(new PlaceBuilding("forge", ForgeAt(), backwards ? 90 : 270)).Ok);
                return s;
            }
            var sim = Forge();
            var raw = new List<(float x, float y)> { (T(-32, 1).x, T(-32, 1).y), (T(-26, 1).x, T(-26, 1).y) };
            if (backwards) raw.Reverse();
            var line = new List<(float x, float y)>(raw);
            TilePlan.TrimInside(line, (x, y) => sim.World.BuildingOn(sim.World.Grid.CellOf(new Vec2(x, y))), GameContent.TileSize);
            var edge = T(-31, 1);
            Assert.Equal((edge.x, edge.y), backwards ? line[line.Count - 1] : line[0]);
            int before = BeltTiles(sim);
            Assert.True(sim.Apply(new PlaceBelt(raw.Select(p => new Vec2(p.x, p.y)).ToList())).Ok);
            int rawLaid = BeltTiles(sim) - before;
            var other = Forge();
            before = BeltTiles(other);
            Assert.True(other.Apply(new PlaceBelt(line.Select(p => new Vec2(p.x, p.y)).ToList())).Ok);
            Assert.Equal(rawLaid, BeltTiles(other) - before);
            Assert.Equal(5, rawLaid);   // -30 to -26: not over the forge
        }

        static int BeltTiles(Hollowtide.Game.Sim sim)
        {
            int n = 0;
            var b = sim.World.BeltPieces;
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i)) n++;
            return n;
        }

        [Theory]
        [InlineData(false, false, 6)]   // open ground to open ground: every tile walked
        [InlineData(true, false, 5)]    // from a forge: not laid over it
        [InlineData(true, true, 4)]     // from a forge to a tower
        public void A_drag_lays_as_many_tiles_as_the_words_say(bool fromForge, bool toTower, int expected)
        {
            var sim = ForkGhostSimTests.Rich();
            var a = T(-31, 1); var b = T(-26, 1);
            if (fromForge) Assert.True(sim.Apply(new PlaceBuilding("forge", ForgeAt(), 270)).Ok);        // a is its east edge tile, its front (out) side
            if (toTower) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", Foot(-26, 1, 2), 0)).Ok);   // b is its west edge tile
            int before = BeltTiles(sim);
            Assert.Equal(expected, TilePlan.NewTiles(5f, fromForge, toTower));
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { a, b }));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(expected, BeltTiles(sim) - before);
        }

        [Fact]
        public void A_long_ghost_bar_is_laid_as_tile_long_pieces_that_meet_end_to_end()
        {
            // 20 Nov (world, the belts' root cause): a highlight side longer than a tile is laid in pieces no longer than a tile,
            // each placed on the ground under its own middle, so it bends over the foot and top of a ramp instead of floating.
            var p = TilePlan.BarPieces(5f, 0.2f, 2f);
            Assert.Equal(3, p.Count);
            Assert.Equal(-0.1f, p[0].from, 4);                  // the first piece covers the bar's start cap
            Assert.Equal(5.1f, p[p.Count - 1].to, 4);           // the last its end cap
            for (int i = 1; i < p.Count; i++) Assert.Equal(p[i - 1].to, p[i].from, 4);   // no gap, no overlap
            foreach (var x in p) Assert.True(x.to - x.from <= 2f + 0.2f + 1e-4f);
            var one = TilePlan.BarPieces(1.5f, 0.2f, 2f);       // a short bar stays one piece, as before
            Assert.Single(one);
            Assert.Equal(-0.1f, one[0].from, 4); Assert.Equal(1.6f, one[0].to, 4);
        }

        [Fact]
        public void A_ghost_bar_is_also_cut_where_the_ground_bends()
        {
            // 20 Nov (shift-audit's ghostslope: a piece across a ramp's foot had its middle 25 cm off the ground): with the ground
            // under the bar given, a piece that does not lie straight on it (checked at its quarters) is cut in two until it does
            // or is very short, so no piece spans the foot or the top of a ramp.
            float Ground(float t) => 0.67f * System.Math.Clamp(t - 1.3f, 0f, 2.4f);   // flat, a ramp from 1.3 m to 3.7 m, flat again
            var p = TilePlan.BarPieces(5f, 0.12f, 2f, Ground);
            for (int i = 1; i < p.Count; i++) Assert.Equal(p[i - 1].to, p[i].from, 4);
            Assert.Equal(-0.06f, p[0].from, 4); Assert.Equal(5.06f, p[p.Count - 1].to, 4);
            foreach (var (from, to) in p)
                foreach (float q in new[] { 0.25f, 0.5f, 0.75f })
                {
                    float t = from + (to - from) * q, line = Ground(from) + (Ground(to) - Ground(from)) * q;
                    Assert.True(System.Math.Abs(Ground(t) - line) <= 0.02f, $"piece {from:0.00} to {to:0.00} is {Ground(t) - line:0.000} m off at {t:0.00}");
                }
            Assert.Equal(3, TilePlan.BarPieces(5f, 0.12f, 2f, t => 0.67f * t).Count);   // an even slope is not cut further
        }

        [Fact]
        public void A_ghost_piece_over_a_cliff_is_the_only_one_left_out()
        {
            // 22 Nov (ghostground: a range ring's piece cut to a sliver at a 3 m step was stood up as a sheet or laid flat with a
            // corner under the raised ground): across a cliff the cutting ends on one short piece that spans the step, and that piece
            // alone is flagged; the pieces on either side, and every piece up a 1 in 1 ramp, its foot and its top, are drawn.
            const float Steepest = Hollowtide.Core.Grid.SteepestGrade;   // read from the rules, the same constant the game hands in through MapView.SteepestGrade
            float Cliff(float t) => t < 2.3f ? 0f : 3f;
            var p = TilePlan.BarPieces(5f, 0.12f, 1f, Cliff);
            int over = 0;
            foreach (var (from, to) in p)
                if (TilePlan.SpansStep(Cliff(from + (to - from) * 0.01f), Cliff(to - (to - from) * 0.01f), (to - from) * 0.98f, Steepest))
                {
                    over++;
                    Assert.True(to - from <= TilePlan.Shortest + 1e-4f);
                    Assert.True(from < 2.3f && to > 2.3f);
                }
            Assert.Equal(1, over);
            float Ramp(float t) => System.Math.Clamp(t - 1.3f, 0f, 2.4f);
            foreach (var (from, to) in TilePlan.BarPieces(5f, 0.12f, 1f, Ramp))
                Assert.False(TilePlan.SpansStep(Ramp(from), Ramp(to), to - from, Steepest));
            Assert.False(TilePlan.SpansStep(0f, 0.2f, 0.05f, Steepest));   // a small rise is never a step
        }
    }
}
