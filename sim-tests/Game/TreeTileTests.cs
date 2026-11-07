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
        public void A_standing_tree_takes_no_belt_and_no_junction_and_a_route_goes_round_it()
        {
            var (sim, _) = OneTree();
            Assert.Equal("forest", sim.Check(new PlaceBelt(L(T(1, 3), T(7, 3)))).Reason);
            Assert.Equal("forest", sim.Check(new PlaceBeltPiece(T(4, 3), 1)).Reason);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("belt_junction", T(4, 3), 0)).Reason); // a junction is a building: a tree stands in its way
            Assert.Equal("forest", sim.RouteBeltPoints(T(1, 3), T(4, 3)).Reason);
            var round = sim.RouteBeltPoints(T(1, 3), T(7, 3));
            Assert.True(round.Ok, round.Reason);
            Assert.True(round.Points.Count > 2, "a straight line would cross the tree");
            Assert.True(sim.Apply(new PlaceBelt(round.Points.ToList())).Ok);
            Assert.Equal(-1, sim.World.TileOut(sim.World.Grid.CellOf(T(4, 3))));
        }

        [Fact]
        public void A_bare_tree_takes_a_building_and_the_covered_stump_is_gone()
        {
            var (sim, slot) = OneTree();
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", T(4, 3), 0)).Reason);
            sim.World.Nodes.items[slot].Remaining = 0;
            int id = sim.World.Nodes.items[slot].Id;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", T(4, 3), 0));
            Assert.True(tower.Ok, tower.ToString());
            var ev = G.Run(sim, 20 * 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.NodeRemoved && e.Id == id);
            Assert.False(sim.World.Nodes.TryResolve(id, out _));
        }

        [Fact]
        public void Take_down_removes_a_tree_for_nothing_and_frees_its_tile_at_once()
        {
            var (sim, slot) = OneTree();
            int id = sim.World.Nodes.items[slot].Id;
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            Assert.True(sim.Check(new Remove(id)).Ok);
            Assert.True(sim.World.Nodes.TryResolve(id, out _));                               // a Check takes nothing down
            var r = sim.Apply(new Remove(id));
            Assert.True(r.Ok, r.ToString());
            Assert.Empty(r.Refund);
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));
            Assert.False(sim.World.Nodes.TryResolve(id, out _));
            Assert.True(sim.Check(new PlaceBelt(L(T(1, 3), T(7, 3)))).Ok, "the tile is free at once");
            Assert.Contains(sim.Tick().ToArray(), e => e.Type == (int)EventType.NodeRemoved && e.Id == id);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new Remove(id)).Reason);
        }

        [Fact]
        public void Take_down_is_for_trees_only()
        {
            var sim = G.Rich();
            var rock = sim.State.Nodes;
            for (int s = 0; s < rock.High; s++)
            {
                if (!rock.IsAlive(s) || rock.Items[s].Kind < 0 || sim.World.Blocks(rock.Items[s].Kind)) continue;
                Assert.Equal(Reasons.NotRemovable, sim.Apply(new Remove(rock.Items[s].Id)).Reason);
                return;
            }
            Assert.Fail("the map has a node that is no tree");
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
        public void A_stump_under_a_belt_is_gone_and_does_not_grow_back_when_the_belt_goes()
        {
            var (sim, slot) = OneTree();
            sim.World.Nodes.items[slot].Remaining = 0;
            int id = sim.World.Nodes.items[slot].Id;
            G.Run(sim, 21);                                                                 // the tile frees at the next whole second
            var belt = sim.Apply(new PlaceBelt(L(T(1, 3), T(7, 3))));
            Assert.True(belt.Ok, belt.ToString());
            var ev = G.Run(sim, 20 * 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.NodeRemoved && e.Id == id);
            Assert.True(sim.Apply(new RemoveBeltRun(sim.World.BeltPieces.items[sim.World.BeltOn(sim.World.Grid.CellOf(T(1, 3)))].Id)).Ok);
            G.Run(sim, 20 * 20);
            Assert.False(sim.World.Nodes.TryResolve(id, out _));
            Assert.False(sim.World.Grid.tree[sim.World.Grid.CellOf(T(4, 3))]);
        }
    }
}
