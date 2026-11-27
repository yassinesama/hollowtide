#nullable enable
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-359, for the barracks card on the screen (FTT-311): the picture the bridge reads (RenderSnapshot.BuildingCards) gives, per barracks,
    /// each garrison entry's unit, alive (out or inside), inside, wanted, most and the fire level it opens at; the fish of the last minute and the
    /// soldiers that feeds; the items still to come per item. The command SetGarrisonWanted changes a wanted count and the garrison follows it.
    /// </summary>
    public class GarrisonSnapshotTests
    {
        readonly ITestOutputHelper output;
        public GarrisonSnapshotTests(ITestOutputHelper o) { output = o; }

        static BuildingCard PictureCard(Hollowtide.Game.Sim sim, int id)
        {
            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            return snap.BuildingCards.Single(c => c.Id == id);
        }

        /// <summary>A level 3 game, a fed barracks wanting 3 warriors, no archers, 2 mages; the 3 warriors made, no coal yet.</summary>
        static (Hollowtide.Game.Sim sim, int id) ThreeWarriors()
        {
            var sim = GarrisonTests.Game(3, GarrisonFishTests.FedContent());
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int id = Barracks(sim, x, y);
            Assert.True(Want(sim, id, "warrior", 3).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            Assert.True(Want(sim, id, "pyromancer", 2).Ok);
            for (int t = 0; t < 20 * 11 * 3 + 40; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            Assert.Equal(3, Made(sim, id, "warrior"));
            return (sim, id);
        }

        [Fact]
        public void The_picture_gives_every_barracks_its_entries_its_fish_and_what_must_still_come()
        {
            var (sim, id) = ThreeWarriors();
            Assert.Equal(2, Feed(sim, id, "fish", 2));
            var card = PictureCard(sim, id);
            var t = sim.Content.Tables;
            foreach (var g in card.Garrison) output.WriteLine($"{t.Units[g.Unit].Name}: alive {g.Alive}, inside {g.Inside}, wanted {g.Wanted}, most {g.Most}, from level {g.FromLevel}");
            output.WriteLine($"fish {card.FedCount}, feeds {card.FedSoldiers}; to come {string.Join(", ", card.ToCome.Select(s => sim.State.ItemName(s.Item) + " " + s.Short))}");

            Assert.Equal(new[] { "warrior", "archer", "pyromancer" }, card.Garrison.Select(g => t.Units[g.Unit].Name));
            Assert.Equal(new[] { 3, 0, 0 }, card.Garrison.Select(g => g.Alive));
            Assert.Equal(new[] { 3, 0, 0 }, card.Garrison.Select(g => g.Inside));   // by day, all inside
            Assert.Equal(new[] { 3, 0, 2 }, card.Garrison.Select(g => g.Wanted));
            Assert.Equal(new[] { 10, 10, 5 }, card.Garrison.Select(g => g.Most));
            Assert.Equal(new[] { 2, 2, 3 }, card.Garrison.Select(g => g.FromLevel));
            Assert.Equal((2, 2), (card.FedCount, card.FedSoldiers));   // 2 fish in the last minute feed 2 soldiers
            var toCome = Assert.Single(card.ToCome);
            Assert.Equal(("coal", 20), (sim.State.ItemName(toCome.Item), toCome.Short));   // 2 mages at 10 coal; the warriors are all made
        }

        [Fact]
        public void A_wanted_count_set_by_the_command_shows_in_the_picture_and_the_garrison_follows()
        {
            var (sim, id) = ThreeWarriors();
            Assert.True(sim.Apply(new SetGarrisonWanted(id, "warrior", 5)).Ok);
            var card = PictureCard(sim, id);
            Assert.Equal(5, card.Garrison[0].Wanted);
            Assert.Contains(card.ToCome, s => sim.State.ItemName(s.Item) == "wood" && s.Short == 20);   // 2 more warriors at 10 wood

            for (int t = 0; t < 20 * 11 * 2 + 40; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            card = PictureCard(sim, id);
            output.WriteLine($"wanted 5: alive {card.Garrison[0].Alive}");
            Assert.Equal(5, card.Garrison[0].Alive);
            Assert.DoesNotContain(card.ToCome, s => sim.State.ItemName(s.Item) == "wood");

            Assert.False(sim.Apply(new SetGarrisonWanted(id, "warrior", 11)).Ok);   // past its most: refused, nothing changes
            Assert.Equal(5, PictureCard(sim, id).Garrison[0].Wanted);
        }
    }
}
