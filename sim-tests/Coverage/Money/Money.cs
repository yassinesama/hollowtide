#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;
using M = Hollowtide.Sim.Tests.Game.BuildingMatrixTests;

namespace Hollowtide.Sim.Tests.Coverage.Money
{
    /// <summary>
    /// 28 Nov, FTT-454 and FTT-457: what every money matrix shares (buildings, walls, gates, traps). A row is a list of lines: a wrong move of
    /// the pile ("place: wood moved -20, the rules say -10") or a moment checked and right ("+ place -10 wood"). Expected numbers are a price
    /// from the kind's row times a share, each item rounded up the way the rules pay (Cost.Charge).
    /// </summary>
    static class Money
    {
        const int Plenty = 2000;   // so wood is always paid as wood, never by planks standing in

        public static void Plentiful(Hollowtide.Game.Sim sim)
        {
            for (int i = 0; i < sim.Content.Tables.Items.Count; i++) sim.World.AddToPile(i, Plenty - sim.World.PileOf(i));
        }

        static int[] Pile(Hollowtide.Game.Sim sim)
        {
            var p = new int[sim.Content.Tables.Items.Count];
            for (int i = 0; i < p.Length; i++) p[i] = sim.World.PileOf(i);
            return p;
        }

        /// <summary>Runs one command and checks the pile moved by exactly price times share: share below 0 when the command pays, above 0 when it
        /// gives back, 0 when nothing may move. Every other item must stay as it was too (nothing ticks in between). False when refused.</summary>
        public static bool Expect(Hollowtide.Game.Sim sim, List<string> miss, string moment, Func<Result> act, Cost? price, float share)
        {
            var before = Pile(sim);
            var r = act();
            if (!r.Ok) { miss.Add($"{moment}: refused ({r.Reason})"); return false; }
            Compare(sim, miss, moment, before, price, share, all: true);
            Plentiful(sim);
            return true;
        }

        static void Compare(Hollowtide.Game.Sim sim, List<string> miss, string moment, int[] before, Cost? price, float share, bool all)
        {
            var t = sim.Content.Tables;
            int wrong = miss.Count;
            var want = new int[before.Length];
            for (int i = 0; price != null && share != 0 && i < price.Items.Length; i++)
                want[price.Items[i]] += Math.Sign(share) * Cost.Charge(price.Counts[i], Math.Abs(share));
            var watched = price?.Items ?? new int[0];
            for (int i = 0; i < before.Length; i++)
            {
                if (!all && !watched.Contains(i)) continue;
                int got = sim.World.PileOf(i) - before[i];
                if (got != want[i]) miss.Add($"{moment}: {t.Items[i]} moved {got:+0;-0;0}, the rules say {want[i]:+0;-0;0}");
            }
            if (miss.Count == wrong)
                miss.Add("+ " + moment + " " + (want.All(w => w == 0) ? "nothing" : string.Join(" ", want.Select((w, i) => (w, i)).Where(x => x.w != 0).Select(x => $"{x.w:+0;-0;0} {t.Items[x.i]}"))));
        }

        /// <summary>The player's Remove on a building, wall, gate, trap or ruin, after its wait since the last hit; it comes down on its clock. The
        /// price's items are compared once it is gone (other items may move meanwhile: the fire, a camp's delivery). share 0: nothing back.</summary>
        public static void TakeDown(Hollowtide.Game.Sim sim, int id, List<string> miss, string moment, Cost price, float share)
        {
            if (sim.World.Buildings.TryResolve(id, out _))
            {
                ref Building b = ref M.B(sim, id);
                for (int i = 0; i < b.Stock.Length; i++) { b.Stock[i] = 0; b.Out[i] = 0; }   // what is inside comes back too; this column is the price
                b.StockTotal = 0;
            }
            for (int i = 0; i < 20 * 60 && !sim.Check(new Remove(id)).Ok; i++) sim.Tick();
            var before = Pile(sim);
            var r = sim.Apply(new Remove(id));
            if (!r.Ok) { miss.Add($"{moment}: refused ({r.Reason})"); return; }
            for (int i = 0; i < 20 * 120 && Exists(sim, id); i++) sim.Tick();
            if (Exists(sim, id)) { miss.Add($"{moment}: still there after 120 s"); return; }
            Compare(sim, miss, moment, before, price, share, all: false);
            Plentiful(sim);
        }

        public static bool Exists(Hollowtide.Game.Sim sim, int id)
            => sim.World.Buildings.TryResolve(id, out _) || sim.World.Walls.TryResolve(id, out _) || sim.World.Traps.TryResolve(id, out _) || sim.World.RuinOf(id) != null;

        /// <summary>The test's verdict on one row: the moments checked on its output, then a failure naming every wrong one.</summary>
        public static void Report(ITestOutputHelper output, string name, List<string> row)
        {
            var miss = row.Where(m => !m.StartsWith("+ ")).ToList();
            output.WriteLine($"{name}: checked " + string.Join(", ", row.Where(m => m.StartsWith("+ ")).Select(m => m.Substring(2))));
            foreach (var m in miss) output.WriteLine(m);
            Assert.True(miss.Count == 0, $"{name}: {miss.Count} money moments wrong:\n" + string.Join("\n", miss));
        }
    }
}
