#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-176 (the twin of FTT-172): a tower's card says what its step really does. The real shot reloads in
    /// World.TowerReloadSeconds (the step's rateScale, the reload techs) and hits for World.TowerShotDamage (the step's damageScale, the
    /// damage techs); the card read the row's plain figures, so a step that fires twice as fast and hits twice as hard showed as plain.
    /// </summary>
    public class TowerCardStepTests
    {
        static Hollowtide.Game.Sim New()
        {
            var c = G.Content();
            var r = (JObject)c.Buildings["arrow_tower"]!;
            r["tiers"] = new JArray(new JObject { ["name"] = "Step 1", ["price"] = new JObject { ["wood"] = 1 }, ["rateScale"] = 2, ["damageScale"] = 3 });
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank" }) sim.Apply(new DebugGive(item, 2000));
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            return sim;
        }

        /// <summary>The card of an arrow tower with this many steps: its wood arrow line (needed a minute), its most shots a minute and damage a shot.</summary>
        static (float needed, float maxShots, float damage, float shotsPerMinute) Card(int steps)
        {
            var sim = New();
            var p = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 10, 2), 0));
            Assert.True(p.Ok, p.ToString());
            G.Run(sim, 20 * 20);
            for (int i = 0; i < steps; i++) { var up = sim.Apply(new UpgradeBuilding(p.Id)); Assert.True(up.Ok, up.ToString()); G.Run(sim, 20 * 20); }
            int wood = sim.State.ItemIndex("wood");
            Assert.True(sim.World.Buildings.TryResolve(p.Id, out int s));
            sim.World.Insert(ref sim.World.Buildings.items[s], wood, new EventBuffer(256));   // one wood in: its ammo is wood
            G.Run(sim, 2);
            var card = new BuildingCard();
            Assert.True(sim.State.FillBuildingCard(p.Id, card));
            var rates = sim.State.Rates(sim.World.Buildings.items[s]);
            return (card.Rates.Single(r => r.Item == wood).RatedNeededPerMinute, card.Stats.MaxShotsPerMinute, card.Stats.DamagePerShot, rates.ShotsPerMinute);
        }

        [Fact]
        public void A_stepped_tower_card_shows_its_faster_shots_and_harder_hits()
        {
            var plain = Card(0);
            var step = Card(1);
            Assert.True(plain.maxShots > 0 && plain.damage > 0 && plain.needed > 0, $"plain card: {plain}");
            Assert.Equal(plain.maxShots * 2f, step.maxShots, 2);
            Assert.Equal(plain.shotsPerMinute * 2f, step.shotsPerMinute, 2);
            Assert.Equal(plain.needed * 2f, step.needed, 2);
            Assert.Equal(plain.damage * 3f, step.damage, 2);
        }

        /// <summary>The fed share of an arrow tower with this many steps after the same trickle: one wood every two seconds for eight seconds, no enemy.</summary>
        static float Fed(int steps)
        {
            var sim = New();
            var p = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 10, 2), 0));
            Assert.True(p.Ok, p.ToString());
            G.Run(sim, 20 * 20);
            for (int i = 0; i < steps; i++) { var up = sim.Apply(new UpgradeBuilding(p.Id)); Assert.True(up.Ok, up.ToString()); G.Run(sim, 20 * 20); }
            int wood = sim.State.ItemIndex("wood");
            Assert.True(sim.World.Buildings.TryResolve(p.Id, out int s));
            for (int i = 0; i < 4; i++)
            {
                Assert.True(sim.World.Insert(ref sim.World.Buildings.items[s], wood, new EventBuffer(256)));
                G.Run(sim, 2 * SimTime.TicksPerSecond);
            }
            return sim.World.Buildings.items[s].FedPercent;
        }

        /// <summary>FTT fed-percent-step: a step that fires twice as fast needs twice the wood, so the same trickle feeds it half as well.</summary>
        [Fact]
        public void A_stepped_tower_fed_share_uses_its_step_pace()
        {
            float plain = Fed(0), step = Fed(1);
            Assert.True(plain > 0 && plain < 100, $"plain fed share {plain}");
            Assert.Equal(plain / 2f, step, 1);
        }
    }
}
