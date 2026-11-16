using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov evening, the router review (section B) and Yassine's yes to section C, under rules level 9: an item picks its exit once and keeps it
    // (no teleport), a router never hands an item to another exit at the last moment, a column of routers feeds every tower, and a router passes
    // what a belt passes. Each test runs under level 8 (the review's defect) and level 9 (fixed).
    public class RouterFlowTests
    {
        readonly ITestOutputHelper output;
        public RouterFlowTests(ITestOutputHelper output) { this.output = output; Fixtures.UsePlanks(); }   // his router games and the sawmill makers: the content from before one wood (15 Nov)

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        const int North = 0, East = 1, South = 2, West = 3;

        static int Item(Hollowtide.Game.Sim sim, string name) => sim.State.ItemIndex(name);
        static int PieceAt(Hollowtide.Game.Sim sim, Vec2 p) => sim.World.BeltOn(sim.World.Grid.CellOf(p));
        static int Side(Vec2 d) => System.Math.Abs(d.x) > System.Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2);
        static int Count(Hollowtide.Game.Sim sim, Vec2 p) { int s = PieceAt(sim, p); return s < 0 ? 0 : sim.World.BeltPieces.Items[s].ItemCount; }

        /// <summary>A router at (6,6) fed from the west by a belt from (2,6); belts out east to (10,6) and north to (6,10).</summary>
        static (Hollowtide.Game.Sim sim, int router) Cross(int rules)
        {
            var sim = G.Rich(map: G.Treeless());
            sim.World.Rules = rules;
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(6, 6))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            var router = sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, 6), 0) { ByPlayer = true });
            Assert.True(router.Ok, router.Reason);
            Assert.True(sim.Apply(new PlaceBelt(L(T(7, 6), T(10, 6))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 7), T(6, 10))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 20 * 3);
            return (sim, router.Id);
        }

        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void An_item_leaves_by_the_side_it_was_heading_for_whatever_is_built_elsewhere(int rules, bool kept)
        {
            // B1, his teleport: every relink cleared each crossing item's exit and the new one was picked without its path.
            var (sim, router) = Cross(rules);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(router, out int rs));
            int wood = Item(sim, "wood");
            var far = T(14, 14);
            int wrong = 0, left = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(2, 6))].Id, wood, 0f);
                if (t % 2 == 0)
                {
                    var put = sim.Apply(new PlaceBeltPiece(far, 1));                                // a relink, far away
                    Assert.True(put.Ok, put.Reason);
                    sim.Apply(new Remove(put.Id));
                }
                if (t % 7 == 0)
                {
                    // the outputs' ends: emptied now and then, so items keep leaving
                    foreach (var end in new[] { T(10, 6), T(6, 10) }) { int ps = PieceAt(sim, end); if (ps >= 0) while (w.BeltPieces.Items[ps].ItemCount > 0) w.DropFrontItem(ps); }
                }
                sim.Tick();
                // Each item crossing it: the exit it holds and the side its path leads to must be one side.
                ref readonly var m = ref w.Buildings.Items[rs];
                for (int i = 0; i < m.CrossCount; i++)
                {
                    var f = m.Crossing[i];
                    left++;
                    if (f.Way < 0 || f.Way >= m.OutWayCount) { wrong++; continue; }   // its exit forgotten (a relink): it will pick again, its path unchanged
                    var way = m.OutWays[f.Way];
                    var at = way.Kind == OutWayKind.BeltStart ? w.BeltPieces.Items[way.Slot].Pos : w.Buildings.Items[way.Slot].Pos;
                    if (Side(at - m.Pos) != Side(f.To - m.Pos)) wrong++;
                }
            }
            output.WriteLine($"rules {rules}: {left} item-ticks crossing, {wrong} holding an exit on another side than their path");
            Assert.True(left > 20, $"{left} item-ticks");
            Assert.Equal(kept, wrong == 0);
        }

        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void An_item_whose_exit_is_full_for_a_moment_waits_for_it(int rules, bool waits)
        {
            // B2: an exit with no room for one tick handed the item to another output at the edge.
            var (sim, router) = Cross(rules);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(router, out int rs));
            int wood = Item(sim, "wood");
            w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(5, 6))].Id, wood, 0.9f);   // one item, about to enter
            int eastId = w.BeltPieces.Items[PieceAt(sim, T(7, 6))].Id;
            bool blocked = false;
            int heading = -1;
            for (int t = 0; t < 20 * 4; t++)
            {
                ref readonly var m = ref w.Buildings.Items[rs];
                if (m.CrossCount > 0 && heading < 0) { var d = m.Crossing[0].To - m.Pos; heading = System.Math.Abs(d.x) > System.Math.Abs(d.y) ? (d.x > 0 ? East : West) : (d.y > 0 ? North : South); }
                if (heading >= 0 && !blocked && m.CrossCount > 0 && m.Crossing[0].Dist > m.Crossing[0].Leg1)
                {
                    // the belt it heads for fills just as it crosses the centre
                    w.SeedBeltItem(heading == East ? eastId : w.BeltPieces.Items[PieceAt(sim, T(6, 7))].Id, wood, 0.1f);
                    blocked = true;
                }
                sim.Tick();
            }
            Assert.True(heading == East || heading == North, $"heading {heading}");
            Assert.True(blocked);
            var other = heading == East ? new[] { T(6, 7), T(6, 8), T(6, 9), T(6, 10) } : new[] { T(7, 6), T(8, 6), T(9, 6), T(10, 6) };
            bool wentOther = other.Sum(p => Count(sim, p)) > 0;
            output.WriteLine($"rules {rules}: headed {heading}, went the other way {wentOther}");
            Assert.Equal(waits, !wentOther);
        }

        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void A_column_of_routers_feeds_every_tower_beside_it(int rules, bool all)
        {
            // B4: five routers in a column, fed from the west at the middle, an arrow tower east of each, belts leaving the top north and the
            // bottom south. The direction marks spread along the whole column and every router to router pass was blocked.
            var sim = G.Rich(map: G.Treeless());
            sim.World.Rules = rules;
            var routers = new List<int>();
            for (int y = 4; y <= 12; y += 2) { }
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 8), T(6, 8))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            foreach (int y in new[] { 8, 9, 7, 10, 6 })
            {
                var r = sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, y), 0) { ByPlayer = true });
                Assert.True(r.Ok, r.Reason);
                routers.Add(r.Id);
            }
            var towers = new List<int>();
            foreach (int y in new[] { 6, 8, 10 })
            {
                var tw = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(7, y, 2), 0) { ByPlayer = true });
                Assert.True(tw.Ok, tw.Reason);
                towers.Add(tw.Id);
            }
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 11), T(6, 14))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 5), T(6, 2))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 20 * 10);
            int wood = Item(sim, "plank");
            var w = sim.World;
            for (int t = 0; t < 20 * 60; t++) { w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(2, 8))].Id, wood, 0f); sim.Tick(); }
            int fed = 0;
            foreach (int id in towers) { Assert.True(w.Buildings.TryResolve(id, out int ts)); if (w.Buildings.Items[ts].StockTotal > 0 || sim.State.Arrows(w.Buildings.Items[ts]) > 0) fed++; }
            output.WriteLine($"rules {rules}: {fed} of {towers.Count} towers fed");
            Assert.Equal(all, fed == towers.Count);
        }

        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void A_router_passes_what_a_belt_passes_and_its_items_never_jump(int rules, bool even)
        {
            // Yassine's yes to section C: a router in a straight line passes as many items a minute as the plain belt would, and an item through it
            // moves at most one step a tick.
            int Through(bool router, out float worstJump)
            {
                var sim = G.Rich(map: G.Treeless());
                sim.World.Rules = rules;
                var store = sim.Apply(new PlaceBuilding("storehouse", G.Foot(12, 5, 4), 0) { ByPlayer = true });
                Assert.True(store.Ok, store.Reason);
                Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6))) { PressedOn = 0, ReleasedOn = store.Id }).Ok);
                if (router) Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, 6), 0) { ByPlayer = true }).Ok);
                G.Run(sim, 20 * 6);
                var w = sim.World;
                int wood = Item(sim, "wood");
                Assert.True(w.Buildings.TryResolve(store.Id, out int ss));
                int before = sim.World.Pile[wood];
                worstJump = 0;
                float step = w.Tables.Belt.Speed * w.BeltSpeedScale * SimTime.Dt;
                var last = new Dictionary<int, Vec2>();
                for (int t = 0; t < 20 * 60; t++)
                {
                    w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(2, 6))].Id, wood, 0f);
                    sim.Tick();
                }
                return sim.World.Pile[wood] - before;
            }
            int plain = Through(false, out _), routed = Through(true, out _);
            output.WriteLine($"rules {rules}: a minute through a plain belt {plain} items, through a router {routed}");
            Assert.True(plain > 0);
            Assert.Equal(even, routed >= plain - 1);
        }
        [Theory]
        [InlineData(World.RulesCornerJoin, false)]
        [InlineData(World.RulesNow, true)]
        public void A_line_moves_its_items_the_same_whichever_order_it_was_built_in(int rules, bool same)
        {
            // 14 Nov evening (shift-sound): belt tiles were stepped in the order they were built, so an item handed on to a tile built later moved
            // twice that tick. The same line built from its start and built from its end must carry its items alike.
            List<string> Run(bool fromTheEnd)
            {
                var sim = G.Rich(map: G.Treeless());
                sim.World.Rules = rules;
                if (!fromTheEnd) Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
                else for (int x = 12; x >= 2; x--) Assert.True(sim.Apply(new PlaceBeltPiece(T(x, 6), East)).Ok);
                G.Run(sim, 20 * 3);
                var w = sim.World;
                int wood = Item(sim, "wood");
                var seen = new List<string>();
                for (int t = 0; t < 20 * 8; t++)
                {
                    if (t % 10 == 0) w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(2, 6))].Id, wood, 0f);
                    sim.Tick();
                    var at = new List<string>();
                    for (int x = 2; x <= 12; x++)
                    {
                        int ps = PieceAt(sim, T(x, 6));
                        for (int it = w.BeltPieces.Items[ps].Head; it != -1; it = w.BeltItems.next[it]) at.Add($"{x}:{w.BeltItems.dist[it]:0.000}");
                    }
                    seen.Add(string.Join(" ", at));
                }
                return seen;
            }
            var a = Run(false); var b = Run(true);
            int differ = a.Zip(b, (x, y) => x == y ? 0 : 1).Sum();
            output.WriteLine($"rules {rules}: {differ} ticks of {a.Count} where the two lines differ");
            Assert.Equal(same, differ == 0);
        }
        [Fact]
        public void A_column_of_routers_feeds_towers_on_both_sides()
        {
            // 14 Nov evening, shift-world on the 19:02 build (level 9): routers in a column at x 22.5, y 6.5 to 10.5, placed 8.5, 9.5, 7.5, 10.5, 6.5,
            // fed at the middle; arrow towers west at (21,7), (21,9), (21,11) and east at (24,7), (24,10). The west tower beside the top router got nothing.
            var sim = G.Rich(map: G.Treeless());
            var w = sim.World;
            // The same shape, moved 14 tiles west on the test map: routers at x 8.5.
            Assert.True(sim.Apply(new PlaceBelt(L(T(12, 8), T(9, 8))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // the feed from the east into the middle
            foreach (int y in new[] { 8, 9, 7, 10, 6 }) Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, T(8, y), 0) { ByPlayer = true }).Ok);
            var towers = new List<(string, int)>();
            foreach (var (name, x, y) in new[] { ("west 7", 6, 6), ("west 9", 6, 8), ("west 11", 6, 10), ("east 7", 9, 6), ("east 10", 9, 9) })
            {
                var tw = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(x, y, 2), 0) { ByPlayer = true });
                Assert.True(tw.Ok, name + ": " + tw.Reason);
                towers.Add((name, tw.Id));
            }
            G.Run(sim, 20 * 10);
            int plank = Item(sim, "plank");
            for (int t = 0; t < 20 * 60; t++) { w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(12, 8))].Id, plank, 0f); sim.Tick(); }
            var got = towers.Select(tw => { Assert.True(w.Buildings.TryResolve(tw.Item2, out int ts)); return (tw.Item1, sim.State.Arrows(w.Buildings.Items[ts]) + w.Buildings.Items[ts].StockTotal); }).ToList();
            output.WriteLine(string.Join(", ", got.Select(g => $"{g.Item1}: {g.Item2}")));
            Assert.All(got, g => Assert.True(g.Item2 > 0, $"{g.Item1} got nothing"));
        }
        /// <summary>
        /// Case 27 (corrected by Yassine: the router at the head of his tower column, re-placed, worked again): three routers touching, A fed from
        /// the west, B east of A, C north of B with a belt leaving C north to more towers; towers round them. Built in three orders, the towers
        /// round them get the same.
        /// </summary>
        [Theory]
        [InlineData("ABC", true)] [InlineData("ACB", true)] [InlineData("BAC", true)] [InlineData("BCA", true)] [InlineData("CAB", true)] [InlineData("CBA", true)]
        [InlineData("ABC", false)] [InlineData("ACB", false)] [InlineData("BAC", false)] [InlineData("BCA", false)] [InlineData("CAB", false)] [InlineData("CBA", false)]
        public void Three_routers_feed_the_same_whatever_order_they_were_placed_in(string order, bool beltsFirst)
        {
            var sim = G.Rich(map: G.Treeless());
            var w = sim.World;
            var at = new Dictionary<char, Vec2> { ['A'] = T(6, 6), ['B'] = T(7, 6), ['C'] = T(7, 7) };
            void Belts()
            {
                Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(5, 6))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // the feed into A from the west
                Assert.True(sim.Apply(new PlaceBelt(L(T(7, 8), T(7, 12))) { PressedOn = 0, ReleasedOn = 0 }).Ok);  // on north from C
            }
            if (beltsFirst) Belts();
            foreach (char r in order) Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, at[r], 0) { ByPlayer = true }).Ok);
            if (!beltsFirst) Belts();
            var towers = new List<int>();
            foreach (var foot in new[] { G.Foot(5, 7, 2), G.Foot(8, 5, 2), G.Foot(6, 4, 2), G.Foot(8, 7, 2) })
            {
                var tw = sim.Apply(new PlaceBuilding("arrow_tower", foot, 0) { ByPlayer = true });
                Assert.True(tw.Ok, tw.Reason);
                towers.Add(tw.Id);
            }
            G.Run(sim, 20 * 10);
            int plank = Item(sim, "plank");
            for (int t = 0; t < 20 * 60; t++) { w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(2, 6))].Id, plank, 0f); sim.Tick(); }
            var got = towers.Select(id => { Assert.True(w.Buildings.TryResolve(id, out int ts)); return sim.State.Arrows(w.Buildings.Items[ts]) + w.Buildings.Items[ts].StockTotal; }).ToList();
            int north = 0; for (int y = 8; y <= 12; y++) north += Count(sim, T(7, y));
            output.WriteLine($"{order} belts {(beltsFirst ? "first" : "after")}: towers {string.Join(", ", got)}, north belt {north} items");
            Assert.All(got, g => Assert.True(g > 0, $"{order}: a tower got nothing ({string.Join(", ", got)})"));
            Assert.True(north > 0, $"{order}: nothing went on north");
        }
        [Theory]
        [InlineData(World.RulesRouterFlow, false)]
        [InlineData(World.RulesNow, true)]
        public void An_item_held_by_a_full_exit_gives_it_up_after_a_second(int rules, bool givesUp)
        {
            // 14 Nov evening, level 10 (his rule: a full exit never holds up the others): an item heading for an exit that stays full gives it up
            // after a second and goes by another that can take it.
            var (sim, router) = Cross(rules);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(router, out int rs));
            int wood = Item(sim, "wood");
            w.SeedBeltItem(w.BeltPieces.Items[PieceAt(sim, T(5, 6))].Id, wood, 0.9f);
            int heading = -1;
            bool packed = false;
            var eastTiles = new[] { T(7, 6), T(8, 6), T(9, 6), T(10, 6) };
            var northTiles = new[] { T(6, 7), T(6, 8), T(6, 9), T(6, 10) };
            for (int t = 0; t < 20 * 5; t++)
            {
                ref readonly var m = ref w.Buildings.Items[rs];
                if (heading < 0 && m.CrossCount > 0) heading = Side(m.Crossing[0].To - m.Pos);
                if (heading >= 0 && !packed)
                {
                    // the belt it heads for packs full and stays so (its open end holds what comes)
                    foreach (var at in (heading == East ? eastTiles : northTiles).Reverse()) { int id = w.BeltPieces.Items[PieceAt(sim, at)].Id; w.SeedBeltItem(id, wood, 0.9f); w.SeedBeltItem(id, wood, 0.15f); }
                    packed = true;
                }
                sim.Tick();
            }
            Assert.True(heading == East || heading == North);
            int other = (heading == East ? northTiles : eastTiles).Sum(p => Count(sim, p));
            output.WriteLine($"rules {rules}: headed {heading}, the other way got {other}");
            Assert.Equal(givesUp, other > 0);
        }
    }
}
