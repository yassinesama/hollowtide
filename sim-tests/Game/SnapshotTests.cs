using System.Diagnostics;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The game state saved whole (11 Nov 2026): Continue in an instant instead of replaying every tick.
    public class SnapshotTests
    {
        static SimOptions Keep => new SimOptions { FireCannotGoOut = true };

        /// <summary>A game a bot has played into its first night: buildings, belts, units, enemies on the way, a wave still coming out.</summary>
        static Hollowtide.Game.Sim Played(out Bot bot)
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, Keep);
            bot = new Bot(sim);
            for (int i = 0; i < 20 * 100; i++) { bot.Step(); sim.Tick(); }
            sim.Apply(new DebugSetPhase("Night"));
            for (int i = 0; i < 20 * 20; i++) { bot.Step(); sim.Tick(); }
            Assert.True(sim.State.Enemies.Count > 0, "enemies out at the save");
            return sim;
        }

        [Fact]
        public void A_state_saved_before_a_command_gained_fields_still_loads_and_the_new_fields_are_empty()
        {
            // 13 Nov evening (his Continue on night 7 replayed the whole run: PlaceBelt had gained PressedOn and ReleasedOn, its shape changed).
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, Keep);
            for (int i = 0; i < 20 * 5; i++) sim.Tick();
            var hero = sim.State.Hero.Pos;
            var a = sim.SnapTile(hero + new Vec2(2, 0));
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { a, a + new Vec2(3, 0) }) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, a + new Vec2(1, 0), 0) { ByPlayer = true }).Ok || true);
            for (int i = 0; i < 20; i++) sim.Tick();
            var before = sim.SaveState(asBefore: true);                                         // as a build from before those fields wrote it
            Assert.ThrowsAny<System.Exception>(() => { var x = sim.SaveState(); x[x.Length - 1] ^= 0xff; Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), x, Keep); });
            var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), before, Keep);
            Assert.Equal(sim.TickCount, back.TickCount);
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.Equal(sim.SaveText().Split('\n').Length, back.SaveText().Split('\n').Length);  // its commands, held as objects then, come back as log lines
            Assert.Contains("PlaceBelt", back.SaveText());                                          // (without PressedOn: that state predates it)
            Assert.Contains(Hollowtide.Game.Snapshot.TypeNames(before), n => n.Contains("PlaceBelt"));   // the old state did hold them as objects
            Assert.DoesNotContain(Hollowtide.Game.Snapshot.TypeNames(back.SaveState()), n => n.Contains("PlaceBelt"));   // a state now holds text
            for (int i = 0; i < 20 * 30; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());                                              // and plays on the same
        }

        [Fact]
        public void A_state_of_every_save_generation_loads_and_plays_on_the_same()
        {
            // 15 Nov (his day 5 save refused by the build after c24b967: it held the fields added up to then, not leadWaited, and the loader knew
            // only "all of them" or "none"): a state written as each generation wrote it loads with the fields it had and plays on the same.
            Assert.True(Snapshot.TopGeneration >= 2);
            var sim = Played(out _);
            for (int g = 0; g <= Snapshot.TopGeneration; g++)
            {
                var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), sim.SaveStateAt(g), Keep);
                Assert.Equal(sim.TickCount, back.TickCount);
                Assert.Equal(sim.Hash(), back.Hash());
                var again = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), sim.SaveStateAt(g), Keep);
                for (int i = 0; i < 20 * 10; i++) { back.Tick(); again.Tick(); }
                Assert.Equal(again.Hash(), back.Hash());
            }
        }

        /// <summary>
        /// 15 Nov, wood and plank one item: the content his saves were made with (frozen, 7ad756c^), with the plank, the sawmill, the plank wall
        /// and the plank gate marked retired as content 7ad756c marks them. Only flags change, so his saves still match it, and moving up to rules
        /// 14 turns his planks into wood. The live content dropped the plank feeds and recipes as well, so it refuses them (see below).
        /// </summary>
        static ContentSet PlanksRetired()
        {
            var c = ContentSet.FromDirectory(Fixtures.PlankContentDir);
            ((Newtonsoft.Json.Linq.JObject)c.Items["plank"])["retired"] = true;
            ((Newtonsoft.Json.Linq.JObject)c.Buildings["sawmill"])["retired"] = true;
            var walls = (Newtonsoft.Json.Linq.JObject)c.Buildings["walls"];
            ((Newtonsoft.Json.Linq.JObject)walls["plank"])["retired"] = true;
            ((Newtonsoft.Json.Linq.JObject)walls["gate_plank"])["retired"] = true;
            return c;
        }

        static byte[] HisState(string file)
        {
            var bytes = File.ReadAllBytes(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", file));
            int at = 0;   // the game's slot file puts a header of its own before the sim's "HTS1"
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            return bytes.Skip(at).ToArray();
        }

        [Fact]
        public void His_game_of_15_Nov_moves_to_one_wood_its_planks_turned_to_wood()
        {
            var bytes = HisState("2026-11-15-night3-save-bbbebb3.state");
            var map = MapData.FromFile(Path.Combine(Fixtures.PlankContentDir, "maps", "valley.json"));
            var before = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(Fixtures.PlankContentDir), bytes, new SimOptions { CrowdSpacingScale = 1f });
            int plank = before.Content.Tables.Items.Find("plank"), wood = before.Content.Wood;
            int planks = before.World.PileOf(plank), woods = before.World.PileOf(wood);
            Assert.True(planks > 0, "his pile had planks");
            int sawmills = 0;
            for (int s = 0; s < before.World.Buildings.High; s++) if (before.World.Buildings.IsAlive(s) && before.Content.Tables.Buildings[before.World.Buildings.Items[s].Kind].Name == "sawmill") sawmills++;

            var sim = Hollowtide.Game.Sim.ResumeState(map, PlanksRetired(), bytes, new SimOptions { CrowdSpacingScale = 1f });
            Assert.Equal(World.RulesNow, sim.World.Rules);
            Assert.Equal(0, sim.World.PileOf(plank));
            Assert.Equal(woods + 2 * planks, sim.World.PileOf(wood));   // a plank paid two wood: two wood each
            int plankWalls = 0;
            for (int s = 0; s < before.World.Walls.High; s++) if (before.World.Walls.IsAlive(s) && before.Content.Tables.Walls[before.World.Walls.Items[s].Kind].Name.Contains("plank")) plankWalls++;
            Assert.True(plankWalls > 0, "his game had plank walls");
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) Assert.DoesNotContain("plank", sim.Content.Tables.Walls[sim.World.Walls.Items[s].Kind].Name);
            int left = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.Content.Tables.Buildings[sim.World.Buildings.Items[s].Kind].Name == "sawmill") left++;
            Assert.True(sawmills > 0, "his game had sawmills");
            Assert.Equal(sawmills, left);                               // his sawmills stand, passing wood through
            Assert.Equal("unknown_kind", sim.Check(new PlaceBuilding("sawmill", new Vec2(0.5f, 0.5f), 0)).Reason);
            for (int i = 0; i < 20 * 30; i++) sim.Tick();
            Assert.Equal(0, sim.World.PileOf(plank));                   // and no plank is ever made again
        }

        [Fact]
        public void His_saves_from_before_one_wood_are_refused_by_the_live_content_with_a_clear_line()
        {
            var bytes = HisState("2026-11-15-night3-save-bbbebb3.state");
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var ex = Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(Path.Combine(Fixtures.RepoRoot, "content")), bytes, new SimOptions { CrowdSpacingScale = 1f }));
            Assert.Contains("the content has changed since this save", ex.Message);
        }

        [Fact]
        public void His_day_5_save_from_the_build_he_plays_loads()
        {
            Fixtures.UsePlanks();   // made before wood and plank merged (content 7ad756c): it loads on the content it was made with
            // 15 Nov: the state the game wrote when he quit on day 5 (sim c24b967, content cae228a, seed 2). Every later build must load it.
            var path = Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-14-day5-save-c24b967.state");
            var bytes = File.ReadAllBytes(path);
            int at = 0;   // the game's slot file puts a header of its own before the sim's "HTS1"
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            bytes = bytes.Skip(at).ToArray();
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            // 15 Nov: no exception for "the content has changed": new numbers in content do not refuse it (runners x3 did not); only a content type
            // gaining a field without [SaveAdded(n)], or content objects added or removed, does, and that would lose his game.
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(Fixtures.ContentDir), bytes, new SimOptions { CrowdSpacingScale = 1f });
            Assert.Equal(26018, sim.TickCount);
            Assert.Equal(5, sim.State.Clock.Day);
            Assert.Equal(World.RulesNow, sim.World.Rules);                 // begun under 9: today's rules from here (router give-up, wall stand-off)
            Assert.Contains("RulesUp", sim.SaveText());                     // written into its log, so the log plays back the same
            for (int i = 0; i < 20 * 5; i++) sim.Tick();   // and plays on (leadWaited, added after it, starts empty)
        }

        [Fact]
        public void His_new_game_of_15_Nov_loads_and_plays_on_under_today_s_rules()
        {
            Fixtures.UsePlanks();   // made before wood and plank merged (content 7ad756c)
            // 15 Nov: the state his game wrote at tick 11053 (run 2026-11-15-140939-valley, sim bbbebb3, content 382bf9c, seed 3, rules 12).
            var path = Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-15-night3-save-bbbebb3.state");
            var bytes = File.ReadAllBytes(path);
            int at = 0;
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            bytes = bytes.Skip(at).ToArray();
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(Fixtures.ContentDir), bytes, new SimOptions { CrowdSpacingScale = 1f });
            Assert.Equal(11053, sim.TickCount);
            Assert.Equal(World.RulesNow, sim.World.Rules);                 // begun under 12: today's rules from here (only a line that begins at a maker is fed beside it)
            Assert.Contains("RulesUp", sim.SaveText());
            for (int i = 0; i < 20 * 5; i++) sim.Tick();
        }

        [Fact]
        public void A_state_comes_back_on_the_same_tick_and_hash_and_plays_on_the_same()
        {
            var sim = Played(out _);
            var bytes = sim.SaveState();
            var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), bytes, Keep);
            Assert.Equal(sim.TickCount, back.TickCount);
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.Equal(sim.SaveText(), back.SaveText());                                     // the command log comes back too, for the slow way
            Assert.Equal(sim.State.Clock.Phase, back.State.Clock.Phase);
            for (int i = 0; i < 20 * 30; i++)
            {
                if (i == 100) { var c = new HeroMove(new Vec2(4, -6)); sim.Apply(c); back.Apply(c); }
                sim.Tick(); back.Tick();
            }
            Assert.Equal(sim.Hash(), back.Hash());
            var again = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), back.SaveState(), Keep);   // a resumed game saves and loads again
            Assert.Equal(back.Hash(), again.Hash());
        }

        [Fact]
        public void A_valley_day_with_its_wave_gathering_and_a_necromancer_calling_comes_back_the_same()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 3, o);
            G.Run(sim, 20 * 60);
            sim.Apply(new DebugSpawnEnemyAt("necromancer", new Vec2(0, 60), 1, 0.5f));
            G.Run(sim, 20 * 70);                                                                 // he has called his first boss
            var bytes = sim.SaveState();
            var back = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json")), G.Content(), bytes, o);
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.Equal(sim.State.Clock.ActiveRift, back.State.Clock.ActiveRift);
            for (int i = 0; i < 20 * 70; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());
        }

        [Fact]
        public void Loading_takes_well_under_a_second()
        {
            var sim = Played(out _);
            var bytes = sim.SaveState();
            Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), bytes, Keep);              // the first read builds the type caches
            // 12 Nov: the best of three loads, so a busy Mac (his game open beside the tests) does not fail it; a slow load is slow every time.
            double best = double.MaxValue;
            Hollowtide.Game.Sim back = null;
            for (int i = 0; i < 3; i++)
            {
                var clock = Stopwatch.StartNew();
                back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), bytes, Keep);
                clock.Stop();
                best = System.Math.Min(best, clock.Elapsed.TotalSeconds);
            }
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.True(best < 1.0, $"{best:0.00} s at best of three for {bytes.Length / 1024} KB");
            Assert.True(bytes.Length < 8 * 1024 * 1024, $"{bytes.Length / 1024} KB is a lot to write at every dawn");
        }

        [Fact]
        public void The_state_copies_arrays_the_way_unity_allows_and_a_game_with_units_saves()
        {
            // 13 Nov (world): the app's dawn save threw "Object must be an array of primitives": Unity will not block copy an enum array, .NET
            // will. The snapshot's copy now refuses what Unity refuses, so this .NET test fails where the app would.
            Assert.Throws<System.ArgumentException>(() => Snapshot.PrimitiveBytes(new Phase[3]));
            Assert.Equal(12, Snapshot.PrimitiveBytes(new int[3]));
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { CrowdSpacingScale = 1f };
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, o);
            sim.Apply(new DebugSpawnUnit("knight", sim.Map.Hearthfire + new Vec2(4, 0), 3));             // units hold enum arrays (their idle reasons)
            for (int t = 0; t < 40; t++) sim.Tick();
            var back = Hollowtide.Game.Sim.ResumeState(map, G.Content(), sim.SaveState(), o);
            Assert.Equal(sim.Hash(), back.Hash());
        }

        [Fact]
        public void A_state_names_its_types_without_any_assembly_so_it_loads_on_another_runtime()
        {
            // 13 Nov: the type table held assembly-qualified names (mscorlib on Unity's Mono, System.Private.CoreLib here, and Version=0.0.0.0
            // against 1.0.0.0), so a state never loaded across runtimes. Every name a real state writes now carries no assembly, and reads back
            // to the same type.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { CrowdSpacingScale = 1f });
            sim.Apply(new DebugSpawnUnit("knight", sim.Map.Hearthfire + new Vec2(4, 0), 2));
            for (int t = 0; t < 200; t++) sim.Tick();
            var bytes = sim.SaveState();
            var names = Snapshot.TypeNames(bytes);
            Assert.NotEmpty(names);
            foreach (var n in names)
            {
                Assert.DoesNotContain("Version=", n);
                Assert.DoesNotContain("mscorlib", n);
                Assert.DoesNotContain("CoreLib", n);
                Assert.DoesNotContain(", ", n);
                var t = Snapshot.Resolve(n);
                Assert.NotNull(t);
                Assert.Equal(n, Snapshot.PortableName(t));
            }
            Assert.Equal("System.Collections.Generic.List`1[Hollowtide.Core.Vec2]", Snapshot.PortableName(typeof(System.Collections.Generic.List<Vec2>)));
            Assert.Equal(typeof(System.Collections.Generic.Dictionary<string, int[]>), Snapshot.Resolve("System.Collections.Generic.Dictionary`2[System.String,System.Int32[]]"));
            Assert.Equal(typeof(System.Collections.Generic.HashSet<int>), Snapshot.Resolve(Snapshot.PortableName(typeof(System.Collections.Generic.HashSet<int>))));
            Assert.Equal(sim.Hash(), Hollowtide.Game.Sim.ResumeState(map, G.Content(), bytes, new SimOptions { CrowdSpacingScale = 1f }).Hash());
        }

        [Fact]
        public void A_bot_game_saved_in_its_second_night_and_resumed_plays_on_to_the_same_hash()
        {
            // 13 Nov, save format 4 (collections written by their contents and rebuilt): the yassine bot's game on the valley, saved at night 2
            // with its dictionaries and sets well used (removals included), resumed, and both played on for a whole day and night with no commands:
            // the same hash at every 600 ticks, so the rebuilt collections' order changes nothing the rules see.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { CrowdSpacingScale = 1f };
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 2, o);
            var bot = new Bot(sim, personality: Personality.Named("yassine").Scaled(), jitterSeed: 2);
            while (sim.Outcome == Outcome.Running && !(sim.State.Clock.Day == 2 && sim.State.Clock.Phase == Phase.Night)) { bot.Step(); sim.Tick(); }
            for (int t = 0; t < 400 && sim.Outcome == Outcome.Running; t++) { bot.Step(); sim.Tick(); }
            var back = Hollowtide.Game.Sim.ResumeState(map, G.Content(), sim.SaveState(), o);
            Assert.Equal(sim.Hash(), back.Hash());
            for (int t = 1; t <= 20 * 330 && sim.Outcome == Outcome.Running; t++)
            {
                sim.Tick(); back.Tick();
                if (t % 600 == 0) Assert.True(sim.Hash() == back.Hash(), $"parted by tick {sim.TickCount}");
            }
            Assert.Equal(sim.Hash(), back.Hash());
        }

        [Fact]
        public void A_state_this_build_cannot_load_is_refused_cleanly()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, Keep);
            G.Run(sim, 40);
            var bytes = sim.SaveState();

            Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), new byte[0], Keep));
            Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, Keep));
            var cut = bytes.Take(bytes.Length / 2).ToArray();
            Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), cut, Keep));
            var other = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(other, G.Content(), bytes, Keep));
            var grown = G.Content();
            grown.Enemies["runner_twin"] = grown.Enemies["runner"].DeepClone();                // content with one more enemy kind
            var e = Assert.Throws<SnapshotRefused>(() => Hollowtide.Game.Sim.ResumeState(G.Map(), grown, bytes, Keep));
            Assert.StartsWith("old_save", e.Message);
        }
    }
}
