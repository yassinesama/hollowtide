using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Newtonsoft.Json.Linq;
using Xunit;
using TargetRule = Hollowtide.Game.TargetRule;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov evening, "Raw and refined, the outside base, the building card": the catapult's rock rule, tower target modes, the card's numbers.
    public class BuildingCardTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BuildingCardTests() => Fixtures.UsePlanks();

        static Hollowtide.Game.Sim Sim(System.Action<ContentSet> change = null)
        {
            var c = G.Content();
            foreach (var (name, hp, flies) in new[] { ("test_small", 60, false), ("test_big", 300, false), ("test_huge", 10000, false), ("test_bird", 500, true), ("test_post", 500, false), ("test_tough", 900, false) })
                c.Enemies[name] = JObject.Parse($"{{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": {hp}, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true, \"flies\": {(flies ? "true" : "false")}}}");
            change?.Invoke(c);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static int Tower(Hollowtide.Game.Sim sim)
        {
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(t.Id, 1f);
            return t.Id;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        /// <summary>The frozen content's files, the storehouse given its own stock of 60 as the live row has it (FTT-077).</summary>
        static Dictionary<string, string> FilesWithStoreStock(bool storeMax = true)
        {
            var files = new Dictionary<string, string>();
            foreach (var path in System.IO.Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[System.IO.Path.GetFileNameWithoutExtension(path)] = System.IO.File.ReadAllText(path);
            var b = JObject.Parse(files["buildings"]);
            if (storeMax) { ((JObject)b["storehouse"])["storeMax"] = 60; ((JObject)b["storehouse"])["itemsPerSecond"] = 1; }
            files["buildings"] = b.ToString();
            return files;
        }

        [Fact]
        public void A_storehouses_card_says_it_holds_one_kind_up_to_its_most_not_that_it_takes_anything()
        {
            // FTT-080 review: Catalog said TakesAnything for a storehouse that now takes the first kind that arrives, until it is empty.
            var row = Catalog.From(FilesWithStoreStock()).Building("storehouse");
            Assert.False(row.TakesAnything, "a storehouse with its own stock takes one kind, not anything");
            Assert.True(row.HoldsOneKind);
            Assert.Equal(60, row.StoreMax);
            var old = Catalog.From(FilesWithStoreStock(storeMax: false)).Building("storehouse");
            Assert.True(old.TakesAnything, "a store row with no storeMax still joins everything to the pile");
            Assert.False(old.HoldsOneKind);
        }

        [Fact]
        public void A_placed_storehouse_names_the_one_thing_it_holds_and_how_many()
        {
            var c = G.Content();
            ((JObject)c.Buildings["storehouse"])["storeMax"] = 60; ((JObject)c.Buildings["storehouse"])["itemsPerSecond"] = 1;
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 2), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int s));
            int wood = sim.Content.Tables.Items.Find("wood");
            Assert.Equal(-1, World.StoreKindOf(sim.World.Buildings.items[s]));          // empty: it holds nothing yet, any kind may come
            var ev = new EventBuffer(64);
            for (int i = 0; i < 12; i++) sim.World.Insert(ref sim.World.Buildings.items[s], wood, ev);
            Assert.Equal(wood, World.StoreKindOf(sim.World.Buildings.items[s]));
            var snap = new RenderSnapshot(Caps.Default(false));
            new SnapshotFiller(sim).Fill(snap);
            int bc = System.Array.IndexOf(snap.BuildingId, r.Id, 0, snap.BuildingCount);
            Assert.True(bc >= 0);
            Assert.Equal(1, snap.HopperN[bc]);
            Assert.Equal(wood, snap.HopperItem[bc * RenderSnapshot.MaxHoppers]);
            Assert.Equal(12, snap.HopperCount[bc * RenderSnapshot.MaxHoppers]);
        }

        [Fact]
        public void A_rock_does_full_damage_up_to_sixty_health_then_scales_down_never_under_four()
        {
            float FirstHit(string kind)
            {
                var sim = Sim(c => { var f = (JObject)c.Buildings["arrow_tower"]["feeds"]["wood"]; f["damage"] = 100; f["fullUpToHp"] = 60; f["fullUpToFloor"] = 4; });
                Tower(sim);
                int e = Enemy(sim, kind, new Vec2(10, 8));
                return G.Run(sim, 20 * 4).First(x => x.Type == CoreEvents.Hit && x.Id == e).Amount;
            }
            Assert.Equal(100f, FirstHit("test_small"), 2);
            Assert.Equal(20f, FirstHit("test_big"), 2);                                            // 100 x 60 / 300
            Assert.Equal(4f, FirstHit("test_huge"), 2);                                            // 0.6 would be less than the floor
        }

        [Fact]
        public void Target_modes_nearest_flyers_first_and_highest_health()
        {
            int Picks(TargetRule rule)
            {
                var sim = Sim();
                int tower = Tower(sim);
                Assert.True(sim.Apply(new SetTargetRule(tower, rule)).Ok);
                int near = Enemy(sim, "test_post", new Vec2(10, 6));                              // nearest the tower
                int bird = Enemy(sim, "test_bird", new Vec2(14, 12));
                int tough = Enemy(sim, "test_tough", new Vec2(6, 14));
                var shot = G.Run(sim, 20 * 3).First(x => x.Type == CoreEvents.ShotFired && x.Id == tower);
                return shot.Other == near ? 0 : shot.Other == bird ? 1 : shot.Other == tough ? 2 : -1;
            }
            Assert.Equal(0, Picks(TargetRule.Nearest));
            Assert.Equal(1, Picks(TargetRule.FlyersFirst));
            Assert.Equal(2, Picks(TargetRule.HighestHp));
            var sim2 = Sim();
            Assert.Equal(Reasons.UnknownKind, sim2.Check(new SetTargetRule(Tower(sim2), (TargetRule)9)).Reason);
        }

        [Fact]
        public void The_card_counts_what_a_maker_made_and_used_and_a_towers_shots_over_the_last_minute()
        {
            var sim = Sim();
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            for (int t = 0; t < 30; t++)
            {
                sim.World.Buildings.TryResolve(mill.Id, out int ms);
                ref Building m = ref sim.World.Buildings.items[ms];
                m.Stock[wood] = 10; m.StockTotal = 10; System.Array.Clear(m.Out, 0, m.Out.Length); m.OutTotal = 0;
                G.Run(sim, 20);
            }
            var rates = new List<ItemRate>();
            sim.World.Buildings.TryResolve(mill.Id, out int s);
            sim.State.BuildingStats(sim.World.Buildings.Items[s], rates);
            Assert.Contains(rates, r => r.Item == plank && r.MadePerMinute > 0);
            Assert.Contains(rates, r => r.Item == wood && r.NeededPerMinute > 0);

            int tower = Tower(sim);
            Enemy(sim, "test_tough", new Vec2(10, 8));
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(tower, out int ts);
            var card = sim.State.TowerStats(sim.World.Buildings.Items[ts]);
            Assert.True(card.ShotsPerMinute > 0);
            Assert.Equal(sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("arrow_tower")].Range, card.Range, 2);
            Assert.True(card.DamagePerShot > 0 && card.MaxShotsPerMinute > 0);
            G.Run(sim, 20 * 70);                                                                   // a minute and more of nothing: the counts fall away
            sim.State.BuildingStats(sim.World.Buildings.Items[s], rates);
            Assert.All(rates, r => Assert.True(r.MadePerMinute == 0 && r.NeededPerMinute == 0));     // only the rated figures stay (16 Nov)
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Lead_shot_lands_the_rock_on_a_walker_and_without_it_the_rock_lands_behind(bool lead)
        {
            // The ember "lead shot" (9 Nov): the rock lands where its target will be after the flight, along its road; without it, where it was.
            var sim = Sim(c =>
            {
                var f = (JObject)c.Buildings["arrow_tower"]["feeds"]["wood"]; f["splashRadius"] = 1; f["projectileSpeed"] = 3.5;
                c.Enemies["test_walker"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 5000, \"speed\": 2, \"size\": 0.8, \"damage\": 0}");
            });
            sim.World.LeadShot = lead;
            if (!lead) sim.World.Rules = World.RulesLeadAll - 1;   // from rules 87 every travelling shot leads, research or not
            sim.Apply(new DebugSetPhase("night"));
            int tower = Tower(sim);
            int e = Enemy(sim, "test_walker", new Vec2(10, 12));
            SimEvent? landed = null;
            Vec2 there = default;
            for (int t = 0; t < 20 * 10 && landed == null; t++)
                foreach (var x in sim.Tick().ToArray())
                    if (x.Type == CoreEvents.ProjectileLanded && x.Id == tower && sim.World.Enemies.TryResolve(e, out int es)) { landed = x; there = new Vec2(sim.World.Enemies.X[es], sim.World.Enemies.Y[es]); break; }
            Assert.True(landed.HasValue, "the rock lands");
            float miss = Vec2.Dist(landed.Value.Pos, there);
            if (lead) Assert.True(miss < 0.5f, $"with the lead it lands {miss:0.00} m from the walker");
            else Assert.True(miss > 1.5f, $"without it the walker has moved on {miss:0.00} m");
        }

        [Fact]
        public void A_thrown_rock_flies_at_its_feeds_speed_and_lands_where_it_was_aimed()
        {
            var sim = Sim(c => { var f = (JObject)c.Buildings["arrow_tower"]["feeds"]["wood"]; f["splashRadius"] = 1; f["projectileSpeed"] = 3.5; });
            int tower = Tower(sim);
            int e = Enemy(sim, "test_post", new Vec2(10, 12));
            var fired = new List<SimEvent>();
            for (int t = 0; t < 40 && !fired.Any(x => x.Type == CoreEvents.ShotFired && x.Id == tower); t++) fired.AddRange(G.Run(sim, 1));
            Assert.True(sim.World.Enemies.TryResolve(e, out int es));
            var aimed = new Vec2(sim.World.Enemies.X[es], sim.World.Enemies.Y[es]);
            sim.World.Enemies.x[es] += 6;                                                          // it steps aside while the rock is up
            var after = G.Run(sim, 20 * 4);
            int flight = after.FindIndex(x => x.Type == CoreEvents.ProjectileLanded && x.Id == tower);
            Assert.True(flight >= 0, "the rock lands");
            var landed = after[flight];
            Assert.True(Vec2.Dist(landed.Pos, aimed) < 0.5f, $"landed at {landed.Pos}, aimed at {aimed}");
            Assert.DoesNotContain(after.Take(flight), x => x.Type == CoreEvents.Hit && x.Id == e);
            // 10 m at 3.5 a second (the feed's own speed): close on 3 s up
            float speed = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("arrow_tower")].FeedByItem[sim.State.ItemIndex("wood")].ProjectileSpeed;
            Assert.Equal(3.5f * GameContent.TileSize, speed, 2);
        }

        [Fact]
        public void The_card_says_what_a_maker_is_making_and_what_it_waits_for()
        {
            var sim = Sim();
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            G.Run(sim, 20 * 5);
            var wait = new List<ItemShort>();
            sim.World.Buildings.TryResolve(mill.Id, out int s);
            var idle = sim.State.BuildingJob(sim.World.Buildings.Items[s], wait);
            Assert.Equal(-1, idle.Recipe);
            Assert.Equal(StallReason.NoInput, idle.Stall);
            var wood = sim.State.ItemIndex("wood");
            Assert.Contains(wait, w => w.Item == wood && w.Short > 0);
            ref Building m = ref sim.World.Buildings.items[s];
            m.Stock[wood] = 10; m.StockTotal = 10;
            G.Run(sim, 5);
            var busy = sim.State.BuildingJob(sim.World.Buildings.Items[s], wait);
            Assert.True(busy.Recipe >= 0);
            Assert.Equal(-1, busy.UnitKind);
            Assert.InRange(busy.Progress, 0.0001f, 1f);
            Assert.Empty(wait);
        }
    }
}
