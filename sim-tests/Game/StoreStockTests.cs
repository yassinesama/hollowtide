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
    /// 26 Nov, FTT-077 (his words, docs/briefs/BRIEF-storehouse.md; the mechanism in docs/why/Depot.md): the storehouse stops storing globally.
    /// One storehouse holds one kind of thing (the first that arrives, until it is empty), up to its row's storeMax (a step writes its own),
    /// and gives it out on a belt drawn out of it with no unloader. The pile is the total over the fire and every storehouse, so paying is
    /// unchanged; a spend takes from the fire first. The fire keeps what is not in a storehouse, with no cap (his call, 26 Nov: "don't limit the
    /// main and global inventory"). The test writes its own numbers on the storehouse row: 60, then 100, 150, 250.
    /// </summary>
    public class StoreStockTests
    {
        readonly ITestOutputHelper output;
        public StoreStockTests(ITestOutputHelper o) { output = o; }

        static ContentSet Content()
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["storehouse"]!;
            row["tiles"] = 2;
            row["cost"] = new JObject { ["wood"] = 30, ["plank"] = 8 };   // rule 6: about a third of the old price
            row["storeMax"] = 60;
            row["itemsPerSecond"] = 1;
            row["tiers"] = new JArray(
                new JObject { ["name"] = "Plank", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 100 },
                new JObject { ["name"] = "Stone", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 150 },
                new JObject { ["name"] = "Iron", ["price"] = new JObject { ["wood"] = 1 }, ["storeMax"] = 250 });
            return c;
        }

        static readonly SimOptions Keep = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };

        static Hollowtide.Game.Sim New(ContentSet? c = null, int rules = World.RulesNow, ulong seed = 1)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c ?? Content(), o.MaxRing, o.Profile), seed, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            return sim;
        }

        static int Store(Hollowtide.Game.Sim sim, int x = 8, int y = 8)
        {
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(x, y, 2), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            return r.Id;
        }

        static ref Building B(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return ref sim.World.Buildings.items[s];
        }

        static int Item(Hollowtide.Game.Sim sim, string name) => sim.Content.Tables.Items.Find(name);

        /// <summary>Hands the building this many of an item, one at a time as a belt would; how many it took.</summary>
        static int Feed(Hollowtide.Game.Sim sim, int id, int item, int count)
        {
            var ev = new EventBuffer(4096);
            int took = 0;
            for (int i = 0; i < count && sim.World.Insert(ref B(sim, id), item, ev); i++) took++;
            return took;
        }

        [Fact]
        public void A_storehouse_holds_one_kind_until_it_is_empty_again()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood"), stone = Item(sim, "stone");
            Assert.Equal(5, Feed(sim, store, wood, 5));
            Assert.Equal(0, Feed(sim, store, stone, 1));              // another kind waits on the belt, as at a full tower
            Assert.Equal(5, B(sim, store).Stock[wood]);
            sim.Apply(new DebugGive("wood", -1000000));                // spend every wood there is: the storehouse empties too
            Assert.Equal(0, B(sim, store).StockTotal);
            Assert.Equal(3, Feed(sim, store, stone, 3));               // empty: the kind is free again
            Assert.Equal(0, Feed(sim, store, wood, 1));
        }

        [Fact]
        public void It_holds_its_steps_storeMax_and_refuses_past_it()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            sim.Apply(new DebugGive("wood", 5000));
            Assert.Equal(60, Feed(sim, store, wood, 400));
            int[] want = { 100, 150, 250 };
            for (int step = 0; step < want.Length; step++)
            {
                var up = sim.Apply(new UpgradeBuilding(store));
                Assert.True(up.Ok, up.ToString());
                G.Run(sim, 20 * 20);
                Feed(sim, store, wood, 400);
                output.WriteLine($"after step {step + 1}: {B(sim, store).Stock[wood]} held");
                Assert.Equal(want[step], B(sim, store).Stock[wood]);
            }
        }

        [Fact]
        public void A_belt_drawn_out_of_it_carries_its_thing_out_about_one_a_second_with_no_unloader()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            Assert.Equal(20, Feed(sim, store, wood, 20));
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 7), G.T(8, 1) }));
            Assert.True(belt.Ok, belt.ToString());
            int pile = sim.World.PileOf(wood);
            G.Run(sim, 20 * 6);
            int gone = 20 - B(sim, store).Stock[wood];
            output.WriteLine($"{gone} left the storehouse in 6 s");
            Assert.InRange(gone, 5, 7);
            Assert.Equal(pile - gone, sim.World.PileOf(wood));         // what rides the belt is no longer in the pile
            Assert.True(sim.World.BeltItems.Count > 0, "items rode out");
        }

        [Fact]
        public void With_no_belt_out_it_keeps_all_its_stock_and_its_idle_line_says_no_belt_out()
        {
            // FTT-080 review: a storehouse with stock and no belt drawn out of it said "output full", a full way out it does not have.
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            Assert.Equal(20, Feed(sim, store, wood, 20));
            G.Run(sim, 20 * 10);
            Assert.Equal(20, B(sim, store).Stock[wood]);
            Assert.Equal(20, B(sim, store).StockTotal);
            Assert.Equal("NoWayOut", B(sim, store).Stall.ToString());
            Assert.Equal("NoWayOut", B(sim, store).Idle.ToString());
        }

        [Fact]
        public void Paused_it_gives_nothing_out_of_its_belt_and_its_idle_line_says_paused()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            Assert.Equal(20, Feed(sim, store, wood, 20));
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 7), G.T(8, 1) })).Ok);
            Assert.True(sim.Apply(new SetPaused(store, true)).Ok);
            G.Run(sim, 20 * 6);
            Assert.Equal(20, B(sim, store).Stock[wood]);
            Assert.Equal(0, sim.World.BeltItems.Count);
            Assert.Equal(IdleReason.Paused, B(sim, store).Idle);
            Assert.True(sim.Apply(new SetPaused(store, false)).Ok);
            G.Run(sim, 20 * 3);
            Assert.True(B(sim, store).Stock[wood] < 20, "unpaused, it gives out again");
            Assert.Equal(IdleReason.None, B(sim, store).Idle);
        }

        [Fact]
        public void Its_light_is_green_while_its_own_stock_fills_and_amber_when_nothing_came_for_ten_seconds()
        {
            // Its light reads when something last arrived; the stock it now keeps itself must count as arriving.
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            G.Run(sim, 20 * 12);
            Assert.Equal(BuildingLight.Amber, B(sim, store).Light);
            Assert.Equal(LightReason.NoBelt, B(sim, store).LightReason);
            for (int s = 0; s < 8; s++) { Feed(sim, store, wood, 1); G.Run(sim, 20); }
            Assert.Equal(8, B(sim, store).Stock[wood]);
            Assert.Equal(BuildingLight.Green, B(sim, store).Light);
            G.Run(sim, 20 * 20);                                       // its 10 s window, then the light's 5 s hold
            Assert.Equal(BuildingLight.Amber, B(sim, store).Light);
            Assert.Equal(LightReason.NoBelt, B(sim, store).LightReason);
            Assert.Equal(8, B(sim, store).Stock[wood]);
        }

        [Fact]
        public void The_pile_is_the_total_and_a_spend_takes_from_the_fire_first()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            sim.Apply(new DebugGive("wood", -1000000));
            sim.Apply(new DebugGive("wood", 50));                      // 50 at the fire
            Assert.Equal(30, Feed(sim, store, wood, 30));              // 30 in the storehouse
            Assert.Equal(80, sim.World.PileOf(wood));                  // the top bar and every price read the total
            Assert.Equal(80, sim.State.PileByItem[wood]);
            Assert.Equal(50, sim.World.FireShare(wood));
            sim.Apply(new DebugGive("wood", -60));                     // the fire's 50 first, then 10 from the storehouse
            Assert.Equal(0, sim.World.FireShare(wood));
            Assert.Equal(20, B(sim, store).Stock[wood]);
            Assert.Equal(20, sim.World.PileOf(wood));
        }

        [Fact]
        public void A_price_is_paid_from_the_storehouses_when_the_fire_is_short()
        {
            var sim = New();
            int store = Store(sim), wood = Item(sim, "wood");
            sim.Apply(new DebugGive("wood", -1000000));
            Assert.Equal(60, Feed(sim, store, wood, 60));              // every wood sits in the storehouse, none at the fire
            int price = G.Price(sim, "storehouse", "wood");
            Assert.True(price <= 60, "the test needs a storehouse priced under 60 wood");
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(14, 8, 2), 0));
            Assert.True(r.Ok, r.ToString());                           // no carrying: the price comes from the total
            Assert.Equal(60 - price, B(sim, store).Stock[wood]);
        }

        [Fact]
        public void The_fire_takes_everything_with_no_cap()
        {
            var sim = New();
            int fire = sim.State.Hearthfire.Id, wood = Item(sim, "wood");
            sim.Apply(new DebugGive("wood", 5000));
            Assert.Equal(300, Feed(sim, fire, wood, 300));
        }

        [Fact]
        public void A_storehouse_row_without_storeMax_joins_the_pile_as_before()
        {
            var c = Content();
            ((JObject)c.Buildings["storehouse"]!).Remove("storeMax");
            foreach (var t in (JArray)c.Buildings["storehouse"]!["tiers"]!) ((JObject)t).Remove("storeMax");
            var sim = New(c);
            int store = Store(sim), wood = Item(sim, "wood"), pile = sim.World.PileOf(wood);
            Assert.Equal(100, Feed(sim, store, wood, 100));           // the outpost's case
            Assert.Equal(pile + 100, sim.World.PileOf(wood));
            Assert.Equal(0, B(sim, store).StockTotal);
        }

        [Fact]
        public void Knocked_down_by_monsters_its_stock_is_lost_taken_down_by_hand_it_goes_to_the_fire()
        {
            var sim = New();
            int wood = Item(sim, "wood");
            int a = Store(sim), b = Store(sim, 14, 8);
            sim.Apply(new DebugGive("wood", -1000000));
            Feed(sim, a, wood, 40); Feed(sim, b, wood, 25);
            Assert.Equal(65, sim.World.PileOf(wood));
            Assert.True(sim.Apply(new DebugKill(a)).Ok);
            G.Run(sim, 2);
            Assert.True(B(sim, a).Wrecked);
            Assert.Equal(25, sim.World.PileOf(wood));                  // the ruin's 40 are gone
            int before = sim.World.PileOf(wood);
            var off = sim.Apply(new Remove(b));
            Assert.True(off.Ok, off.ToString());
            int refund = sim.World.PileOf(wood) - before;
            Assert.True(refund >= 0);
            Assert.Equal(25 + refund, sim.World.FireShare(wood));     // its 25 stay in the total, now at the fire
        }

        [Fact]
        public void Before_its_rules_level_a_storehouse_joins_the_pile_as_it_did()
        {
            var sim = New(rules: World.RulesStoreStock - 1);
            int store = Store(sim), wood = Item(sim, "wood"), stone = Item(sim, "stone");
            int pile = sim.World.PileOf(wood);
            Assert.Equal(100, Feed(sim, store, wood, 100));
            Assert.Equal(5, Feed(sim, store, stone, 5));
            Assert.Equal(pile + 100, sim.World.PileOf(wood));
            Assert.Equal(0, B(sim, store).StockTotal);
        }

        [Fact]
        public void The_stock_never_exceeds_the_total_and_holds_one_kind_while_a_game_plays()
        {
            var sim = New();
            int wood = Item(sim, "wood"), stone = Item(sim, "stone");
            int a = Store(sim), b = Store(sim, 14, 8);
            Feed(sim, a, wood, 50); Feed(sim, b, stone, 30);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 7), G.T(8, 1) })).Ok);
            var items = sim.Content.Tables.Items.Count;
            for (int t = 0; t < 20 * 30; t++)
            {
                sim.Tick();
                if (t % 40 == 0) sim.Apply(new DebugGive("wood", -7));
                if (t % 60 == 0) Feed(sim, b, stone, 3);
                for (int i = 0; i < items; i++) Assert.True(sim.World.FireShare(i) >= 0, $"tick {t}: {sim.Content.Tables.Items[i]} stored more than the pile holds");
                foreach (int id in new[] { a, b })
                {
                    int kinds = 0;
                    foreach (int n in B(sim, id).Stock) if (n > 0) kinds++;
                    Assert.True(kinds <= 1, $"tick {t}: two kinds in one storehouse");
                }
            }
        }

        [Fact]
        public void A_game_saved_with_stocked_storehouses_plays_on_to_the_same_hash()
        {
            var c = Content();
            Hollowtide.Game.Sim Play(out int a)
            {
                var sim = Hollowtide.Game.Sim.Create(G.Treeless(), c, 7, Keep);
                sim.Apply(new DebugBuildRadius(0));
                a = Store(sim);
                int b = Store(sim, 14, 8);
                Feed(sim, a, Item(sim, "wood"), 40); Feed(sim, b, Item(sim, "stone"), 20);
                sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 7), G.T(8, 1) }));
                G.Run(sim, 20 * 4);
                return sim;
            }
            var never = Play(out _);
            var saved = Play(out int store);
            var back = Hollowtide.Game.Sim.ResumeState(G.Treeless(), c, saved.SaveState(), Keep);   // the night retry's restore
            Assert.True(back.World.Buildings.TryResolve(store, out int s));
            Assert.True(back.World.Buildings.items[s].StockTotal > 0, "the stock came back");
            G.Run(never, 20 * 10); G.Run(back, 20 * 10);
            Assert.Equal(never.Hash(), back.Hash());
        }

        [Fact]
        public void A_camp_fills_the_storehouse_by_belt_and_a_belt_out_of_it_feeds_a_tower_that_shoots()
        {
            // FTT-125: the chain the storehouse is for. Camp, belt, storehouse, belt, arrow tower; four trees north of the camp, nothing else.
            var map = G.Treeless();
            float radius = G.Map().Nodes.First(n => n.Kind == "woods").Radius;
            var at = G.T(6, 6);
            for (int i = 0; i < 4; i++) map.Nodes.Add(new MapNode { Name = "tree" + i, Kind = "woods", Pos = at + new Vec2(-3 + 2 * i, 4), Amount = 2000, Radius = radius });
            // FTT-371: from rules 146 a camp stands on top of its tree: one at the centre of the camp's square (tiles 5 and 6), clear of the belt tiles
            map.Nodes.Add(new MapNode { Name = "tree_under", Kind = "woods", Pos = G.Foot(5, 5, 2), Amount = 2000, Radius = radius });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(Content(), Keep.MaxRing, Keep.Profile), 1, Keep);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            int wood = Item(sim, "wood");
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", at, 0));
            Assert.True(camp.Ok, camp.ToString());
            int store = Store(sim, 10, 6);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(15, 6, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(7, 6), G.T(9, 6) })).Ok);     // camp into the storehouse
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(12, 6), G.T(14, 6) })).Ok);   // out of the storehouse into the tower
            int fire = sim.World.FireShare(wood);

            // What the pile says at every tick: the fire's share never moves (no wood goes there, none is spent), and the pile is that plus the storehouse.
            void Tick(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    sim.Tick();
                    Assert.Equal(fire, sim.World.FireShare(wood));
                    Assert.Equal(fire + B(sim, store).Stock[wood], sim.World.PileOf(wood));
                }
            }

            ref Building T() => ref B(sim, tower.Id);
            int full = 0, seconds = 0;
            for (; seconds < 400 && B(sim, store).Stock[wood] < 10; seconds++) Tick(20);
            output.WriteLine($"after {seconds} s: tower {T().Shots[wood]} shots, storehouse {B(sim, store).Stock[wood]} wood");
            Assert.True(B(sim, store).Stock[wood] >= 10, "the camp's wood never piled up in the storehouse");
            full = T().Shots[wood];
            var feed = sim.Content.Tables.Buildings[T().Kind].FeedByItem[wood];
            Assert.True(full + feed.ShotsPerItem > feed.StoreMax, $"the storehouse filled while the tower still had room ({full} shots of {feed.StoreMax})");
            int before = B(sim, store).Stock[wood];
            Tick(20 * 10);
            Assert.True(B(sim, store).Stock[wood] > before, "with the tower full, the storehouse keeps filling");

            // The tower shoots what came through the storehouse.
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", T().Pos + new Vec2(0, 7), 3, 1f)).Ok);
            int shots = 0;
            for (int t = 0; t < 20 * 6; t++) foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.ShotFired && ev.Id == tower.Id) shots++;
            output.WriteLine($"{shots} shots at the runners");
            Assert.True(shots > 0, "the tower did not shoot");

            // The maker stops: the storehouse empties into the tower as the tower spends (here by hand: its shots taken away each second).
            Assert.True(sim.Apply(new SetPaused(camp.Id, true)).Ok);
            fire = sim.World.FireShare(wood);
            for (int s = 0; s < 300 && B(sim, store).Stock[wood] > 0; s++) { T().Shots[wood] = 0; Tick(20); }
            output.WriteLine($"storehouse after the camp stopped: {B(sim, store).Stock[wood]}");
            Assert.Equal(0, B(sim, store).StockTotal);
            Tick(20 * 5);
            Assert.True(T().Shots[wood] > 0, "the last of the storehouse reached the tower");
        }

        [Fact]
        public void An_unloader_takes_from_the_first_built_storehouse_then_the_second_and_stalls_when_all_is_gone()
        {
            // FTT-126: nothing at the fire, two storehouses holding wood, an unloader beside the first giving onto a belt south.
            var sim = New();
            int wood = Item(sim, "wood");
            int a = Store(sim), b = Store(sim, 14, 8);
            var u = sim.Apply(new PlaceBuilding("unloader", G.Foot(10, 8, 2), 0));
            Assert.True(u.Ok, u.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(10, 7), G.T(10, -6) })).Ok);
            G.Run(sim, 20 * 6);
            sim.Apply(new DebugGive("wood", -1000000));
            Assert.Equal(6, Feed(sim, a, wood, 6));
            Assert.Equal(4, Feed(sim, b, wood, 4));
            Assert.Equal(0, sim.World.FireShare(wood));
            Assert.True(sim.Apply(new SetUnloaderItem(u.Id, wood)).Ok);

            bool firstEmptied = false;
            for (int t = 0; t < 20 * 20; t++)
            {
                sim.Tick();
                Assert.True(sim.World.FireShare(wood) >= 0, $"tick {t}: the fire's share went below zero");
                Assert.Equal(B(sim, a).Stock[wood] + B(sim, b).Stock[wood], sim.World.PileOf(wood));
                if (B(sim, a).Stock[wood] > 0) Assert.Equal(4, B(sim, b).Stock[wood]);   // the second is untouched while the first holds any
                else firstEmptied = true;
            }
            Assert.True(firstEmptied, "the first storehouse never emptied");
            Assert.Equal(0, B(sim, a).StockTotal);
            Assert.Equal(0, B(sim, b).StockTotal);
            Assert.Equal(0, sim.World.PileOf(wood));
            Assert.Equal(StallReason.PileEmpty, B(sim, u.Id).Stall);
        }

        /// <summary>Walks the hero to the storehouse and lets him work there for this many seconds.</summary>
        static void Work(Hollowtide.Game.Sim sim, int seconds) => G.Run(sim, 20 * seconds);

        static int Carrying(Hollowtide.Game.Sim sim, int item)
        {
            var h = sim.State.Hero;
            int n = 0;
            for (int i = 0; i < h.StackItems.Length; i++) if (h.StackItems[i] == item) n += h.StackCounts[i];
            return n;
        }

        [Fact]
        public void The_hero_loads_at_a_storehouse_only_what_that_storehouse_holds()
        {
            // FTT-124 (his words: "the hero takes only what this storehouse holds"): the pile's total does not count, this storehouse's stock does.
            var sim = New();
            int store = Store(sim), empty = Store(sim, 14, 8), wood = Item(sim, "wood"), stone = Item(sim, "stone");
            sim.Apply(new DebugGive("stone", 500));                                    // plenty of stone at the fire
            Assert.Equal(10, Feed(sim, store, wood, 10));
            var r = sim.Apply(new HeroLoad(store, "stone"));
            Assert.False(r.Ok, "stone is at the fire, not in this wood storehouse");
            r = sim.Apply(new HeroLoad(empty, "wood"));
            Assert.False(r.Ok, "an empty storehouse gives nothing");
            r = sim.Apply(new HeroLoad(store, "wood"));
            Assert.True(r.Ok, r.ToString());
            int fireWood = sim.World.FireShare(wood);
            Work(sim, 40);
            Assert.Equal(10, Carrying(sim, wood));                                     // all ten, and no more
            Assert.Equal(0, B(sim, store).Stock[wood]);
            Assert.Equal(fireWood, sim.World.FireShare(wood));                         // the fire's wood stayed where it was
            Assert.Equal(0, Carrying(sim, stone));
        }

        [Fact]
        public void The_hero_unloads_into_a_storehouse_only_its_kind_and_the_refusal_says_wrong_item()
        {
            var sim = New();
            int store = Store(sim), empty = Store(sim, 14, 8), wood = Item(sim, "wood");
            Assert.Equal(5, Feed(sim, store, wood, 5));
            sim.Apply(new DebugGive("stone", 500));
            Assert.True(sim.Apply(new HeroLoad(sim.State.Hearthfire.Id, "stone")).Ok);  // he takes stone at the fire
            Work(sim, 30);
            int carried = Carrying(sim, Item(sim, "stone"));
            Assert.True(carried > 0, "he carries stone");
            var r = sim.Apply(new HeroUnload(store));
            Assert.False(r.Ok, "a wood storehouse refuses stone");
            Assert.Equal(Reasons.WrongItem, r.Reason);                                 // not "full": it has room, it is the wrong thing
            r = sim.Apply(new HeroUnload(empty));
            Assert.True(r.Ok, r.ToString());                                           // an empty one takes any kind
            Work(sim, 40);
            Assert.Equal(carried, B(sim, empty).Stock[Item(sim, "stone")]);
        }

        [Fact]
        public void The_load_refuses_storeMax_off_a_storehouse_and_a_step_below_the_one_before()
        {
            var c = Content();
            ((JObject)c.Buildings["arrow_tower"]!)["storeMax"] = 10;
            var e = Assert.Throws<ContentException>(() => GameContent.Build(c));
            Assert.Contains("storeMax", e.Message);
            var d = Content();
            ((JObject)((JArray)d.Buildings["storehouse"]!["tiers"]!)[1])["storeMax"] = 90;   // below the plank step's 100
            e = Assert.Throws<ContentException>(() => GameContent.Build(d));
            Assert.Contains("storeMax", e.Message);
        }
    }
}
