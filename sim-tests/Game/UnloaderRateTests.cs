#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-136, rules 125 (his ask on FTT-112: "have upgrade so it unload faster"): a giving building (the unloader, a storehouse with a
    /// belt out) gives about one item every SecondsPerItem divided by its step's rateScale. Before rules 125 the step was paid for and changed
    /// nothing. The test writes the live unloader ladder on the frozen row (plank 1.5, stone 2, iron 3) and counts what leaves the pile in a
    /// minute on a plain belt (2.5 m a second, an item every 0.75 m: room for 3.3 a second), so the output cap of 1 must not hide the gain.
    /// </summary>
    public class UnloaderRateTests
    {
        readonly ITestOutputHelper output;
        public UnloaderRateTests(ITestOutputHelper o) { output = o; }

        static readonly float[] Ladder = { 1.5f, 2f, 3f };

        static ContentSet Content(string row)
        {
            var c = G.Content();
            var r = (JObject)c.Buildings[row]!;
            if (row == "storehouse") { r["tiles"] = 2; r["storeMax"] = 300; r["itemsPerSecond"] = 1; }   // a storehouse that keeps its own stock (G.Content makes it the old endless sink)
            r["tiers"] = new JArray(Ladder.Select((s, i) => new JObject
            {
                ["name"] = "Step " + (i + 1), ["price"] = new JObject { ["wood"] = 1 }, ["rateScale"] = s,
            }));
            return c;
        }

        static Hollowtide.Game.Sim New(string row, int rules)
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(Content(row), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank" }) sim.Apply(new DebugGive(item, 2000));
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            return sim;
        }

        static void Upgrade(Hollowtide.Game.Sim sim, int id, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                var up = sim.Apply(new UpgradeBuilding(id));
                Assert.True(up.Ok, up.ToString());
                G.Run(sim, 20 * 20);
            }
        }

        /// <summary>
        /// A storehouse (the tests' endless sink), an unloader on its east side, and a belt from under it that loops back into the storehouse's
        /// south side, so it never fills: a dead end belt of 14 tiles holds about 20 items and would cap the count. The unloader's id.
        /// </summary>
        static int UnloaderLine(Hollowtide.Game.Sim sim)
        {
            var store = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 4), 0));
            Assert.True(store.Ok, store.ToString());
            var u = sim.Apply(new PlaceBuilding("unloader", G.Foot(12, 10, 2), 0));
            Assert.True(u.Ok, u.ToString());
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(12, 9), G.T(12, 5), G.T(9, 5), G.T(9, 7) }));
            Assert.True(belt.Ok, belt.ToString());
            return u.Id;
        }

        /// <summary>Items that left this building onto its belt during these ticks.</summary>
        static int GivenOut(Hollowtide.Game.Sim sim, int id, int ticks) => G.Run(sim, ticks).Count(e => e.Type == CoreEvents.ItemOut && e.Id == id);

        /// <summary>Items an unloader with this many steps puts on its belt in one minute, once it is running.</summary>
        int UnloadedAMinute(int steps, int rules = World.RulesNow)
        {
            var sim = New("unloader", rules);
            int u = UnloaderLine(sim), stone = sim.State.ItemIndex("stone");
            Upgrade(sim, u, steps);
            Assert.True(sim.Apply(new SetUnloaderItem(u, stone)).Ok);
            G.Run(sim, 20 * 2);
            int gone = GivenOut(sim, u, 20 * 60);
            output.WriteLine($"rules {rules}, {steps} steps: {gone} unloaded in a minute");
            return gone;
        }

        [Fact]
        public void A_stone_unloader_gives_twice_a_plain_one_and_every_step_gives_more()
        {
            int plain = UnloadedAMinute(0);
            Assert.InRange(plain, 57, 61);                              // about one a second
            int last = plain;
            for (int step = 1; step <= Ladder.Length; step++)
            {
                int n = UnloadedAMinute(step);
                Assert.True(n > last, $"step {step} gives {n}, the step before {last}");
                Assert.InRange(n, (int)(plain * Ladder[step - 1] * 0.95f), (int)(plain * Ladder[step - 1] * 1.05f) + 1);   // the cap of 1 hides none of it
                last = n;
            }
        }

        /// <summary>The card's rated figure for the unloaded item (made a minute at full speed) with this many steps.</summary>
        static float CardRate(int steps, int rules = World.RulesNow)
        {
            var sim = New("unloader", rules);
            int u = UnloaderLine(sim), stone = sim.State.ItemIndex("stone");
            Upgrade(sim, u, steps);
            Assert.True(sim.Apply(new SetUnloaderItem(u, stone)).Ok);
            var card = new BuildingCard();
            Assert.True(sim.State.FillBuildingCard(u, card));
            return card.Rates.Single(r => r.Item == stone).RatedMadePerMinute;
        }

        /// <summary>26 Nov, FTT-172 (Codex in the build review): the card said 60 a minute at every step while a stone step really unloads 120.</summary>
        [Fact]
        public void The_card_of_a_stepped_unloader_says_the_speed_it_really_unloads()
        {
            float plain = CardRate(0), stone = CardRate(2);
            Assert.Equal(60f, plain, 2);
            Assert.Equal(plain * Ladder[1], stone, 2);
            Assert.Equal(plain, CardRate(2, World.RulesGiveRate - 1), 2);   // before rules 125 a step changed nothing, on the card too
        }

        [Fact]
        public void Before_rules_125_a_step_changed_nothing()
        {
            int rules = World.RulesGiveRate - 1;
            Assert.Equal(UnloadedAMinute(0, rules), UnloadedAMinute(2, rules));
        }

        [Fact]
        public void A_storehouse_with_a_step_gives_out_faster_on_its_belt_too()
        {
            int Given(int steps)
            {
                var sim = New("storehouse", World.RulesNow);
                var store = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 2), 0));
                Assert.True(store.Ok, store.ToString());
                G.Run(sim, 2);
                Upgrade(sim, store.Id, steps);
                int wood = sim.Content.Tables.Items.Find("wood");
                Assert.True(sim.World.Buildings.TryResolve(store.Id, out int s));
                var ev = new EventBuffer(4096);
                for (int i = 0; i < 200; i++) sim.World.Insert(ref sim.World.Buildings.items[s], wood, ev);
                var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 7), G.T(8, 4), G.T(11, 4), G.T(11, 8), G.T(10, 8) }));   // loops back into its east side
                Assert.True(belt.Ok, belt.ToString());
                int gone = GivenOut(sim, store.Id, 20 * 20);
                output.WriteLine($"storehouse, {steps} steps: {gone} given out in 20 s");
                return gone;
            }
            int plain = Given(0), stone = Given(2);
            Assert.True(plain >= 15, $"plain gave {plain}");
            Assert.InRange(stone, (int)(plain * 1.8f), (int)(plain * 2.2f) + 1);
        }
    }
}
