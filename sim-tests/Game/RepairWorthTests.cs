using System;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov, rules 93 (his tower card review, board hollowtide/tower-card): a repair costs the share of life the building lacks times what it
    /// cost in all, its build price and every step of its ladder it took, each item rounded up. Full life is refused not_damaged. Before rules
    /// 93 a repair costs its kind's repairShare (0.5) of its build price times the share it lacks.
    /// </summary>
    public class RepairWorthTests
    {
        readonly ITestOutputHelper output;
        public RepairWorthTests(ITestOutputHelper output) { this.output = output; }

        const string Kind = "ballista_mast";   // two steps on its ladder in the frozen content (stone, then iron)

        static (Hollowtide.Game.Sim sim, int id) Built(int rules, int steps)
        {
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "first.json")), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true, StartLevel = 9, Rules = rules });
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 5000));
            var w = sim.World;
            int kind = w.Tables.FindBuilding(Kind);
            int id = 0;
            for (int c = 0; c < w.Grid.CellCount && id == 0; c++)
            {
                var at = sim.SnapBuilding(w.Grid.CellCentre(c), (int)Math.Round(w.Tables.Buildings[kind].Size));
                if (!sim.State.InBuildCircle(at) || !w.SlopeExtra(kind, at).IsFree) continue;
                var r = sim.Apply(new PlaceBuilding(Kind, at, 0) { ByPlayer = true });
                if (r.Ok) id = r.Id;
            }
            Assert.True(id != 0, "no spot for the ballista");
            void Settle() { for (int s = 0; s < 20 * 120 && w.OnSite(id); s++) sim.Tick(); Assert.False(w.OnSite(id), "still on its site"); }
            Settle();
            for (int i = 0; i < steps; i++)
            {
                var up = sim.Apply(new UpgradeBuilding(id));
                Assert.True(up.Ok, $"upgrade {i + 1}: {up.Reason}");
                Settle();
            }
            Assert.Equal(steps, w.TierCount(id));
            return (sim, id);
        }

        /// <summary>Hurts the building to about half its life; gives the share it lacks.</summary>
        static float HurtHalf(Hollowtide.Game.Sim sim, int id)
        {
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(id, out int s));
            Assert.True(w.ForceHit(id, w.Buildings.items[s].MaxHp * 0.5f, false, new EventBuffer(64)));
            ref readonly var b = ref w.Buildings.items[s];
            return Math.Min(1f, (b.MaxHp - b.Hp) / b.MaxHp);
        }

        [Fact]
        public void A_repair_costs_the_missing_share_of_all_it_cost_and_nothing_at_full_life()
        {
            var (sim, id) = Built(0, 2);
            var t = sim.World.Tables;
            var k = t.Buildings[t.FindBuilding(Kind)];
            var full = sim.Check(new RepairBuilding(id));
            Assert.True(!full.Ok && full.Reason == Reasons.NotDamaged, $"at full life: '{full.Reason}'");

            float share = HurtHalf(sim, id);
            var all = new float[t.Items.Count];
            void Add(Cost c) { for (int i = 0; i < c.Items.Length; i++) all[c.Items[i]] += c.Counts[i]; }
            Add(k.Cost);
            Add(k.Tiers[0].Cost);
            Add(k.Tiers[1].Cost);
            var r = sim.Check(new RepairBuilding(id));
            Assert.True(r.Ok, $"repair: {r.Reason}");
            output.WriteLine($"share lacking {share:0.###}; asks " + string.Join(", ", r.Cost.Select(kv => kv.Key + " " + kv.Value)));
            for (int i = 0; i < all.Length; i++)
            {
                int want = all[i] > 0 ? Cost.Charge(all[i], share) : 0;
                Assert.True((r.Cost.TryGetValue(t.Items[i], out int n) ? n : 0) == want, $"{t.Items[i]}: asks {n}, want {want} (all it cost {all[i]}, share {share:0.###})");
            }
            Assert.True(sim.Apply(new RepairBuilding(id)).Ok);
            Assert.Equal(Reasons.NotDamaged, sim.Check(new RepairBuilding(id)).Reason);
        }

        [Fact]
        public void Before_rules_93_a_repair_costs_half_the_build_price_times_the_share_lacking()
        {
            var (sim, id) = Built(World.RulesRepairWorth - 1, 2);
            var t = sim.World.Tables;
            var k = t.Buildings[t.FindBuilding(Kind)];
            float share = HurtHalf(sim, id);
            var r = sim.Check(new RepairBuilding(id));
            Assert.True(r.Ok, $"repair: {r.Reason}");
            for (int i = 0; i < k.Cost.Items.Length; i++)
                Assert.Equal(Cost.Charge(k.Cost.Counts[i], k.RepairShare * share), r.Cost[t.Items[k.Cost.Items[i]]]);
            Assert.Equal(k.Cost.Items.Length, r.Cost.Count);
        }
    }
}
