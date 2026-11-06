using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Nothing builds on a standing tree, belts included (DESIGN.md, 6 Nov 20:05). T(x, y) is the centre of tile (x, y).
    public class TreeTileTests
    {
        static Vec2 T(int x, int y) => new Vec2(2 * x + 1, 2 * y + 1);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        /// <summary>Open ground and the only tree on the map on tile 4, 3, with wood enough to grow back fast.</summary>
        static (Hollowtide.Game.Sim sim, int slot) OneTree()
        {
            var map = G.Map();
            var tree = map.Nodes.Find(n => n.Kind == "woods");
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            tree.Pos = T(4, 3);
            map.Nodes.Add(tree);
            var sim = G.Rich(map: map);
            for (int s = 0; s < sim.World.Nodes.High; s++)
                if (sim.World.Nodes.IsAlive(s) && sim.World.Grid.CellOf(sim.World.Nodes.items[s].Pos) == sim.World.Grid.CellOf(tree.Pos)) return (sim, s);
            throw new System.InvalidOperationException("the tree did not land");
        }

        [Fact]
        public void A_standing_tree_takes_no_belt_and_no_fork_and_a_route_goes_round_it()
        {
            var (sim, _) = OneTree();
            Assert.Equal("forest", sim.Check(new PlaceBelt(L(T(1, 3), T(7, 3)))).Reason);
            Assert.Equal("forest", sim.Check(new PlaceBeltPiece(T(4, 3), 1)).Reason);
            Assert.Equal("forest", sim.Check(new PlaceSplitter(T(4, 3), 0)).Reason);
            Assert.Equal("forest", sim.RouteBeltPoints(T(1, 3), T(4, 3)).Reason);
            var round = sim.RouteBeltPoints(T(1, 3), T(7, 3));
            Assert.True(round.Ok, round.Reason);
            Assert.True(round.Points.Count > 2, "a straight line would cross the tree");
            Assert.True(sim.Apply(new PlaceBelt(round.Points.ToList())).Ok);
            Assert.Equal(-1, sim.World.TileOut(sim.World.Grid.CellOf(T(4, 3))));
        }

        [Fact]
        public void A_bare_tree_takes_a_building_and_waits_under_it()
        {
            var (sim, slot) = OneTree();
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", T(4, 3), 0)).Reason);
            sim.World.Nodes.items[slot].Remaining = 0;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", T(4, 3), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * (int)(4f / sim.World.Nodes.items[slot].RegrowPerSecond));
            Assert.Equal(0f, sim.World.Nodes.items[slot].Remaining);
        }

        [Fact]
        public void A_route_asked_before_a_tree_falls_or_grows_back_is_asked_again()
        {
            var (sim, slot) = OneTree();
            Assert.Equal("forest", sim.RouteBeltPoints(T(4, 3), T(7, 3)).Reason);
            sim.World.Nodes.items[slot].Remaining = 0;
            G.Run(sim, 20 * 2);
            Assert.True(sim.RouteBeltPoints(T(4, 3), T(7, 3)).Ok, "the stump is free ground");
            G.Run(sim, (int)(20 * (2f / sim.World.Nodes.items[slot].RegrowPerSecond)));
            Assert.True(sim.World.Nodes.items[slot].Remaining >= 1f);
            Assert.Equal("forest", sim.RouteBeltPoints(T(4, 3), T(7, 3)).Reason);
        }

        [Fact]
        public void A_bare_tree_under_a_belt_waits_and_grows_once_the_tile_is_free()
        {
            var (sim, slot) = OneTree();
            sim.World.Nodes.items[slot].Remaining = 0;
            G.Run(sim, 20 * 2);
            var belt = sim.Apply(new PlaceBelt(L(T(1, 3), T(7, 3))));
            float stump = sim.World.Nodes.items[slot].Remaining;
            Assert.True(belt.Ok, belt.ToString());
            int seconds = (int)(4f / sim.World.Nodes.items[slot].RegrowPerSecond);
            G.Run(sim, 20 * seconds);
            Assert.Equal(stump, sim.World.Nodes.items[slot].Remaining);
            Assert.True(sim.Apply(new RemoveBeltRun(sim.World.BeltPieces.items[sim.World.BeltOn(sim.World.Grid.CellOf(T(1, 3)))].Id)).Ok);
            G.Run(sim, 20 * seconds);
            Assert.True(sim.World.Nodes.items[slot].Remaining >= 1f, "the tile is free again");
        }
    }
}
