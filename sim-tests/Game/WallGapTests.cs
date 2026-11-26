#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-293 (for FTT-292, his words: "there was a hole in my wall I could not see with my eyes"): the rules list the holes in the wall
    /// lines that walking monsters pass through, for the picture to mark in red. World.WallGaps says what counts.
    /// </summary>
    public class WallGapTests
    {
        static Vec2 C(float x, float y) => new Vec2(x * GameContent.TileSize, y * GameContent.TileSize);   // a tile corner, where walls start and end

        static Hollowtide.Game.Sim New()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 9000));
            return sim;
        }

        static void Wall(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b)
        {
            var r = sim.Apply(new PlaceWall(a, b, "stone"));
            Assert.True(r.Ok, r.ToString());
        }

        static List<Vec2> Gaps(Hollowtide.Game.Sim sim) { G.Run(sim, 2); return sim.World.WallGaps().ToList(); }

        static void Only(List<Vec2> gaps, Vec2 at)
        {
            Assert.Single(gaps);
            Assert.True(Vec2.Dist(gaps[0], at) < 0.01f, $"the gap at {gaps[0].x:0.##}, {gaps[0].y:0.##}, expected {at.x:0.##}, {at.y:0.##}");
        }

        [Fact]
        public void A_closed_line_has_no_gap()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(20, 14));
            Assert.Empty(Gaps(sim));
        }

        [Fact]
        public void A_line_missing_one_piece_gives_that_gap_and_none_once_it_is_built()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(15, 14));
            Wall(sim, C(16, 14), C(20, 14));
            Only(Gaps(sim), C(15.5f, 14));
            Wall(sim, C(15, 14), C(16, 14));
            Assert.Empty(Gaps(sim));
        }

        [Fact]
        public void A_diagonal_leak_gives_the_tile_it_crosses()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(15, 14));
            Wall(sim, C(16, 15), C(20, 15));   // one tile up and on: a walker goes through tile (15, 14) between the two ends
            Only(Gaps(sim), C(15.5f, 14.5f));
        }

        [Fact]
        public void A_missing_corner_gives_the_corner_tile()
        {
            var sim = New();
            Wall(sim, C(10, 15), C(10, 20));   // north from (10, 15)
            Wall(sim, C(11, 14), C(16, 14));   // east from (11, 14): the corner tile (10, 14) is open
            Only(Gaps(sim), C(10.5f, 14.5f));
        }

        /// <summary>Rock (or a plateau's cliff, raised) on the tiles x 21 to 26, y 8 to 20: the wall's own ground ends at x 21.</summary>
        static Hollowtide.Game.Sim Against(bool cliff)
        {
            var sim = New();
            var g = sim.World.Grid;
            for (int x = 21; x <= 26; x++)
                for (int y = 8; y <= 20; y++)
                {
                    int c = g.CellOf(G.T(x, y));
                    if (cliff) g.level[c] = 1; else g.terrain[c] = Grid.Mountain;
                }
            sim.World.MarkFlowDirty();
            return sim;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_wall_ending_one_tile_short_of_rock_or_a_cliff_gives_that_gap(bool cliff)
        {
            var sim = Against(cliff);
            Wall(sim, C(10, 14), C(20, 14));
            Only(Gaps(sim), C(20.5f, 14));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_wall_up_to_the_rock_or_two_tiles_short_gives_none(bool cliff)
        {
            var sim = Against(cliff);
            Wall(sim, C(10, 14), C(21, 14));
            Assert.Empty(Gaps(sim));
            var wide = Against(cliff);
            Wall(wide, C(10, 14), C(19, 14));                                                     // an opening two tiles wide: he sees it
            Assert.Empty(Gaps(wide));
        }

        [Fact]
        public void Two_walls_side_by_side_are_not_a_gap()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(20, 14));
            Wall(sim, C(10, 15), C(20, 15));   // a double wall: its ends are one step apart, but neither runs away from the other
            Assert.Empty(Gaps(sim));
        }

        [Fact]
        public void The_search_runs_only_when_a_wall_or_building_changes()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(15, 14));
            Wall(sim, C(16, 14), C(20, 14));
            Gaps(sim);
            int searches = sim.World.WallGapSearches;
            for (int i = 0; i < 20 * 5; i++) { sim.Tick(); sim.World.WallGaps(); }
            Assert.Equal(searches, sim.World.WallGapSearches);
            Wall(sim, C(15, 14), C(16, 14));
            sim.Tick();
            sim.World.WallGaps();
            Assert.Equal(searches + 1, sim.World.WallGapSearches);
        }

        [Fact]
        public void The_snapshot_carries_the_gaps()
        {
            var sim = New();
            Wall(sim, C(10, 14), C(15, 14));
            Wall(sim, C(16, 14), C(20, 14));
            G.Run(sim, 2);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.Equal(1, s.WallGapCount);
            Assert.Equal(C(15.5f, 14).x, s.WallGapX[0], 3);
            Assert.Equal(C(15.5f, 14).y, s.WallGapY[0], 3);
        }
    }
}
