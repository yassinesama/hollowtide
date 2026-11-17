using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov, "The second wave of content", one step at a time.
    public class SecondWaveTests
    {
        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        [Fact]
        public void One_barracks_per_map_a_second_is_at_limit_even_while_the_first_is_a_ruin()
        {
            var sim = Rich();
            Assert.Equal(1, sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("barracks")].MaxPerMap);
            var first = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 0));
            Assert.True(first.Ok, first.ToString());
            Assert.Equal(Reasons.AtLimit, sim.Check(new PlaceBuilding("barracks", G.Foot(14, 2, 3), 0)).Reason);
            G.Run(sim, 20 * 30);
            sim.World.Buildings.TryResolve(first.Id, out int s);
            sim.World.Buildings.items[s].Hp = 0;                                                    // knocked down: a ruin stays
            G.Run(sim, 2);
            Assert.Equal(Reasons.AtLimit, sim.Check(new PlaceBuilding("barracks", G.Foot(14, 2, 3), 0)).Reason);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", G.Foot(14, 2, 2), 0)).Ok);     // other kinds have no cap
        }

        [Fact]
        public void A_ring_two_barracks_takes_coal_and_makes_a_pyromancer()
        {
            // His 23:05 game (ring 2): the pyromancer was ring 3, so the coal recipe was dropped and the barracks refused the coal at its door
            // (two items stuck on the belt into it). Content e10983b makes it ring 2.
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, MaxRing = 2 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 500));
            Assert.True(sim.Content.Tables.FindUnit("pyromancer") >= 0, "the pyromancer is loaded at ring 2");
            var placed = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, 20 * 30);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(placed.Id, out int s));
            int coal = sim.State.ItemIndex("coal");
            Assert.True(w.Accepts(w.Buildings.Items[s], coal), "the barracks takes coal");
            var events = new EventBuffer(64);
            for (int i = 0; i < 10; i++) Assert.True(w.Insert(ref w.Buildings.items[s], coal, events));
            int units = sim.State.Units.Count;
            G.Run(sim, 20 * 25);
            int pyro = sim.Content.Tables.FindUnit("pyromancer");
            var u = sim.State.Units;
            Assert.True(Enumerable.Range(0, u.High).Any(x => u.IsAlive(x) && u.Kind[x] == pyro), $"a pyromancer came out (units {units} to {u.Count})");
        }

        // Step 2: test kinds in the content so the numbers here do not move with content's tuning.
        static Hollowtide.Game.Sim Step2(bool airOnly, int pierce)
        {
            var c = G.Content();
            c.Enemies["test_flyer"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.6, \"damage\": 0, \"flies\": true, \"stationary\": true}");
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            c.Enemies["test_shield"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true, \"shield\": {\"arcDegrees\": 180, \"blocks\": [\"physical\", \"pierce\"]}}");
            if (airOnly) c.Buildings["arrow_tower"]["hitsGround"] = false;
            c.Buildings["arrow_tower"]["feeds"]["wood"]["pierceCount"] = pierce;
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static int FedTower(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(at, 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(t.Id, 1f);
            return t.Id;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);
            Assert.NotEqual(0, id);
            return id;
        }

        [Fact]
        public void An_air_only_tower_never_shoots_the_ground_and_shoots_a_flyer()
        {
            var sim = Step2(airOnly: true, pierce: 1);
            int tower = FedTower(sim, new Vec2(10, 2));
            Enemy(sim, "test_post", new Vec2(10, 8));
            Assert.DoesNotContain(G.Run(sim, 20 * 3), e => e.Type == CoreEvents.ShotFired && e.Id == tower);
            int bat = Enemy(sim, "test_flyer", new Vec2(14, 8));
            Assert.Contains(G.Run(sim, 20 * 3), e => e.Type == CoreEvents.ShotFired && e.Id == tower && e.Other == bat);
        }

        [Fact]
        public void A_tower_shows_its_target_and_reload()
        {
            var sim = Step2(airOnly: false, pierce: 1);
            int tower = FedTower(sim, new Vec2(10, 2));
            int post = Enemy(sim, "test_post", new Vec2(10, 8));
            Building B() { sim.World.Buildings.TryResolve(tower, out int ts); return sim.World.Buildings.Items[ts]; }
            Assert.Equal(1f, B().Reload);
            var ev = G.Run(sim, 2);
            Assert.Contains(ev, e => e.Type == CoreEvents.ShotFired && e.Id == tower);
            Assert.Equal(post, B().TargetId);
            Assert.True(B().Reload < 0.2f, $"just shot: {B().Reload}");
            G.Run(sim, 10);
            Assert.InRange(B().Reload, 0.3f, 0.8f);
        }

        [Fact]
        public void A_piercing_bolt_hits_the_target_and_the_one_just_behind_it_in_line()
        {
            foreach (int pierce in new[] { 1, 2 })
            {
                var sim = Step2(airOnly: false, pierce: pierce);
                int tower = FedTower(sim, new Vec2(10, 2));
                int near = Enemy(sim, "test_post", new Vec2(10, 8)), far = Enemy(sim, "test_post", new Vec2(10, 9.5f));
                var ev = G.Run(sim, 20 * 4);
                int farHits = ev.Count(e => e.Type == CoreEvents.Hit && e.Id == far);
                Assert.True(ev.Any(e => e.Type == CoreEvents.Hit && e.Id == near), "the near one is hit");
                if (pierce == 1) Assert.Equal(0, farHits); else Assert.True(farHits > 0, "the bolt went on into the one behind");
                // 17 Nov (world, the ballista bolt): one Pierced per enemy it goes through, in order, then where it comes to rest.
                var pierced = ev.Where(e => e.Type == CoreEvents.Pierced).ToList();
                var rests = ev.Where(e => e.Type == CoreEvents.BoltRest).ToList();
                if (pierce == 1) { Assert.Empty(pierced); Assert.Empty(rests); continue; }
                var first = pierced.First();
                Assert.Equal(near, first.Id); Assert.Equal(0, first.Kind); Assert.Equal(tower, first.Other);
                var second = pierced.First(e => e.Kind == 1);
                Assert.Equal(far, second.Id);
                var rest = rests.First();
                Assert.Equal(tower, rest.Id); Assert.Equal(0, rest.Kind);
                Assert.True(rest.Pos.y > second.Pos.y, $"it rests past the last one hit: {rest.Pos} after {second.Pos}");
            }
        }

        [Fact]
        public void A_shield_stops_arrows_from_the_front_and_not_from_behind()
        {
            foreach (bool facing in new[] { true, false })
            {
                var sim = Step2(airOnly: false, pierce: 1);
                int tower = FedTower(sim, new Vec2(10, 2));
                int husk = Enemy(sim, "test_shield", new Vec2(10, 8));
                Assert.True(sim.World.Enemies.TryResolve(husk, out int hs));
                sim.World.FaceEnemy(hs, facing ? new Vec2(0, -1) : new Vec2(0, 1));             // the tower is south of it
                var ev = G.Run(sim, 20 * 4);
                var hits = ev.Where(e => e.Type == CoreEvents.Hit && e.Id == husk).ToList();
                Assert.NotEmpty(hits);
                if (facing)
                {
                    Assert.All(hits, h => Assert.Equal(0f, h.Amount));
                    Assert.Contains(ev, e => e.Type == CoreEvents.Bounced && e.Id == husk);
                }
                else Assert.All(hits, h => Assert.True(h.Amount > 0));
            }
        }

        // Steps 3 to 5 on the first map with a river two tiles wide east of the core (tiles 24 and 25, a ford at tile row 20) and a small lake further east.
        static Hollowtide.Game.Sim Wet()
        {
            var c = G.Content();
            foreach (var name in new[] { "mire_eel", "drowned", "bone_archer", "carrion_kite", "shield_husk" }) c.Enemies[name]["ring"] = 0;
            c.Enemies["test_swimmer"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"swims\": \"also\", \"stationary\": true}");
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 500, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            foreach (var name in new[] { "harpoon_pier", "ballista_mast" }) c.Buildings[name]["ring"] = 0;
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            float t = GameContent.TileSize;
            map.Water.Clear();                                                                    // the first map's own lake lies just east: only ours here
            map.Water.Add(new MapWater { Name = "test_river", River = true, Polygon = new[] { new Vec2(24 * t, -10 * t), new Vec2(26 * t, -10 * t), new Vec2(26 * t, 30 * t), new Vec2(24 * t, 30 * t) }, Fords = { G.T(24, 20), G.T(25, 20) } });
            map.Water.Add(new MapWater { Name = "test_lake", Polygon = new[] { new Vec2(32 * t, -4 * t), new Vec2(36 * t, -4 * t), new Vec2(36 * t, 0), new Vec2(32 * t, 0) } });
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron", "fire_pot" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static bool Wet(Hollowtide.Game.Sim sim, Vec2 p) => sim.World.Grid.Swimmable(sim.World.Grid.CellOf(p)) && sim.World.Grid.TerrainAt(p) != Grid.Ground;

        [Fact]
        public void A_river_stops_walkers_its_ford_lets_them_cross_and_only_a_water_belt_goes_over_water()
        {
            var sim = Wet();
            var g = sim.World.Grid;
            Assert.True(g.Solid(g.CellOf(G.T(24, 5)), false));
            Assert.False(g.Solid(g.CellOf(G.T(24, 20)), false));                                  // the ford
            Assert.True(g.Swimmable(g.CellOf(G.T(24, 20))));                                     // and still river for swimmers
            // A plain belt never goes on water (8 Nov evening): the river and the lake both say water.
            Assert.Equal(Reasons.Water, sim.Check(new PlaceBelt(new List<Vec2> { G.T(22, 5), G.T(27, 5) })).Reason);
            Assert.Equal(Reasons.Water, sim.Check(new PlaceBelt(new List<Vec2> { G.T(31, -2), G.T(37, -2) })).Reason);
            // The water belt: across the river from shore to shore, and refused on land past its end tiles.
            var water = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(23, 5), G.T(26, 5) }) { Kind = "belt_water" });
            Assert.True(water.Ok, water.ToString());
            Assert.Equal(Reasons.NotWater, sim.Check(new PlaceBelt(new List<Vec2> { G.T(18, 8), G.T(22, 8) }) { Kind = "belt_water" }).Reason);
            G.Run(sim, 2);
            Assert.True(g.Solid(g.CellOf(G.T(24, 5)), false));                                    // walkers do not cross on it
            var kinds = sim.State.BeltTiles.Select(t => t.Kind).Distinct().ToList();
            Assert.Equal(new[] { "belt_water" }, kinds);
        }

        [Fact]
        public void A_water_belt_pays_its_own_price_a_tile_and_carries_items_over_the_river()
        {
            var sim = Wet();
            var t = sim.Content.Tables;
            var cost = t.Belt.WaterCost;
            Assert.True(cost.Items.Length > 0, "the content row gives the water belt a price");
            int[] before = cost.Items.Select(i => sim.World.PileOf(i)).ToArray();
            var water = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(23, 5), G.T(26, 5) }) { Kind = "belt_water" });
            Assert.True(water.Ok, water.ToString());
            for (int i = 0; i < cost.Items.Length; i++) Assert.Equal(before[i] - (int)System.Math.Ceiling(cost.Counts[i] * 4 - 1e-4f), sim.World.PileOf(cost.Items[i])); // four tiles
            G.Run(sim, 20 * 3);
            Assert.True(sim.World.BeltPieces.TryResolve(water.Id, out int bp));
            sim.World.AppendItem(bp, sim.State.ItemIndex("wood"), 0f);
            G.Run(sim, 20 * 6);
            var last = sim.World.BeltOn(sim.World.Grid.CellOf(G.T(26, 5)));
            Assert.Equal(1, sim.World.BeltPieces.Items[last].ItemCount);                          // it rode to the far end
        }

        [Fact]
        public void A_swimmer_crosses_the_river_where_a_walker_goes_round_by_the_ford()
        {
            var sim = Wet();
            var drowned = sim.Content.Tables.FindEnemy("drowned");
            var walker = sim.Content.Tables.FindEnemy("runner");
            int d = sim.World.SpawnEnemy(drowned, G.T(29, 5), -1), w = sim.World.SpawnEnemy(walker, G.T(29, 5), -1);
            bool dSwam = false, wSwam = false, surfaced = false;
            string where = "";
            for (int t = 0; t < 20 * 40; t++)
            {
                surfaced |= G.Run(sim, 1).Any(e => e.Type == CoreEvents.Surfaced && e.Id == d);
                if (sim.World.Enemies.TryResolve(d, out int ds) && Wet(sim, new Vec2(sim.World.Enemies.X[ds], sim.World.Enemies.Y[ds]))) dSwam = true;
                if (sim.World.Enemies.TryResolve(w, out int ws) && Wet(sim, new Vec2(sim.World.Enemies.X[ws], sim.World.Enemies.Y[ws])) && !wSwam)
                {
                    wSwam = true;
                    var at = new Vec2(sim.World.Enemies.X[ws], sim.World.Enemies.Y[ws]);
                    int cell = sim.World.Grid.CellOf(at);
                    where = $" at {at} tick {sim.World.Tick} terrain {sim.World.Grid.Terrain[cell]} walkway {sim.World.Grid.walkway[cell]} river {sim.World.Grid.river[cell]} state {sim.World.Enemies.State[ws]}";
                }
            }
            Assert.True(dSwam, "the drowned took to the water");
            Assert.True(surfaced, "and came up out of it (Surfaced)");
            Assert.False(wSwam, "a walker never stands in the river" + where);
        }

        [Fact]
        public void The_eel_keeps_to_the_water_to_the_shore_nearest_the_core_then_comes_ashore_for_a_building()
        {
            var sim = Wet();
            int eel = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("mire_eel"), G.T(25, 28), -1);
            Assert.NotEqual(0, eel);
            G.Run(sim, 1);
            int landing = sim.World.LandingCell;
            Assert.True(landing >= 0);
            Assert.True(sim.World.Grid.Swimmable(landing));
            bool landed = false;
            for (int t = 0; t < 20 * 30 && !landed; t++)
            {
                G.Run(sim, 1);
                Assert.True(sim.World.Enemies.TryResolve(eel, out int es));
                var at = new Vec2(sim.World.Enemies.X[es], sim.World.Enemies.Y[es]);
                landed = sim.World.Enemies.landed[es];
                if (!landed) Assert.True(sim.World.Grid.Swimmable(sim.World.Grid.CellOf(at)), $"on land at {at} before its landing tile");
            }
            Assert.True(landed, "it came ashore");
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Enemies.TryResolve(eel, out int s2));
            Assert.NotEqual(0, sim.World.Enemies.chaseId[s2]);                                    // going for a building
        }

        [Fact]
        public void A_harpoon_pier_stands_only_across_a_shore()
        {
            var sim = Wet();
            Assert.True(sim.Check(new PlaceBuilding("harpoon_pier", G.Foot(23, 2, 2), 0)).Ok);     // tile 23 land, 24 water
            Assert.Equal("not_shore", sim.Check(new PlaceBuilding("harpoon_pier", G.Foot(20, 2, 2), 0)).Reason);
            Assert.Equal("not_shore", sim.Check(new PlaceBuilding("harpoon_pier", G.Foot(24, 2, 2), 0)).Reason);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", G.Foot(20, 2, 2), 0)).Ok);
            Assert.False(sim.Check(new PlaceBuilding("arrow_tower", G.Foot(23, 2, 2), 0)).Ok);      // anything else stays off the water
        }

        [Fact]
        public void The_pier_harpoons_only_swimmers_in_the_water_and_its_barrel_bursts_only_on_the_water()
        {
            foreach (string ammo in new[] { "iron", "fire_pot" })
            {
                var sim = Wet();
                var pier = sim.Apply(new PlaceBuilding("harpoon_pier", G.Foot(23, 2, 2), 0));
                Assert.True(pier.Ok, pier.ToString());
                G.Run(sim, 20 * 6);
                sim.World.Buildings.TryResolve(pier.Id, out int ps);
                var ev0 = new EventBuffer(64);
                for (int i = 0; i < 5; i++) sim.World.Insert(ref sim.World.Buildings.items[ps], sim.State.ItemIndex(ammo), ev0);
                int post = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_post"), G.T(23, 10), -1);    // on the bank
                Assert.DoesNotContain(G.Run(sim, 20 * 3), e => e.Type == CoreEvents.ShotFired && e.Id == pier.Id);
                int swimmer = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_swimmer"), G.T(24, 10), -1); // in the river, a tile from it
                var ev = G.Run(sim, 20 * 6);
                Assert.Contains(ev, e => e.Type == CoreEvents.ShotFired && e.Id == pier.Id && e.Other == swimmer);
                Assert.Contains(ev, e => e.Type == CoreEvents.Hit && e.Id == swimmer && e.Amount > 0);
                Assert.DoesNotContain(ev, e => e.Type == CoreEvents.Hit && e.Id == post);       // the barrel's burst left the bank alone
            }
        }

        /// <summary>Rules 20 and before: from 21 (17 Nov) the wall across its road, in range first, is shot before it ever sees the tower (ArcherWallTests).</summary>
        [Fact]
        public void The_bone_archer_stops_at_range_and_shoots_a_tower_over_a_wall()
        {
            var sim = Wet();
            sim.World.Rules = World.RulesFloorWalls;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(1, 10, 2), 0));           // beside the road the archer walks in on (x -1.5)
            Assert.True(tower.Ok, tower.ToString());
            var wall = sim.Apply(new PlaceWall(G.T(-6, 15) - new Vec2(0.5f, 0.5f), G.T(8, 15) - new Vec2(0.5f, 0.5f), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            int archer = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bone_archer"), G.T(11, 26), -1);
            var ev = G.Run(sim, 20 * 20);
            var shots = ev.Where(e => e.Type == CoreEvents.FireArrow && e.Id == archer).ToList();               // 10 Nov: a building takes only its fire arrow
            Assert.NotEmpty(shots);
            Assert.True(shots.All(e => e.Other == tower.Id), $"shot at {string.Join(", ", shots.Select(e => e.Other).Distinct())}, tower {tower.Id}, core {sim.State.Hearthfire.Id}");
            float fireArrow = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("bone_archer")].FireArrowDamage;
            Assert.All(shots, e => Assert.Equal(fireArrow, e.Amount));
            int bone = sim.Content.Tables.Projectiles.Find("boneArrow");
            Assert.True(bone >= 0);
            Assert.Contains(ev, e => e.Type == CoreEvents.ShotFired && e.Id == archer && e.Kind == bone && e.Other == tower.Id);   // a real arrow (feel, 8 Nov)
            Assert.Contains(ev, e => e.Type == CoreEvents.ProjectileLanded && e.Id == archer && e.Kind == bone);
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int tws) && sim.World.Buildings.items[tws].Hp < sim.World.Buildings.items[tws].MaxHp, "the arrows landed");
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) Assert.Equal(sim.World.Walls.items[s].MaxHp, sim.World.Walls.items[s].Hp); // over it, not through it
        }

        [Fact]
        public void The_carrion_kite_dives_on_a_belt_and_takes_up_to_three_items()
        {
            var sim = Wet();
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(8, 14), G.T(18, 14) }));
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 2);
            Assert.True(sim.World.BeltPieces.TryResolve(belt.Id, out int bp));
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 5; i++) { sim.World.AppendItem(bp, wood, 0f); G.Run(sim, 10); }
            int before = sim.World.BeltPieces.Items[bp].ItemCount;
            int kite = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("carrion_kite"), G.T(9, 15), -1);
            var ev = G.Run(sim, 20 * 2);
            var lost = ev.Where(e => e.Type == CoreEvents.ItemLost && e.Other == kite).ToList();
            Assert.InRange(lost.Count, 1, 3);
            Assert.All(lost, e => Assert.Equal(wood, e.Kind));
            int wind = ev.FindIndex(e => e.Type == CoreEvents.AttackWindup && e.Id == kite);
            Assert.True(wind >= 0 && wind < ev.FindIndex(e => e.Type == CoreEvents.ItemLost), "the dive winds up first");
            Assert.True(sim.World.Enemies.TryResolve(kite, out int ks));
            Assert.Equal(wood, sim.World.Enemies.CarryItem[ks]);
        }

        [Fact]
        public void A_wave_dropped_on_the_river_puts_its_walkers_on_the_bank_and_its_swimmers_in_the_water()
        {
            var sim = Wet();
            var t = sim.Content.Tables;
            sim.World.AddSpawnJob(G.T(24, 5), t.FindEnemy("bone_archer"), 3, 0, -1);
            sim.World.AddSpawnJob(G.T(24, 5), t.FindEnemy("drowned"), 2, 0, -1);
            G.Run(sim, 2);
            var e = sim.World.Enemies;
            int walkers = 0, swimmers = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var at = new Vec2(e.X[s], e.Y[s]);
                if (e.Kind[s] == t.FindEnemy("bone_archer")) { walkers++; Assert.False(Wet(sim, at), $"an archer started in the river at {at}"); }
                else if (e.Kind[s] == t.FindEnemy("drowned")) swimmers++;
            }
            Assert.Equal(3, walkers);
            Assert.Equal(2, swimmers);
        }

        [Fact]
        public void An_archer_with_nothing_in_range_walks_the_road_and_turns_to_a_tower_once_in_range()
        {
            var sim = Wet();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(1, 18, 2), 0));          // beside the road (x -1.5), well short of the core
            Assert.True(tower.Ok, tower.ToString());
            int archer = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bone_archer"), G.T(11, 45), -1);
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Enemies.TryResolve(archer, out int s));
            Assert.Equal(0, sim.World.Enemies.chaseId[s]);                                         // 40 m off: nothing in range yet
            float y0 = sim.World.Enemies.Y[s];
            var ev = new List<SimEvent>();
            var trace = new System.Text.StringBuilder();
            for (int t = 0; t < 30; t++)
            {
                ev.AddRange(G.Run(sim, 20));
                if (sim.World.Enemies.TryResolve(archer, out int ts2)) trace.Append($" ({sim.World.Enemies.X[ts2]:0.0},{sim.World.Enemies.Y[ts2]:0.0} c{sim.World.Enemies.chaseId[ts2]} t{sim.World.Enemies.TargetId[ts2]})");
            }
            Assert.True(ev.Any(e => e.Type == CoreEvents.FireArrow && e.Id == archer && e.Other == tower.Id), "path:" + trace);
            Assert.True(sim.World.Enemies.TryResolve(archer, out s));
            Assert.True(sim.World.Enemies.Y[s] < y0 - 5f, "it walked on toward the core");
            Assert.Contains(ev, e => e.Type == CoreEvents.FireArrow && e.Id == archer && e.Other == tower.Id);
        }

        [Fact]
        public void The_kite_dives_on_a_belt_with_wood_then_hits_a_building_between_dives()
        {
            var sim = Wet();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 20, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(18, 14), G.T(26, 14) }.Select(p => p - new Vec2(4, 0)).ToList()));
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 2);
            Assert.True(sim.World.BeltPieces.TryResolve(belt.Id, out int bp));
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 5; i++) { sim.World.AppendItem(bp, wood, 0f); G.Run(sim, 10); }
            int kite = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("carrion_kite"), G.T(11, 23), -1);  // right over the tower, the belt 10 m off
            var ev = G.Run(sim, 20 * 10);
            int dive = ev.FindIndex(e => e.Type == CoreEvents.ItemLost && e.Other == kite);
            Assert.True(dive >= 0, "it dives on the belt first");
            // 10 Nov: between dives it hits buildings instead of hovering over the belt.
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts));
            Assert.True(sim.World.Buildings.Items[ts].Hp < sim.World.Buildings.Items[ts].MaxHp, "the tower took its blows between dives");
        }

        [Fact]
        public void A_walker_boxed_in_by_forest_walks_out_to_the_road_after_three_seconds()
        {
            var sim = Wet();
            var g = sim.World.Grid;
            // A ring of thick woods two tiles deep round a 2 by 2 pocket at tiles 10 to 11, 30 to 31: no road out of it.
            float t = GameContent.TileSize;
            Vec2 P(float x, float y) => new Vec2(x * t, y * t);
            g.MarkForest(new[] { P(8, 28), P(14, 28), P(14, 30), P(8, 30) });
            g.MarkForest(new[] { P(8, 32), P(14, 32), P(14, 34), P(8, 34) });
            g.MarkForest(new[] { P(8, 30), P(10, 30), P(10, 32), P(8, 32) });
            g.MarkForest(new[] { P(12, 30), P(14, 30), P(14, 32), P(12, 32) });
            sim.World.MarkFlowDirty();
            sim.Apply(new DebugSetPhase("night"));                                            // no sunburn
            int runner = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), P(11, 31), -1);
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Enemies.TryResolve(runner, out int s));
            Assert.True(System.Math.Abs(sim.World.Enemies.X[s] - 11 * t) < 1.5f && System.Math.Abs(sim.World.Enemies.Y[s] - 31 * t) < 1.5f, "still in the pocket at 2 s");
            var at = new Vec2(sim.World.Enemies.X[s], sim.World.Enemies.Y[s]);
            bool left = false;
            for (int tick = 0; tick < 20 * 10 && !left; tick++)                                // out of the woods at some point (it may die on the road after)
            {
                G.Run(sim, 1);
                if (!sim.World.Enemies.TryResolve(runner, out s)) break;
                at = new Vec2(sim.World.Enemies.X[s], sim.World.Enemies.Y[s]);
                left = !(at.x > 8 * t && at.x < 14 * t && at.y > 28 * t && at.y < 34 * t);
            }
            Assert.True(left, $"it should have walked out of the woods, last seen at {at}");
        }
    }
}
