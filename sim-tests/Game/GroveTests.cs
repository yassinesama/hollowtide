using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Forests grow back (DESIGN.md, 6 Nov 21:30): a grove is the trees sharing an id without its last number. A tree gone for good is
    // replaced at one tree's regrowth time, on a free tile touching one of its trees with wood.
    public class GroveTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        const float Rate = 0.4f, Most = 8f;                                                // a tree's worth in 20 seconds
        const int ATree = 20 * 20;

        /// <summary>A tree of the test grove: radius 1 on a tile corner, so it holds 2 by 2 tiles, the trees 2 tiles apart along row 20.</summary>
        static Vec2 Tree(int i) => new Vec2(20 + 2 * i, 20);

        /// <summary>Open ground and one grove of three trees in a row (Tree 0, 1 and 2).</summary>
        static Hollowtide.Game.Sim Grove(ulong seed = 1, int trees = 3, Vec2[] at = null, int rules = World.RulesNow)
        {
            var map = G.Treeless();
            var model = G.Map().Nodes.Find(n => n.Kind == "woods");
            for (int i = 0; i < trees; i++)
                map.Nodes.Add(new MapNode { Name = "woods_test_" + (i + 1), Kind = "woods", Pos = at != null ? at[i] : Tree(i), Radius = model.Radius, Amount = Most, Purity = 1 });
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var gc = GameContent.Build(G.Content(), o.MaxRing, o.Profile);
            gc.NodeRegrow["woods"] = (Rate, Most);
            var sim = Hollowtide.Game.Sim.Create(map, gc, seed, o);
            sim.Apply(new DebugGive("wood", 500));
            return sim;
        }

        static int Trees(Hollowtide.Game.Sim sim)
        {
            int count = 0;
            for (int s = 0; s < sim.World.Nodes.High; s++)
                if (sim.World.Nodes.IsAlive(s) && sim.World.Nodes.items[s].Grove >= 0) count++;
            return count;
        }

        /// <summary>Covers the last tree's stump with a belt and lets it go.</summary>
        static void LoseTheLastTree(Hollowtide.Game.Sim sim, Vec2? tree = null)
        {
            var at = tree ?? Tree(2);
            int slot = Slot(sim, at);
            sim.World.Nodes.items[slot].Remaining = 0;
            G.Run(sim, 21);                                                                 // the tile frees at the next whole second
            int x = (int)at.x, y = (int)at.y;
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { T(x, y), T(x, y - 4) }));     // over one of the four tiles it held
            Assert.True(belt.Ok, belt.ToString());
        }

        static int Slot(Hollowtide.Game.Sim sim, Vec2 at)
        {
            for (int s = 0; s < sim.World.Nodes.High; s++)
                if (sim.World.Nodes.IsAlive(s) && sim.World.Grid.CellOf(sim.World.Nodes.items[s].Pos) == sim.World.Grid.CellOf(at)) return s;
            throw new System.InvalidOperationException("no node there");
        }

        [Theory]
        [InlineData("woods_n_3", "woods_n")]
        [InlineData("woods_wood_12_7", "woods_wood_12")]
        [InlineData("woods_n", "woods_n")]
        public void A_grove_is_the_id_without_its_last_number(string id, string grove) => Assert.Equal(grove, Hollowtide.Game.Sim.GroveOf(id));

        [Fact]
        public void A_tree_lost_sprouts_back_at_one_trees_time_touching_the_grove_and_takes_its_tile_at_once()
        {
            var sim = Grove();
            LoseTheLastTree(sim);
            var early = G.Run(sim, ATree / 2);
            Assert.DoesNotContain(early, e => e.Type == (int)EventType.NodeSprouted);
            Assert.Equal(2, Trees(sim));
            var ev = G.Run(sim, ATree / 2 + 40);
            var sprout = Assert.Single(ev, e => e.Type == (int)EventType.NodeSprouted);
            Assert.True(sim.World.Nodes.TryResolve(sprout.Id, out int s));
            ref readonly Node n = ref sim.World.Nodes.items[s];
            Assert.Equal(Most, n.Remaining);
            Assert.True(sim.World.Grid.tree[sim.World.Grid.CellOf(n.Pos)], "it blocks its tile at once");
            float near = System.Math.Min(Vec2.Dist(n.Pos, Tree(0)), Vec2.Dist(n.Pos, Tree(1)));
            Assert.True(near < 3f, $"{n.Pos} touches a tree of the grove");
            Assert.True(System.Math.Abs(n.Pos.x - Tree(0).x) % 2 == 0 && System.Math.Abs(n.Pos.y - Tree(0).y) % 2 == 0, $"{n.Pos} lands a tree's width away, on the grove's corner grid");
            Assert.NotEqual(Tree(2), n.Pos);                                                   // not under the belt
        }

        [Fact]
        public void A_grove_never_grows_above_its_most()
        {
            var sim = Grove();
            LoseTheLastTree(sim);
            G.Run(sim, ATree * 5);
            Assert.Equal(3, Trees(sim));
        }

        [Fact]
        public void Nothing_sprouts_while_regrowth_is_off()
        {
            var sim = Grove();
            LoseTheLastTree(sim);
            G.Run(sim, 40);
            int before = Trees(sim);
            sim.World.RegrowMultiplier = 0;
            for (int i = 0; i < ATree * 2; i++) { sim.World.RegrowMultiplier = 0; sim.Tick(); }
            Assert.Equal(before, Trees(sim));
        }

        [Fact]
        public void A_grove_with_no_tree_left_never_comes_back()
        {
            var sim = Grove(trees: 1);
            LoseTheLastTree(sim, Tree(0));
            G.Run(sim, ATree * 3);
            Assert.Equal(0, Trees(sim));
        }

        [Fact]
        public void A_camp_says_which_trees_it_cleared_on_the_next_tick_and_a_prebuilt_camp_says_nothing()
        {
            var sim = Grove(at: new[] { Tree(0), Tree(0) + new Vec2(0.5f, 0), Tree(1) + new Vec2(0, 2) }, rules: World.RulesOnNode - 1);   // FTT-371: the circle gatherer, before rules 146 (it clears every tree under it; from 146 it holds the one it stands on)
            int id = sim.World.Nodes.items[Slot(sim, Tree(0))].Id;
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", Tree(0), 0));             // 2 by 2 on the tree's corner: both first trees under it
            Assert.True(camp.Ok, camp.ToString());
            Assert.False(sim.World.Nodes.TryResolve(id, out _));
            var removed = sim.Tick().ToArray().Where(e => e.Type == (int)EventType.NodeRemoved).ToList();
            Assert.Equal(2, removed.Count);
            Assert.Contains(removed, e => e.Id == id);
            Assert.DoesNotContain(G.Run(sim, 3), e => e.Type == (int)EventType.NodeRemoved);

            string text = System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var hold = Hollowtide.Game.Sim.Create(MapData.FromJson(text, "maps/mountain-hold"), G.Content(), 1, TestGame.Options(so => so.MaxRing = 0));
            Assert.DoesNotContain(hold.Tick().ToArray(), e => e.Type == (int)EventType.NodeRemoved);
        }

        [Fact]
        public void A_one_tile_gap_in_a_barrier_grove_never_closes()
        {
            // A rock wall two tiles thick across the map at tile columns 28 and 29, with one gap two tiles tall at rows 0 and 1. The grove's
            // two trees stand in the wall just north of the gap, and the only spots a tree could sprout on are the gap and the spots either
            // side of it: a tree on any of them shuts the east rift out.
            var far = Tree(10);
            var sim = Grove(at: new[] { new Vec2(29, 3), new Vec2(29, 5), far });
            var g = sim.World.Grid;
            for (int c = 0; c < g.CellCount; c++) g.terrain[c] = Grid.Ground;               // the map's own ridges and lake out of the way
            for (int y = 0; y < g.Height; y++)
                foreach (int x in new[] { 28, 29 })
                {
                    int c = g.CellOf(T(x, y - g.Height / 2));
                    int row = y - g.Height / 2;
                    if (row < 0 || row > 5) g.terrain[c] = Grid.Mountain;                      // rows 0 and 1 the gap, 2 to 5 the trees
                }
            foreach (int x in new[] { 26, 27, 30, 31 })
                for (int row = 2; row <= 7; row++) g.terrain[g.CellOf(T(x, row))] = Grid.Mountain;
            int gap = g.CellOf(T(28, 0));
            const ulong east = 2;                                                           // rift_east is the second road end
            Assert.Equal(east, sim.World.RoadsReached(-1) & east);
            int gx = g.CellX(T(28, 0).x), gy = g.CellY(T(28, 0).y);                             // the box is in grid cells
            Assert.Equal(0UL, sim.World.RoadsReached(gx, gy, gx + 1, gy + 1) & east);
            LoseTheLastTree(sim, far);
            G.Run(sim, ATree * 3);
            Assert.Equal(2, Trees(sim));
            foreach (var free in new[] { gap, g.CellOf(T(29, 1)), g.CellOf(T(27, 0)), g.CellOf(T(30, 0)) }) Assert.False(g.tree[free]);
            Assert.Equal(east, sim.World.RoadsReached(-1) & east);
        }

        [Fact]
        public void The_same_seed_grows_the_same_forest()
        {
            var one = Grove(7);
            var two = Grove(7);
            foreach (var sim in new[] { one, two }) { LoseTheLastTree(sim); G.Run(sim, ATree * 2); }
            Assert.Equal(one.Hash(), two.Hash());
        }
    }
}
