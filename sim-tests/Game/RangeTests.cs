using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 19 Nov night (his order, the Range): lanes from the map, an endless pile, no fire to lose, no night clock, and each tower's counts.
    public class RangeTests
    {
        readonly ITestOutputHelper output;
        public RangeTests(ITestOutputHelper output) { this.output = output; }

        /// <summary>The flat arena with one lane of runners 20 tiles north of the fire, west to east, and the Range's flags.</summary>
        static MapData Range(string enemy = "runner", int count = 10, float every = 20f, bool flags = true)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["lanes"] = new JArray(new JObject { ["enemy"] = enemy, ["count"] = count, ["everySeconds"] = every, ["from"] = new JArray(-26, 20), ["to"] = new JArray(26, 20) });
            if (flags) { j["endlessAmmo"] = true; j["dayOnly"] = true; j["endlessPile"] = true; j["fireCannotGoOut"] = true; j["revealAll"] = true; j["towerCounters"] = true; j["bare"] = true; }
            return MapData.FromJson(j.ToString(), "maps/test-range");
        }

        static Hollowtide.Game.Sim New(MapData map) => G.New(o: TestGame.Options(), map: map);

        [Fact]
        public void A_lane_sends_a_line_of_ten_every_twenty_seconds_and_they_leave_at_its_end_with_no_body()
        {
            var sim = New(Range());
            int spawned = 0, left = 0, died = 0;
            for (int t = 0; t < 20 * 61; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.EnemySpawned && e.Amount == 3f) spawned++;
                    if (e.Type == CoreEvents.EnemyLeft) left++;
                    if (e.Type == CoreEvents.Died && e.Other == 1) died++;
                }
            output.WriteLine($"spawned {spawned}, left {left}, died {died}, corpses {sim.World.Corpses.Count}");
            Assert.Equal(40, spawned);            // at 0, 20, 40 and 60 s
            Assert.True(left >= 10, $"only {left} reached the end");
            Assert.Equal(0, died);
            Assert.Equal(0, sim.World.Corpses.Count);
            Assert.Single(sim.World.Lanes);
        }

        [Fact]
        public void Contents_range_block_names_lanes_and_turns_everything_on()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": [{""id"": ""runner_A"", ""enemy"": ""runner"", ""count"": 10, ""everySeconds"": 20, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 6},
                {""id"": ""runner_B"", ""enemy"": ""runner"", ""count"": 10, ""everySeconds"": 20, ""from"": [-26, -20], ""to"": [26, -20], ""width"": 6}],
                ""endlessPile"": true, ""allUnlocked"": true, ""buildAnywhere"": true, ""noNight"": true, ""noLose"": true}");
            var map = MapData.FromJson(j.ToString(), "maps/test-range");
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content()), 1, TestGame.Options());
            Assert.True(map.DayOnly && map.FireCannotGoOut && map.EndlessPile && map.TowerCounters && map.BuildAnywhere);
            Assert.Equal(sim.Content.HearthfireLevels.Count, sim.State.Hearthfire.Level);   // every level open
            Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", G.T(20, 0), 0)).Ok);   // far from the hero
            int a = 0, b = 0;
            for (int t = 0; t < 20 * 2; t++)
                foreach (var e in sim.Tick())
                    if (e.Type == CoreEvents.EnemySpawned) { if (e.Pos.y > 0) a++; else b++; }
            Assert.Equal(10, a); Assert.Equal(10, b);   // the same tick
            Assert.Equal(new[] { "runner_A", "runner_B" }, sim.LaneCounts().Select(l => l.Id));
        }

        [Fact]
        public void With_endless_ammo_a_tower_never_runs_dry_and_fires_the_ammo_chosen_for_it()
        {
            var sim = New(Range());
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.T(0, 16), 0));
            Assert.True(r.Ok, r.ToString());
            var t = sim.Content.Tables;
            var k = t.Buildings[t.FindBuilding("arrow_tower")];
            int def = sim.TowerAmmoOf(r.Id);
            Assert.True(def >= 0 && k.FeedByItem[def] != null);
            Assert.Equal(k.FeedPriority.Length > 0 ? k.FeedPriority[0] : def, def);   // the best it takes
            int wood = t.Items.Find("wood");
            Assert.True(sim.Apply(new SetTowerAmmo(r.Id, "wood")).Ok);
            Assert.Equal("not_its_ammo", sim.Apply(new SetTowerAmmo(r.Id, "stone")).Reason);
            int shots = 0, other = 0;
            for (int i = 0; i < 20 * 60; i++)
                foreach (var e in sim.Tick())
                    if (e.Type == CoreEvents.ShotFired && e.Id == r.Id) { shots++; if (sim.World.Buildings.TryResolve(r.Id, out int s0) && sim.World.Buildings.items[s0].Ammo != wood) other++; }
            sim.World.Buildings.TryResolve(r.Id, out int s);
            var b = sim.World.Buildings.items[s];
            output.WriteLine($"{shots} shots, stock {b.Stock[wood]} of {k.HopperMax}");
            Assert.True(shots > 20);
            Assert.Equal(0, other);
            Assert.Equal(k.HopperMax, b.Stock[wood]);   // full after a minute of shooting
        }

        [Fact]
        public void Choosing_ammo_is_refused_off_the_range()
        {
            var sim = G.New();
            var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            Assert.Equal("not_endless_ammo", sim.Apply(new SetTowerAmmo(r.Id, "wood")).Reason);
        }

        [Fact]
        public void Contents_range_map_loads_and_its_lanes_come_and_go()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json"));
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent()), 1, TestGame.Options());
            Assert.True(sim.World.Lanes.Count > 0);
            int spawned = 0, left = 0, died = 0;
            for (int t = 0; t < 20 * 45; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.EnemySpawned && e.Amount == 3f) spawned++;
                    if (e.Type == CoreEvents.EnemyLeft) left++;
                    if (e.Type == CoreEvents.Died && e.Other == 1) died++;
                }
            output.WriteLine($"{sim.World.Lanes.Count} lanes: spawned {spawned}, left {left}, died {died}, phase {sim.State.Clock.Phase}, outcome {sim.Outcome}");
            Assert.True(spawned > 0 && left > 0);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(Outcome.Running, sim.Outcome);
        }

        [Fact]
        public void On_contents_range_every_building_is_affordable_from_tick_0_and_stays_so()
        {
            // 19 Nov night (his game: every PlaceBuilding refused not_enough_wood; range.json's start pile was empty)
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json"));
            map.StartPile.Clear();   // whatever content lists
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent()), 1, TestGame.Options());
            var t = sim.Content.Tables;
            void AllAffordable(string when)
            {
                foreach (var k in t.Buildings)
                    if (k.Cost != null) Assert.True(sim.World.MissingReason(k.Cost) == null, $"{when}: {k.Name} {sim.World.MissingReason(k.Cost)}");
            }
            AllAffordable("tick 0");
            var h = sim.State.Hearthfire.Pos;
            int placed = 0;
            var why = new System.Collections.Generic.HashSet<string>();
            var lane = sim.World.Lanes[0];
            var mid = (lane.From + lane.To) * 0.5f;
            for (int i = 0; i < 40; i++)
            {
                var r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(mid + new Vec2(-30 + 3 * (i % 20), 8 + 3 * (i / 20)), 2), 0));
                if (r.Ok) placed++; else why.Add(r.Reason);
            }
            output.WriteLine("refused: " + string.Join(", ", why));
            G.Run(sim, 20 * 30);
            output.WriteLine($"{placed} towers placed");
            Assert.True(placed >= 20, $"only {placed} placed");
            AllAffordable("after building");
        }

        [Fact]
        public void A_filled_snapshot_keeps_its_counts_while_the_game_runs_on()
        {
            // 19 Nov night (world: "Collection was modified" while the screen read the counts): the snapshot holds its own copies
            var sim = New(Range(count: 1, every: 5f));
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.T(-16, 16), 0));
            G.Run(sim, 20 * 15);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            Assert.NotEmpty(s.TowerCounts);
            Assert.NotSame(sim.TowerCounts(), s.TowerCounts);
            float before = s.TowerCounts.Sum(c => c.Damage);
            int rows = s.TowerCounts.Count;
            G.Run(sim, 20 * 15);
            Assert.True(sim.TowerCounts().Sum(c => c.Damage) > before);   // the game counted on
            Assert.Equal(rows, s.TowerCounts.Count);                       // the published snapshot did not change
            Assert.Equal(before, s.TowerCounts.Sum(c => c.Damage));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void With_walls_hold_a_wall_across_a_lane_takes_blows_and_never_falls(bool hold)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": [{""id"": ""husk_B"", ""enemy"": ""husk"", ""count"": 6, ""everySeconds"": 10, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 4}],
                ""endlessPile"": true, ""noNight"": true, ""noLose"": true, ""buildAnywhere"": true, ""lanePassive"": false, ""wallsHold"": " + (hold ? "true" : "false") + "}");   // they strike here
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), G.Content(), 1, TestGame.Options());
            var w = sim.Apply(new PlaceWall(new Vec2(0, 14), new Vec2(0, 26), "palisade"));
            Assert.True(w.Ok, w.ToString());
            int hits = 0, fell = 0;
            for (int t = 0; t < 20 * 90; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindWall) hits++;
                    if (e.Type == CoreEvents.WallDestroyed) fell++;
                }
            output.WriteLine($"hold {hold}: {hits} blows on the wall, {fell} pieces fell");
            Assert.True(hits > 0, "nothing struck the wall");
            if (hold) Assert.Equal(0, fell); else Assert.True(fell > 0);
        }

        [Theory]
        [InlineData(World.RulesLaneHeld - 1)]
        [InlineData(World.RulesLaneHeld)]
        public void Held_at_an_unbreakable_wall_for_one_spawn_period_they_leave_and_the_lane_counts_them(int rules)
        {
            // rules 88 (design: the B lanes would pile up behind walls that hold; each group gets one period in front of the volleys)
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": [{""id"": ""husk_B"", ""enemy"": ""husk"", ""count"": 6, ""everySeconds"": 10, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 4}],
                ""endlessPile"": true, ""noNight"": true, ""noLose"": true, ""buildAnywhere"": true, ""wallsHold"": true}");
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), G.Content(), 1, TestGame.Options(so => so.Rules = rules));
            Assert.True(sim.Apply(new PlaceWall(new Vec2(0, 14), new Vec2(0, 26), "palisade")).Ok);
            int held = 0, most = 0;
            for (int t = 0; t < 20 * 120; t++)
            {
                foreach (var e in sim.Tick()) if (e.Type == CoreEvents.EnemyLeft && e.Amount == 1f) held++;
                int alive = 0; for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s)) alive++;
                most = System.Math.Max(most, alive);
            }
            var lane = sim.LaneCounts().Single();
            output.WriteLine($"rules {rules}: {held} left held at the wall, at most {most} alive, lane left {lane.Left}");
            if (rules < World.RulesLaneHeld) { Assert.Equal(0, held); Assert.True(most > 50); }
            else { Assert.True(held > 0); Assert.True(most <= 6 * 4, $"{most} alive");   /* a group walks to the wall, then one period there: about four groups at once */ Assert.Equal(held, lane.Left); }
        }

        [OffTheory, Trait("speed", "slow")]
        [InlineData(false, 60)]
        [InlineData(true, 300)]
        public void On_contents_range_the_lanes_run_past_and_no_building_loses_life(bool passive, int seconds)
        {
            // 19 Nov night (him, in the Range: "the enemy shouldn't attack the turret, just run past")
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "range.json")));
            ((JObject)j["range"])["lanePassive"] = passive;
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/range"), GameContent.Build(G.RealContent()), 1, TestGame.Options());
            int towers = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++)
                if (sim.World.Buildings.IsAlive(s) && sim.Content.Tables.Buildings[sim.World.Buildings.Items[s].Kind].Role == BuildingRole.Tower) towers++;
            int hurt = 0; float lost = 0;
            var wasHurt = new System.Collections.Generic.HashSet<int>();
            for (int t = 0; t < 20 * seconds; t++)
            {
                sim.Tick();
                if (t % 20 != 0) continue;
                for (int s = 0; s < sim.World.Buildings.High; s++)
                {
                    if (!sim.World.Buildings.IsAlive(s)) continue;
                    var b = sim.World.Buildings.Items[s];
                    if ((b.Hp < b.MaxHp - 0.01f || b.Wrecked) && sim.Content.Tables.Buildings[b.Kind].Name != "hearthfire" && wasHurt.Add(b.Id)) { hurt++; lost += b.MaxHp - b.Hp; }
                }
            }
            float damage = sim.TowerCounts().Sum(c => c.Damage);
            output.WriteLine($"lanePassive {passive}: {towers} towers, {seconds} s: {hurt} buildings lost life ({lost:0} at first sight), towers dealt {damage:0}");
            Assert.True(towers > 0, "the map placed no towers");
            Assert.True(damage > 0, "the towers hurt nothing");
            if (passive) Assert.Equal(0, hurt); else Assert.True(hurt > 0, "nothing hit back: the test proves nothing");
        }

        [Theory]
        [InlineData(GameRules.RulesLaneDomes - 1)]
        [InlineData(GameRules.RulesLaneDomes)]
        public void On_a_range_a_shield_giants_dome_shelters_the_runners_beside_it(int rules)
        {
            // rules 89 (design's (a): on the Range domes sheltered nobody, lane walkers use no road): a giant and 9 runners on one way, 3 arrow towers
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray();
            j["range"] = JObject.Parse(@"{""lanes"": [{""id"": ""giant"", ""enemy"": ""shield_husk"", ""count"": 1, ""everySeconds"": 60, ""from"": [-26, 20], ""to"": [26, 20]},
                {""id"": ""runners"", ""enemy"": ""runner"", ""count"": 9, ""everySeconds"": 60, ""from"": [-26, 20], ""to"": [26, 20], ""width"": 3}],
                ""endlessPile"": true, ""noNight"": true, ""noLose"": true, ""buildAnywhere"": true, ""endlessAmmo"": true}");
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/test-range"), G.Content(), 1, TestGame.Options(so => so.Rules = rules));
            foreach (int x in new[] { -16, -6, 4 }) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(x, 13), 2), 0)).Ok);
            int runner = sim.Content.Tables.FindEnemy("runner"), giant = sim.Content.Tables.FindEnemy("shield_husk");
            int sheltered = 0, runnersDown = 0, downUnderDome = 0;
            bool giantUp = true;
            for (int t = 0; t < 20 * 40; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.Sheltered) sheltered++;
                    if (e.Type == (int)EventType.DomeDown || (e.Type == CoreEvents.Died && e.Kind == giant)) giantUp = false;
                    if (e.Type == CoreEvents.Died && e.Other == 1 && e.Kind == runner) { runnersDown++; if (giantUp) downUnderDome++; }
                }
            output.WriteLine($"rules {rules}: {sheltered} sheltered, {runnersDown} of 9 runners down, {downUnderDome} while the dome was up");
            // towers aim only at what they can hurt (rules 6), so a dome that works shows as runners left alone while it stands
            if (rules < GameRules.RulesLaneDomes) Assert.True(downUnderDome > 0, "the runners stayed safe even before: the test proves nothing");
            else { Assert.True(sheltered >= 9, $"{sheltered} sheltered"); Assert.Equal(0, downUnderDome); }
        }

        [Fact]
        public void Without_lanes_nothing_comes()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            j["rifts"] = new JArray(); j["dayOnly"] = true;
            var sim = New(MapData.FromJson(j.ToString(), "maps/test-range"));
            int spawned = 0;
            for (int t = 0; t < 20 * 30; t++) foreach (var e in sim.Tick()) if (e.Type == CoreEvents.EnemySpawned) spawned++;
            Assert.Equal(0, spawned);
            Assert.Empty(sim.World.Lanes);
        }

        [Fact]
        public void The_range_has_an_endless_pile_no_fire_to_lose_and_no_night()
        {
            var sim = New(Range());
            int wood = sim.World.PileOf(sim.State.ItemIndex("wood"));
            for (int i = 0; i < 6; i++)
                Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", G.T(-8 + 4 * i, 8), 0)).Ok);
            Assert.Equal(wood, sim.World.PileOf(sim.State.ItemIndex("wood")));   // building spends nothing
            G.Run(sim, 20 * 60 * 6);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(Outcome.Running, sim.Outcome);
            Assert.True(sim.Map.Bare && sim.Map.TowerCounters);
        }

        [Fact]
        public void A_tower_counts_its_damage_kills_and_shots_by_kind_and_a_reset_zeroes_them()
        {
            var sim = New(Range(count: 1, every: 5f));   // one at a time past a row of towers, so their arrows finish some
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.T(-16, 16), 0));   // the first they pass
            Assert.True(r.Ok, r.ToString());
            foreach (int x in new[] { -8, 0, 8 }) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", G.T(x, 16), 0)).Ok);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            G.Run(sim, 20 * 30);
            int runner = sim.Content.Tables.FindEnemy("runner");
            Assert.True(sim.TowerCounts().Where(x => x.EnemyKind == runner).Sum(x => x.Kills) > 0, "the row killed none");
            var c = sim.TowerCounts().Where(x => x.Tower == r.Id && x.EnemyKind == runner).ToList();
            Assert.Single(c);
            output.WriteLine($"damage {c[0].Damage:0} ({c[0].Damage20:0} in 20 s), kills {c[0].Kills} ({c[0].Kills20}), shots {c[0].Shots} ({c[0].Shots20})");
            Assert.True(c[0].Damage > 0 && c[0].Shots > 0);
            Assert.True(c[0].Damage20 <= c[0].Damage);
            var lane = Assert.Single(sim.LaneCounts());
            Assert.Equal("lane_0", lane.Id);
            Assert.Equal(sim.TowerCounts().Sum(x => x.Damage), lane.Damage, 1);   // every hit here was on the one lane
            Assert.True(sim.Apply(new ResetTowerCounters(r.Id)).Ok);
            Assert.DoesNotContain(sim.TowerCounts(), x => x.Tower == r.Id);
        }

        [Fact]
        public void The_last_twenty_seconds_forget_what_came_before()
        {
            var sim = New(Range(every: 600f));   // one line at the start, then nothing for ten minutes
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.T(0, 16), 0));
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            G.Run(sim, 20 * 40);
            var c = sim.TowerCounts().First(x => x.Tower == r.Id && x.EnemyKind >= 0);
            Assert.True(c.Damage > 0);
            Assert.Equal(0f, c.Damage20);
            Assert.Equal(0, c.Shots20);
        }

        [Fact]
        public void Without_the_flag_no_counts_are_kept()
        {
            var sim = New(Range(flags: false));
            sim.Apply(new DebugGive("wood", 500));
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.T(0, 16), 0));
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            G.Run(sim, 20 * 20);
            Assert.Empty(sim.TowerCounts());
        }

        [Fact]
        public void A_range_game_saves_and_resumes_the_same()
        {
            var map = Range();
            var sim = New(map);
            sim.Apply(new PlaceBuilding("arrow_tower", G.T(0, 16), 0));
            G.Run(sim, 20 * 25);
            var back = Hollowtide.Game.Sim.Resume(Range(), G.Content(), sim.SaveText(), TestGame.Options(so => so.StartLevel = 5));
            Assert.False(back.ResumeDiffers);
            for (int i = 0; i < 200; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());
        }
    }

    /// <summary>The Range's start, timed: alone, never beside the parallel tests (22 Nov).</summary>
    [Collection(Alone.Name)]
    public class RangeStartTimeTests
    {
        readonly ITestOutputHelper output;
        public RangeStartTimeTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void The_range_starts_in_well_under_a_second()
        {
            // 19 Nov night (world: "world made 2527 ms" on the Range, the game seemed frozen): its 225 rock outlines each tested all 400,000
            // cells; now each tests the cells under its own outline (956 ms here before, about 150 after; Unity's runtime is slower)
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "range.json"));
            var gc = GameContent.Build(G.RealContent());
            Hollowtide.Game.Sim.Create(map, gc, 1, TestGame.Options());   // warm up
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Hollowtide.Game.Sim.Create(map, gc, 1, TestGame.Options());
            output.WriteLine($"range made in {sw.ElapsedMilliseconds} ms");
            Assert.True(sw.ElapsedMilliseconds < 500, $"{sw.ElapsedMilliseconds} ms");
        }
    }
}
