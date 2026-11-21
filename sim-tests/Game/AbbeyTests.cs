using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 16 Nov, the jam map (docs/DESIGN.md "15 Nov, the jam map", content 9af9d7d, 8401212, 6125088): the abbey opens on night 0 with its base
    /// and one mage standing, rift B shuts until night 2, surviving night 4 wins, its nights file sets the counts, and the admin's "Next night"
    /// changes the coming one.
    /// </summary>
    public class AbbeyTests
    {
        static MapData Abbey() => MapData.FromFile(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "maps", "abbey-17nov.json"));   // 18 Nov: the abbey as these rules were written for (content 935181ab moved its rifts)

        static Hollowtide.Game.Sim New(MapData map = null) => G.New(map: map ?? Abbey(), o: new SimOptions { StartLevel = 2 });

        /// <summary>A night's whole count of one kind as the abbey's map writes it (its byRift rows on every rift live that night): content tunes these numbers.</summary>
        static int MapCount(int night, string kind, int fromNight2 = 2)
        {
            int n = 0;
            foreach (Newtonsoft.Json.Linq.JObject row in (Newtonsoft.Json.Linq.JArray)Abbey().Raw["waves"]["nights"])
                if ((int)row["night"] == night)
                    foreach (var rift in ((Newtonsoft.Json.Linq.JObject)row["byRift"]).Properties())
                        if (rift.Name != "rift_b" || night >= fromNight2)
                            foreach (Newtonsoft.Json.Linq.JObject e in (Newtonsoft.Json.Linq.JArray)rift.Value) if ((string)e["enemy"] == kind) n += (int)e["count"];
            return n;
        }

        static int Count(Hollowtide.Game.Sim sim, int night, string kind)
        {
            var wave = sim.ComingWave(night, out _);
            int k = sim.Content.Tables.FindEnemy(kind);
            return wave.Where(e => e.Enemy == k).Sum(e => e.Count);
        }

        [Fact]
        public void The_abbey_opens_on_night_0_from_rift_A_with_its_units_and_day_1_follows()
        {
            var sim = New();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(0, sim.State.Clock.Day);
            int mage = sim.Content.Tables.FindUnit("pyromancer");
            int mages = 0;
            for (int s = 0; s < sim.World.Units.High; s++) if (sim.World.Units.IsAlive(s) && sim.World.Units.Kind[s] == mage) mages++;
            Assert.Equal(sim.Map.Prebuilt?.Units?.Count(u => u.kind == "pyromancer") ?? 0, mages);   // 19 Nov night (design): the mage leaves the start; whatever the map lists stands
            var first = sim.Tick().ToArray();
            var started = first.Where(e => e.Type == (int)EventType.WaveStarted).ToList();
            Assert.Single(started);
            Assert.Equal(sim.State.Rifts[0].Id, started[0].Id);   // rift A only: rift B opens on night 2
            Assert.Equal(MapCount(0, "runner"), started[0].Other);
            for (int t = 0; t < 20 * 65 && sim.State.Clock.Phase == Phase.Night; t++) sim.Tick();   // maxSeconds 60
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
        }

        [Fact]
        public void Rift_B_sends_nothing_before_night_2()
        {
            var sim = New();
            Assert.Equal(2, sim.State.Rifts[1].OpensNight);
            sim.day = 1;
            Assert.False(sim.RiftSends(1));
            Assert.True(sim.RiftSends(0));
            Assert.Equal(MapCount(1, "runner"), Count(sim, 1, "runner"));   // night 1's whole count, all from rift A
            sim.day = 2;
            Assert.True(sim.RiftSends(1));
            Assert.Equal(MapCount(2, "runner"), Count(sim, 2, "runner"));   // both rifts from night 2
        }

        [Fact]
        public void No_night_wins_the_nights_past_the_last_grow_and_the_score_counts_the_nights_survived()
        {
            // Content e312358: "noWin", afterLastNight (counts x1.2 and strength x1.1 a night past night 9, a pool boss every 2 nights).
            var sim = New();
            Assert.Equal(0, sim.State.Clock.TotalNights);                                        // no last night
            int nine = Count(sim, 9, "runner");
            Assert.InRange(Count(sim, 10, "runner"), (int)(nine * 1.2) - 2, (int)(nine * 1.2) + 2);   // each rift's rows x1.2, each rounded
            Assert.Equal(sim.NightStrength(9) * 1.1f, sim.NightStrength(10), 3);
            Assert.Equal(sim.NightStrength(9) * 1.21f, sim.NightStrength(11), 3);
            var bosses = new System.Collections.Generic.List<(int enemy, string rift, float hpScale)>();
            int ox = sim.Content.Tables.FindEnemy("rift_ox"), drake = sim.Content.Tables.FindEnemy("ember_drake");
            sim.BossesOf(10, bosses); Assert.Empty(bosses);
            sim.BossesOf(11, bosses); Assert.Equal((ox, "rift_b"), (bosses.Single().enemy, bosses.Single().rift)); Assert.Equal(1.875f, bosses.Single().hpScale, 3);
            sim.BossesOf(13, bosses); Assert.Equal((drake, "rift_a"), (bosses.Single().enemy, bosses.Single().rift)); Assert.Equal(1.875f, bosses.Single().hpScale, 3);
            sim.BossesOf(15, bosses); Assert.Equal(ox, bosses.Single().enemy); Assert.Equal(1.5f * 1.25f * 1.25f, bosses.Single().hpScale, 3);
            sim.ComingWave(11, out int boss); Assert.Equal(ox, boss);

            while (sim.State.Clock.Day < 12) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); Assert.Equal(Outcome.Running, sim.Outcome); }
            Assert.Equal(12, sim.State.NightsSurvived);                                         // night 0 to night 11
            Assert.Null(sim.State.Score);
            sim.Apply(new DebugFireImmortal(true));                 // the day's own waves (rules 19) must not end it by day
            for (int t = 0; t < 20 * 300 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            for (int t = 0; t < 20 * 10; t++) sim.Tick();
            sim.Apply(new DebugFireImmortal(false));
            sim.World.GoalRef.Hp = 0;
            sim.Tick();
            Assert.Equal(Outcome.Lost, sim.Outcome);
            var score = sim.State.Score;
            Assert.Equal(12, score.NightsSurvived);
            Assert.True(score.SecondsInLastNight > 0f, $"seconds held in the night lost: {score.SecondsInLastNight}");
            Assert.True(score.FireHpAtLastDawn > 0);
        }

        [Fact]
        public void A_nights_file_sets_each_kinds_whole_night_and_a_kind_the_night_lacks_comes_in()
        {
            Assert.Equal(MapCount(4, "runner"), Count(New(), 4, "runner"));   // the map's own night 4, both rifts
            var edited = Abbey().WithNights("# a note\nnight runner bat\n1 7 3\n");
            var sim2 = New(edited);
            Assert.Equal(7, Count(sim2, 1, "runner"));
            Assert.Equal(3, Count(sim2, 1, "bat"));                // night 1 has no bats in the map: they come in
            Assert.Equal(MapCount(2, "runner"), Count(sim2, 2, "runner"));   // a night not in the file keeps the map's

            Assert.Throws<ContentException>(() => Abbey().WithNights("night runner\n1 seven\n"));
        }

        [Fact]
        public void Next_night_changes_the_coming_nights_count_and_is_logged()
        {
            var sim = New();                                        // night 0 is on: the coming night is 1
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.True(sim.Apply(new DebugSetNextNight("runner", 12)).Ok);
            Assert.True(sim.Apply(new DebugSetNextNight("bat", 2)).Ok);
            Assert.Equal(12, Count(sim, 1, "runner"));
            Assert.Equal(2, Count(sim, 1, "bat"));
            Assert.Contains(sim.State.NextNight, e => e.Count == 12);
            Assert.Equal("unknown_kind", sim.Apply(new DebugSetNextNight("dragonfly", 1)).Reason);
            Assert.Equal("bad_shape", sim.Apply(new DebugSetNextNight("runner", -1)).Reason);
            Assert.Contains("DebugSetNextNight", sim.SaveText());
            var log = CommandLog.Read(sim.SaveText().Split('\n'));
            Assert.Contains(log.Commands, c => c.cmd is DebugSetNextNight d && d.Enemy == "runner" && d.Count == 12);

            Assert.True(sim.Apply(new DebugSkipNight()).Ok);       // to day 1
            int runners = 0;                                        // the night's wave events, from its first tick (the day is short: it may start in the wait)
            for (int t = 0; t < 20 * 200 && sim.State.Clock.Phase != Phase.Night; t++) foreach (var e in sim.Tick()) if (e.Type == (int)EventType.WaveStarted) runners += e.Other;
            Assert.Equal(1, sim.State.Clock.Day);
            for (int t = 0; t < 20 * 90; t++) foreach (var e in sim.Tick()) if (e.Type == (int)EventType.WaveStarted) runners += e.Other;
            Assert.True(runners >= 14, $"{runners}: 12 runners and 2 bats came out of rift A, with whatever else night 1 lists");

            while (sim.State.Clock.Day < 12) Assert.True(sim.Apply(new DebugSkipNight()).Ok);   // nights without end: always a coming night
            Assert.True(sim.Apply(new DebugSetNextNight("runner", 1)).Ok);
        }

        [Fact]
        public void The_ember_drake_is_a_boss_of_the_abbey_and_its_breath_lights_wood()
        {
            var sim = New();
            int drakeNight = Enumerable.Range(1, 9).First(n => { var l = new System.Collections.Generic.List<(int enemy, string rift, float hpScale)>(); sim.BossesOf(n, l); return l.Any(b => b.enemy == sim.Content.Tables.FindEnemy("ember_drake")); });
            sim.ComingWave(drakeNight, out int boss);
            Assert.Equal(sim.Content.Tables.FindEnemy("ember_drake"), boss);
            var k = sim.Content.Tables.Enemies[boss];
            Assert.True(((GameEnemyKind)k).Boss, "a boss");

            var flat = G.New(o: new SimOptions { IgnoreFog = true });
            var wood = flat.Apply(new PlaceWall(new Vec2(5, 12), new Vec2(9, 12), "palisade"));
            Assert.True(wood.Ok, wood.ToString());
            int drake = flat.World.SpawnEnemy(flat.Content.Tables.FindEnemy("ember_drake"), new Vec2(7, 16), -1);
            Assert.NotEqual(0, drake);
            Assert.True(flat.World.Enemies.TryResolve(drake, out int ds));
            flat.World.FaceEnemy(ds, new Vec2(0, -1));
            bool breathed = false, lit = false;
            for (int t = 0; t < 20 * 30 && !lit; t++)
                foreach (var e in flat.Tick())
                {
                    if (e.Type == CoreEvents.FireBreath && e.Id == drake) breathed = true;
                    if (e.Type == CoreEvents.CaughtFire && e.Kind == 0 && e.Other == drake) lit = true;
                }
            Assert.True(breathed, "the ember drake breathed");
            Assert.True(lit, "its breath set a wooden wall alight");
        }

        /// <summary>Content's wave design shape (16 Nov): each rift's own rows for the whole night, and several bosses each with its rift and hit point scale.</summary>
        [Fact]
        public void A_night_by_rift_sends_each_rifts_own_rows_and_every_boss_with_its_hit_points()
        {
            var map = Abbey();
            var waves = (Newtonsoft.Json.Linq.JObject)map.Raw["waves"];
            var night1 = (Newtonsoft.Json.Linq.JObject)((Newtonsoft.Json.Linq.JArray)waves["nights"]).First(n => (int)n["night"] == 1);
            night1.Remove("total");
            night1["byRift"] = Newtonsoft.Json.Linq.JObject.Parse("{\"rift_a\": [{\"enemy\": \"runner\", \"count\": 9, \"groups\": 3}], \"rift_b\": [{\"enemy\": \"runner\", \"count\": 50}]}");
            night1["bosses"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"enemy\": \"ember_drake\", \"rift\": \"rift_a\", \"hpScale\": 0.5}, {\"enemy\": \"rift_ox\", \"rift\": \"rift_b\"}]");
            var sim = New(map);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.Equal(9, Count(sim, 1, "runner"));             // rift B is shut on night 1: only rift A's rows
            sim.ComingWave(1, out int boss);
            Assert.Equal(sim.Content.Tables.FindEnemy("ember_drake"), boss);

            Assert.True(sim.Apply(new DebugSkipNight()).Ok);       // to day 1
            for (int t = 0; t < 20 * 200 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            int drake = sim.Content.Tables.FindEnemy("ember_drake"), ox = sim.Content.Tables.FindEnemy("rift_ox");
            float drakeHp = -1; bool oxCame = false;
            for (int t = 0; t < 20 * 30; t++)
            {
                sim.Tick();
                var e = sim.World.Enemies;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s)) continue;
                    if (e.Kind[s] == drake && drakeHp < 0) drakeHp = e.MaxHp[s];
                    if (e.Kind[s] == ox) oxCame = true;
                }
            }
            Assert.Equal(sim.Content.Tables.Enemies[drake].Hp * 0.5f * sim.NightStrength(1), drakeHp, 1);
            Assert.False(oxCame);                                   // its rift is shut until night 2
        }

        /// <summary>
        /// 19 Nov night (content 6f21f02c, the abbey's start set): the camp's belt comes into an overflow junction; its front runs south to the
        /// arrow tower, a second belt north to the fire. From tick 0 the tower fills first, then the fire gets wood. Today's abbey and content.
        /// </summary>
        [Fact]
        public void The_start_sets_overflow_fills_the_tower_first_then_the_fire()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
            var o = new SimOptions { FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var t = sim.Content.Tables;
            int overflow = t.FindBuilding("belt_overflow"), tower = t.FindBuilding("arrow_tower"), wood = sim.State.ItemIndex("wood");
            // 21 Nov (feed-the-towers-map: the start tower went up the west ramp and the overflow moved with it): the start set's overflow is the
            // one nearest the fire, wherever the maker puts it; none at all is a failure, never a silent pass.
            int os = -1, ts = -1, fire = t.FindBuilding("hearthfire"), fs = -1;
            for (int b = 0; b < sim.World.Buildings.High; b++)
                if (sim.World.Buildings.IsAlive(b) && sim.World.Buildings.items[b].Kind == fire) fs = b;
            Assert.True(fs >= 0, "the abbey's fire");
            float nearFire = float.MaxValue;
            for (int b = 0; b < sim.World.Buildings.High; b++)
            {
                if (!sim.World.Buildings.IsAlive(b) || sim.World.Buildings.items[b].Kind != overflow) continue;
                float d = Vec2.Dist(sim.World.Buildings.items[b].Pos, sim.World.Buildings.items[fs].Pos);
                if (d < nearFire) { nearFire = d; os = b; }
            }
            Assert.True(os >= 0, "the start set's overflow junction");
            // 20 Nov (the map maker moved the start tower west of the moved west ramp, (-1, -12) to (-9, -12)): the start set's arrow tower is the
            // one nearest the overflow, wherever the maker puts it.
            float near = float.MaxValue;
            for (int b = 0; b < sim.World.Buildings.High; b++)
            {
                if (!sim.World.Buildings.IsAlive(b) || sim.World.Buildings.items[b].Kind != tower) continue;
                float d = Vec2.Dist(sim.World.Buildings.items[b].Pos, sim.World.Buildings.items[os].Pos);
                if (d < near) { near = d; ts = b; }
            }
            Assert.True(ts >= 0, "the arrow tower of the start set");
            // it starts full ("fill": 1); emptied here so the order shows
            ref var tw0 = ref sim.World.Buildings.items[ts];
            if (tw0.Stock != null) System.Array.Clear(tw0.Stock, 0, tw0.Stock.Length);
            if (tw0.Shots != null) System.Array.Clear(tw0.Shots, 0, tw0.Shots.Length);
            tw0.StockTotal = 0; tw0.Ammo = -1;
            int pile0 = sim.World.PileOf(wood), max = t.Buildings[tower].HopperMax;
            int towerFullAt = -1, fireFirstAt = -1, towerAtFireFirst = -1;
            for (int g = 0; g < 20 * 300 && (towerFullAt < 0 || fireFirstAt < 0); g++)
            {
                sim.Tick();
                var tb = sim.World.Buildings.items[ts];
                float full = sim.State.AmmoFraction(tb);
                if (towerFullAt < 0 && full >= 0.999f) towerFullAt = g / 20;
                if (fireFirstAt < 0 && sim.World.PileOf(wood) > pile0) { fireFirstAt = g / 20; towerAtFireFirst = (int)System.Math.Round(full * 100); }
            }
            System.Console.WriteLine($"tower full at {towerFullAt} s; the fire's first wood at {fireFirstAt} s, the tower then {towerAtFireFirst}% full");
            Assert.True(towerFullAt >= 0, "the tower filled");
            Assert.True(fireFirstAt >= 0, "the fire got wood");
            Assert.True(fireFirstAt >= towerFullAt, $"the tower first: full at {towerFullAt} s, the fire's first wood at {fireFirstAt} s");
        }
    }
}
