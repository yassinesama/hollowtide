#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-156 (asked by world for the storehouse look's proof scene: DebugGive fills only the fire's pile, the hero carries 10 a trip):
    /// DebugFillStore puts stock into one storehouse through the rules' own store door, so the pile follows. It fills up to the step's most,
    /// refuses a second kind and anything past the most, and moves nothing when refused. The test writes its own storehouse numbers: 60, then 100.
    /// </summary>
    public class DebugFillStoreTests
    {
        static Hollowtide.Game.Sim New()
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["storehouse"]!;
            row["tiles"] = 2;
            row["storeMax"] = 60;
            row["itemsPerSecond"] = 1;
            row["tiers"] = new JArray(new JObject { ["name"] = "Plank", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 100 });
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            return sim;
        }

        static int Store(Hollowtide.Game.Sim sim)
        {
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 2), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            return r.Id;
        }

        static Building B(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return sim.World.Buildings.items[s];
        }

        [Fact]
        public void It_fills_up_to_the_most_and_the_pile_follows()
        {
            var sim = New();
            int id = Store(sim), stone = sim.Content.Tables.Items.Find("stone");
            int pile = sim.World.PileOf(stone), fire = sim.World.FireShare(stone);
            Assert.True(sim.Apply(new DebugFillStore(id, "stone", 40)).Ok);
            Assert.True(sim.Apply(new DebugFillStore(id, "stone", 20)).Ok);   // 60: exactly its most
            var b = B(sim, id);
            Assert.Equal(60, b.Stock[stone]);
            Assert.Equal(60, b.StockTotal);
            Assert.Equal(pile + 60, sim.World.PileOf(stone));   // the pile is the total over the fire and every store
            Assert.Equal(fire, sim.World.FireShare(stone));     // the fire's own share did not move
            Assert.Equal(60, sim.World.StoredIn(stone));
        }

        [Fact]
        public void Past_its_most_it_is_refused_and_nothing_moves()
        {
            var sim = New();
            int id = Store(sim), stone = sim.Content.Tables.Items.Find("stone");
            Assert.True(sim.Apply(new DebugFillStore(id, "stone", 50)).Ok);
            int pile = sim.World.PileOf(stone);
            Assert.Equal(Reasons.TargetFull, sim.Apply(new DebugFillStore(id, "stone", 11)).Reason);
            Assert.Equal(50, B(sim, id).Stock[stone]);
            Assert.Equal(pile, sim.World.PileOf(stone));
        }

        [Fact]
        public void A_step_up_raises_the_most_it_takes()
        {
            var sim = New();
            int id = Store(sim);
            Assert.True(sim.Apply(new DebugGive("wood", 50)).Ok);
            var up = sim.Apply(new UpgradeBuilding(id));
            Assert.True(up.Ok, up.ToString());
            Assert.True(sim.Apply(new DebugFillStore(id, "iron", 100)).Ok);   // the Plank step's 100
            Assert.Equal(Reasons.TargetFull, sim.Apply(new DebugFillStore(id, "iron", 1)).Reason);
        }

        [Fact]
        public void A_second_kind_is_refused()
        {
            var sim = New();
            int id = Store(sim), iron = sim.Content.Tables.Items.Find("iron");
            Assert.True(sim.Apply(new DebugFillStore(id, "stone", 5)).Ok);
            int pile = sim.World.PileOf(iron);
            Assert.Equal(Reasons.WrongItem, sim.Apply(new DebugFillStore(id, "iron", 5)).Reason);
            Assert.Equal(0, B(sim, id).Stock[iron]);
            Assert.Equal(pile, sim.World.PileOf(iron));
        }

        /// <summary>
        /// 26 Nov, FTT-167 (Codex build review): a wrecked storehouse takes no stock, so a proof scene cannot add to the pile through a ruin.
        /// </summary>
        [Fact]
        public void A_ruin_is_refused_and_the_pile_is_unchanged()
        {
            var sim = New();
            int id = Store(sim), stone = sim.Content.Tables.Items.Find("stone");
            Assert.True(sim.World.ForceHit(id, 0, true, new EventBuffer(64)));
            G.Run(sim, 20 * 4);
            Assert.True(B(sim, id).Wrecked, "not a ruin");
            int pile = sim.World.PileOf(stone);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new DebugFillStore(id, "stone", 5)).Reason);
            Assert.Equal(pile, sim.World.PileOf(stone));
            Assert.Equal(0, sim.World.StoredIn(stone));
        }

        [Fact]
        public void Only_a_store_with_its_own_stock_and_a_known_thing()
        {
            var sim = New();
            int id = Store(sim);
            Assert.Equal(Reasons.UnknownKind, sim.Apply(new DebugFillStore(id, "no_such_thing", 5)).Reason);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new DebugFillStore(999999, "stone", 5)).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(-12, 8, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.Equal(Reasons.NotAStorehouse, sim.Apply(new DebugFillStore(tower.Id, "stone", 5)).Reason);
        }
    }
}
