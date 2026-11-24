#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// 23 Nov (card replay-click, "click things in a replay just like in the game"): the picture holds every building's card and every live
    /// monster's, the same figures the live card gets (one place, State.FillBuildingCard / FillEnemyCard), and a film keeps them.
    /// </summary>
    public class SnapshotCardTests
    {
        readonly ITestOutputHelper output;
        public SnapshotCardTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void The_picture_holds_the_live_cards_and_a_film_image_keeps_them()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, StartLevel = 5 });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(8, 6), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 15);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            int monster = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), h + new Vec2(8, 20), -1);
            G.Run(sim, 20 * 3);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            var card = s.BuildingCards.Single(c => c.Id == tower.Id);
            var live = new BuildingCard();
            Assert.True(sim.State.FillBuildingCard(tower.Id, live));
            output.WriteLine($"{s.BuildingCards.Count} building cards, {s.EnemyCards.Count} monster cards; the tower: {card.Stats.ShotsPerMinute:0} shots a minute (most {card.Stats.MaxShotsPerMinute:0}), range {card.Stats.Range:0.0}, {card.Stats.DamagePerShot:0} a shot, {card.Ins.Count} stocks in");
            Assert.True(card.Tower);
            Assert.Equal(live.Stats.Range, card.Stats.Range);
            Assert.Equal(live.Stats.MaxShotsPerMinute, card.Stats.MaxShotsPerMinute);
            Assert.Equal(live.Rates.Count, card.Rates.Count);
            Assert.Equal(sim.State.Buildings.Count, s.BuildingCards.Count);
            var mc = s.EnemyCards.Single(c => c.Card.Id == monster);
            Assert.Equal("husk", mc.Card.Name);
            Assert.True(mc.Card.Hp > 0 && mc.Card.MaxHp >= mc.Card.Hp);
            // a film's image of the picture, read back into a fresh one, holds the same cards
            var back = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            Hollowtide.View.FilmImage.Into(Hollowtide.View.FilmImage.Bytes(s), back);
            var again = back.BuildingCards.Single(c => c.Id == tower.Id);
            Assert.Equal(card.Stats.Range, again.Stats.Range);
            Assert.Equal(card.Ins.Count, again.Ins.Count);
            Assert.Equal(mc.Card.Hp, back.EnemyCards.Single(c => c.Card.Id == monster).Card.Hp);
        }
    }
}
