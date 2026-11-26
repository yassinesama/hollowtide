#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-102 (his words, 26 Nov: "maybe they dont come back as iron if I rebuild them"): a ruin keeps its step. An iron tower wrecked and
    /// rebuilt is iron again, with an iron tower's life, step and numbers, by day (at once) and by night (rising slowly, rules 101).
    /// </summary>
    public class RebuildStepTests
    {
        readonly ITestOutputHelper output;
        public RebuildStepTests(ITestOutputHelper o) { output = o; }

        static ref Building B(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return ref sim.World.Buildings.items[s];
        }

        /// <summary>The frozen content's tower has one plain step; the test writes its own plank, stone and iron ladder (today's shape, 26 Nov).</summary>
        static Hollowtide.Game.Sim New()
        {
            var c = G.Content();
            var tower = (JObject)c.Buildings["arrow_tower"]!;
            tower["buildSeconds"] = 4;   // G.Content makes every building instant; a ruin rebuilt at night rises over its build time
            tower["tiers"] = new JArray(
                new JObject { ["name"] = "Plank", ["price"] = new JObject { ["plank"] = 20 }, ["damageScale"] = 1.2, ["hpScale"] = 1.25 },
                new JObject { ["name"] = "Stone", ["material"] = "stone", ["price"] = new JObject { ["block"] = 12 }, ["damageScale"] = 1.4, ["hpScale"] = 1.6, ["rangeScale"] = 1.1 },
                new JObject { ["name"] = "Iron", ["material"] = "iron", ["price"] = new JObject { ["iron"] = 25 }, ["damageScale"] = 1.6, ["hpScale"] = 2.0, ["rangeScale"] = 1.2 });
            var o = new SimOptions { IgnoreFog = true, StartLevel = 12, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 2000));
            return sim;
        }

        /// <summary>
        /// Runs this many ticks with no monster on the map. 26 Nov (FTT-102 reopened): on the live content the night's monsters came during
        /// the minutes the ladder takes and wrecked the tower before the test began ("step Stone: wrecked"); this test is about the ruin's step,
        /// not about a fight, so it clears them every second. Stops early when until says so.
        /// </summary>
        void Calm(Hollowtide.Game.Sim sim, int ticks, System.Func<bool>? until = null)
        {
            for (int t = 0; t < ticks && (until == null || !until()); t++)
            {
                if (t % 20 == 0 && sim.State.Enemies.Count > 0) { output.WriteLine($"tick {sim.World.Tick}: {sim.State.Enemies.Count} monsters cleared"); sim.Apply(new DebugKillAllEnemies()); }
                sim.Tick();
            }
        }

        /// <summary>An arrow tower taken up every step of its ladder, each step finished.</summary>
        int IronTower(Hollowtide.Game.Sim sim, int x)
        {
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(x, 8, 2), 0));
            Assert.True(r.Ok, r.ToString());
            Calm(sim, 20 * 10);
            var k = sim.Content.Tables.Buildings[B(sim, r.Id).Kind];
            Assert.NotNull(k.Tiers);
            for (int i = 0; i < k.Tiers!.Length; i++)
            {
                var up = sim.Apply(new UpgradeBuilding(r.Id));
                Assert.True(up.Ok, $"step {k.Tiers[i].Name}: {up.Reason}");
                Calm(sim, 20 * 60, () => !B(sim, r.Id).Rising);
                Assert.False(B(sim, r.Id).Rising, $"step {k.Tiers[i].Name} never finished");
            }
            Assert.Equal(Materials.Iron, B(sim, r.Id).Material);
            return r.Id;
        }

        static (int material, int tiers, float maxHp, float range) Numbers(Hollowtide.Game.Sim sim, int id)
            => (B(sim, id).Material, sim.World.TierCount(id), B(sim, id).MaxHp, sim.State.TowerStats(B(sim, id)).Range);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_iron_tower_wrecked_and_rebuilt_comes_back_iron(bool atNight)
        {
            var sim = New();
            int keep = IronTower(sim, 8), lost = IronTower(sim, 14);
            var iron = Numbers(sim, keep);
            Assert.Equal(iron, Numbers(sim, lost));

            Assert.True(sim.Apply(new DebugHit(lost, B(sim, lost).MaxHp * 2f)).Ok);
            G.Run(sim, 5);
            Assert.True(B(sim, lost).Wrecked);
            if (atNight) sim.World.WorkSlow = 12f;   // the night's slow work (limits "nightWorkSlow")
            var rb = sim.Apply(new Rebuild(lost));
            Assert.True(rb.Ok, rb.ToString());
            if (atNight)
            {
                // While it rises it is already an iron tower on its frame: the step the picture is told is iron, only its life is low.
                Assert.True(B(sim, lost).Rising, "at night a rebuilt ruin rises slowly");
                Assert.Equal(Materials.Iron, B(sim, lost).Material);
                Assert.Equal(iron.tiers, sim.World.TierCount(lost));
                output.WriteLine($"rising at night: life {B(sim, lost).Hp:0} of {B(sim, lost).MaxHp:0}");
                Calm(sim, 20 * 60 * 20, () => !B(sim, lost).Rising);
            }
            Assert.False(B(sim, lost).Rising, "the rebuilt tower never finished rising");
            Assert.Equal(iron, Numbers(sim, lost));
            Assert.Equal(B(sim, lost).MaxHp, B(sim, lost).Hp);
        }
    }
}
