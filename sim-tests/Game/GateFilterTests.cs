using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 32 (Yassine: small belt blocks, each doing one thing, composed into circuits): the gate (open a plain belt, closed it takes
    /// nothing, so the piece feeding it reads that way as full) and the filter (takes only its item). His case: wood into an overflow junction,
    /// its front through a gate to the tower line, the rest to storage.
    /// </summary>
    public class GateFilterTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        static Hollowtide.Game.Sim New(int rules = World.RulesNow)
        {
            var c = G.Content();
            c.Buildings["belt_gate"] = JObject.Parse(@"{""group"": ""belts"", ""shape"": ""junction"", ""level"": 1, ""ring"": 0, ""buildSeconds"": 1, ""cost"": {""wood"": 2}, ""hp"": 60, ""repairShare"": 0.5, ""tiles"": 1, ""kind"": ""merge"", ""beltGate"": true, ""front"": ""south""}");
            c.Buildings["belt_filter"] = JObject.Parse(@"{""group"": ""belts"", ""shape"": ""junction"", ""level"": 1, ""ring"": 0, ""buildSeconds"": 1, ""cost"": {""wood"": 3}, ""hp"": 60, ""repairShare"": 0.5, ""tiles"": 1, ""kind"": ""merge"", ""beltFilter"": true, ""front"": ""south""}");
            c.Buildings["watcher"] = JObject.Parse(@"{""group"": ""belts"", ""level"": 1, ""ring"": 0, ""buildSeconds"": 1, ""cost"": {""wood"": 1}, ""hp"": 60, ""repairShare"": 0.5, ""tiles"": 1, ""watcher"": true, ""emptySeconds"": 3, ""front"": ""north""}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static int Place(Hollowtide.Game.Sim sim, string kind, Vec2 at, int rot = 0)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, rot));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static int Belt(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(new List<Vec2>(points)));
            Assert.True(r.Ok, $"{r} {string.Join(" ", points)}");
            return r.Id;
        }

        static int ItemsOn(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b)
        {
            int n = 0;
            var g = sim.World.Grid;
            int x0 = g.CellX(System.Math.Min(a.x, b.x)), x1 = g.CellX(System.Math.Max(a.x, b.x)), y0 = g.CellY(System.Math.Min(a.y, b.y)), y1 = g.CellY(System.Math.Max(a.y, b.y));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int s = sim.World.BeltOn(y * g.Width + x);
                    if (s >= 0) n += sim.World.BeltPieces.Items[s].ItemCount;
                }
            return n;
        }

        static void Feed(Hollowtide.Game.Sim sim, int belt, int count, string what = "wood")
        {
            int wood = sim.State.ItemIndex(what);
            for (int i = 0; i < count; i++)
            {
                Assert.True(sim.World.BeltPieces.TryResolve(belt, out int p));
                sim.World.AppendItem(p, wood, 0f);
                G.Run(sim, 20);
            }
            G.Run(sim, 20 * 4);
        }

        /// <summary>Wood belt in from the north into an overflow junction whose front (west) goes through a piece to the tower line; east is storage.</summary>
        static (Hollowtide.Game.Sim sim, int input, int piece) Circuit(string piece, int rules = 0)
        {
            var sim = New();
            if (rules > 0) sim.World.Rules = rules;
            Place(sim, "belt_overflow", T(6, 4), 90);                                            // front south turned 90: west
            int p = Place(sim, piece, T(5, 4), 90);                                              // its front west too
            int input = Belt(sim, T(6, 9), T(6, 5));
            Belt(sim, T(4, 4), T(1, 4));                                                         // the tower line
            Belt(sim, T(7, 4), T(11, 4));                                                        // storage
            G.Run(sim, 20 * 3);
            return (sim, input, p);
        }

        [Fact]
        public void A_closed_gate_sends_all_the_wood_to_storage_an_open_one_to_the_towers_first()
        {
            var (sim, input, gate) = Circuit("belt_gate");
            Assert.True(sim.World.GateOpen(gate));
            Assert.True(sim.Apply(new FlipGate(gate)).Ok);
            Assert.False(sim.World.GateOpen(gate));
            Feed(sim, input, 4);
            Assert.Equal(0, ItemsOn(sim, T(1, 4), T(4, 4)));                                     // closed: none to the towers
            Assert.Equal(4, ItemsOn(sim, T(7, 4), T(11, 4)));                                    // all to storage

            var seen = new List<SimEvent>();
            var r = sim.Apply(new FlipGate(gate));
            Assert.True(r.Ok);
            seen.AddRange(G.Run(sim, 1));
            Assert.Contains(seen, e => e.Type == (int)EventType.GateFlipped && e.Id == gate && e.Kind == 1);
            Feed(sim, input, 3);
            Assert.Equal(3, ItemsOn(sim, T(1, 4), T(4, 4)));                                     // open: to the towers first
            Assert.Equal(4, ItemsOn(sim, T(7, 4), T(11, 4)));
            Assert.Equal(Reasons.NotAGate, sim.Apply(new FlipGate(input)).Reason);

            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.True(s.BuildingGateOpen[System.Array.IndexOf(s.BuildingId, gate, 0, s.BuildingCount)]);
        }

        [Fact]
        public void Before_rules_32_a_closed_gate_still_passed_the_wood()
        {
            var (sim, input, gate) = Circuit("belt_gate", World.RulesGates - 1);
            sim.World.SetGate(gate, false);
            Feed(sim, input, 4);
            Assert.True(ItemsOn(sim, T(1, 4), T(4, 4)) > 0);
        }

        /// <summary>Wood and arrows in from the north into a filter at (6, 4): straight on is south, its yellow arrow west (front south turned 90).</summary>
        static (Hollowtide.Game.Sim sim, int input, int filter) Line(bool sideBelt, int rules = World.RulesNow, bool straightBelt = true)
        {
            var sim = New(rules);
            int f = Place(sim, "belt_filter", T(6, 4), 90);
            int input = Belt(sim, T(6, 9), T(6, 5));
            if (straightBelt) Belt(sim, T(6, 3), T(6, 0));                                       // straight on: storage
            if (sideBelt) Belt(sim, T(5, 4), T(1, 4));                                           // the yellow arrow side: the towers
            G.Run(sim, 20 * 3);
            return (sim, input, f);
        }

        [Fact]
        public void A_filter_turns_its_item_aside_and_lets_the_rest_carry_on_straight()
        {
            var (sim, input, filter) = Line(true);
            Feed(sim, input, 2);                                                                 // none chosen: a plain belt
            Assert.Equal(2, ItemsOn(sim, T(6, 0), T(6, 3)));
            Assert.True(sim.Apply(new SetFilter(filter, "arrow")).Ok);
            Assert.Equal(sim.State.ItemIndex("arrow"), sim.World.FilterOf(filter));
            Feed(sim, input, 2);                                                                 // wood: straight on
            Feed(sim, input, 3, "arrow");                                                        // arrows: aside
            Assert.Equal(4, ItemsOn(sim, T(6, 0), T(6, 3)));
            Assert.Equal(3, ItemsOn(sim, T(1, 4), T(5, 4)));
            Assert.Equal(Reasons.UnknownKind, sim.Apply(new SetFilter(filter, "nothing")).Reason);
            Assert.Equal(Reasons.NotAFilter, sim.Apply(new SetFilter(input, "wood")).Reason);

            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, filter, 0, s.BuildingCount);
            Assert.Equal(3, s.BuildingFilterSide[i]);                                            // west
            Assert.Equal(sim.State.ItemIndex("arrow"), s.BuildingFilterItem[i]);
        }

        [Fact]
        public void With_no_way_out_aside_its_item_carries_on_straight_and_never_jams_the_line()
        {
            var (sim, input, filter) = Line(false);
            Assert.True(sim.Apply(new SetFilter(filter, "arrow")).Ok);
            Feed(sim, input, 3, "arrow");
            Assert.Equal(3, ItemsOn(sim, T(6, 0), T(6, 3)));
        }

        /// <summary>
        /// 27 Nov, FTT-378 (his live bug, a copper filter with no straight exit threw everything out of its side: "It's not priority, though:
        /// filtered items go there"): the side takes ONLY the picked item. Stone and copper into a copper filter whose straight way has no belt:
        /// copper goes aside, stone never does (it waits at the filter).
        /// </summary>
        [Fact]
        public void With_no_way_straight_on_only_the_picked_item_takes_the_side_the_rest_waits()
        {
            var (sim, input, filter) = Line(true, straightBelt: false);
            Assert.True(sim.Apply(new SetFilter(filter, "copper")).Ok);
            Feed(sim, input, 3, "copper");
            int copper = ItemsOn(sim, T(1, 4), T(5, 4));
            Feed(sim, input, 3, "stone");
            Feed(sim, input, 2, "copper");
            var (copperAside, stoneAside) = Count(sim, T(1, 4), T(5, 4), "copper", "stone");
            Assert.Equal(3, copper);                                                             // the copper went aside
            Assert.Equal(0, stoneAside);                                                         // no stone ever takes the side
            Assert.Equal(3, copperAside);                                                        // and the copper behind the stone waits with it
        }

        /// <summary>
        /// FTT-378, his layout: the belt comes in opposite the yellow arrow, so straight on IS the yellow side, and it is the only way out. Copper
        /// goes out there; stone never does, it waits at the filter.
        /// </summary>
        [Fact]
        public void Fed_from_opposite_its_arrow_only_the_picked_item_leaves_by_the_arrow()
        {
            var sim = New();
            int filter = Place(sim, "belt_filter", T(6, 4), 90);                                 // yellow arrow west
            int input = Belt(sim, T(11, 4), T(7, 4));                                            // in from the east
            Belt(sim, T(5, 4), T(1, 4));                                                         // out west, under the arrow: the only way out
            G.Run(sim, 20 * 3);
            Assert.True(sim.Apply(new SetFilter(filter, "copper")).Ok);
            Feed(sim, input, 2, "copper");
            Feed(sim, input, 2, "stone");
            Feed(sim, input, 2, "copper");
            var (copperOut, stoneOut) = Count(sim, T(1, 4), T(5, 4), "copper", "stone");
            Assert.Equal(0, stoneOut);                                                           // no stone out of the side
            Assert.Equal(2, copperOut);                                                          // the copper before the stone went; the rest waits behind it
        }

        /// <summary>FTT-378: with both ways out, copper only aside and stone only straight on.</summary>
        [Fact]
        public void With_both_ways_copper_only_aside_and_stone_only_straight()
        {
            var (sim, input, filter) = Line(true);
            Assert.True(sim.Apply(new SetFilter(filter, "copper")).Ok);
            for (int i = 0; i < 3; i++) { Feed(sim, input, 1, "stone"); Feed(sim, input, 1, "copper"); }
            Assert.Equal((3, 3), (ItemsOn(sim, T(6, 0), T(6, 3)), ItemsOn(sim, T(1, 4), T(5, 4))));
            Assert.Equal((0, 3), Count(sim, T(6, 0), T(6, 3), "copper", "stone"));
            Assert.Equal((3, 0), Count(sim, T(1, 4), T(5, 4), "copper", "stone"));
        }

        /// <summary>Of the items on the belts between a and b, how many are of each of two kinds.</summary>
        static (int a, int b) Count(Hollowtide.Game.Sim sim, Vec2 from, Vec2 to, string first, string second)
        {
            int ia = sim.State.ItemIndex(first), ib = sim.State.ItemIndex(second), na = 0, nb = 0;
            var w = sim.World; var g = w.Grid;
            int x0 = g.CellX(System.Math.Min(from.x, to.x)), x1 = g.CellX(System.Math.Max(from.x, to.x)), y0 = g.CellY(System.Math.Min(from.y, to.y)), y1 = g.CellY(System.Math.Max(from.y, to.y));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int s = w.BeltOn(y * g.Width + x);
                    if (s < 0) continue;
                    var bi = w.BeltItems;
                    for (int i = 0; i < bi.High; i++) if (bi.IsAlive(i) && bi.piece[i] == s) { if (bi.item[i] == ia) na++; else if (bi.item[i] == ib) nb++; }
                }
            return (na, nb);
        }

        /// <summary>
        /// 26 Nov, rules 137 (card filter-blocks, his words: "if the lane gets stuck ... it should really block instead of not filtering"): arrows
        /// into a filter for arrows whose aside belt ends in nothing and fills. Arrows that reach the straight belt.
        /// </summary>
        int ArrowsStraightOnWithTheLaneFull(int rules, out Hollowtide.Game.Sim sim)
        {
            var line = Line(true, rules); sim = line.sim; int input = line.input, filter = line.filter;
            Assert.True(sim.Apply(new SetFilter(filter, "arrow")).Ok);
            Feed(sim, input, 20, "arrow");
            return ItemsOn(sim, T(6, 0), T(6, 3));
        }

        [Fact]
        public void A_filter_whose_lane_is_full_holds_its_item_and_lets_it_go_when_the_lane_moves()
        {
            int straight = ArrowsStraightOnWithTheLaneFull(World.RulesNow, out var sim);
            int aside = ItemsOn(sim, T(1, 4), T(5, 4));
            Assert.Equal(0, straight);                                                           // no arrow past the filter the wrong way
            Belt(sim, T(0, 4), T(-4, 4));                                                        // the aside lane carries on west: it moves again
            G.Run(sim, 20 * 10);
            Assert.Equal(0, ItemsOn(sim, T(6, 0), T(6, 3)));
            Assert.True(ItemsOn(sim, T(-4, 4), T(5, 4)) > aside, $"the held arrows went aside once the lane moved ({aside} before)");
            Assert.True(ArrowsStraightOnWithTheLaneFull(World.RulesFilterHolds - 1, out _) > 0, "before rules 137 the arrows went straight on");
        }

        [Fact]
        public void His_case_a_watcher_on_the_arrow_belt_opens_the_wood_gate_only_when_the_arrows_run_out()
        {
            var (sim, input, gate) = Circuit("belt_gate");
            int arrows = Belt(sim, T(5, 6), T(5, 10));                                           // the arrow line, running north past the watcher
            int watcher = Place(sim, "watcher", T(5, 5));                                        // touches the gate (south of it), faces the arrow belt
            int wood = sim.State.ItemIndex("wood"), arrow = sim.State.ItemIndex("arrow");
            var seen = new List<SimEvent>();
            for (int i = 0; i < 4; i++)
            {
                Assert.True(sim.World.BeltPieces.TryResolve(arrows, out int ap)); sim.World.AppendItem(ap, arrow, 0f);
                Assert.True(sim.World.BeltPieces.TryResolve(input, out int wp)); sim.World.AppendItem(wp, wood, 0f);
                seen.AddRange(G.Run(sim, 20));
            }
            seen.AddRange(G.Run(sim, 20 * 2));
            Assert.False(sim.World.SignalOn(watcher));
            Assert.False(sim.World.GateOpen(gate));
            Assert.Equal(0, ItemsOn(sim, T(1, 4), T(4, 4)));                                     // arrows flowing: the wood goes to storage
            Assert.Equal(4, ItemsOn(sim, T(7, 4), T(11, 4)));

            seen.AddRange(G.Run(sim, 20 * 5));                                                   // the arrows have run out
            Assert.True(sim.World.SignalOn(watcher));
            Assert.Contains(seen, e => e.Type == CoreEvents.SignalChanged && e.Id == watcher && e.Kind == 1);
            Feed(sim, input, 3);
            Assert.Equal(3, ItemsOn(sim, T(1, 4), T(4, 4)));                                     // now the wood goes to the towers

            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.True(s.BuildingSignalOn[System.Array.IndexOf(s.BuildingId, watcher, 0, s.BuildingCount)]);
        }

        /// <summary>
        /// 19 Nov night (world's barshots, "the arrow and wood case", on today's content rows): content's watcher fronts south at rotation 0, so on
        /// his layout it is turned 180 to face the arrow belt north of it. Facing the gate instead (rotation 0) it watches no belt and stays lit.
        /// </summary>
        [Theory]
        [InlineData(180, true)]
        [InlineData(0, false)]
        public void His_case_on_todays_rows(int watcherRot, bool works)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            Place(sim, "belt_overflow", T(6, 4), 90);
            int gate = Place(sim, "belt_gate", T(5, 4), 90);
            int input = Belt(sim, T(6, 9), T(6, 5));
            Belt(sim, T(4, 4), T(1, 4));
            Belt(sim, T(7, 4), T(11, 4));
            int arrows = Belt(sim, T(5, 6), T(5, 10));
            int watcher = Place(sim, "watcher", T(5, 5), watcherRot);
            G.Run(sim, 20 * 3);
            int wood = sim.State.ItemIndex("wood"), arrow = sim.State.ItemIndex("arrow");
            for (int i = 0; i < 4; i++)
            {
                Assert.True(sim.World.BeltPieces.TryResolve(arrows, out int ap)); sim.World.AppendItem(ap, arrow, 0f);
                Assert.True(sim.World.BeltPieces.TryResolve(input, out int wp)); sim.World.AppendItem(wp, wood, 0f);
                G.Run(sim, 20);
            }
            G.Run(sim, 20 * 2);
            bool dark = !sim.World.SignalOn(watcher), shut = !sim.World.GateOpen(gate);
            int towers = ItemsOn(sim, T(1, 4), T(4, 4)), storage = ItemsOn(sim, T(7, 4), T(11, 4));
            System.Console.WriteLine($"watcher turned {watcherRot}: arrows flowing, watcher dark {dark}, gate shut {shut}, wood to towers {towers}, to storage {storage}");
            if (!works) { Assert.False(dark && shut, "facing the gate it watches no belt"); return; }
            Assert.True(dark && shut);
            Assert.Equal(0, towers);
            Assert.Equal(4, storage);
            G.Run(sim, 20 * 6);
            Assert.True(sim.World.SignalOn(watcher));
            Assert.True(sim.World.GateOpen(gate));
            for (int i = 0; i < 3; i++) { Assert.True(sim.World.BeltPieces.TryResolve(input, out int wp)); sim.World.AppendItem(wp, wood, 0f); G.Run(sim, 20); }
            G.Run(sim, 20 * 4);
            Assert.Equal(3, ItemsOn(sim, T(1, 4), T(4, 4)));
        }
    }
}
