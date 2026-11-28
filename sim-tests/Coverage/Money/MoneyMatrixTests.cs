#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;
using M = Hollowtide.Sim.Tests.Game.BuildingMatrixTests;
using G = Hollowtide.Sim.Tests.Game.G;

namespace Hollowtide.Sim.Tests.Coverage.Money
{
    /// <summary>
    /// 28 Nov, FTT-454 (he likes tests that prove every building is charged right; the stake trap's remove bug FTT-453 slipped through): the
    /// money matrix. One row per building kind in the content (a new kind is covered with no edit), each column one money moment, all from the
    /// player's commands: placing takes its price; taking down a frame still rising gives it all back at once; each step of its ladder takes
    /// that step's price; a repair at half life takes the share of life it lacks times what it cost in all (its price and the steps it took,
    /// World.Worth, rules 93); taking it down whole gives that worth back (rules 94); a ruin rebuilds for half its price and is cleared for half
    /// its worth. Every expected number comes from the kind's row (Cost, Tiers) and the rounding the rules pay by (Cost.Charge, rounded up per
    /// item). A failure names the kind, the moment and the item that moved wrong.
    /// </summary>
    public class MoneyMatrixTests
    {
        readonly ITestOutputHelper output;
        public MoneyMatrixTests(ITestOutputHelper output) { this.output = output; }

        const int Plenty = 2000;   // so wood is always paid as wood, never by planks standing in

        public static IEnumerable<object[]> KindNames() => M.Kinds(M.New()).Select(k => new object[] { k.Name });

        [Fact]
        public void The_matrix_covers_every_building_kind_in_the_content()
        {
            var sim = M.New();
            var all = sim.Content.Tables.Buildings.Where(k => !k.Retired && k.Name != "hearthfire" && k.Removable).Select(k => k.Name).ToList();
            var rows = KindNames().Select(r => (string)r[0]).ToList();
            output.WriteLine($"money matrix: {rows.Count} building kinds");
            Assert.True(rows.Count > 10, $"only {rows.Count} kinds read from the content");
            Assert.Equal(all, rows);
        }

        [Theory]
        [MemberData(nameof(KindNames))]
        public void Every_money_moment_of_a_building_moves_exactly_its_price(string name)
        {
            var all = Row(name);
            var miss = all.Where(m => !m.StartsWith("+ ")).ToList();
            output.WriteLine($"{name}: checked " + string.Join(", ", all.Where(m => m.StartsWith("+ ")).Select(m => m.Substring(2))));
            foreach (var m in miss) output.WriteLine(m);
            Assert.True(miss.Count == 0, $"{name}: {miss.Count} money moments wrong:\n" + string.Join("\n", miss));
        }

        static List<string> Row(string name)
        {
            var miss = new List<string>();
            var sim = M.NewFor(name, out var k);
            Plentiful(sim);

            // place, then take the frame down while it rises: all of it back at once
            int id = Place(sim, k, miss, "place");
            if (id == 0) return miss;
            Expect(sim, miss, "take down a rising frame", () => sim.Apply(new Remove(id)), k.Cost, 1f, all: true);
            if (sim.World.Buildings.TryResolve(id, out _)) miss.Add("take down a rising frame: still standing");

            // place again and finish it
            id = Place(sim, k, miss, "place again");
            if (id == 0 || !M.Finish(sim, id)) { if (id != 0) miss.Add("never finished building"); return miss; }

            // each step of its ladder that is open at this level
            var steps = new List<Cost>();
            for (int ti = 0; k.Tiers != null && ti < k.Tiers.Length; ti++)
            {
                var tier = k.Tiers[ti];
                var check = sim.Check(new UpgradeBuilding(id));
                if (!check.Ok && check.Reason != null && !check.Reason.StartsWith("not_enough_")) break;   // locked or at the top: not money
                if (!Expect(sim, miss, $"upgrade step {ti + 1} ({tier.Name})", () => sim.Apply(new UpgradeBuilding(id)), tier.Cost, 1f, all: true)) break;
                steps.Add(tier.Cost ?? Cost.Free);
                if (!M.Finish(sim, id, 60)) { miss.Add($"upgrade step {ti + 1} never finished"); return miss; }
            }
            Cost worth = steps.Aggregate(k.Cost ?? Cost.Free, Cost.Sum);

            // repair at half life: the share it lacks times its worth
            float max = M.B(sim, id).MaxHp;
            sim.Apply(new DebugHit(id, max * 0.5f));
            G.Run(sim, 2);
            float share = (max - M.B(sim, id).Hp) / max;
            if (share <= 0.01f) miss.Add("repair: the hit took no life");
            else Expect(sim, miss, $"repair at {share:P0} lost", () => sim.Apply(new RepairBuilding(id)), worth, share, all: true);

            // take it down whole: its worth back
            TakeDown(sim, id, miss, "take down whole", worth, 1f);

            // a ruin: rebuilt for half its price, cleared for half its worth
            id = Place(sim, k, miss, "place a third time");
            if (id == 0 || !M.Finish(sim, id)) return miss;
            if (!Wreck(sim, id)) { miss.Add("not a ruin after losing its life"); return miss; }
            Expect(sim, miss, "rebuild a ruin", () => sim.Apply(new Rebuild(id)), k.Cost, 0.5f, all: true);
            if (!M.Finish(sim, id)) { miss.Add("rebuild never finished"); return miss; }
            if (!Wreck(sim, id)) { miss.Add("not a ruin after losing its life again"); return miss; }
            TakeDown(sim, id, miss, "clear a ruin", k.Cost ?? Cost.Free, 0.5f);   // a rebuilt ruin stands at the bottom of its ladder
            return miss;
        }

