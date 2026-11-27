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
    /// FTT-307, slice 1 of the barracks garrison (his words, 26 Nov: "the barracks pops one soldier every so much wood; up to 10 warriors, level 2
    /// adds 10 archers, level 3 adds 5 mages; a dead soldier is replaced the same way; 1, 2, 3 barracks by level"; FTT-305: "we can select how
    /// many of what we want, then it says how much resources must come and then it starts popping them"). A barracks row with a "garrison" list
    /// makes, in the list's order, up to the count wanted of each kind; the numbers are the row's (docs/design/barracks-garrison/proposal.json).
    /// </summary>
    public class GarrisonTests
    {
        readonly ITestOutputHelper output;
        public GarrisonTests(ITestOutputHelper o) { output = o; }

        static Vec2 T(int x, int y) => G.T(x, y);

        /// <summary>The test content with the proposed barracks: the garrison list (maxes given), no old recipes, and the warrior unit.</summary>
        internal static ContentSet Content(int warriors = 10, int archers = 10, int mages = 5)
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["barracks"]!;
            foreach (var key in new[] { "recipes", "queueMax", "outputCap", "maxPerMap", "fed" }) row.Remove(key);   // 27 Nov, FTT-308: "fed" too, the live barracks row is fed by fish; these tests are of a garrison with no fish (FedContent adds it back)
            row["level"] = 2; row["ring"] = 1;
            row["maxByLevel"] = new JArray(0, 2, 3);
            row["hopperMax"] = 20;
            row["alertTiles"] = 14; row["leashTiles"] = 18; row["strollTiles"] = 4; row["warriorsPerMonster"] = 3;
            row["garrison"] = JArray.Parse($@"[
                {{""unit"": ""warrior"", ""max"": {warriors}, ""fromLevel"": 2, ""in"": {{""wood"": 10}}, ""seconds"": 10}},
                {{""unit"": ""archer"", ""max"": {archers}, ""fromLevel"": 2, ""in"": {{""wood"": 15}}, ""seconds"": 15}},
                {{""unit"": ""pyromancer"", ""max"": {mages}, ""fromLevel"": 3, ""in"": {{""coal"": 10}}, ""seconds"": 25}}]");
            var warrior = (JObject)c.Units["knight"]!.DeepClone();
            warrior.Remove("resist"); warrior["displayName"] = "Warrior"; warrior["plural"] = "warriors"; warrior["hp"] = 120; warrior["speed"] = 6; warrior["blocks"] = false; warrior["ring"] = 1;
            c.Units["warrior"] = warrior;
            foreach (var u in new[] { "archer", "pyromancer" }) c.Units[u]!["ring"] = 1;
            return c;
        }

        internal static Hollowtide.Game.Sim Game(int level, ContentSet? c = null)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = level };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c ?? Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);   // no waves: a long test passes a real night, whose monsters would wreck the barracks
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone", "coal" }) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        internal static int Barracks(Hollowtide.Game.Sim sim, int x = 8, int y = 8)
        {
            var b = sim.Apply(new PlaceBuilding("barracks", G.Foot(x, y, 3), 0));
            Assert.True(b.Ok, b.ToString());
            G.Run(sim, 20 * 10);   // stands, whatever its build time
            return b.Id;
        }

        /// <summary>Hands it this many of an item, as a belt would, one at a time; how many it took.</summary>
        internal static int Feed(Hollowtide.Game.Sim sim, int id, string item, int count)
        {
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(id, out int s));
            int it = sim.State.ItemIndex(item), took = 0;
            for (int i = 0; i < count; i++) if (w.Insert(ref w.Buildings.items[s], it, new EventBuffer(64))) took++;
            return took;
        }

        /// <summary>Its soldiers of this kind alive, out on the map or inside (FTT-323: by day they are inside).</summary>
        internal static int Made(Hollowtide.Game.Sim sim, int id, string unit) => sim.World.GarrisonAlive(id, sim.Content.Tables.FindUnit(unit));

        /// <summary>Its soldiers of this kind out on the map now.</summary>
        internal static List<int> Soldiers(Hollowtide.Game.Sim sim, int id, string unit)
        {
            var w = sim.World;
            int kind = sim.Content.Tables.FindUnit(unit);
            var list = new List<int>();
            for (int s = 0; s < w.Units.High; s++) if (w.Units.IsAlive(s) && w.Units.MadeBy[s] == id && w.Units.Kind[s] == kind) list.Add(w.Units.IdOf(s));
            return list;
        }

        /// <summary>Kills one of its soldiers of this kind: at dusk, when they are out; then day again, and they walk back in.</summary>
        internal static void KillOne(Hollowtide.Game.Sim sim, int id, string unit)
        {
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            Assert.True(sim.Apply(new DebugKill(Soldiers(sim, id, unit)[0])).Ok);
            G.Run(sim, 2);
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            G.Run(sim, 20 * 10);
        }

        internal static int Stock(Hollowtide.Game.Sim sim, int id, string item)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return sim.World.Buildings.Items[s].Stock[sim.State.ItemIndex(item)];
        }

        internal static BuildingCard Card(Hollowtide.Game.Sim sim, int id)
        {
            var card = new BuildingCard();
            Assert.True(sim.State.FillBuildingCard(id, card));
            return card;
        }

        internal static Result Want(Hollowtide.Game.Sim sim, int id, string unit, int count) => sim.Apply(new SetGarrisonWanted(id, unit, count));

        [Fact]
        public void A_barracks_makes_a_warrior_for_10_wood_in_10_s_an_archer_for_15_wood_a_mage_for_10_coal()
        {
            var sim = Game(3);
            int id = Barracks(sim);
            Assert.Equal(10, Feed(sim, id, "wood", 10));
            G.Run(sim, 20 * 9);
            Assert.Equal(0, Made(sim, id, "warrior"));
            G.Run(sim, 20 * 2);
            Assert.Equal(1, Made(sim, id, "warrior"));
            Assert.Equal(0, Stock(sim, id, "wood"));

            Assert.True(Want(sim, id, "warrior", 1).Ok);   // the warriors are done: next the archers
            Assert.Equal(15, Feed(sim, id, "wood", 15));
            G.Run(sim, 20 * 14);
            Assert.Equal(0, Made(sim, id, "archer"));
            G.Run(sim, 20 * 2);
            Assert.Equal(1, Made(sim, id, "archer"));

            Assert.True(Want(sim, id, "archer", 1).Ok);
            Assert.Equal(0, Feed(sim, id, "wood", 1));    // nobody left to make of wood: it takes none
            Assert.Equal(10, Feed(sim, id, "coal", 10));
            G.Run(sim, 20 * 24);
            Assert.Equal(0, Made(sim, id, "pyromancer"));
            G.Run(sim, 20 * 2);
            Assert.Equal(1, Made(sim, id, "pyromancer"));
        }

        [Fact]
        public void Full_it_takes_no_more_than_its_hopper_and_it_makes_up_to_the_wanted_count_past_the_unit_cap()
        {
            var sim = Game(2);
            int id = Barracks(sim);
            Assert.Equal(20, Feed(sim, id, "wood", 30));   // its hopper: 20, the rest stays on the belt for the next taker
            Assert.True(Want(sim, id, "archer", 0).Ok);
            for (int t = 0; t < 20 * 200; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            output.WriteLine($"warriors {Made(sim, id, "warrior")}, unit cap {sim.World.UnitCap}, ordinary units {sim.World.OrdinaryUnitCount}");
            Assert.Equal(10, Made(sim, id, "warrior"));   // its ten, though the fire's cap for units is lower: soldiers are not counted
            Assert.True(sim.World.UnitCap < 10);
            Assert.Equal(0, sim.World.OrdinaryUnitCount);
            G.Run(sim, 20 * 30);
            Assert.Equal(10, Made(sim, id, "warrior"));
            Assert.Equal(0, Feed(sim, id, "wood", 1));   // all made: it takes nothing more
        }

        [Fact]
        public void Fill_order_by_fire_level_and_a_dead_soldier_is_made_again()
        {
            var c = Content(warriors: 2, archers: 2, mages: 1);
            var sim = Game(2, c);
            int id = Barracks(sim);
            var order = new List<string>();
            for (int t = 0; t < 20 * 120; t++)
            {
                if (t % 20 == 0) Feed(sim, id, "wood", 20);
                foreach (var ev in sim.Tick()) if (ev.Type == CoreEvents.UnitMade && ev.Other == id) order.Add(sim.Content.Tables.Units[ev.Kind].Name);
            }
            output.WriteLine("level 2: " + string.Join(", ", order));
            Assert.Equal(new[] { "warrior", "warrior", "archer", "archer" }, order);
            Assert.Equal(0, Feed(sim, id, "coal", 1));   // level 2: no mage yet, its coal is not taken

            var sim3 = Game(3, c);
            int id3 = Barracks(sim3);
            order.Clear();
            for (int t = 0; t < 20 * 160; t++)
            {
                if (t % 20 == 0) { Feed(sim3, id3, "wood", 20); Feed(sim3, id3, "coal", 20); }
                foreach (var ev in sim3.Tick()) if (ev.Type == CoreEvents.UnitMade && ev.Other == id3) order.Add(sim3.Content.Tables.Units[ev.Kind].Name);
            }
            output.WriteLine("level 3: " + string.Join(", ", order));
            Assert.Equal(new[] { "warrior", "warrior", "archer", "archer", "pyromancer" }, order);

            KillOne(sim3, id3, "warrior");
            Assert.Equal(1, Made(sim3, id3, "warrior"));
            for (int t = 0; t < 20 * 15; t++) { if (t % 20 == 0) Feed(sim3, id3, "wood", 20); sim3.Tick(); }
            Assert.Equal(2, Made(sim3, id3, "warrior"));   // made again, the same way
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(2, 2)]
        [InlineData(3, 3)]
        public void Barracks_by_fire_level_none_at_1_two_at_2_three_at_3(int level, int most)
        {
            var sim = Game(level);
            for (int i = 0; i < most; i++) Barracks(sim, 8 + 5 * i, 8);
            var next = sim.Apply(new PlaceBuilding("barracks", G.Foot(8 + 5 * most, 8, 3), 0));
            output.WriteLine($"level {level}: {most} stand, the next: {next}");
            Assert.False(next.Ok);
        }

        [Fact]
        public void A_wanted_count_per_kind_set_by_a_command_and_the_card_gives_what_must_still_come()
        {
            var sim = Game(3);
            int id = Barracks(sim);
            var card = Card(sim, id);
            Assert.Equal(new[] { "warrior", "archer", "pyromancer" }, card.Garrison.Select(g => sim.Content.Tables.Units[g.Unit].Name));
            Assert.Equal(new[] { 10, 10, 5 }, card.Garrison.Select(g => g.Wanted));   // a new barracks wants the most of every kind
            Assert.Equal(new[] { 10, 10, 5 }, card.Garrison.Select(g => g.Most));

            Assert.False(Want(sim, id, "warrior", 11).Ok);
            Assert.False(Want(sim, id, "warrior", -1).Ok);
            Assert.False(Want(sim, id, "knight", 1).Ok);
            Assert.True(Want(sim, id, "warrior", 4).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            Assert.True(Want(sim, id, "pyromancer", 0).Ok);
            for (int t = 0; t < 20 * 80; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            Assert.Equal(4, Made(sim, id, "warrior"));   // up to it and no further

            Assert.Equal(0, Stock(sim, id, "wood"));   // it takes only what is still to make
            int alive = Made(sim, id, "warrior");
            Assert.True(Want(sim, id, "warrior", 10).Ok);
            Assert.Equal(20, Feed(sim, id, "wood", 20));
            card = Card(sim, id);
            var w = card.Garrison[0];
            output.WriteLine($"warriors alive {w.Alive}, wanted {w.Wanted}, wood in {Stock(sim, id, "wood")}, to come {string.Join(", ", card.ToCome.Select(s => sim.State.ItemName(s.Item) + " " + s.Short))}");
            Assert.Equal(alive, w.Alive);
            int wood = sim.State.ItemIndex("wood");
            Assert.Equal((10 - alive) * 10 - 20, card.ToCome.Single(s => s.Item == wood).Short);

            Assert.True(Want(sim, id, "warrior", 1).Ok);   // fewer than alive: nobody leaves
            Assert.Equal(alive, Made(sim, id, "warrior"));
            KillOne(sim, id, "warrior");
            for (int t = 0; t < 20 * 30; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            Assert.Equal(alive - 1, Made(sim, id, "warrior"));   // and a dead one is not made again
        }
    }
}
