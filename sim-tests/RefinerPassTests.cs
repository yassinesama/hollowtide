#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// 28 Nov, FTT-423 (the bots on the abbey test map: a forge with one entry, ore and coal on one belt; the ore store filled, the belt before
    /// it filled with ore, the coal never reached the entry and the forge waited for it forever). The lead's rule: from rules
    /// World.RulesRefinerPass a refiner never blocks its entry belt; a thing it cannot take now rides through and leaves by its exit like a
    /// product. The forge row is the frozen one in the live shape (one tile wide, two deep, in north, out south, a 0.5 s hand-over), standing
    /// with a belt from its exit to the fire laid by the game's own router. Its belt carries ore, ore, coal, one thing a second: ore at twice
    /// the coal rate, coal slower than the forge uses it.
    /// </summary>
    public class RefinerPassTests
    {
        readonly ITestOutputHelper output;
        public RefinerPassTests(ITestOutputHelper o) { output = o; }

        const int Second = SimTime.TicksPerSecond;

        sealed class Run
        {
            public int IronEarly, IronLate, OreAtFire, IronAtFire, Fed;
            /// <summary>What reached the fire by item name.</summary>
            public readonly Dictionary<string, int> AtFire = new Dictionary<string, int>();
            public int At(string item) => AtFire.TryGetValue(item, out int n) ? n : 0;
        }

        static Hollowtide.Game.Sim New(int rules, string kind = "forge") =>
            G.Rich(5, map: G.Treeless(), rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings[kind]!;
                row["tiles"] = 1; row["depth"] = 2; row["in"] = "north"; row["out"] = "south"; row["handoverSeconds"] = 0.5;
            });

        /// <summary>
        /// Ten minutes of the forge fed ore, ore, coal; iron made in the first and the last two minutes, what reached the fire. kind and items: another
        /// refiner fed those items in turn; seconds: one thing on the belt every that many seconds (0: whenever the belt has room).
        /// </summary>
        Run Play(int rules, bool junction = false, string kind = "forge", string[]? items = null, float seconds = 1f, int length = 600)
        {
            var sim = New(rules, kind);   // junction: the feed ends in a junction standing on the entry tile, as the guided game lays it
            var w = sim.World;
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);                                    // ten minutes: the night must not end the game
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) sim.Apply(new DebugGive(item, 900));
            var r = sim.Apply(new PlaceBuilding(kind, new Vec2(10.5f * GameContent.TileSize, 11f * GameContent.TileSize), 0));
            Assert.True(r.Ok, r.ToString());
            Assert.True(w.Buildings.TryResolve(r.Id, out int b));
            w.FootTiles(w.Buildings.items[b], out int bx0, out int by0, out int bx1, out int by1);
            Assert.Equal((1, 2), (bx1 - bx0 + 1, by1 - by0 + 1));                                      // one wide, two deep
            int x = bx0, top = by1 + 6;
            Vec2 At(int gx, int gy) => w.Grid.CellCentre(gy * w.Grid.Width + gx);
            if (junction) { var j = sim.Apply(new PlaceBuilding("belt_junction", At(x, by1 + 1), 0)); Assert.True(j.Ok, $"junction {j}"); }
            var feed = sim.Apply(new PlaceBelt(new List<Vec2> { At(x, top), At(x, by1 + (junction ? 2 : 1)) }));   // down into its north entry
            Assert.True(feed.Ok, $"feed {feed} at x {x}, rows {by0} to {by1}");
            var route = sim.RouteBelt(r.Id, sim.State.Hearthfire.Id);                                   // from its south exit to the fire
            Assert.True(route.Ok, route.Reason);
            var exit = sim.Apply(new PlaceBelt(route.Points.ToList()));
            Assert.True(exit.Ok, $"exit {exit}: {string.Join(" ", route.Points)}");
            G.Run(sim, 10 * Second);
            int first = w.BeltOn(top * w.Grid.Width + x);
            var t = sim.Content.Tables;
            int ore = t.Items.Find("iron_ore"), coal = t.Items.Find("coal"), iron = t.Items.Find("iron");
            int[] pattern = items == null ? new[] { ore, ore, coal } : items.Select(t.Items.Find).ToArray();
            int every = System.Math.Max(1, (int)(seconds * Second));
            var run = new Run();
            int fire = sim.State.Hearthfire.Id;
            for (int tick = 0; tick < length * Second; tick++)
            {
                if (tick % every == 0 && w.CanAppend(first, t.Belt.Spacing) && w.AppendItem(first, pattern[run.Fed % pattern.Length], 0f)) run.Fed++;
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.ItemProduced && e.Id == r.Id && e.Kind == iron) { if (tick < 120 * Second) run.IronEarly++; else if (tick >= 480 * Second) run.IronLate++; }
                    if (e.Type == CoreEvents.ItemArrived && e.Id == fire)
                    {
                        if (e.Kind == ore) run.OreAtFire++; if (e.Kind == iron) run.IronAtFire++;
                        string name = t.Items.Names[e.Kind]; run.AtFire[name] = run.At(name) + 1;
                    }
                }
            }
            output.WriteLine($"rules {rules} {kind}{(junction ? ", a junction at the entry" : "")}: fed {run.Fed}, iron made {run.IronEarly} in the first two minutes and {run.IronLate} in the last two, at the fire {string.Join(", ", run.AtFire.Select(kv => $"{kv.Value} {kv.Key}"))}");
            return run;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Rules_154_to_156_a_forge_fed_ore_and_coal_on_one_belt_keeps_making_iron_for_ten_minutes(bool junction)
        {
            var run = Play(World.RulesRefinerWaits - 1, junction);
            Assert.True(run.IronLate >= 30, $"only {run.IronLate} iron in the last two minutes");     // a coal every 3 s: 40 in two minutes
            Assert.True(run.Fed > 500, $"the belt took only {run.Fed} in ten minutes");               // the entry never stopped taking
        }

        [Fact]
        public void Rules_154_to_156_the_ore_it_cannot_take_leaves_by_the_exit_and_reaches_the_fire()
        {
            var run = Play(World.RulesRefinerWaits - 1);
            Assert.True(run.OreAtFire > 100, $"only {run.OreAtFire} ore reached the fire");           // two ore a coal, one used: about a third of what is fed
            Assert.True(run.IronAtFire > 100, $"only {run.IronAtFire} iron reached the fire");        // the products share the exit
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Before_the_rules_the_ore_blocks_the_entry_and_the_forge_stops(bool junction)
        {
            var run = Play(World.RulesRefinerPass - 1, junction);
            Assert.Equal(0, run.IronLate);
            Assert.Equal(0, run.OreAtFire);
        }

        /// <summary>
        /// 28 Nov evening, FTT-486 full-refiner-waits (his play: a mason full of stone sent stone out with its blocks). His word: "It blocks and
        /// that's it. We have filters to avoid clogging." From World.RulesRefinerWaits nothing rides through a refiner: a thing it cannot take
        /// now, its own input while full or a kind it never takes, stays on the entry belt and the belt waits. Two minutes of a mason fed
        /// stone as fast as the belt takes it (more than it uses), with a junction at the entry or not, and then stone, stone, wood.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_mason_full_of_stone_sends_only_blocks_out_and_its_entry_belt_waits(bool junction)
        {
            var now = Play(World.RulesNow, junction, "mason", new[] { "stone" }, seconds: 0f, length: 120);
            Assert.Equal(0, now.At("stone"));                                                           // no stone out of the exit
            Assert.True(now.At("block") >= 40, $"only {now.At("block")} blocks reached the fire");    // it still works at its own pace: 2 stone a block every 2 s
            var before = Play(World.RulesRefinerWaits - 1, junction, "mason", new[] { "stone" }, seconds: 0f, length: 120);
            Assert.True(before.At("stone") > 0, "before the rules no stone rode through: the test shows nothing");
            Assert.True(now.Fed < before.Fed, $"the belt took {now.Fed} things, as many as when stone rode through ({before.Fed}): it did not wait");
        }

        [Fact]
        public void A_kind_the_mason_never_takes_stays_on_its_entry_belt_too()
        {
            var now = Play(World.RulesNow, false, "mason", new[] { "stone", "stone", "wood" }, seconds: 0f, length: 120);
            Assert.Equal(0, now.At("wood"));
            Assert.Equal(0, now.At("stone"));
            var before = Play(World.RulesRefinerWaits - 1, false, "mason", new[] { "stone", "stone", "wood" }, seconds: 0f, length: 120);
            Assert.True(before.At("wood") > 0, "before the rules no wood rode through: the test shows nothing");
        }

        /// <summary>
        /// The lead's rule A (28 Nov): a plain junction fed wood and stone, one way a line to an arrow tower (it takes wood, never stone), the
        /// other a line to the fire. Two minutes, a thing a second. Wood reaching the tower, and the front thing on the tower's line at the end.
        /// </summary>
        (int woodAtTower, string front) Split(int rules)
        {
            var sim = New(rules);
            var w = sim.World;
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) sim.Apply(new DebugGive(item, 900));
            Vec2 At(int gx, int gy) => w.Grid.CellCentre(gy * w.Grid.Width + gx);
            int c0 = w.Grid.CellOf(new Vec2(10.5f * GameContent.TileSize, 10.5f * GameContent.TileSize)), x = c0 % w.Grid.Width, y = c0 / w.Grid.Width;
            var j = sim.Apply(new PlaceBuilding("belt_junction", At(x, y), 0));
            Assert.True(j.Ok, $"junction {j}");
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", At(x + 6, y), 0));
            Assert.True(tower.Ok, $"tower {tower}");
            G.Run(sim, 5 * Second);
            var feed = sim.Apply(new PlaceBelt(new List<Vec2> { At(x, y + 6), At(x, y + 1) }));     // down into the junction
            Assert.True(feed.Ok, $"feed {feed}");
            foreach (var to in new[] { tower.Id, sim.State.Hearthfire.Id })
            {
                var route = sim.RouteBelt(j.Id, to);
                Assert.True(route.Ok, route.Reason);
                var r = sim.Apply(new PlaceBelt(route.Points.ToList()));
                Assert.True(r.Ok, $"line {r}");
            }
            G.Run(sim, 5 * Second);
            var t = sim.Content.Tables;
            int wood = t.Items.Find("wood"), stone = t.Items.Find("stone"), first = w.BeltOn((y + 6) * w.Grid.Width + x), fed = 0, woodAtTower = 0;
            for (int tick = 0; tick < 120 * Second; tick++)
            {
                if (tick % Second == 0 && w.CanAppend(first, t.Belt.Spacing) && w.AppendItem(first, fed % 3 < 2 ? wood : stone, 0f)) fed++;   // wood, wood, stone: never in step with the junction taking turns
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ItemArrived && e.Id == tower.Id && e.Kind == wood) woodAtTower++;
            }
            Assert.True(w.Buildings.TryResolve(tower.Id, out int ts));
            string front = "nothing";
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p) && w.BeltPieces.items[p].NextType == BeltNext.Building && w.BeltPieces.items[p].NextSlot == ts && w.BeltPieces.items[p].ItemCount > 0)
                    front = t.Items.Names[w.BeltItems.item[w.BeltPieces.items[p].Head]];
            output.WriteLine($"rules {rules}: fed {fed}, wood at the tower {woodAtTower}, the front of its line {front}");
            return (woodAtTower, front);
        }

        [Fact]
        public void A_plain_junction_never_sends_a_thing_down_a_line_to_a_building_that_never_takes_it()
        {
            var (wood, front) = Split(World.RulesNow);
            Assert.NotEqual("stone", front);
            var tables = New(World.RulesNow).Content.Tables;
            var feed = tables.Buildings[tables.FindBuilding("arrow_tower")].FeedByItem[tables.Items.Find("wood")];
            int fills = feed.StoreMax / feed.ShotsPerItem;                                   // it fills its store: the row's shots, so many a wood
            Assert.True(wood >= fills, $"only {wood} wood reached the tower, its store takes {fills}");
            var (oldWood, oldFront) = Split(World.RulesRefinerPass - 1);
            Assert.Equal("stone", oldFront);                                                          // before: a stone stands at the tower for good
            Assert.True(oldWood < wood, $"before the rules {oldWood} wood, after {wood}");
        }
    }
}
