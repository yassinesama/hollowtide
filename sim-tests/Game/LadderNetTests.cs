using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov, the safety net of "one upgrade ladder" (target B3). For every building row of the frozen content: the building as built,
    /// then each upgrade the rules let it take, in order, with what the player gets at that step: the price, the fire level it needs, its
    /// hit points, its material, what its damage, reach and rate are multiplied by, and what the picture for the screen says of it.
    /// The golden file was written while the stone and iron steps and the tiers were two mechanisms. With one mechanism it must come out
    /// byte for byte: nothing the player gets may change.
    /// </summary>
    [Trait("Suite", "Regression")]
    public class LadderNetTests
    {
        readonly ITestOutputHelper output;
        public LadderNetTests(ITestOutputHelper output) { this.output = output; }

        static string N(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>The next upgrade of this building, asked (apply false) or taken. The one place that knows which order is sent.</summary>
        static Result Next(Hollowtide.Game.Sim sim, int id, bool apply)
        {
            var tier = apply ? sim.Apply(new UpgradeTower(id)) : sim.Check(new UpgradeTower(id));
            if (tier.Ok || (tier.Reason != Reasons.NotATower && tier.Reason != Reasons.TopTier)) return tier;
            return apply ? sim.Apply(new UpgradeBuilding(id)) : sim.Check(new UpgradeBuilding(id));
        }

        static string Line(Hollowtide.Game.Sim sim, int id)
        {
            sim.World.Buildings.TryResolve(id, out int s);
            ref readonly Building b = ref sim.World.Buildings.items[s];
            var snap = new RenderSnapshot(Caps.FromLimits(Net.Files(), false));
            new SnapshotFiller(sim).Fill(snap);
            int i = Array.IndexOf(snap.BuildingId, id, 0, snap.BuildingCount);
            return $"hp {N(b.Hp)} of {N(b.MaxHp)}; material {b.Material}; damage x{N(sim.World.TowerDamageScale(b))}; reach {N(sim.World.TowerReach(b))}; rate x{N(sim.World.TowerRateScale(b))}"
                 + $"; picture: stone {snap.BuildingStone[i]}, level {snap.BuildingLevel[i]}, tier {snap.BuildingTier[i]} of {snap.BuildingTierMax[i]}, model \"{snap.BuildingTierModel[i]}\""
                 + $", next x{N(snap.BuildingNextRateScale[i])} rate x{N(snap.BuildingNextDamageScale[i])} damage {N(snap.BuildingNextHp[i])} hp";
        }

        [Fact]
        public void Every_step_of_every_building_gives_the_player_the_same()
        {
            var content = Net.Content();
            string file = Path.Combine(Net.FreezeDir, "maps", "test-flat-arena.json");
            var names = GameContent.Build(content).Tables.Buildings.Select(k => k.Name).ToList();
            var sb = new StringBuilder();
            foreach (string name in names)
            {
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), content, 1, new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 });
                var t = sim.Content.Tables;
                int kind = t.FindBuilding(name);
                if (kind == sim.Content.HearthfireKind) continue;
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                for (int item = 0; item < t.Items.Count; item++) sim.World.AddToPile(item, 5000);
                int id = sim.World.AddBuilding(kind, sim.SnapBuilding(sim.State.Hearthfire.Pos + new Vec2(12, 0), t.Buildings[kind].Size), 0, -1);
                Assert.True(id != 0, name + " could not be stood");
                sim.Tick();
                sb.Append(name).Append(" as built: ").Append(Line(sim, id)).Append('\n');
                for (int step = 1; step <= 8; step++)
                {
                    Assert.True(sim.Apply(new DebugSetCoreLevel(1)).Ok);
                    string low = Next(sim, id, false).Reason;
                    Assert.True(sim.Apply(new DebugSetCoreLevel(5)).Ok);
                    var ask = Next(sim, id, false);
                    if (!ask.Ok) break;
                    string cost = ask.Cost == null ? "free" : string.Join(", ", ask.Cost.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value + " " + kv.Key));
                    var done = Next(sim, id, true);
                    Assert.True(done.Ok, name + " step " + step + ": " + done);
                    sim.Tick();
                    sb.Append(name).Append(" step ").Append(step).Append(": costs ").Append(cost)
                      .Append("; at fire level 1: ").Append(low != null && low.StartsWith("locked", StringComparison.Ordinal) ? low : "open")
                      .Append("; ").Append(Line(sim, id)).Append('\n');
                }
            }
            Net.Golden("ladder-steps.txt", sb.ToString(), output);
        }
    }
}
