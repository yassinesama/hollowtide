using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov: a bought technology shows on the building it boosts, with its numbers with and without it.
    public class BoostCardTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BoostCardTests() => Fixtures.UsePlanks();

        [Fact]
        public void Sharp_saws_speeds_the_sawmill_and_shows_on_its_card_not_on_a_tower()
        {
            var sim = G.New();
            sim.Apply(new DebugBuildRadius(0));
            foreach (var item in new[] { "wood", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            sim.Apply(new DebugSetCoreLevel(5));
            var saw = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(new Vec2(8, 8), 3), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(8, -8), 2), 0));
            Assert.True(saw.Ok && tower.Ok, saw + " " + tower);
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(saw.Id, out int ss);
            sim.World.Buildings.TryResolve(tower.Id, out int ts);
            var st = sim.State;
            var before = st.Rates(st.Buildings.Items[ss]);
            Assert.True(before.PlainPerMinute > 0);
            Assert.Equal(before.PlainPerMinute, before.PerMinute, 3);

            Assert.True(sim.Apply(new Research("sharp_saws")).Ok);
            Assert.True(sim.Apply(new Research("sharp_arrows")).Ok);
            var boosts = new List<BoostLine>();
            st.Boosts(st.Buildings.Items[ss], boosts);
            Assert.Equal(new[] { "sharp_saws" }, boosts.Select(x => x.TechId));
            Assert.Equal(TechEffects.RefinerSpeedPct, boosts[0].Effect);
            var after = st.Rates(st.Buildings.Items[ss]);
            Assert.Equal(before.PlainPerMinute * (1f + boosts[0].Amount / 100f), after.PerMinute, 3);
            Assert.Equal(before.PlainPerMinute, after.PlainPerMinute, 3);
            var makes = new List<MakeLine>();
            st.MakerCard(st.Buildings.Items[ss], makes, new List<StockLine>(), new List<StockLine>());
            Assert.Equal(after.PerMinute, makes[0].PerMinute, 3);

            st.Boosts(st.Buildings.Items[ts], boosts);
            Assert.Equal(new[] { "sharp_arrows" }, boosts.Select(x => x.TechId));             // the saws do nothing for a tower
            var tr = st.Rates(st.Buildings.Items[ts]);
            Assert.True(tr.DamageScale > 1f);
            Assert.Equal(tr.PlainShotsPerMinute, tr.ShotsPerMinute, 3);                       // no reload boost bought
            Assert.Equal(tr.PlainRange, tr.Range, 3);
        }

        // 26 Nov, FTT-218: a sped up refiner's card counts its seconds left at the speed it really works, not the plain recipe time.
        [Fact]
        public void Sharp_saws_shorten_the_seconds_left_on_the_sawmill_card()
        {
            var sim = G.New();
            sim.Apply(new DebugBuildRadius(0));
            foreach (var item in new[] { "wood", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            sim.Apply(new DebugSetCoreLevel(5));
            var saw = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(new Vec2(8, 8), 3), 0));
            Assert.True(saw.Ok, saw.ToString());
            Assert.True(sim.Apply(new Research("sharp_saws")).Ok);
            float speed = sim.World.RefinerSpeedScale;
            Assert.True(speed > 1f);

            sim.World.Buildings.TryResolve(saw.Id, out int s0);
            ref Building m = ref sim.World.Buildings.items[s0];
            int wood = sim.State.ItemIndex("wood");
            m.Stock[wood] = 10; m.StockTotal = 10;
            var card = new BuildingCard();
            for (int i = 0; i < 20 * 30 && !(sim.State.FillBuildingCard(saw.Id, card) && card.CookItem >= 0 && card.Progress > 0.1f); i++) G.Run(sim, 1);
            Assert.True(card.CookItem >= 0 && card.Progress > 0.1f, "the sawmill never started");
            sim.World.Buildings.TryResolve(saw.Id, out int ss);
            var b = sim.State.Buildings.Items[ss];
            float recipeSeconds = sim.Content.Tables.Buildings[b.Kind].Recipes[b.Recipe].Seconds;
            Assert.Equal(recipeSeconds * (1f - card.Progress) / speed, card.SecondsLeft, 3);

            // and the real cycle: running that many seconds finishes it (its progress starts over or the item is out)
            G.Run(sim, (int)System.Math.Ceiling(card.SecondsLeft / SimTime.Dt) + 1);
            sim.State.FillBuildingCard(saw.Id, card);
            Assert.True(card.Progress < 0.5f, "still cooking after the seconds the card promised: " + card.Progress);
        }
    }
}
