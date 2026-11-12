using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Stamps: the crop, the turn, the order of the commands, a real stamp laid in the real sim, and the
    // depth of undo.
    public class BlueprintTests
    {
        const float Tile = GameContent.TileSize;

        static BpPiece Belt(int x, int y, int side) => new BpPiece { kind = BpKind.Belt, name = "belt", x = x, y = y, outSide = side };
        static BpPiece Fork(int x, int y) => new BpPiece { kind = BpKind.Fork, name = "belt_junction", x = x, y = y };
        static BpPiece Tower(int x, int y) => new BpPiece { kind = BpKind.Building, name = "arrow_tower", x = x, y = y };
        static BpPiece Big(string kind, int x, int y, int n) => new BpPiece { kind = BpKind.Building, name = kind, x = x, y = y, size = n };
        static BpPiece Wall(int x, int y, int x2, int y2) => new BpPiece { kind = BpKind.Wall, name = "palisade", x = x, y = y, x2 = x2, y2 = y2 };

        [Fact]
        public void The_box_is_cropped_to_what_is_built()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Tower(10, 20), Belt(12, 21, 1) });
            Assert.Equal((3, 2), (b.width, b.height));
            Assert.Equal((0, 0), (b.pieces[0].x, b.pieces[0].y));
            Assert.Equal((2, 1), (b.pieces[1].x, b.pieces[1].y));
            Assert.Empty(Blueprint.From("s", new List<BpPiece>()).pieces);
        }

        [Fact]
        public void A_wall_counts_to_its_corners()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Wall(5, 5, 5, 8) });
            Assert.Equal((0, 3), (b.width, b.height));
        }

        [Fact]
        public void A_turn_goes_clockwise_with_the_sides()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Belt(0, 0, 1), Tower(2, 0), Tower(0, 1) });   // 3 wide, 2 high
            var t = b.Turned();
            Assert.Equal((2, 3), (t.width, t.height));
            Assert.Equal((0, 2), (t.pieces[0].x, t.pieces[0].y));   // the lower left tile goes to the upper left
            Assert.Equal(2, t.pieces[0].outSide);                   // east turns to south
            Assert.Equal((0, 0), (t.pieces[1].x, t.pieces[1].y));
            Assert.Equal(90, t.pieces[1].rotation);
        }

        // A building 2 tiles square keeps its lower left tile through the turn: in a block 3 wide and
        // 2 high it covers (0..1, 0..1), turned it covers (0..1, 1..2) of a block 2 wide and 3 high.
        [Fact]
        public void A_big_building_turns_on_its_lower_left_tile()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Big("arrow_tower", 0, 0, 2), Belt(2, 0, 1) });
            Assert.Equal((3, 2), (b.width, b.height));
            var t = b.Turned();
            Assert.Equal((0, 1), (t.pieces[0].x, t.pieces[0].y));
            Assert.Equal((0, 0), (t.pieces[1].x, t.pieces[1].y));
            Assert.Equal(b.pieces, b.Turned().Turned().Turned().Turned().pieces);
        }

        [Fact]
        public void Four_turns_come_back()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Belt(0, 0, 1), Tower(2, 3), Wall(1, 1, 1, 2) });
            var t = b.Turned().Turned().Turned().Turned();
            Assert.Equal((b.width, b.height), (t.width, t.height));
            Assert.Equal(b.pieces, t.pieces);
        }

        [Fact]
        public void A_wall_turns_on_its_corners()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Tower(0, 0), Tower(1, 0), Wall(0, 1, 2, 1) });   // along the top of 2 by 1
            var t = b.Turned();
            var w = t.pieces[2];
            Assert.Equal((1, 2, 1, 0), (w.x, w.y, w.x2, w.y2));     // along the right side of 1 by 2
        }

        [Fact]
        public void Buildings_go_first_then_forks_belts_and_walls()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Wall(0, 0, 1, 0), Belt(0, 0, 1), Belt(1, 0, 1), Fork(2, 0), Tower(3, 0) });
            var kinds = b.Steps().Select(s => s.piece.kind).ToList();
            Assert.Equal(new[] { BpKind.Building, BpKind.Fork, BpKind.Belt, BpKind.Wall }, kinds);
        }

        [Fact]
        public void A_run_follows_its_out_sides_and_reaches_the_fork()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Belt(0, 0, 1), Belt(1, 0, 0), Belt(1, 1, 0), Fork(1, 2) });
            var run = b.Steps().Single(s => s.points != null);
            Assert.Equal(new[] { (0, 0), (1, 0), (1, 2) }, run.points);
        }

        [Fact]
        public void A_red_tile_cuts_the_run_in_two()
        {
            var b = Blueprint.From("s", new List<BpPiece> { Belt(0, 0, 1), Belt(1, 0, 1), Belt(2, 0, 1), Belt(3, 0, 1), Belt(4, 0, 1) });
            var steps = b.Steps(new HashSet<int> { 2 });
            Assert.Equal(2, steps.Count);
            Assert.Equal(new[] { (0, 0), (1, 0) }, steps[0].points);
            Assert.Equal(new[] { (3, 0), (4, 0) }, steps[1].points);
        }

        static void Lay(Hollowtide.Game.Sim sim, Blueprint b, int ox, int oy)
        {
            Vec2 Centre(int x, int y) => ForkGhostSimTests.T(ox + x, oy + y);
            foreach (var step in b.Steps())
            {
                var p = step.piece;
                Result r;
                if (step.points != null) r = sim.Apply(new PlaceBelt(step.points.Select(q => Centre(q.x, q.y)).ToList()));
                else if (p.kind == BpKind.Belt) r = sim.Apply(new PlaceBeltPiece(Centre(p.x, p.y), p.outSide));
                else if (p.kind == BpKind.Fork) r = sim.Apply(new PlaceBuilding("belt_junction", Centre(p.x, p.y), 0));
                else r = sim.Apply(new PlaceBuilding(p.name, ForkGhostSimTests.Foot(ox + p.x, oy + p.y, p.Side), p.rotation));
                Assert.True(r.Ok, p.kind + " " + r);
            }
            sim.Tick();
        }

        // The first stretch of open ground this many tiles square.
        static (int x, int y) ClearBlock(Hollowtide.Game.Sim sim, int size)
        {
            for (int y = -20; y <= 20; y++)
                for (int x = -20; x <= 20; x++)
                {
                    bool clear = true;
                    for (int i = 0; i < size && clear; i++)
                        for (int k = 0; k < size && clear; k++)
                            clear = sim.Check(new PlaceBuilding("arrow_tower", new Vec2((x + i + 0.5f) * Tile, (y + k + 0.5f) * Tile), 0)).Ok;
                    if (clear) return (x, y);
                }
            throw new System.Exception("no clear ground found");
        }

        // A little line copied by hand from the sim's tiles, laid again turned, in the open: a 3 by 3
        // forge, belts out of its south side (content, 8 Nov: in north, east and west, out south), east
        // and then north past it to a junction, a 2 by 2 tower east of that.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void A_stamp_lands_in_the_sim_as_it_shows(int turns)
        {
            var sim = ForkGhostSimTests.Rich();
            var b = Blueprint.From("s", new List<BpPiece> { Big("forge", 0, 1, 3), Belt(1, 0, 1), Belt(2, 0, 1), Belt(3, 0, 1), Belt(4, 0, 0), Belt(4, 1, 0), Belt(4, 2, 0), Belt(4, 3, 0), Fork(4, 4), Big("arrow_tower", 5, 4, 2) });
            for (int i = 0; i < turns; i++) b = b.Turned();
            var (ox, oy) = ClearBlock(sim, 8);
            Lay(sim, b, ox, oy);
            foreach (var p in b.pieces.Where(q => q.kind == BpKind.Belt))
                Assert.Equal(p.outSide, sim.World.TileOut(sim.World.Grid.CellOf(ForkGhostSimTests.T(ox + p.x, oy + p.y))));
            foreach (var p in b.pieces.Where(q => q.kind == BpKind.Fork))
                Assert.True(sim.World.BuildingOn(sim.World.Grid.CellOf(ForkGhostSimTests.T(ox + p.x, oy + p.y))) >= 0);   // the junction
        }

        [Fact]
        public void The_bill_counts_half_wood_and_rounds_up_once()
        {
            var bill = new StampBill();
            var half = new[] { new KeyValuePair<string, float>("wood", 0.5f) };
            for (int i = 0; i < 3; i++) Assert.True(bill.Pay(half, _ => 100, out _));
            Assert.Equal(2, StampBill.Shown(bill.Items.Single().Value));
        }

        [Fact]
        public void The_pile_runs_out_part_way()
        {
            var bill = new StampBill();
            var one = new[] { new KeyValuePair<string, float>("wood", 1f) };
            Assert.True(bill.Pay(one, k => k == "wood" ? 1 : 0, out _));
            Assert.False(bill.Pay(one, k => k == "wood" ? 1 : 0, out string missing));
            Assert.Equal("wood", missing);
        }

        [Fact]
        public void Undo_goes_five_deep_newest_first_and_passes_over_empty_ones()
        {
            var undo = new UndoPlan<string>();
            foreach (var e in new[] { "a", "b", "", "c", "d", "e", "f" }) undo.Add(e);
            Assert.Equal(UndoPlan<string>.Depth, undo.Count);
            Assert.NotNull(undo.Last);
            Assert.Equal("f", undo.Take(e => e.Length > 0));
            Assert.Equal("e", undo.Take(e => e.Length > 0));
            Assert.Equal("d", undo.Take(e => e.Length > 0));
            Assert.Equal("c", undo.Take(e => e.Length > 0));
            Assert.Null(undo.Take(e => e.Length > 0));
        }
    }
}
