using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Yassine, 9 Nov (10:59 and 11:00 screenshots): a belt ending on the side of another belt joins it, no merge needed; its items take turns
    // with the ones already on it. The 5 Nov "no side joins" rule is withdrawn.
    public class SideJoinTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        static int Piece(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && !w.BeltPieces.Items[p].Bridge && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }

        /// <summary>Feeds the given first tiles one item a second each (wood, stone, block in that order) for the seconds; then counts each item on the whole map's belts beyond the given tile row.</summary>
        static Dictionary<string, int> Feed(Hollowtide.Game.Sim sim, Vec2[] starts, string[] items, float seconds, Vec2 trunkEnd, int pieceCount, bool north = false)
        {
            var w = sim.World;
            var slots = new int[starts.Length];
            for (int i = 0; i < starts.Length; i++) { slots[i] = Piece(sim, starts[i]); Assert.True(slots[i] >= 0, $"a belt at {starts[i]}"); }
            for (int t = 0; t < seconds * 20; t++)
            {
                if (t % 10 == 0) for (int i = 0; i < starts.Length; i++) w.AppendItem(slots[i], sim.State.ItemIndex(items[i]), 0f);
                sim.Tick();
            }
            var seen = new Dictionary<string, int>();
            int end = Piece(sim, trunkEnd);
            Assert.True(end >= 0);
            var bi = w.BeltItems;
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                // Only the trunk past the join (the last pieceCount tiles up to the end) counts what got in.
                bool onTrunk = false;
                for (int k = 0; k < pieceCount; k++) if (w.Grid.CellOf(q.Pos) == w.Grid.CellOf(trunkEnd) - k * (north ? w.Grid.Width : 1)) onTrunk = true;
                if (!onTrunk) continue;
                for (int it = q.Head; it != -1; it = bi.next[it]) { string n = sim.Content.Tables.Items[bi.item[it]]; seen[n] = (seen.TryGetValue(n, out int c) ? c : 0) + 1; }
            }
            return seen;
        }

        [Theory]
        [InlineData("from the south", 0)]
        [InlineData("from the north", 1)]
        public void A_belt_ending_on_either_side_of_a_running_belt_joins_it(string where, int north)
        {
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 8), T(14, 8)))).Ok);                    // the trunk, east along row 8
            int y0 = north == 1 ? 12 : 4, y1 = north == 1 ? 9 : 7;
            var side = sim.Apply(new PlaceBelt(L(T(8, y0), T(8, y1))));                          // ends one tile short of the trunk, aimed at its side
            Assert.True(side.Ok, side.ToString());
            Assert.False(side.EndsBesideBelt, where + ": no merge needed");
            G.Run(sim, 20 * 2);
            Assert.Equal(BeltNext.Piece, sim.World.BeltPieces.Items[Piece(sim, T(8, y1))].NextType);
            var seen = Feed(sim, new[] { T(8, y0) }, new[] { "stone" }, 20, T(14, 8), 6);
            Assert.True(seen.TryGetValue("stone", out int s) && s > 0, where + ": the stone reaches the trunk past the join");
        }

        [Fact]
        public void A_belt_joins_onto_a_bend()
        {
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 8), T(8, 8), T(8, 14)))).Ok);           // east, then north at tile 8
            Assert.True(sim.Apply(new PlaceBelt(L(T(12, 8), T(9, 8)))).Ok);                    // from the east onto the bend's outer side
            G.Run(sim, 20 * 2);
            var seen = Feed(sim, new[] { T(12, 8) }, new[] { "stone" }, 20, T(8, 14), 6, north: true);
            Assert.True(seen.TryGetValue("stone", out int s) && s > 0, "the stone turns up the trunk");
        }

        [Fact]
        public void Two_joins_on_one_belt_both_get_in_and_share_fairly_with_a_full_trunk()
        {
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            var store = sim.Apply(new PlaceBuilding("storehouse", G.Foot(19, 6, 4), 0));
            Assert.True(store.Ok, store.ToString());
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 8), T(18, 8)))).Ok);                    // the trunk, into the storehouse
            Assert.True(sim.Apply(new PlaceBelt(L(T(7, 4), T(7, 7)))).Ok);                     // a stone join from the south at tile 7
            Assert.True(sim.Apply(new PlaceBelt(L(T(11, 12), T(11, 9)))).Ok);                  // a block join from the north at tile 11
            G.Run(sim, 20 * 2);
            var w = sim.World;
            int trunk = Piece(sim, T(2, 8)), south = Piece(sim, T(7, 4)), north = Piece(sim, T(11, 12));
            int Pile(string n) => sim.State.Pile.TryGetValue(n, out int v) ? v : 0;
            int wood0 = Pile("wood"), stone0 = Pile("stone"), block0 = Pile("block");
            // Every feeder kept topped up, so the trunk past the joins is saturated and each join must still get its turn.
            for (int t = 0; t < 20 * 60; t++)
            {
                if (t % 5 == 0) { w.AppendItem(trunk, sim.State.ItemIndex("wood"), 0f); w.AppendItem(south, sim.State.ItemIndex("stone"), 0f); w.AppendItem(north, sim.State.ItemIndex("block"), 0f); }
                sim.Tick();
            }
            int wood = Pile("wood") - wood0, stone = Pile("stone") - stone0, block = Pile("block") - block0;
            Assert.True(stone > 0 && block > 0 && wood > 0, $"all three get in: wood {wood}, stone {stone}, block {block}");
            Assert.InRange(block, (wood + stone) * 2 / 3, (wood + stone) * 3 / 2);             // the block join gets about half at its tile
            Assert.InRange(stone, wood * 2 / 3, wood * 3 / 2);                                  // and the stone about half at its own
        }
    }
}
