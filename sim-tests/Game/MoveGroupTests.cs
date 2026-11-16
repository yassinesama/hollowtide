using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 15 Nov: MoveGroup (ui 556bff6), a box of buildings and belt tiles picked up together. T(x, y) is the centre of tile (x, y) on open ground east
    // of the fire (as BuildOverBeltTests). A sawmill (3 by 3) turned 270 (in on the west, out on the east) on tiles 6 to 8 by 5 to 7, and its
    // out belt along row 6 from tile 9 to tile 12: the box is tiles 6 to 12 by 5 to 7.
    public class MoveGroupTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public MoveGroupTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);

        static Hollowtide.Game.Sim Line(out int mill, out List<int> belts)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")];
            var r = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(T(7, 6), k.Size), 270));
            Assert.True(r.Ok, r.ToString());
            mill = r.Id;
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { T(9, 6), T(12, 6) })).Ok);
            G.Run(sim, 20 * 6);
            belts = new List<int>();
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) belts.Add(w.BeltPieces.Items[p].Id);
            Assert.Equal(4, belts.Count);
            return sim;
        }

        /// <summary>The box's lower left tile in world tiles (what the UI sends), from the tile that is T(x, y).</summary>
        static (int x, int y) Tile(Hollowtide.Game.Sim sim, int x, int y)
        {
            var p = T(x, y);
            float cs = sim.World.Grid.CellSize;
            return ((int)System.Math.Floor(p.x / cs), (int)System.Math.Floor(p.y / cs));
        }

        static Vec2 PosOf(Hollowtide.Game.Sim sim, int id) { sim.World.Buildings.TryResolve(id, out int s); return sim.World.Buildings.Items[s].Pos; }

        static BeltPiece Piece(Hollowtide.Game.Sim sim, int id) { sim.World.BeltPieces.TryResolve(id, out int s); return sim.World.BeltPieces.Items[s]; }

        /// <summary>The mill gives onto the belt tile on this cell.</summary>
        static bool MillFeeds(Hollowtide.Game.Sim sim, int mill, int cell)
        {
            var w = sim.World;
            w.Buildings.TryResolve(mill, out int s);
            var b = w.Buildings.Items[s];
            for (int i = 0; i < b.OutWayCount; i++)
                if (b.OutWays[i].Kind == OutWayKind.BeltStart && w.BeltPieces.Items[b.OutWays[i].Slot].Cell == cell) return true;
            return false;
        }

        [Fact]
        public void A_group_shifted_keeps_its_ids_and_its_links()
        {
            var sim = Line(out int mill, out var belts);
            var (bx, by) = Tile(sim, 6, 5);
            var before = PosOf(sim, mill);
            var cells = belts.Select(id => Piece(sim, id).Cell).ToList();
            var r = sim.Apply(new MoveGroup(new List<int> { mill }, belts, 0, 6, 0, bx, by, 7, 3));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            Assert.Equal(before + new Vec2(0, 6), PosOf(sim, mill));
            var w = sim.World;
            for (int i = 0; i < belts.Count; i++) Assert.Equal(cells[i] + 6 * w.Grid.Width, Piece(sim, belts[i]).Cell);
            Assert.True(MillFeeds(sim, mill, w.Grid.CellOf(T(9, 12))), "the mill still gives onto its belt");
        }

        [Fact]
        public void A_group_turned_once_turns_clockwise_inside_its_box()
        {
            var sim = Line(out int mill, out var belts);
            var (bx, by) = Tile(sim, 6, 5);
            // Turned once, the 7 by 3 box stands 3 wide and 7 tall; the mill (lower left (0, 0), 3 tiles) goes to (0, 4), the belt tile (3, 1) to (1, 3)
            // and the belt's end (6, 1) to (1, 0): the belt now leaves the mill on the south and runs south. Shifted up 8 so it stands on free ground.
            var r = sim.Apply(new MoveGroup(new List<int> { mill }, belts, 0, 8, 1, bx, by, 7, 3));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            var w = sim.World;
            w.Buildings.TryResolve(mill, out int ms);
            Assert.Equal(0, w.Buildings.Items[ms].Rotation);                                    // 270 + 90
            Assert.Equal(T(7, 18), PosOf(sim, mill));                                          // lower left tile (6, 17): rel (0, 4) + (6, 13)
            var tiles = belts.Select(id => Piece(sim, id)).ToList();
            Assert.All(tiles, q => Assert.Equal(2, (int)q.Out));                               // east turned clockwise is south
            Assert.Contains(tiles, q => q.Cell == w.Grid.CellOf(T(7, 16)));                    // rel (1, 3) + (6, 13)
            Assert.Contains(tiles, q => q.Cell == w.Grid.CellOf(T(7, 13)));                    // rel (1, 0) + (6, 13)
            Assert.True(MillFeeds(sim, mill, w.Grid.CellOf(T(7, 16))), "the mill gives onto its belt's first tile, turned with it");
        }

        [Fact]
        public void A_group_moved_one_tile_onto_its_own_old_place_is_not_in_its_own_way()
        {
            var sim = Line(out int mill, out var belts);
            var (bx, by) = Tile(sim, 6, 5);
            var r = sim.Apply(new MoveGroup(new List<int> { mill }, belts, 1, 0, 0, bx, by, 7, 3));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(T(8, 6), PosOf(sim, mill));
        }

        [Fact]
        public void A_group_that_would_land_on_something_else_is_refused_whole()
        {
            var sim = Line(out int mill, out var belts);
            var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")];
            var other = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(T(13, 12), k.Size), 0));
            Assert.True(other.Ok, other.ToString());
            var (bx, by) = Tile(sim, 6, 5);
            var cells = belts.Select(id => Piece(sim, id).Cell).ToList();
            var before = PosOf(sim, mill);
            var r = sim.Apply(new MoveGroup(new List<int> { mill }, belts, 0, 6, 0, bx, by, 7, 3));   // its belt's end would land on the other mill
            Assert.False(r.Ok);
            Assert.Equal("blocked", r.Reason);
            Assert.Equal(before, PosOf(sim, mill));
            for (int i = 0; i < belts.Count; i++) Assert.Equal(cells[i], Piece(sim, belts[i]).Cell);
            Assert.False(sim.Apply(new MoveGroup(new List<int>(), new List<int>(), 0, 1, 0, bx, by, 7, 3)).Ok);
            Assert.Equal("no_target", sim.Apply(new MoveGroup(new List<int> { 999999 }, belts, 0, 6, 0, bx, by, 7, 3)).Reason);
        }

        [Fact]
        public void A_group_move_survives_the_command_log()
        {
            var sim = Line(out int mill, out var belts);
            var (bx, by) = Tile(sim, 6, 5);
            Assert.True(sim.Apply(new MoveGroup(new List<int> { mill }, belts, 0, 8, 1, bx, by, 7, 3)).Ok);
            G.Run(sim, 20);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var back = Hollowtide.Game.Sim.Resume(map, G.Content(), sim.SaveText(), new SimOptions { IgnoreFog = true, StartLevel = 5 });
            Assert.False(back.ResumeDiffers);
            Assert.Equal(sim.Hash(), back.Hash());
        }
    }
}
