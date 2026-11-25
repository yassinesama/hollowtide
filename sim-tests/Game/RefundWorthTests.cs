using System;
using System.IO;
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
    /// </summary>
    public class RefundWorthTests
    {
        readonly ITestOutputHelper output;
        public RefundWorthTests(ITestOutputHelper output) { this.output = output; }

        static (Hollowtide.Game.Sim sim, int id) BracedTower(int rules)
        {
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true, StartLevel = 9, Rules = rules });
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
            var up = sim.Apply(new UpgradeBuilding(id));
            Assert.True(up.Ok, $"brace: {up.Reason}");
            Settle();
            Assert.Equal(1, w.TierCount(id));
            return (sim, id);
        }

        /// <summary>Takes it down (nothing inside it, so only its price comes back) and gives what the pile gained, wood and planks.</summary>
        static (int wood, int plank) TakenDown(Hollowtide.Game.Sim sim, int id)
        {
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(id, out int s));
            ref var b = ref w.Buildings.items[s];
            if (b.Stock != null) Array.Clear(b.Stock, 0, b.Stock.Length);
            if (b.Out != null) Array.Clear(b.Out, 0, b.Out.Length);
            if (b.Shots != null) Array.Clear(b.Shots, 0, b.Shots.Length);
            b.StockTotal = 0; b.OutTotal = 0;
            int wood = w.Tables.Items.Find("wood"), plank = w.Tables.Items.Find("plank");
            int wood0 = w.PileOf(wood), plank0 = w.PileOf(plank);
            var r = sim.Apply(new Remove(id));
            Assert.True(r.Ok, $"take down: {r.Reason}");
            for (int t = 0; t < 20 * 60 && w.Buildings.TryResolve(id, out _); t++) sim.Tick();
            Assert.False(w.Buildings.TryResolve(id, out _), "still standing");
            return (w.PileOf(wood) - wood0, w.PileOf(plank) - plank0);
        }

        /// <summary>25 Nov (a price edit broke the typed 40 and 20): the arrow tower's build price and its first step's price of an item, from its row.</summary>
        static (int build, int step) Price(string item)
        {
            var row = (Newtonsoft.Json.Linq.JObject)G.RealContent().Buildings["arrow_tower"];
            int Of(Newtonsoft.Json.Linq.JToken? bill) => bill?[item] is Newtonsoft.Json.Linq.JToken v ? (int)v : 0;
            return (Of(row["cost"]), Of(row["tiers"]?[0]?["price"]));
        }

        [Fact]
        public void Taking_down_a_braced_arrow_tower_gives_back_its_wood_and_its_planks()
        {
            var (sim, id) = BracedTower(0);
            var (wood, plank) = TakenDown(sim, id);
            output.WriteLine($"standing: {wood} wood, {plank} planks back");
            var (w0, w1) = Price("wood"); var (p0, p1) = Price("plank");
            Assert.True(p0 + p1 > 0, "the test wants a plank in the price");
            Assert.Equal(w0 + w1, wood);
            Assert.Equal(p0 + p1, plank);
        }

        [Fact]
        public void Clearing_a_braced_arrow_tower_ruin_gives_back_half_of_both()
        {
            var (sim, id) = BracedTower(0);
            Assert.True(sim.World.ForceHit(id, 0, true, new EventBuffer(64)));
            for (int t = 0; t < 20 * 4; t++) sim.Tick();   // a ruin hit in the last 3 s is under attack and cannot be cleared
            Assert.True(sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Wrecked, "not a ruin");
            var (wood, plank) = TakenDown(sim, id);
            output.WriteLine($"ruin: {wood} wood, {plank} planks back");
            var (w0, w1) = Price("wood"); var (p0, p1) = Price("plank");
            Assert.Equal((w0 + w1) / 2, wood);
            Assert.Equal((p0 + p1) / 2, plank);
        }

        [Fact]
        public void Before_rules_94_taking_it_down_gives_back_the_build_price_only()
        {
            var (sim, id) = BracedTower(World.RulesRefundWorth - 1);
            var (wood, plank) = TakenDown(sim, id);
            Assert.Equal(Price("wood").build, wood);
            Assert.Equal(Price("plank").build, plank);
        }
    }
}
