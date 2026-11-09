using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov night: "nightlyStrength" (every enemy spawned on night n has hp and damage times it to the power n minus 1, bosses too),
    // four seasons of three nights, and content's prebuilt barracks map.
    public class NightStrengthTests
    {
        static Hollowtide.Game.Sim Hold() =>
            Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json")), G.Content(), 1,
                new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true });

        [Fact]
        public void Night_six_on_mountain_hold_spawns_enemies_with_hp_and_hits_times_1_06_to_the_fifth()
        {
            var sim = Hold();
            Assert.Equal(1.06f, sim.Waves.NightlyStrength, 4);
            for (int i = 0; i < 5; i++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); G.Run(sim, 2); }
            Assert.Equal(6, sim.State.Clock.Day);
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            float strength = 1f;
            for (int i = 0; i < 5; i++) strength *= 1.06f;
            Assert.Equal(strength, sim.World.SpawnStrength, 5);
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var k = sim.Content.Tables.Enemies[runner];
            int id = w.SpawnEnemy(runner, new Vec2(20, 20), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            Assert.Equal(k.Hp * strength, w.Enemies.MaxHp[s], 3);
            Assert.Equal(k.Hp * strength, w.Enemies.Hp[s], 3);
            // Its bite on a knight standing in reach: the kind's damage times the night's strength.
            sim.Apply(new DebugSpawnUnit("knight", new Vec2(20.5f, 20), 1));
            var ev = G.Run(sim, 20 * 3);
            var bite = ev.First(e => e.Type == CoreEvents.Hit && e.Other == id);
            Assert.Equal(k.Damage * strength, bite.Amount, 3);
            Assert.Contains("spawning=", sim.HashReport());
        }

        [Fact]
        public void Night_one_and_a_map_without_the_key_keep_the_plain_numbers()
        {
            var sim = G.New();
            Assert.Equal(1f, sim.Waves.NightlyStrength);
            G.Run(sim, 2);
            Assert.Equal(1f, sim.World.SpawnStrength);
            var hold = Hold();
            G.Run(hold, 2);
            Assert.Equal(1f, hold.World.SpawnStrength);                                        // night 1: to the power 0
        }

        [Fact]
        public void Four_seasons_twelve_nights_and_the_win_comes_at_dawn_after_the_twelfth()
        {
            var sim = G.New(o: new SimOptions { FireCannotGoOut = true });
            Assert.Equal(4, sim.Content.Calendar.Seasons.Count);
            Assert.Equal(12, sim.State.Clock.TotalNights);
            for (int n = 1; n < 12; n++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); G.Run(sim, 2); Assert.Equal(Outcome.Running, sim.Outcome); }
            Assert.Equal(12, sim.State.Clock.Day);
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            G.Run(sim, 2);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }

        [Fact]
        public void The_barracks_map_loads_by_the_normal_path_with_its_rally_point()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "barracks.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 3 });
            G.Run(sim, 2);
            var w = sim.World;
            int barracks = sim.Content.Tables.FindBuilding("barracks");
            int found = -1;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == barracks) found = s;
            Assert.True(found >= 0, "the prebuilt barracks stands");
            var rally = w.Buildings.Items[found].Rally;
            Assert.True(Vec2.Dist(rally, new Vec2(0.5f, 6.5f) * GameContent.TileSize) < 0.01f, $"rally at {rally}");
        }

        [Fact]
        public void The_barracks_maps_filled_barracks_starts_stocked_for_each_recipe_and_makes_from_20_seconds()
        {
            // Content 0ac991b: the prebuilt barracks has "fill": 1.0, its hopper stocked with what each recipe needs (9 Nov).
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "barracks.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 3 });
            var t = sim.Content.Tables;
            var w = sim.World;
            int barracks = t.FindBuilding("barracks"), slot = -1;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == barracks) slot = s;
            var stock = w.Buildings.Items[slot].Stock;
            Assert.Equal((5, 10, 5, 10), (stock[sim.State.ItemIndex("wood")], stock[sim.State.ItemIndex("iron")], stock[sim.State.ItemIndex("stone")], stock[sim.State.ItemIndex("coal")]));
            var made = new System.Collections.Generic.List<(int tick, string kind)>();
            for (int tick = 0; tick < 20 * 70; tick++)
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.UnitMade) made.Add((sim.TickCount, t.Units[e.Kind].Name));
            string said = string.Join(", ", made.Select(m => $"{m.kind} at {m.tick / 20f:0.0} s"));
            Assert.True(made.Count >= 3 && made[0].tick <= 20 * 21, $"made: {said}"); // one every 20 s from the start
            Assert.Equal(new[] { "pyromancer", "knight", "archer" }, made.Take(3).Select(m => m.kind));
        }

        [Fact]
        public void A_barracks_with_no_rally_set_sends_its_units_out_of_its_front_not_onto_its_own_centre()
        {
            // His 13:27 game: two pyromancers stood on the barracks' own centre, hidden by its model.
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            var placed = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 180));          // front north at 180
            Assert.True(placed.Ok, placed.ToString());
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(placed.Id, out int s));
            var b = w.Buildings.Items[s];
            Assert.True(b.Rally.y > b.Pos.y + b.Half, $"the rally {b.Rally} is outside its north edge (centre {b.Pos})");
            Assert.True(System.Math.Abs(b.Rally.x - b.Pos.x) < 0.01f);
        }

        [Fact]
        public void Units_from_one_barracks_stand_apart_at_its_rally_point()
        {
            // World's 70 s picture, 9 Nov: archer, knight and pyromancer stood on one spot and looked like one pyromancer.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "barracks.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 3 });
            G.Run(sim, 20 * 90);
            var u = sim.State.Units;
            var spots = Enumerable.Range(0, u.High).Where(s => u.IsAlive(s) && !u.Special[s]).Select(s => new Vec2(u.X[s], u.Y[s])).ToList();
            Assert.True(spots.Count >= 3, $"{spots.Count} units");
            for (int a = 0; a < spots.Count; a++)
                for (int b = a + 1; b < spots.Count; b++)
                    Assert.True(Vec2.Dist(spots[a], spots[b]) > 0.5f, $"units {a} and {b} stand on one spot at {spots[a]}");
        }

        [Fact]
        public void A_barracks_fed_for_every_unit_takes_turns_least_recent_first()
        {
            // Game design, 9 Nov: of the recipes ready, the barracks starts the one it made least recently; the coal is topped up all along,
            // so strongest first would make only pyromancers.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "barracks.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 3 });
            var t = sim.Content.Tables;
            var w = sim.World;
            int barracks = t.FindBuilding("barracks"), slot = -1;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == barracks) slot = s;
            var items = new[] { "wood", "iron", "stone", "coal" }.Select(n => sim.State.ItemIndex(n)).ToArray();
            var made = new System.Collections.Generic.List<string>();
            for (int tick = 0; tick < 20 * 125; tick++)
            {
                ref var b = ref w.Buildings.items[slot];
                foreach (int item in items) while (b.Stock[item] < 15) { b.Stock[item]++; b.StockTotal++; }
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.UnitMade) made.Add(t.Units[e.Kind].Name);
            }
            Assert.True(made.Count >= 5, string.Join(", ", made));
            Assert.Equal(new[] { "pyromancer", "knight", "archer", "pyromancer", "knight" }, made.Take(5));
        }
    }
}
