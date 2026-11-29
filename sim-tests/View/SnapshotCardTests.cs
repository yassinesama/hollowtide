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
            var sim = G.New(o: TestGame.Options(so => so.StartLevel = 5));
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

        /// <summary>
        /// 29 Nov (his play: "In the barracks, the progression bar goes up and down"). The bridge fills four pictures in turn (SimRunner's
        /// buffers); a barracks training a warrior, read from them one frame after another as the screen does, never shows its bar going back
        /// unless a soldier came out, and every picture between two fills holds the same cards. Before, each picture kept its own second: the
        /// bar went back by up to a second's training every few frames.
        /// </summary>
        [Fact]
        public void Pictures_taken_in_turn_show_a_barracks_bar_that_never_goes_back()
        {
            var sim = GarrisonTests.Game(2);
            int id = GarrisonTests.Barracks(sim);
            Assert.True(GarrisonTests.Want(sim, id, "warrior", 3).Ok);
            Assert.True(GarrisonTests.Want(sim, id, "archer", 0).Ok);
            var filler = new Hollowtide.View.SnapshotFiller(sim);
            var pics = Enumerable.Range(0, 4).Select(_ => new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false))).ToArray();
            float last = -1f; int lastMade = 0, lastStamp = -1, backs = 0, stampBacks = 0;
            for (int t = 0; t < 20 * 25; t++)
            {
                if (t % 20 == 0) GarrisonTests.Feed(sim, id, "wood", 10);
                sim.Tick();
                var s = pics[t % pics.Length];
                filler.Fill(s);
                var card = s.BuildingCards.Single(c => c.Id == id);
                int made = card.Garrison.Sum(g => g.Alive);   // as the card says, at the moment it was filled (the live count runs ahead of it)
                if (s.CardsTick < lastStamp) stampBacks++;
                if (card.Progress < last - 1e-4f && made == lastMade) { backs++; if (backs <= 5) output.WriteLine($"tick {t}: bar {last:0.00} back to {card.Progress:0.00}, picture {t % pics.Length}"); }
                last = card.Progress; lastMade = made; lastStamp = s.CardsTick;
            }
            output.WriteLine($"bar went back {backs} times with no soldier, card stamps went back {stampBacks} times; {lastMade} warriors made");
            Assert.True(lastMade >= 2);   // it trained: the bar filled and emptied at least twice
            Assert.Equal(0, stampBacks);
            Assert.Equal(0, backs);
        }

        /// <summary>29 Nov: a card's copy (the pictures between two fills) holds every field of the card it copies, lists item by item, so a field added later cannot be left out.</summary>
        [Fact]
        public void A_copied_card_holds_every_field()
        {
            var sim = GarrisonTests.Game(2);
            int id = GarrisonTests.Barracks(sim);
            Assert.True(GarrisonTests.Want(sim, id, "warrior", 3).Ok);
            GarrisonTests.Feed(sim, id, "wood", 15);
            G.Run(sim, 20 * 3);
            var card = new BuildingCard();
            Assert.True(sim.State.FillBuildingCard(id, card));
            Assert.True(card.Progress > 0f && card.Garrison.Count > 0);
            var copy = new BuildingCard();
            copy.CopyFrom(card);
            SameFields(card, copy);
            var e = new EnemyCardView();
            e.Resists.Add(new DamageLine { Kind = "fire", Scale = 0.5f });
            e.Card.Name = "husk"; e.Card.Hp = 7;
            var ec = new EnemyCardView();
            ec.CopyFrom(e);
            SameFields(e, ec);
        }

        static void SameFields(object a, object b)
        {
            foreach (var f in a.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                object? x = f.GetValue(a), y = f.GetValue(b);
                if (x is System.Collections.IList lx && y is System.Collections.IList ly)
                    Assert.True(lx.Cast<object>().SequenceEqual(ly.Cast<object>()), f.Name + " differs in the copy");
                else Assert.True(Equals(x, y), f.Name + " differs in the copy");
            }
        }
    }
}
