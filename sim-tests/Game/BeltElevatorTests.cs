#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-381 (his words: "a vertical elevator ... so that we can carry things up or down a cliff"; the design FTT-380, his yes the
    /// same evening): from rules World.RulesElevator a belt line drawn straight across a cliff edge lays an elevator on the tile at the foot and
    /// the tile on top, where before it was refused too_steep. The elevator is the two belt tiles of the line on either side of the edge, bound
    /// as one (World.Elevator.cs): its row's price once, one pool of life, the belt's speed and spacing, the rise added to the ride, nobody walks
    /// it, it steps with its line, it leaves one ruin. The row belt_elevator is written here (the frozen content has none) with the numbers of
    /// docs/design/belt-elevator/proposal.json. The cliff is test-cliff-ramp's plateau at the height a test asks for; the edge is found by
    /// reading Grid.CliffBetween, never typed. Survey and first drafts by feed-the-towers-core-helper-2.
    /// </summary>
    public class BeltElevatorTests
    {
        readonly ITestOutputHelper output;
        public BeltElevatorTests(ITestOutputHelper o) { output = o; }

        const int Second = 20;
        // proposal.json, belt_elevator
        const int Level = 2, Wood = 20, Plank = 10, Hp = 120, CountsAsBeltTiles = 8, MaxRise = 4;

        /// <summary>The proposal's row, without buildSeconds: as every test row from G.Content, it stands at once.</summary>
        static void ElevatorRow(ContentSet c) => c.Buildings["belt_elevator"] = JObject.Parse(
            "{\"group\": \"hidden\", \"displayName\": \"Belt elevator\", \"level\": " + Level + ", \"ring\": 0, \"placement\": \"cliff\", \"tiles\": 2," +
            " \"cost\": {\"wood\": " + Wood + ", \"plank\": " + Plank + "}, \"hp\": " + Hp + ", \"countsAsBeltTiles\": " + CountsAsBeltTiles + ", \"maxRiseTiles\": " + MaxRise + "}");

        /// <summary>test-cliff-ramp with its plateau this many metres high (a tile is a metre), no ramp unless asked; polygon replaces the plateau's.</summary>
        static MapData Cliff(float height, bool ramps = false, JArray? polygon = null)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json")));
            var p = (JObject)j["plateaus"]![0]!;
            p["height"] = height;
            if (!ramps) p["ramps"] = new JArray();
            if (polygon != null) p["polygon"] = polygon;
            j["nodes"] = new JArray();
            return MapData.FromJson(j.ToString(), "maps/test-elevator");
        }

        static Hollowtide.Game.Sim New(MapData map, int level = 5, int rules = World.RulesNow, bool row = true, bool tiers = false)
        {
            var sim = G.Rich(level, map: map, rules: rules, edit: c =>
            {
                if (row) ElevatorRow(c); else c.Buildings.Remove("belt_elevator");   // the live content has the row: take it out
                if (tiers) ((JObject)c.Buildings["belt"]!)["tiers"] = BeltTierTests.Tiers();   // the belt's ladder as content writes it
            });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            return sim;
        }

        /// <summary>
        /// A cliff edge running east and west: foot (low, south) and top (high, north) neighbours across it, two flat dry free tiles before the
        /// foot and after the top on the same column, no ramp within four tiles. straightFace: the edge also runs on one tile east and west
        /// (a clean wall); false: a corner of a stepped edge.
        /// </summary>
        static (int foot, int top) Edge(World w, bool straightFace = true)
        {
            var g = w.Grid;
            int W = g.Width;
            for (int y = 3; y < g.Height - 3; y++)
                for (int x = 6; x < W - 6; x++)
                {
                    int foot = y * W + x, top = foot + W;
                    if (!g.CliffBetween(foot, top) || g.GroundHeight(foot) >= g.GroundHeight(top)) continue;
                    bool ok = true;
                    foreach (int c in new[] { foot - 2 * W, foot - W, foot, top, top + W, top + 2 * W })
                        if (g.ramp[c] || g.tree[c] || g.Solid(c, false) || g.terrain[c] != Grid.Ground) ok = false;
                    if (!ok || g.level[foot - 2 * W] != g.level[foot] || g.level[foot - W] != g.level[foot] || g.level[top + W] != g.level[top] || g.level[top + 2 * W] != g.level[top]) continue;
                    if (g.CliffBetween(foot - W, foot) || g.CliffBetween(top, top + W)) continue;
                    for (int dy = -4; dy <= 4 && ok; dy++) for (int dx = -4; dx <= 4 && ok; dx++) if (g.ramp[foot + dy * W + dx]) ok = false;
                    if (!ok) continue;
                    bool wall = g.CliffBetween(foot - 1, top - 1) && g.CliffBetween(foot + 1, top + 1);
                    if (straightFace != wall) continue;
                    return (foot, top);
                }
            throw new Xunit.Sdk.XunitException("no cliff edge found on the map");
        }

        static List<Vec2> Line(World w, params int[] cells) => cells.Select(c => w.Grid.CellCentre(c)).ToList();

        /// <summary>Two tiles before the foot to two tiles past the top: up. Down: the other way.</summary>
        static List<Vec2> Up(World w, int foot, int top) => Line(w, foot - 2 * w.Grid.Width, top + 2 * w.Grid.Width);
        static List<Vec2> Down(World w, int foot, int top) => Line(w, top + 2 * w.Grid.Width, foot - 2 * w.Grid.Width);

        static float RiseTiles(World w, int foot, int top) => (w.Grid.GroundHeight(top) - w.Grid.GroundHeight(foot)) / w.Grid.CellSize;

        static int Pile(Hollowtide.Game.Sim sim, string item) => sim.World.Pile[sim.State.ItemIndex(item)];

        static int Slot(World w, int cell) => w.BeltOn(cell);
        static int IdAt(World w, int cell) => w.BeltPieces.items[w.BeltOn(cell)].Id;

        static int AliveItems(World w)
        {
            int n = 0;
            for (int i = 0; i < w.BeltItems.High; i++) if (w.BeltItems.IsAlive(i)) n++;
            return n;
        }

        static int TilePrice(Tables t, string item, int tiles)
        {
            int i = Array.IndexOf(t.Belt.CostPerTile.Items, t.Items.Find(item));
            return i < 0 ? 0 : Cost.Charge(t.Belt.CostPerTile.Counts[i] * tiles, 1f);
        }

        /// <summary>
        /// Feeds n things onto the first tile (wood and stone in turn, as soon as there is room) and records, per thing reaching the last
        /// tile, the tick and its kind. Runs at most maxTicks.
        /// </summary>
        static (List<int> ticks, List<int> kinds, List<int> fed) Ride(Hollowtide.Game.Sim sim, int firstCell, int lastCell, int n, int maxTicks)
        {
            var w = sim.World;
            int wood = sim.State.ItemIndex("wood"), stone = sim.State.ItemIndex("stone");
            float spacing = sim.Content.Tables.Belt.Spacing;
            var fed = new List<int>();
            var seen = new HashSet<int>();
            var ticks = new List<int>();
            var kinds = new List<int>();
            for (int t = 0; t < maxTicks && ticks.Count < n; t++)
            {
                if (fed.Count < n && w.CanAppend(Slot(w, firstCell), spacing))
                {
                    int kind = fed.Count % 2 == 0 ? wood : stone;
                    if (w.AppendItem(Slot(w, firstCell), kind, 0f)) fed.Add(kind);
                }
                G.Run(sim, 1);
                int last = Slot(w, lastCell);
                for (int i = 0; i < w.BeltItems.High; i++)
                    if (w.BeltItems.IsAlive(i) && w.BeltItems.piece[i] == last && seen.Add(w.BeltItems.IdOf(i))) { ticks.Add(t); kinds.Add(w.BeltItems.item[i]); }
                if (w.BeltPieces.items[last].ItemCount > 0 && w.BeltItems.dist[w.BeltPieces.items[last].Head] >= w.BeltPieces.items[last].Length - 1e-3f) w.DropFrontItem(last);   // the end takes what reaches it
            }
            return (ticks, kinds, fed);
        }

        [Fact]
        public void A_line_across_a_flat_cliff_edge_lays_one_elevator_on_two_tiles_and_pays_its_price_once()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            var (foot, top) = Edge(w);
            var line = new PlaceBelt(Up(w, foot, top));
            var ghost = sim.Check(line);
            Assert.True(ghost.Ok, ghost.ToString());
            Assert.Equal(new[] { foot, top }, w.ElevatorCells.ToArray());                                 // the two tiles of each elevator, in line order
            Assert.Equal(2, ghost.LineTiles.Count(t => t.Status == "elevator"));
            Assert.Equal(1, ghost.Elevators);
            Assert.Equal(Wood, ghost.ElevatorCost!["wood"]);
            var t = sim.Content.Tables;
            const int plainTiles = 4;                                                                       // two before the foot, two past the top
            int wood0 = Pile(sim, "wood"), plank0 = Pile(sim, "plank");
            var laid = sim.Apply(line);
            Assert.True(laid.Ok, laid.ToString());
            output.WriteLine($"paid wood {wood0 - Pile(sim, "wood")} plank {plank0 - Pile(sim, "plank")}");
            Assert.Equal(TilePrice(t, "wood", plainTiles) + Wood, wood0 - Pile(sim, "wood"));
            Assert.Equal(TilePrice(t, "plank", plainTiles) + Plank, plank0 - Pile(sim, "plank"));
            int a = IdAt(w, foot), b = IdAt(w, top);
            Assert.True(w.IsElevator(a) && w.IsElevator(b));
            Assert.Equal(b, w.ElevatorPartner(a));
            Assert.Equal(a, w.ElevatorPartner(b));
            Assert.Equal(1, w.ElevatorCount);
            Assert.Equal((float)Hp, w.BeltPieces.items[Slot(w, foot)].MaxHp);
            Assert.False(w.IsElevator(IdAt(w, foot - w.Grid.Width)));
            Assert.True(w.Grid.CliffBetween(foot, top));                                                    // the cliff stays a cliff
        }

        [Fact]
        public void Below_the_rows_level_it_is_refused_elevator_level()
        {
            var sim = New(Cliff(3f), level: Level - 1);
            var w = sim.World;
            var (foot, top) = Edge(w);
            Assert.Equal("elevator_level", sim.Check(new PlaceBelt(Up(w, foot, top))).Reason);
        }

        [Fact]
        public void A_cliff_taller_than_max_rise_is_refused_elevator_too_tall()
        {
            var sim = New(Cliff(MaxRise + 1));
            var w = sim.World;
            var (foot, top) = Edge(w);
            Assert.True(RiseTiles(w, foot, top) > MaxRise);
            Assert.Equal("elevator_too_tall", sim.Check(new PlaceBelt(Up(w, foot, top))).Reason);
            var ok = New(Cliff(MaxRise));                                                                   // exactly the tallest it climbs
            var (f2, t2) = Edge(ok.World);
            var r = ok.Check(new PlaceBelt(Up(ok.World, f2, t2)));
            Assert.True(r.Ok, r.ToString());
        }

        [Fact]
        public void A_leaning_tile_at_the_foot_is_refused_elevator_needs_flat()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            var g = w.Grid;
            var (foot, top) = Edge(w);
            G.Run(sim, 1);                                                                                  // the floor rules of these rules are set by a tick
            g.ramp[foot] = true; g.RampUpX[foot] = 1f; g.RampRise[foot] = 0.3f;                           // the foot tile leans sideways, part way up a slope
            w.MarkLinksDirty();
            Assert.True(g.Leans(foot));
            Assert.True(g.CliffBetween(foot, top), "the test's leaning foot opened the cliff: pick another way to lean it");
            Assert.Equal("elevator_needs_flat", sim.Check(new PlaceBelt(Up(w, foot, top))).Reason);
        }

        [Fact]
        public void A_bend_or_an_end_on_either_elevator_tile_is_refused_elevator_straight()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.Equal("elevator_straight", sim.Check(new PlaceBelt(Line(w, foot - 2 * W, top, top + 3))).Reason);     // turns on the top tile
            Assert.Equal("elevator_straight", sim.Check(new PlaceBelt(Line(w, foot - 3, foot, top + 2 * W))).Reason);     // turns on the foot tile
            Assert.Equal("elevator_straight", sim.Check(new PlaceBelt(Line(w, foot - 2 * W, top))).Reason);               // ends on the top tile
            Assert.Equal("elevator_straight", sim.Check(new PlaceBelt(Line(w, foot, top + 2 * W))).Reason);               // starts on the foot tile
        }

        [Fact]
        public void Things_fed_at_the_foot_arrive_on_top_in_order_none_lost_as_often_as_on_a_flat_belt_later_by_the_rise()
        {
            const int n = 8;
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            var up = Ride(sim, foot - 2 * W, top + 2 * W, n, 60 * Second);

            // the same number of tiles on flat low ground, the yardstick
            var flat = New(Cliff(3f));
            var fw = flat.World;
            int a = foot - 8 * W - 6, b = a + 5 * W;
            Assert.True(flat.Apply(new PlaceBelt(Line(fw, a, b))).Ok);
            G.Run(flat, 2);
            var even = Ride(flat, a, b, n, 60 * Second);

            output.WriteLine($"up: {string.Join(",", up.ticks)}  flat: {string.Join(",", even.ticks)}");
            Assert.Equal(n, up.ticks.Count);                                                                // none lost
            Assert.Equal(up.fed.Take(n), up.kinds);                                                         // in order
            float rise = RiseTiles(w, foot, top);
            int late = (int)Math.Round(rise * w.Grid.CellSize / sim.Content.Tables.Belt.Speed * Second);
            Assert.True(late > 0);
            Assert.InRange(up.ticks[0] - even.ticks[0], late - 2, late + 2);                                // later by rise over belt speed
            Assert.InRange(up.ticks[n - 1] - up.ticks[0], even.ticks[n - 1] - even.ticks[0] - 2, even.ticks[n - 1] - even.ticks[0] + 2);   // as many a minute
        }

        [Fact]
        public void Drawn_from_the_top_it_carries_down()
        {
            const int n = 4;
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            var laid = sim.Apply(new PlaceBelt(Down(w, foot, top)));
            Assert.True(laid.Ok, laid.ToString());
            Assert.True(w.IsElevator(IdAt(w, foot)));
            G.Run(sim, 2);
            var down = Ride(sim, top + 2 * W, foot - 2 * W, n, 60 * Second);
            Assert.Equal(n, down.ticks.Count);
            Assert.Equal(down.fed.Take(n), down.kinds);
            var views = new List<ElevatorView>();
            w.ElevatorsInto(views);
            Assert.Single(views);
            Assert.False(views[0].Up);
            Assert.Equal(foot, views[0].FootCell);
            Assert.Equal(top, views[0].TopCell);
        }

        [Fact]
        public void A_full_exit_stops_the_ride_and_loses_nothing()
        {
            const int n = 14;
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);                                     // ends open on the plateau: it backs up
            G.Run(sim, 2);
            int fed = 0;
            float spacing = sim.Content.Tables.Belt.Spacing;
            for (int t = 0; t < 90 * Second; t++)
            {
                if (fed < n && w.CanAppend(Slot(w, foot - 2 * W), spacing) && w.AppendItem(Slot(w, foot - 2 * W), sim.State.ItemIndex("wood"), 0f)) fed++;
                G.Run(sim, 1);
            }
            output.WriteLine($"fed {fed}, on the belt {AliveItems(w)}");
            Assert.Equal(fed, AliveItems(w));
            Assert.True(w.BeltPieces.items[Slot(w, foot)].Stopped);
            Assert.True(w.BeltPieces.items[Slot(w, foot)].ItemCount > 0);
        }

        [Fact]
        public void Things_riding_it_say_how_far_up_they_are()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            Assert.True(w.AppendItem(Slot(w, foot), sim.State.ItemIndex("wood"), 0f));
            float last = -1f;
            bool reachedTop = false;
            for (int t = 0; t < 20 * Second; t++)
            {
                int it = -1;
                for (int i = 0; i < w.BeltItems.High; i++) if (w.BeltItems.IsAlive(i)) it = i;
                float ride = w.ElevatorRide(it);
                if (ride < 0) { reachedTop = last > 0.9f; break; }
                Assert.InRange(ride, 0f, 1f);
                Assert.True(ride >= last, "a thing rides backwards");
                last = ride;
                G.Run(sim, 1);
            }
            Assert.True(reachedTop, $"the ride ended at {last}");
            Assert.True(w.ElevatorRide(-1) < 0);
        }

        [Fact]
        public void No_walker_road_crosses_it()
        {
            var sim = New(Cliff(3f, ramps: true));
            var w = sim.World;
            var g = w.Grid;
            int W = g.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2 * Second);
            Assert.True(g.CliffBetween(foot, top));                                                         // what the hero's, the soldiers' and the monsters' ways read
            var road = new List<Vec2>();
            var from = g.CellCentre(top + 2 * W);                                                          // on the plateau right above it: the way to the fire goes round by the ramp
            w.Flow.Trace(from, road);
            Assert.True(road.Count > 1);
            for (int i = 1; i < road.Count; i++)
            {
                int p = g.CellOf(road[i - 1]), q = g.CellOf(road[i]);
                Assert.False((p == top && q == foot) || (p == foot && q == top), "a walker's road takes the elevator");
            }
            for (int k = 0; k < sim.Content.Tables.Enemies.Count; k++)
            {
                w.FieldFor(k).Trace(from, road);
                for (int i = 1; i < road.Count; i++)
                    Assert.False(g.CellOf(road[i - 1]) == top && g.CellOf(road[i]) == foot, $"enemy kind {k} walks down the elevator");
            }
        }

        [Fact]
        public void It_steps_up_with_its_line_and_pays_counts_as_belt_tiles_of_the_step()
        {
            var sim = New(Cliff(3f), tiers: true);
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            var t = sim.Content.Tables;
            Assert.NotNull(t.Belt.Tiers);
            var step = t.Belt.Tiers![0];
            int item = step.Cost.Items[0];
            int before = w.Pile[item];
            var r = sim.Apply(new UpgradeBeltRun(IdAt(w, foot - 2 * W)));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            const int plainTiles = 4;
            int expected = Cost.Charge(step.Cost.Counts[0] * (plainTiles + CountsAsBeltTiles), 1f);
            output.WriteLine($"step paid {before - w.Pile[item]} {t.Items[item]}, expected {expected}");
            Assert.Equal(expected, before - w.Pile[item]);
            foreach (int c in new[] { foot, top })
            {
                ref readonly var p = ref w.BeltPieces.items[Slot(w, c)];
                Assert.Equal(1, p.Tier);
                Assert.Equal(t.Belt.Speed * step.RateScale, p.Speed, 3);
                float hp = step.Hp > 0 ? Hp * step.Hp / t.Belt.PieceHp : step.HpScale > 0 ? Hp * step.HpScale : Hp;
                Assert.Equal(hp, p.MaxHp, 2);                                                               // its own life, scaled as the belt's step scales a tile
            }
        }

        [Fact]
        public void Hit_on_either_tile_it_loses_from_one_pool_and_falls_whole_leaving_one_ruin_that_rebuilds()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            int lead = IdAt(w, foot);
            w.BeltPieces.items[Slot(w, top)].Hp -= 30f;                                                    // a blow on the top tile
            G.Run(sim, 1);
            Assert.Equal(Hp - 30f, w.BeltPieces.items[Slot(w, foot)].Hp, 2);                               // the foot shares it
            Assert.Equal(Hp - 30f, w.BeltPieces.items[Slot(w, top)].Hp, 2);
            w.BeltPieces.items[Slot(w, foot)].Hp = 0;
            G.Run(sim, 2);
            Assert.True(w.BeltOn(foot) < 0 && w.BeltOn(top) < 0);                                           // both tiles gone together
            Assert.Equal(0, w.ElevatorCount);
            var ruins = w.BeltGaps.Where(r => w.Grid.CellOf(r.Pos) == foot || w.Grid.CellOf(r.Pos) == top).ToList();
            Assert.Single(ruins);                                                                           // one ruin for the one elevator
            Assert.Equal(lead, ruins[0].Id);
            int wood0 = Pile(sim, "wood");
            var rebuilt = sim.Apply(new Rebuild(lead));
            Assert.True(rebuilt.Ok, rebuilt.ToString());
            output.WriteLine($"rebuild paid wood {wood0 - Pile(sim, "wood")}");
            Assert.True(wood0 - Pile(sim, "wood") >= Wood / 2);                                             // half its worth, as every ruin: the elevator's price, not a tile's
            G.Run(sim, 2);
            Assert.True(w.IsElevator(IdAt(w, foot)));
            Assert.Equal(IdAt(w, top), w.ElevatorPartner(IdAt(w, foot)));
            var ride = Ride(sim, foot - 2 * W, top + 2 * W, 3, 40 * Second);
            Assert.Equal(3, ride.ticks.Count);
        }

        [Fact]
        public void Taking_one_tile_up_takes_the_whole_elevator_and_gives_its_price_back()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            int plank0 = Pile(sim, "plank");
            var r = sim.Apply(new Remove(IdAt(w, top)));
            Assert.True(r.Ok, r.ToString());
            Assert.True(w.BeltOn(foot) < 0 && w.BeltOn(top) < 0);
            Assert.Equal(0, w.ElevatorCount);
            Assert.Equal(Plank, Pile(sim, "plank") - plank0);
        }

        [Fact]
        public void Another_line_cannot_cross_bend_on_or_take_over_its_tiles()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            var across = sim.Check(new PlaceBelt(Line(w, foot - 3, foot + 3)));   // along the foot of the cliff, straight through its foot tile
            Assert.False(across.Ok);
            Assert.NotNull(w.CheckSplitter(w.Grid.CellCentre(top)));                                       // no splitter on it
            Assert.True(w.IsElevator(IdAt(w, foot)));
        }

        [Fact]
        public void Without_the_row_or_below_the_elevator_rules_the_same_line_is_still_too_steep()
        {
            var old = New(Cliff(3f), rules: World.RulesElevator - 1);
            var w = old.World;
            var (foot, top) = Edge(w);
            Assert.Equal("too_steep", old.Check(new PlaceBelt(Up(w, foot, top))).Reason);
            Assert.Empty(w.ElevatorCells);
            Assert.False(old.Apply(new PlaceBelt(Up(w, foot, top))).Ok);                                   // a record made before replays as it was played
            Assert.True(w.BeltOn(foot) < 0);

            var noRow = New(Cliff(3f), row: false);
            var (f2, t2) = Edge(noRow.World);
            Assert.Equal("too_steep", noRow.Check(new PlaceBelt(Up(noRow.World, f2, t2))).Reason);
        }

        [Fact]
        public void Its_in_and_out_are_the_middles_of_its_outer_sides_on_one_straight_line()
        {
            var sim = New(Cliff(3f));
            var w = sim.World;
            int W = w.Grid.Width;
            var (foot, top) = Edge(w);
            Assert.True(sim.Apply(new PlaceBelt(Up(w, foot, top))).Ok);
            G.Run(sim, 2);
            ref readonly var f = ref w.BeltPieces.items[Slot(w, foot)];
            ref readonly var t = ref w.BeltPieces.items[Slot(w, top)];
            Assert.Equal(2, f.In); Assert.Equal(0, f.Out);                                                  // in from the south, out to the north
            Assert.Equal(2, t.In); Assert.Equal(0, t.Out);
            ref readonly var before = ref w.BeltPieces.items[Slot(w, foot - W)];
            Assert.Equal(BeltNext.Piece, before.NextType);
            Assert.Equal(Slot(w, foot), before.NextSlot);                                                   // the tile before hands into its foot side
            Assert.Equal(BeltNext.Piece, f.NextType);
            Assert.Equal(Slot(w, top), f.NextSlot);                                                         // across the edge, foot to top
            Assert.Equal(BeltNext.Piece, t.NextType);
            Assert.Equal(Slot(w, top + W), t.NextSlot);                                                     // and on past the top
        }

        [Fact]
        public void On_a_cliff_whose_edge_is_not_a_clean_straight_wall_a_straight_line_still_lays_one_elevator()
        {
            // His words 27 Nov (FTT-381, 20:22): "if built even on something not 100% straight, if it is placed well, it can accommodate".
            // The plateau's south edge runs slanted, so on the tiles it is a staircase of short edges and corners. A line crossing it
            // straight, foot and top on one line across one edge, is accepted on a corner tile as on a clean wall.
            var slanted = JArray.Parse("[[-30, -4], [30, 6], [30, 30], [-30, 30]]");
            var sim = New(Cliff(3f, polygon: slanted));
            var w = sim.World;
            var (foot, top) = Edge(w, straightFace: false);
            var laid = sim.Apply(new PlaceBelt(Up(w, foot, top)));
            Assert.True(laid.Ok, laid.ToString());
            Assert.True(w.IsElevator(IdAt(w, foot)));
            G.Run(sim, 2);
            var ride = Ride(sim, foot - 2 * w.Grid.Width, top + 2 * w.Grid.Width, 3, 40 * Second);
            Assert.Equal(3, ride.ticks.Count);
        }
    }
}
