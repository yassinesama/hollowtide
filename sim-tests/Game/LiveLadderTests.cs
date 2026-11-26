#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-080 test review, card ladder-tests (his goal: "every tower step is truly better than the one before"): the other ladder tests write
    /// their own numbers, so nobody watched the shipped rows. This one reads the SHIPPED content (Fixtures.LiveContentDir), builds every
    /// tower that has steps, climbs them in the game and reads each number from the game itself, never from the row: life, damage and rate
    /// must rise at every step; reach and the ammo store must never fall, and a step that writes a bigger reach or store must really give
    /// more (the store counted in whole items, since a tower takes an item only when all its shots fit).
    /// </summary>
    public class LiveLadderTests
    {
        readonly ITestOutputHelper output;
        public LiveLadderTests(ITestOutputHelper o) { output = o; }

        static ref Building B(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return ref sim.World.Buildings.items[s];
        }

        /// <summary>What one step of a tower gives, read from the game. Store: per ammo it takes into a store, the whole items it holds.</summary>
        sealed record Step(string Name, float Life, float Damage, float Rate, float Reach, Dictionary<string, int> Store);

        static Step Read(Hollowtide.Game.Sim sim, int id, string name)
        {
            ref Building b = ref B(sim, id);
            var k = sim.Content.Tables.Buildings[b.Kind];
            var store = new Dictionary<string, int>();
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var f = k.FeedByItem[item];
                if (f == null || f.StoreMax <= 0) continue;
                store[sim.Content.Tables.Items[item]] = sim.World.StoreOf(b, k, item) / f.ShotsPerItem;   // shots + one item's shots must fit: whole items only
            }
            return new Step(name, b.MaxHp, sim.World.TowerDamageScale(b), sim.World.TowerRateScale(b), sim.World.TowerReach(b), store);
        }

        /// <summary>Runs until done, at most this many ticks, with no monster on the map: this test is about the steps, not a fight.</summary>
        static void Calm(Hollowtide.Game.Sim sim, int ticks, System.Func<bool> done)
        {
            for (int t = 0; t < ticks && !done(); t++)
            {
                if (t % 20 == 0 && sim.State.Enemies.Count > 0) sim.Apply(new DebugKillAllEnemies());
                sim.Tick();
            }
        }

        /// <summary>Every shipped tower with steps, climbed: its plain numbers, then each step's.</summary>
        List<(string tower, List<Step> steps)> Climb()
        {
            var content = GameContent.Build(ContentSet.FromDirectory(Fixtures.LiveContentDir));
            var towers = new List<(string, List<Step>)>();
            for (int kind = 0; kind < content.Tables.Buildings.Count; kind++)
            {
                var k = content.Tables.Buildings[kind];
                if (k.Role != BuildingRole.Tower || k.Retired || k.Tiers == null || k.Tiers.Length == 0) continue;
                var o = new SimOptions { IgnoreFog = true, StartLevel = 99, FireCannotGoOut = true };
                var sim = Hollowtide.Game.Sim.Create(G.Treeless(), content, 1, o);
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                for (int i = 0; i < content.Tables.Items.Count; i++) sim.Apply(new DebugGive(content.Tables.Items[i], 5000));
                var r = sim.Apply(new PlaceBuilding(k.Name, G.Foot(10, 8, (int)(k.Size / GameContent.TileSize)), 0));
                Assert.True(r.Ok, $"{k.Name}: {r}");
                Calm(sim, 20 * 120, () => !B(sim, r.Id).Rising);
                Assert.False(B(sim, r.Id).Rising, $"{k.Name} never finished building");
                var steps = new List<Step> { Read(sim, r.Id, "plain") };
                foreach (var tier in k.Tiers)
                {
                    var up = sim.Apply(new UpgradeBuilding(r.Id));
                    Assert.True(up.Ok, $"{k.Name} step {tier.Name}: {up.Reason}");
                    Calm(sim, 20 * 300, () => !B(sim, r.Id).Rising);
                    Assert.False(B(sim, r.Id).Rising, $"{k.Name} step {tier.Name} never finished");
                    steps.Add(Read(sim, r.Id, tier.Name));
                }
                towers.Add((k.Name, steps));
            }
            Assert.NotEmpty(towers);
            return towers;
        }

        [Fact]
        public void Every_shipped_tower_step_is_truly_better_than_the_one_before()
        {
            var wrong = new List<string>();
            foreach (var (tower, steps) in Climb())
            {
                foreach (var s in steps)
                    output.WriteLine($"{tower} {s.Name}: life {s.Life:0.#} damage x{s.Damage:0.##} rate x{s.Rate:0.##} reach {s.Reach:0.##} store {string.Join(" ", s.Store)}");
                for (int i = 1; i < steps.Count; i++)
                {
                    Step a = steps[i - 1], b = steps[i];
                    string at = $"{tower}: the {b.Name} step";
                    if (!(b.Life > a.Life)) wrong.Add($"{at} has life {b.Life:0.#}, not more than the {a.Name} step's {a.Life:0.#}");
                    if (!(b.Damage > a.Damage)) wrong.Add($"{at} does damage x{b.Damage:0.##}, not more than the {a.Name} step's x{a.Damage:0.##}");
                    if (!(b.Rate > a.Rate)) wrong.Add($"{at} fires at x{b.Rate:0.##}, not faster than the {a.Name} step's x{a.Rate:0.##}");
                    if (b.Reach < a.Reach - 1e-4f) wrong.Add($"{at} reaches {b.Reach:0.##}, less than the {a.Name} step's {a.Reach:0.##}");
                    foreach (var (item, held) in b.Store)
                    {
                        int before = a.Store[item];
                        if (held < before) wrong.Add($"{at} holds {held} {item}, fewer than the {a.Name} step's {before}");
                    }
                }
                // A step that writes a bigger store or reach must give more of it, in whole items: the volley tower's plank step said "x1.2"
                // and still held the same arrows (8 shots x 1.2 = 9, two shots an item, so 4 items either way).
                for (int i = 1; i < steps.Count; i++)
                {
                    var kind = Tier(tower, i);
                    foreach (var (item, held) in steps[i].Store)
                        if (kind.stock > Tier(tower, i - 1).stock && held <= steps[i - 1].Store[item])
                            wrong.Add($"{tower}: the {steps[i].Name} step scales its store (x{kind.stock:0.##}) but still holds {held} {item}, as the {steps[i - 1].Name} step did");
                    if (kind.range > Tier(tower, i - 1).range && !(steps[i].Reach > steps[i - 1].Reach))
                        wrong.Add($"{tower}: the {steps[i].Name} step scales its reach (x{kind.range:0.##}) but reaches no further than the {steps[i - 1].Name} step");
                }
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        /// <summary>The store and reach scale a step writes (the plain tower at 0: 1 each), read from the shipped kind.</summary>
        static (float stock, float range) Tier(string tower, int step)
        {
            if (step == 0) return (1f, 1f);
            var t = Shipped.Tables.Buildings[Shipped.Tables.FindBuilding(tower)].Tiers![step - 1];
            return (t.StockScale > 0 ? t.StockScale : 1f, t.RangeScale);
        }

        static readonly GameContent Shipped = GameContent.Build(ContentSet.FromDirectory(Fixtures.LiveContentDir));
    }
}
