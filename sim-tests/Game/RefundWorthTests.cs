using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov, rules 94 (his pick, board hollowtide/refund-upgrades): taking a building down gives back its build price plus every step of its
    /// ladder it took, at the same share as before (all of it standing, half for a ruin). A braced arrow tower (its row's build price, then its
    /// plank step): both back standing, half of each as a ruin; the prices are read from the row. Before rules 94, the build price only.
    /// 26 Nov, FTT-133: the same for a tower taken to iron, all three steps of the real ladder, every item of every price.
    /// </summary>
    public class RefundWorthTests
    {
        readonly ITestOutputHelper output;
        public RefundWorthTests(ITestOutputHelper output) { this.output = output; }

        /// <summary>An arrow tower of the live content, built and taken this many steps up its ladder.</summary>
        static (Hollowtide.Game.Sim sim, int id) Tower(int rules, int steps, ContentSet? content = null)
        {
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), GameContent.Build(content ?? G.RealContent()), 1, new SimOptions { IgnoreFog = true, StartLevel = 9, Rules = rules });
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            var w = sim.World;
            int kind = w.Tables.FindBuilding("arrow_tower"), id = 0;
            for (int c = 0; c < w.Grid.CellCount && id == 0; c++)
            {
                var at = sim.SnapBuilding(w.Grid.CellCentre(c), (int)Math.Round(w.Tables.Buildings[kind].Size));
                if (!sim.State.InBuildCircle(at) || !w.SlopeExtra(kind, at).IsFree) continue;
                var r = sim.Apply(new PlaceBuilding("arrow_tower", at, 0) { ByPlayer = true });
                if (r.Ok) id = r.Id;
            }
            Assert.True(id != 0, "no spot for the arrow tower");
            void Settle() { for (int s = 0; s < 20 * 120 && w.OnSite(id); s++) sim.Tick(); Assert.False(w.OnSite(id), "still on its site"); }
            Settle();
            for (int step = 1; step <= steps; step++)
            {
                var up = sim.Apply(new UpgradeBuilding(id));
                Assert.True(up.Ok, $"step {step}: {up.Reason}");
                Settle();
                Assert.Equal(step, w.TierCount(id));
            }
            return (sim, id);
        }

        /// <summary>Takes it down (nothing inside it, so only its price comes back) and gives what the pile gained of each item.</summary>
        static Dictionary<string, int> TakenDown(Hollowtide.Game.Sim sim, int id)
        {
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(id, out int s));
            ref var b = ref w.Buildings.items[s];
            if (b.Stock != null) Array.Clear(b.Stock, 0, b.Stock.Length);
            if (b.Out != null) Array.Clear(b.Out, 0, b.Out.Length);
            if (b.Shots != null) Array.Clear(b.Shots, 0, b.Shots.Length);
            b.StockTotal = 0; b.OutTotal = 0;
            var names = w.Tables.Items.Names.ToList();
            var before = names.ToDictionary(n => n, n => w.PileOf(w.Tables.Items.Find(n)));
            var r = sim.Apply(new Remove(id));
            Assert.True(r.Ok, $"take down: {r.Reason}");
            for (int t = 0; t < 20 * 60 && w.Buildings.TryResolve(id, out _); t++) sim.Tick();
            Assert.False(w.Buildings.TryResolve(id, out _), "still standing");
            return names.ToDictionary(n => n, n => w.PileOf(w.Tables.Items.Find(n)) - before[n]);
        }

        /// <summary>Makes it a ruin it may clear (a ruin hit in the last 3 s is under attack and cannot be cleared).</summary>
        static void Ruin(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.ForceHit(id, 0, true, new EventBuffer(64)));
            for (int t = 0; t < 20 * 4; t++) sim.Tick();
            Assert.True(sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Wrecked, "not a ruin");
        }

        /// <summary>
        /// 25 Nov (a price edit broke the typed 40 and 20): the arrow tower's build price of an item, then each step's price, from its row.
        /// </summary>
        static int[] Prices(string item, ContentSet? content = null)
        {
            var row = (Newtonsoft.Json.Linq.JObject)(content ?? G.RealContent()).Buildings["arrow_tower"];
            int Of(Newtonsoft.Json.Linq.JToken? bill) => bill?[item] is Newtonsoft.Json.Linq.JToken v ? (int)v : 0;
            var tiers = (Newtonsoft.Json.Linq.JArray)row["tiers"]!;
            return new[] { Of(row["cost"]) }.Concat(tiers.Select(t => Of(t["price"]))).ToArray();
        }

        /// <summary>The build price and the first this many steps of an item, summed.</summary>
        static int Paid(string item, int steps, ContentSet? content = null) => Prices(item, content).Take(1 + steps).Sum();

        /// <summary>
        /// The frozen test content's arrow tower has one step; the live one (26 Nov) has three, plank, stone and iron, priced in wood, planks,
        /// blocks and iron. This writes that ladder on the frozen row; the test reads every price back from the row it built with.
        /// </summary>
        static ContentSet IronLadder()
        {
            var c = G.RealContent();
            var row = (Newtonsoft.Json.Linq.JObject)c.Buildings["arrow_tower"];
            Newtonsoft.Json.Linq.JObject Step(string name, string? material, int wood, int plank, int block, int iron)
            {
                var price = new Newtonsoft.Json.Linq.JObject { ["wood"] = wood, ["plank"] = plank };
                if (block > 0) price["block"] = block;
                if (iron > 0) price["iron"] = iron;
                var t = new Newtonsoft.Json.Linq.JObject { ["name"] = name, ["price"] = price };
                if (material != null) t["material"] = material;
                return t;
            }
            row["tiers"] = new Newtonsoft.Json.Linq.JArray(Step("Plank", null, 20, 20, 0, 0), Step("Stone", "stone", 20, 20, 12, 0), Step("Iron", "iron", 20, 20, 20, 25));
            return c;
        }

        [Fact]
        public void Taking_down_a_braced_arrow_tower_gives_back_its_wood_and_its_planks()
        {
            var (sim, id) = Tower(0, 1);
            var back = TakenDown(sim, id);
            output.WriteLine($"standing: {back["wood"]} wood, {back["plank"]} planks back");
            Assert.True(Paid("plank", 1) > 0, "the test wants a plank in the price");
            Assert.Equal(Paid("wood", 1), back["wood"]);
            Assert.Equal(Paid("plank", 1), back["plank"]);
        }

        [Fact]
        public void Clearing_a_braced_arrow_tower_ruin_gives_back_half_of_both()
        {
            var (sim, id) = Tower(0, 1);
            Ruin(sim, id);
            var back = TakenDown(sim, id);
            output.WriteLine($"ruin: {back["wood"]} wood, {back["plank"]} planks back");
            Assert.Equal(Paid("wood", 1) / 2, back["wood"]);
            Assert.Equal(Paid("plank", 1) / 2, back["plank"]);
        }

        [Fact]
        public void Before_rules_94_taking_it_down_gives_back_the_build_price_only()
        {
            var (sim, id) = Tower(World.RulesRefundWorth - 1, 1);
            var back = TakenDown(sim, id);
            Assert.Equal(Paid("wood", 0), back["wood"]);
            Assert.Equal(Paid("plank", 0), back["plank"]);
        }

        [Fact]
        public void Taking_down_an_iron_arrow_tower_gives_back_the_build_price_and_every_step_item_by_item()
        {
            var c = IronLadder();
            var (sim, id) = Tower(0, 3, c);
            var back = TakenDown(sim, id);
            var items = sim.World.Tables.Items.Names.Where(n => Paid(n, 3, c) > 0).ToList();
            Assert.True(items.Count >= 4, $"the test wants four items over the prices, has {string.Join(", ", items)}");
            foreach (var item in sim.World.Tables.Items.Names)
            {
                output.WriteLine($"standing iron: {item} paid {Paid(item, 3, c)}, back {back[item]}");
                Assert.Equal(Paid(item, 3, c), back[item]);   // an item no price names comes back 0
            }
        }

        [Fact]
        public void Clearing_an_iron_arrow_tower_ruin_gives_back_half_of_every_item()
        {
            var c = IronLadder();
            var (sim, id) = Tower(0, 3, c);
            Ruin(sim, id);
            var back = TakenDown(sim, id);
            foreach (var item in sim.World.Tables.Items.Names)
            {
                output.WriteLine($"ruin iron: {item} paid {Paid(item, 3, c)}, back {back[item]}");
                Assert.Equal((Paid(item, 3, c) + 1) / 2, back[item]);   // half of what it cost in all, an odd count rounded up (Cost.Charge, as every share)
            }
        }
    }
}
