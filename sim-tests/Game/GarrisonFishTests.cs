#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-324, slice 3 of the barracks garrison (his words: "the number of fish coming during the past minute is what determines how many
    /// soldiers max you can have, so more or better fishing makes a bigger army. The hero can fish too"). A barracks row with "fed" counts the
    /// fish that came into it in the last windowSeconds, by belt or from the hero's hands; that many of its soldiers (soldiersPerItem each) come
    /// out, in the garrison list's order, the others wait inside, kept. It takes a fish only while that count is under the soldiers wanted.
    /// The numbers are the proposal's (docs/design/barracks-garrison/proposal.json, barracks.fed and fish).
    /// </summary>
    public class GarrisonFishTests
    {
        readonly ITestOutputHelper output;
        public GarrisonFishTests(ITestOutputHelper o) { output = o; }

        /// <summary>The garrison content of GarrisonTests with the fed rule, the fish item and the pond node (the frozen content has neither).</summary>
        internal static ContentSet FedContent(int warriors = 10)
        {
            var c = GarrisonTests.Content(warriors: warriors);
            c.Buildings["barracks"]!["fed"] = JObject.Parse(@"{""item"": ""fish"", ""windowSeconds"": 60, ""soldiersPerItem"": 1}");
            c.Items["fish"] = JObject.Parse(@"{""color"": ""#5b9bd5"", ""raw"": true, ""level"": 2, ""ring"": 0, ""icon"": ""Items/fish"", ""name"": ""fish"", ""plural"": ""fish""}");
            c.Nodes["pond"] = JObject.Parse(@"{""item"": ""fish"", ""secondsPerItem"": 6.0}");
            return c;
        }

        /// <summary>A level 2 game with a fed barracks holding this many warriors (no archers wanted), made by day, inside; no waves, no fish yet.</summary>
        static (Hollowtide.Game.Sim sim, int id) FedWithWarriors(int warriors, ContentSet? c = null)
        {
            var sim = GarrisonTests.Game(2, c ?? FedContent(warriors));
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int id = Barracks(sim, x, y);
            Assert.True(Want(sim, id, "warrior", warriors).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            for (int t = 0; t < 20 * 11 * warriors + 40; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            Assert.Equal(warriors, Made(sim, id, "warrior"));
            Assert.Equal(warriors, Card(sim, id).Garrison[0].Inside);
            return (sim, id);
        }

        static Vec2 Door(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return sim.World.Buildings.items[s].Pos; }

        static int Out(Hollowtide.Game.Sim sim, int id) => Soldiers(sim, id, "warrior").Count;

        [Fact]
        public void Fourteen_soldiers_and_ten_fish_in_the_last_minute_ten_come_out_and_four_stay_inside_kept()
        {
            var (sim, id) = FedWithWarriors(14);
            Assert.Equal(10, Feed(sim, id, "fish", 10));
            Assert.Equal(0, Stock(sim, id, "fish"));   // eaten: fish is never stock nor the price of a soldier
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 2);
            var line = Card(sim, id).Garrison[0];
            output.WriteLine($"10 fish: out {Out(sim, id)}, inside {line.Inside}, alive {line.Alive}");
            Assert.Equal(10, Out(sim, id));
            Assert.Equal((14, 4), (line.Alive, line.Inside));

            Assert.Equal(2, Feed(sim, id, "fish", 2));   // more fish: more come out
            G.Run(sim, 2);
            Assert.Equal(12, Out(sim, id));
            Assert.Equal(2, Card(sim, id).Garrison[0].Inside);

            // A minute with no fish: the fed count runs out and those out walk back in; none is lost.
            G.Run(sim, 20 * 75);
            line = Card(sim, id).Garrison[0];
            output.WriteLine($"75 s later, no fish: out {Out(sim, id)}, inside {line.Inside}, alive {line.Alive}");
            Assert.Equal(0, Out(sim, id));
            Assert.Equal((14, 14), (line.Alive, line.Inside));
        }

        [Fact]
        public void With_no_fish_none_comes_out_and_none_is_lost()
        {
            var (sim, id) = FedWithWarriors(4);
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 20);
            Assert.Equal(0, Out(sim, id));
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(0, Out(sim, id));
            Assert.Equal((4, 4), (Card(sim, id).Garrison[0].Alive, Card(sim, id).Garrison[0].Inside));
        }

        [Fact]
        public void A_barracks_takes_a_fish_only_while_its_count_of_the_last_minute_is_under_the_soldiers_wanted()
        {
            var sim = GarrisonTests.Game(2, FedContent());
            int id = Barracks(sim);
            Assert.True(Want(sim, id, "warrior", 3).Ok);
            Assert.True(Want(sim, id, "archer", 2).Ok);   // the mages (fire level 3) are not open: 5 wanted in all
            Assert.Equal(5, Feed(sim, id, "fish", 8));
            Assert.Equal(0, Feed(sim, id, "fish", 1));
            G.Run(sim, 20 * 61);   // a minute on, those fish no longer count: it takes again
            Assert.Equal(5, Feed(sim, id, "fish", 8));
        }

        [Fact]
        public void A_belt_of_fish_past_a_fed_barracks_flows_on_to_the_next()
        {
            var sim = GarrisonTests.Game(2, FedContent());
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int first = Barracks(sim, x, y), next = Barracks(sim, x + 8, y);
            foreach (int b in new[] { first, next }) { Assert.True(Want(sim, b, "warrior", 3).Ok); Assert.True(Want(sim, b, "archer", 0).Ok); }
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(first, out int fs));
            Assert.True(w.Buildings.TryResolve(next, out int ns));
            var a = w.Buildings.items[fs]; var n = w.Buildings.items[ns];
            float half = 1.5f * w.Grid.CellSize;
            // A belt along the north side of the first barracks that ends in the next one's west side.
            var from = new Vec2(a.Pos.x - half - 4f, a.Pos.y + half + 0.5f);
            var to = new Vec2(n.Pos.x - half - 0.5f, a.Pos.y + half + 0.5f);
            var corner = new Vec2(to.x, n.Pos.y);
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { from, to, corner, new Vec2(n.Pos.x - half, n.Pos.y) }) { PressedOn = 0, ReleasedOn = next });
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 20);
            int start = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == w.Grid.CellOf(from));
            int fish = sim.State.ItemIndex("fish"), sent = 0;
            int besideFirst = Enumerable.Range(0, w.BeltPieces.High).Count(p => w.BeltPieces.IsAlive(p) && Enumerable.Range(0, 4).Any(side => w.Neighbour(w.BeltPieces.Items[p].Cell, side) is int nc && nc >= 0 && w.BuildingOn(nc) == fs));
            output.WriteLine($"belt pieces {Enumerable.Range(0, w.BeltPieces.High).Count(p => w.BeltPieces.IsAlive(p))}, beside the first barracks {besideFirst}, first at {a.Pos}, next at {n.Pos}, cell {w.Grid.CellSize}");
            for (int t = 0; t < 20 * 30; t++) { if (t % 20 == 0 && sent < 6 && w.AppendItem(start, fish, 0f)) sent++; sim.Tick(); }
            int gotFirst = w.FedCount(first), gotNext = w.FedCount(next);
            output.WriteLine($"{sent} fish sent: the first barracks took {gotFirst}, the next {gotNext}");
            Assert.Equal(6, sent);
            Assert.Equal(3, gotFirst);
            Assert.Equal(3, gotNext);
        }

        [Fact]
        public void The_hero_fishes_by_hand_at_a_pond_and_unloads_it_into_a_barracks_where_it_counts_as_fish_that_came_in()
        {
            var sim = GarrisonTests.Game(2, FedContent());
            var (x, y) = GarrisonNightTests.OpenSpot(sim);
            int id = Barracks(sim, x, y);
            var w = sim.World;
            var hero = sim.State.Hero.Pos;
            int pond = w.AddNode(sim.Content.Tables.NodeKinds.Find("pond"), sim.State.ItemIndex("fish"), hero + new Vec2(4, 0), 1.5f, 100f, 1f);
            Assert.True(sim.Apply(new HeroGather(pond)).Ok);
            G.Run(sim, 20 * 10);
            output.WriteLine($"after 10 s at the pond he carries {sim.State.Hero.StackCount} of item {sim.State.Hero.StackItem}, idle {sim.State.Hero.Idle}");
            Assert.True(sim.State.Hero.StackCount >= 3);
            var un = sim.Apply(new HeroUnload(id));
            Assert.True(un.Ok, un.ToString());
            for (int t = 0; t < 20 * 60 && w.FedCount(id) < 3; t++) sim.Tick();
            output.WriteLine($"after the unload: he carries {sim.State.Hero.StackCount}, idle {sim.State.Hero.Idle}, at {sim.State.Hero.Pos}, the barracks at {Door(sim, id)}");
            var card = Card(sim, id);
            output.WriteLine($"fish from his hands: {w.FedCount(id)}, the card: {card.FedCount} feeding {card.FedSoldiers}");
            Assert.True(w.FedCount(id) >= 3);
            Assert.Equal(w.FedCount(id), card.FedCount);
            Assert.Equal(card.FedCount, card.FedSoldiers);   // one soldier a fish
        }

        [Fact]
        public void The_card_gives_each_barracks_its_fish_of_the_last_minute_and_how_many_that_feeds()
        {
            var (sim, id) = FedWithWarriors(3);
            Assert.Equal(3, Feed(sim, id, "fish", 3));   // 3 wanted, archers none
            var card = Card(sim, id);
            Assert.Equal((3, 3), (card.FedCount, card.FedSoldiers));
            var plain = GarrisonTests.Game(2);   // a barracks without "fed": the card says nothing of fish
            int other = Barracks(plain);
            var none = Card(plain, other);
            Assert.Equal((-1, -1), (none.FedCount, none.FedSoldiers));
        }
    }
}
