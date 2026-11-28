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
            Money.Report(output, name, Row(name));
        }

        static List<string> Row(string name)
        {
            var miss = new List<string>();
            var sim = M.NewFor(name, out var k);
            Money.Plentiful(sim);

            // place, then take the frame down while it rises: all of it back at once
            int id = Place(sim, k, miss, "place");
            if (id == 0) return miss;
            Money.Expect(sim, miss, "take down a rising frame", () => sim.Apply(new Remove(id)), k.Cost, 1f);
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
                if (!Money.Expect(sim, miss, $"upgrade step {ti + 1} ({tier.Name})", () => sim.Apply(new UpgradeBuilding(id)), tier.Cost, -1f)) break;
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
            else Money.Expect(sim, miss, $"repair at {share:P0} lost", () => sim.Apply(new RepairBuilding(id)), worth, -share);

            // take it down whole: its worth back
            Money.TakeDown(sim, id, miss, "take down whole", worth, 1f);

            // a ruin: rebuilt for half its price, cleared for half its worth
            id = Place(sim, k, miss, "place a third time");
            if (id == 0 || !M.Finish(sim, id)) return miss;
            if (!Wreck(sim, id)) { miss.Add("not a ruin after losing its life"); return miss; }
            Money.Expect(sim, miss, "rebuild a ruin", () => sim.Apply(new Rebuild(id)), k.Cost, -0.5f);
            if (!M.Finish(sim, id)) { miss.Add("rebuild never finished"); return miss; }
            if (!Wreck(sim, id)) { miss.Add("not a ruin after losing its life again"); return miss; }
            Money.TakeDown(sim, id, miss, "clear a ruin", k.Cost ?? Cost.Free, 0.5f);   // a rebuilt ruin stands at the bottom of its ladder
            return miss;
        }

        static int Place(Hollowtide.Game.Sim sim, BuildingKind k, List<string> miss, string moment)
        {
            var at = M.Spot(sim, k, 0, out string why);
            if (at == null) { miss.Add($"{moment}: cannot be placed ({why})"); return 0; }
            int id = 0;
            Money.Expect(sim, miss, moment, () => { var r = sim.Apply(new PlaceBuilding(k.Name, at.Value, 0) { ByPlayer = true }); id = r.Ok ? r.Id : 0; return r; }, k.Cost, -1f);
            return id;
        }

        static bool Wreck(Hollowtide.Game.Sim sim, int id)
        {
            sim.Apply(new DebugHit(id, M.B(sim, id).MaxHp * 2f));
            G.Run(sim, 5);
            return sim.World.Buildings.TryResolve(id, out int s) && sim.World.Buildings.items[s].Wrecked;
        }
    }
}