        static void Plentiful(Hollowtide.Game.Sim sim)
        {
            for (int i = 0; i < sim.Content.Tables.Items.Count; i++) sim.World.AddToPile(i, Plenty - sim.World.PileOf(i));
        }

        static int Place(Hollowtide.Game.Sim sim, BuildingKind k, List<string> miss, string moment)
        {
            var at = M.Spot(sim, k, 0, out string why);
            if (at == null) { miss.Add($"{moment}: cannot be placed ({why})"); return 0; }
            int id = 0;
            Expect(sim, miss, moment, () => { var r = sim.Apply(new PlaceBuilding(k.Name, at.Value, 0) { ByPlayer = true }); id = r.Ok ? r.Id : 0; return r; }, k.Cost, 1f, all: true);
            return id;
        }

        /// <summary>Runs one command and checks the pile moved by exactly price times scale, each item rounded up (Cost.Charge): taken when the
        /// command pays (sign -1), given back when it refunds. all: every other item must stay as it was too (nothing ticks in between).</summary>
        static bool Expect(Hollowtide.Game.Sim sim, List<string> miss, string moment, Func<Result> act, Cost? price, float scale, bool all)
        {
            var before = Pile(sim);
            var r = act();
            if (!r.Ok) { miss.Add($"{moment}: refused ({r.Reason})"); return false; }
            bool refund = moment.StartsWith("take down") || moment.StartsWith("clear");
            Compare(sim, miss, moment, before, price, refund ? scale : -scale, all);
            Plentiful(sim);
            return true;
        }

        static void Compare(Hollowtide.Game.Sim sim, List<string> miss, string moment, int[] before, Cost? price, float signedScale, bool all)
        {
            var t = sim.Content.Tables;
            int wrong = miss.Count;
            var want = new int[before.Length];
            for (int i = 0; price != null && i < price.Items.Length; i++)
                want[price.Items[i]] += Math.Sign(signedScale) * Cost.Charge(price.Counts[i], Math.Abs(signedScale));
            for (int i = 0; i < before.Length; i++)
            {
                if (!all && want[i] == 0) continue;
                int got = sim.World.PileOf(i) - before[i];
                if (got != want[i]) miss.Add($"{moment}: {t.Items[i]} moved {got:+0;-0;0}, the rules say {want[i]:+0;-0;0}");
            }
            if (miss.Count == wrong) miss.Add("+ " + moment + " " + string.Join(" ", want.Select((w, i) => (w, i)).Where(x => x.w != 0).Select(x => $"{x.w:+0;-0;0} {t.Items[x.i]}")));
        }

        /// <summary>The Remove command on a building (whole or a ruin), after its wait since the last hit; it comes down on its clock. The cost items
        /// are compared once it is gone (other items may move meanwhile: the fire, a camp's delivery).</summary>
        static void TakeDown(Hollowtide.Game.Sim sim, int id, List<string> miss, string moment, Cost worth, float scale)
        {
            ref Building b = ref M.B(sim, id);
            for (int i = 0; i < b.Stock.Length; i++) { b.Stock[i] = 0; b.Out[i] = 0; }   // what is inside comes back too; this column is the price
            b.StockTotal = 0;
            for (int i = 0; i < 20 * 60 && !sim.Check(new Remove(id)).Ok; i++) sim.Tick();
            var before = Pile(sim);
            var r = sim.Apply(new Remove(id));
            if (!r.Ok) { miss.Add($"{moment}: refused ({r.Reason})"); return; }
            for (int i = 0; i < 20 * 120 && sim.World.Buildings.TryResolve(id, out _); i++) sim.Tick();
            if (sim.World.Buildings.TryResolve(id, out _)) { miss.Add($"{moment}: still standing after 120 s"); return; }
            Compare(sim, miss, moment, before, worth, scale, all: false);
            Plentiful(sim);
        }

        static bool Wreck(Hollowtide.Game.Sim sim, int id)
        {
            sim.Apply(new DebugHit(id, M.B(sim, id).MaxHp * 2f));
            G.Run(sim, 5);
            return sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Wrecked;
        }

        static int[] Pile(Hollowtide.Game.Sim sim)
        {
            var p = new int[sim.Content.Tables.Items.Count];
            for (int i = 0; i < p.Length; i++) p[i] = sim.World.PileOf(i);
            return p;
        }
    }
}
