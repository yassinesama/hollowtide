using System.Collections.Generic;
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
            Assert.Equal(South, Click(ForkGhostSimTests.Rich(), new Vec2(-27, 7), South));
        }

        [Fact]
        public void Next_to_an_open_end_it_carries_the_belt_on()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-31, 1), new Vec2(-27, 1) })).Ok);
            Assert.Equal(East, Click(sim, new Vec2(-25, 1), North));
            Assert.True(sim.World.TileHasNext(sim.World.Grid.CellOf(new Vec2(-27, 1)), East));
        }

        [Fact]
        public void Behind_a_first_tile_it_feeds_the_belt()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-31, 1), new Vec2(-27, 1) })).Ok);
            Assert.Equal(East, Click(sim, new Vec2(-33, 1), North));
        }

        [Fact]
        public void Beside_a_giving_side_it_leaves_the_building()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBuilding("forge", new Vec2(-31, 1), 0)).Ok);   // gives east and west
            Assert.Equal(East, Click(sim, new Vec2(-29, 1), North));
        }

        [Fact]
        public void Beside_a_taking_side_it_feeds_the_building()
        {
            var sim = ForkGhostSimTests.Rich();
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-31, 1), 0)).Ok);
            Assert.Equal(West, Click(sim, new Vec2(-29, 1), North));
            Assert.True(sim.World.TileHasNext(sim.World.Grid.CellOf(new Vec2(-29, 1)), West));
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

        // The gate's ends as the ghost sends them: one edge, corner to corner, either way round.
        [Theory]
        [InlineData(-28f, -25f, -28f, -27f)]   // north to south, on a tile corner's x
        [InlineData(-27f, -24f, -25f, -24f)]   // east to west, on a tile corner's y
        public void A_gate_is_one_edge(float x0, float y0, float x1, float y1)
        {
            var sim = ForkGhostSimTests.Rich();
            var r = sim.Check(new PlaceWall(new Vec2(x0, y0), new Vec2(x1, y1), "gate"));
            Assert.True(r.Ok, r.ToString());
            Assert.Single(r.Plan);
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
            var a = new Vec2(-31, 1); var b = new Vec2(-21, 1);
            if (fromForge) Assert.True(sim.Apply(new PlaceBuilding("forge", a, 0)).Ok);
            if (toTower) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", b, 0)).Ok);
            int before = BeltTiles(sim);
            Assert.Equal(expected, TilePlan.NewTiles(5f, fromForge, toTower));
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { a, b }));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(expected, BeltTiles(sim) - before);
        }
    }
}
