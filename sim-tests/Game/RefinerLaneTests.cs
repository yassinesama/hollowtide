#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-369 (his words: "the sawmill ... should have 2 entry, 2 exit so maybe one of its upgrade when iron is to double the thing that
    /// cut and produce twice by using the other lane as well? right now belt and sawmill can't be aligned"): from rules World.RulesRefinerLanes
    /// a refiner row with "lanes" has one lane per tile across its front. Lane i takes at back tile i and gives at front tile i, in a straight
    /// line, so a straight belt meets it with no offset. Below the row's "laneTwoStep" one cutter works; from it, the second. No refiner is named
    /// in the rules; these tests write the rows (the frozen content still has the 3 by 3 sawmill and arrow maker with one Stone step).
    /// Geometry at rotation 0: the 2 by 1 covers (X0, Y0) and (X0 + 1, Y0); the back is north (y Y0 + 1), the front south (y Y0 - 1).
    /// </summary>
    public class RefinerLaneTests
    {
        readonly ITestOutputHelper output;
        public RefinerLaneTests(ITestOutputHelper o) { output = o; }

        const int X0 = 10, Y0 = 10, Second = 20;
        static readonly string[] Laned = { "sawmill", "mason", "forge", "combiner" };   // his pick of 27 Nov (through the lead): all four refiners, two wide, with an Iron step

        /// <summary>The live 2 by 1 rows with their Plank, Stone and Iron steps, plus the two new words. lanes null: the row left without them.</summary>
        static void Rows(ContentSet c, int? lanes = 2)
        {
            foreach (var name in Laned)
            {
                var row = (JObject)c.Buildings[name]!;
                row["tiles"] = 2; row["depth"] = 1; row["in"] = new JArray("north", "east", "west"); row["out"] = new JArray("south");   // FTT-420: the laned shape whole, the live rows are one belt wide now
                row["tiers"] = JArray.Parse("[{\"name\": \"Plank\", \"price\": {\"wood\": 15, \"plank\": 10}, \"rateScale\": 1.15, \"hpScale\": 1.25}," +
                                            " {\"name\": \"Stone\", \"material\": \"stone\", \"price\": {\"block\": 8}, \"rateScale\": 1.3, \"hpScale\": 1.6}," +
                                            " {\"name\": \"Iron\", \"material\": \"iron\", \"price\": {\"iron\": 12}, \"rateScale\": 1.5, \"hpScale\": 2.0}]");
                if (lanes != null) { row["lanes"] = lanes; row["laneTwoStep"] = "Iron"; }
            }
        }

        static Hollowtide.Game.Sim New(int rules = World.RulesNow, int? lanes = 2)
        {
            var sim = G.Rich(5, map: G.Treeless(), rules: rules, edit: c => Rows(c, lanes));
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static Vec2 Centre => new Vec2((X0 + 1f) * GameContent.TileSize, (Y0 + 0.5f) * GameContent.TileSize);

        static int Place(Hollowtide.Game.Sim sim, string kind, out int id)
        {
            var r = sim.Apply(new PlaceBuilding(kind, Centre, 0));
            Assert.True(r.Ok, r.ToString());
            id = r.Id;
            Assert.True(sim.World.Buildings.TryResolve(id, out int slot));
            G.Run(sim, 2);
            return slot;
        }

        /// <summary>Steps it up to the step with this name (Plank 1, Stone 2, Iron 3), one step at a time.</summary>
        static void StepTo(Hollowtide.Game.Sim sim, int id, int tier)
        {
            for (int i = 0; i < tier; i++) { var u = sim.Apply(new UpgradeBuilding(id)); Assert.True(u.Ok, u.ToString()); G.Run(sim, 2); }
        }

        /// <summary>A straight belt from 4 tiles north down into the back of lane (0 or 1); returns its first tile's slot.</summary>
        static int Feed(Hollowtide.Game.Sim sim, int lane)
        {
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(X0 + lane, Y0 + 4), G.T(X0 + lane, Y0 + 1) }));
            Assert.True(r.Ok, $"into lane {lane}: {r}");
            G.Run(sim, 2);
            return sim.World.BeltOn(sim.World.Grid.CellOf(G.T(X0 + lane, Y0 + 4)));
        }

        /// <summary>A straight belt from the front of lane (0 or 1) 4 tiles south, ending open; returns its last tile's slot.</summary>
        static int Exit(Hollowtide.Game.Sim sim, int lane)
        {
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(X0 + lane, Y0 - 1), G.T(X0 + lane, Y0 - 6) }));
            Assert.True(r.Ok, $"out of lane {lane}: {r}");
            G.Run(sim, 2);
            return sim.World.BeltOn(sim.World.Grid.CellOf(G.T(X0 + lane, Y0 - 6)));
        }

        /// <summary>Every item now on the belt tiles of column x from y0 to y1.</summary>
        static List<int> ItemsOnColumn(World w, int x, int y0, int y1)
        {
            var into = new List<int>();
            for (int y = y0; y <= y1; y++)
            {
                int p = w.BeltOn(w.Grid.CellOf(G.T(x, y)));
                if (p < 0) continue;
                for (int it = w.BeltPieces.items[p].Head; it != -1; it = w.BeltItems.next[it]) into.Add(w.BeltItems.item[it]);
            }
            return into;
        }

        /// <summary>The kind's first recipe's inputs, each as many times as it takes: what to feed, in turn.</summary>
        static List<int> Inputs(Hollowtide.Game.Sim sim, string kind)
        {
            var t = sim.Content.Tables;
            var r = t.Buildings[t.FindBuilding(kind)].Recipes[0];
            var list = new List<int>();
            for (int i = 0; i < r.In.Length; i++) for (int n = 0; n < r.InCount[i]; n++) list.Add(r.In[i]);
            return list;
        }

        /// <summary>The kind's first recipe's inputs into the given lanes, one every half second where there is room, for seconds.</summary>
        static void Run(Hollowtide.Game.Sim sim, string kind, int[] feeds, int seconds)
        {
            var w = sim.World;
            var ins = Inputs(sim, kind);
            var next = new int[feeds.Length];
            float spacing = sim.Content.Tables.Belt.Spacing;
            for (int t = 0; t < seconds * Second; t++)
            {
                if (t % (Second / 2) == 0)
                    for (int f = 0; f < feeds.Length; f++)
                        if (w.CanAppend(feeds[f], spacing) && w.AppendItem(feeds[f], ins[next[f] % ins.Count], 0f)) next[f]++;
                sim.Tick();
            }
        }

        public static IEnumerable<object[]> Kinds() => Laned.Select(k => new object[] { k });

        static int Made(Hollowtide.Game.Sim sim, string kind) { var t = sim.Content.Tables; return t.Buildings[t.FindBuilding(kind)].Recipes[0].Out[0]; }

        // 1
        [Theory]
        [MemberData(nameof(Kinds))]
        public void Each_lane_takes_from_its_back_tile_and_gives_on_its_own_front_tile(string kind)
        {
            var sim = New();
            var w = sim.World;
            int slot = Place(sim, kind, out int id);
            StepTo(sim, id, 3);                                                                     // both cutters on
            int in0 = Feed(sim, 0), in1 = Feed(sim, 1);
            Exit(sim, 0); Exit(sim, 1);
            Run(sim, kind, new[] { in0 }, 30);                                                       // lane one only
            var out0 = ItemsOnColumn(w, X0, Y0 - 6, Y0 - 1);
            var out1 = ItemsOnColumn(w, X0 + 1, Y0 - 6, Y0 - 1);
            output.WriteLine($"{kind}, lane one fed: exit one {out0.Count}, exit two {out1.Count}");
            Assert.NotEmpty(out0);
            Assert.Empty(out1);                                                                     // nothing crosses to the other lane
            Assert.All(out0, it => Assert.Equal(Made(sim, kind), it));

            var other = New();
            var ow = other.World;
            Place(other, kind, out int oid);
            StepTo(other, oid, 3);
            Feed(other, 0); int o1 = Feed(other, 1);
            Exit(other, 0); Exit(other, 1);
            Run(other, kind, new[] { o1 }, 30);                                                      // lane two only
            Assert.Empty(ItemsOnColumn(ow, X0, Y0 - 6, Y0 - 1));
            Assert.NotEmpty(ItemsOnColumn(ow, X0 + 1, Y0 - 6, Y0 - 1));
        }

        // 2
        [Theory]
        [MemberData(nameof(Kinds))]
        public void Below_the_step_that_opens_lane_two_one_cutter_works(string kind)
        {
            var sim = New();
            var w = sim.World;
            Place(sim, kind, out int id);
            StepTo(sim, id, 2);                                                                     // Stone: one cutter
            int in0 = Feed(sim, 0), in1 = Feed(sim, 1);
            Exit(sim, 0); Exit(sim, 1);
            Run(sim, kind, new[] { in0, in1 }, 30);
            Assert.NotEmpty(ItemsOnColumn(w, X0, Y0 - 6, Y0 - 1));
            Assert.Empty(ItemsOnColumn(w, X0 + 1, Y0 - 6, Y0 - 1));                                // lane two makes nothing yet
            Assert.NotEmpty(ItemsOnColumn(w, X0 + 1, Y0 + 1, Y0 + 4));                              // its belt waits at the closed entry, nothing lost
        }

        // 3
        [Theory]
        [MemberData(nameof(Kinds))]
        public void At_the_iron_step_two_fed_lanes_make_twice_what_one_makes(string kind)
        {
            int Count(bool both)
            {
                var sim = New();
                var w = sim.World;
                Place(sim, kind, out int id);
                StepTo(sim, id, 3);
                int in0 = Feed(sim, 0), in1 = Feed(sim, 1);
                Exit(sim, 0); Exit(sim, 1);
                Run(sim, kind, both ? new[] { in0, in1 } : new[] { in0 }, 40);
                return ItemsOnColumn(w, X0, Y0 - 6, Y0 - 1).Count + ItemsOnColumn(w, X0 + 1, Y0 - 6, Y0 - 1).Count;
            }
            int one = Count(false), two = Count(true);
            output.WriteLine($"{kind} at Iron: one lane fed {one}, both {two}");
            Assert.True(one > 0);
            Assert.InRange(two, 2 * one - 1, 2 * one + 1);
        }

        // 4
        [Theory]
        [MemberData(nameof(Kinds))]
        public void From_the_lanes_rules_a_belt_into_a_side_or_off_a_lane_is_not_taken(string kind)
        {
            var sim = New();
            Place(sim, kind, out int id);
            // into the east end (a side): refused when laid, the way a belt into the out side is
            var side = sim.Check(new PlaceBelt(new List<Vec2> { G.T(X0 + 5, Y0), G.T(X0 + 1, Y0) }));   // ends on its east tile, as a belt into a building does
            Assert.False(side.Ok, "a belt into the side of a laned refiner");
            // its ports: two in, both on the back (north), one per tile; two out, both on the front (south), one per tile
            var ins = sim.World.Ports(id, true); var outs = sim.World.Ports(id, false);
            Assert.Equal(new[] { 0, 0 }, ins.Select(p => p.Side).ToArray());
            Assert.Equal(new[] { 2, 2 }, outs.Select(p => p.Side).ToArray());
            Assert.Equal(2, ins.Select(p => p.Cell).Distinct().Count());
            Assert.Equal(ins.Select(p => p.Cell % sim.World.Grid.Width).OrderBy(x => x), outs.Select(p => p.Cell % sim.World.Grid.Width).OrderBy(x => x));   // lane i in and out on one column
        }

        // 5
        [Fact]
        public void Before_the_lanes_rules_the_same_row_takes_on_any_side_but_its_front()
        {
            var sim = New(rules: World.RulesRefinerLanes - 1);
            var w = sim.World;
            int slot = Place(sim, "sawmill", out _);
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(X0 + 5, Y0), G.T(X0 + 2, Y0) }));     // into the east end, as before (rules 78)
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            int first = w.BeltOn(w.Grid.CellOf(G.T(X0 + 5, Y0)));
            for (int t = 0; t < 10 * Second; t++) { if (t % Second == 0 && t < 4 * Second && w.CanAppend(first, sim.Content.Tables.Belt.Spacing)) w.AppendItem(first, sim.State.ItemIndex("wood"), 0f); sim.Tick(); }
            ref readonly Building b = ref w.Buildings.items[slot];
            Assert.True(b.StockTotal + b.OutTotal > 0 || b.Progress > 0, "the side belt fed the sawmill before the lanes rules");
        }

        // 6
        [Theory]
        [MemberData(nameof(Kinds))]
        public void No_belt_item_moves_more_than_one_step_in_a_tick_beside_a_2x1_refiner(string kind)
        {
            // FTT-368 (screens, fletcherline): belt wood jumped 0.77 m and arrows 0.6 m next to the arrow maker. Fed and emptied by straight
            // belts on both lanes, every item on every belt moves at most speed x tick (a hair over for rounding), every tick, for a minute.
            var sim = New();
            var w = sim.World;
            Place(sim, kind, out int id);
            StepTo(sim, id, 3);
            int in0 = Feed(sim, 0), in1 = Feed(sim, 1);
            Exit(sim, 0); Exit(sim, 1);
            float most = sim.Content.Tables.Belt.Speed * 1.5f * SimTime.Dt + 1e-3f;                  // the fastest step (Iron rateScale 1.5) of a tick
            var was = new Dictionary<int, Vec2>();
            var ins = Inputs(sim, kind);
            float spacing = sim.Content.Tables.Belt.Spacing;
            int fed = 0;
            float worst = 0f; string where = "";
            for (int t = 0; t < 60 * Second; t++)
            {
                if (t % (Second / 2) == 0)
                    foreach (int f in new[] { in0, in1 }) if (w.CanAppend(f, spacing) && w.AppendItem(f, ins[fed % ins.Count], 0f)) fed++;
                sim.Tick();
                var now = new Dictionary<int, Vec2>();
                for (int i = 0; i < w.BeltItems.High; i++)
                {
                    if (!w.BeltItems.IsAlive(i)) continue;
                    int key = w.BeltItems.IdOf(i);
                    var p = w.BeltItemPosition(i);
                    now[key] = p;
                    if (was.TryGetValue(key, out var q) && Vec2.Dist(p, q) > worst) { worst = Vec2.Dist(p, q); where = $"tick {t}, item {w.BeltItems.item[i]} at {p}"; }
                }
                was = now;
            }
            output.WriteLine($"{kind}: largest move in a tick {worst:F3} m (allowed {most:F3}) {where}");
            Assert.True(worst <= most, $"{kind}: a belt item jumped {worst:F3} m in one tick ({where})");
        }

        // 7
        [Fact]
        public void The_rows_say_lanes_and_the_step_that_opens_lane_two()
        {
            var sim = New();
            var t = sim.Content.Tables;
            foreach (var name in Laned)
            {
                var k = t.Buildings[t.FindBuilding(name)];
                Assert.Equal(2, k.Lanes);
                Assert.Equal(3, k.LaneTwoStep);                                                       // "Iron", the third step
            }
            var plain = New(lanes: null);
            var pk = plain.Content.Tables.Buildings[plain.Content.Tables.FindBuilding("sawmill")];
            Assert.Equal(1, pk.Lanes);                                                                 // no word: one lane, the old sides
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void Saved_and_loaded_with_both_lanes_working_it_plays_on_the_same(string kind)
        {
            var sim = New();
            Place(sim, kind, out int id);
            StepTo(sim, id, 3);
            int in0 = Feed(sim, 0), in1 = Feed(sim, 1);
            Exit(sim, 0); Exit(sim, 1);
            Run(sim, kind, new[] { in0, in1 }, 20);
            Assert.True(sim.World.LaneTwoState(id, out int stock, out int made, out _, out _));
            output.WriteLine($"{kind}: lane two holds {stock} in, {made} out");
            var opts = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = World.RulesNow };
            var c = G.Content(); Rows(c);
            var back = Hollowtide.Game.Sim.ResumeState(G.Treeless(), c, sim.SaveState(), opts);   // the whole state, lane two's stock and cutter in it
            Assert.True(back.World.LaneTwoState(id, out int stock2, out int made2, out _, out _));
            Assert.Equal((stock, made), (stock2, made2));
            for (int i = 0; i < 200; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());
        }
    }
}
