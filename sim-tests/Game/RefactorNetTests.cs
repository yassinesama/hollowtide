using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, shift-audit, the safety net before the refactor (docs/code-audit.md). These tests pin what the code does TODAY on a frozen copy of
    /// the content (sim-tests/fixtures/content-freeze, written by docs/tools/architecture/freeze_content.py), as golden text files in
    /// sim-tests/fixtures/refactor-net. A refactor that moves code without changing behaviour leaves every golden file as it is. A golden file
    /// that changes is a behaviour change: either a mistake, or meant, and then the file is written again on purpose (HT_NET_WRITE=1) and its
    /// diff is read in the commit.
    /// </summary>
    static class Net
    {
        public static string FreezeDir => Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "content-freeze");
        public static string GoldenDir => Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "refactor-net");

        public static ContentSet Content() => ContentSet.FromDirectory(FreezeDir);

        public static Dictionary<string, string> Files()
        {
            var files = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles(FreezeDir, "*.json")) files[Path.GetFileName(f)] = File.ReadAllText(f);
            return files;
        }

        public static string[] MapFiles() => Directory.GetFiles(Path.Combine(FreezeDir, "maps"), "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();

        /// <summary>Compares with the golden file of this name; writes it when it does not exist yet or when HT_NET_WRITE=1.</summary>
        public static void Golden(string name, string text, ITestOutputHelper output)
        {
            string path = Path.Combine(GoldenDir, name);
            text = text.Replace("\r\n", "\n");
            if (!File.Exists(path) || Environment.GetEnvironmentVariable("HT_NET_WRITE") == "1")
            {
                Directory.CreateDirectory(GoldenDir);
                File.WriteAllText(path, text);
                output.WriteLine("golden written: " + name + ", " + text.Split('\n').Length + " lines");
                return;
            }
            string was = File.ReadAllText(path).Replace("\r\n", "\n");
            if (was == text) return;
            var a = was.Split('\n'); var b = text.Split('\n');
            var diff = new List<string>();
            for (int i = 0; i < Math.Max(a.Length, b.Length) && diff.Count < 12; i++)
            {
                string x = i < a.Length ? a[i] : "(no line)", y = i < b.Length ? b[i] : "(no line)";
                if (x != y) diff.Add($"line {i + 1}\n   was: {x}\n   now: {y}");
            }
            Assert.Fail($"{name} changed ({a.Length} lines before, {b.Length} now). First differences:\n" + string.Join("\n", diff));
        }

        /// <summary>An event's name, not its number: a golden file must read "Died 12", and survive a renumbering only if the names hold.</summary>
        public static string EventName(object type) => Enum.GetName(typeof(EventType), Convert.ToInt32(type)) ?? ("number " + Convert.ToInt32(type));

        public static ulong Fnv(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
            return h;
        }

        static string Scalar(object v)
        {
            switch (v)
            {
                case null: return "null";
                case float f: return f.ToString("R", CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case string s: return "\"" + s.Replace("\n", "\\n") + "\"";
                case IFormattable fm: return fm.ToString(null, CultureInfo.InvariantCulture);
                default: return v.ToString();
            }
        }

        static bool IsScalar(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal);

        /// <summary>
        /// Every public field of an object as "path = value" lines, in a fixed order: lists by position, dictionaries by key. An array of plain
        /// values longer than hashOver is one line (its length and a hash), so a big table stays readable and still pins every value.
        /// </summary>
        public static string Dump(object root, int hashOver = 64)
        {
            var sb = new StringBuilder();
            Walk(root, "", sb, new List<object>(), hashOver, 0);
            return sb.ToString();
        }

        static void Walk(object v, string path, StringBuilder sb, List<object> stack, int hashOver, int depth)
        {
            if (v == null) { sb.Append(path).Append(" = null\n"); return; }
            var t = v.GetType();
            if (IsScalar(t)) { sb.Append(path).Append(" = ").Append(Scalar(v)).Append('\n'); return; }
            if (v is JToken tok) { sb.Append(path).Append(" = json ").Append(Fnv(tok.ToString(Newtonsoft.Json.Formatting.None))).Append('\n'); return; }
            if (v is Delegate) return;
            if (depth > 9) { sb.Append(path).Append(" = (deeper)\n"); return; }
            if (!t.IsValueType)
            {
                foreach (var s in stack) if (ReferenceEquals(s, v)) { sb.Append(path).Append(" = (itself)\n"); return; }
                stack.Add(v);
            }
            try
            {
                if (v is IDictionary dict)
                {
                    var keys = new List<(string k, object val)>();
                    foreach (DictionaryEntry e in dict) keys.Add((Scalar(e.Key), e.Value));
                    sb.Append(path).Append(".count = ").Append(keys.Count).Append('\n');
                    foreach (var (k, val) in keys.OrderBy(x => x.k, StringComparer.Ordinal)) Walk(val, path + "[" + k + "]", sb, stack, hashOver, depth + 1);
                    return;
                }
                if (v is IEnumerable seq)
                {
                    var items = seq.Cast<object>().ToList();
                    var et = t.IsArray ? t.GetElementType() : (t.IsGenericType ? t.GetGenericArguments()[0] : typeof(object));
                    if (IsScalar(et) && items.Count > hashOver)
                    {
                        var all = new StringBuilder();
                        foreach (var it in items) all.Append(Scalar(it)).Append(',');
                        sb.Append(path).Append(" = ").Append(items.Count).Append(" values, hash ").Append(Fnv(all.ToString())).Append('\n');
                        return;
                    }
                    sb.Append(path).Append(".count = ").Append(items.Count).Append('\n');
                    for (int i = 0; i < items.Count; i++) Walk(items[i], path + "[" + i + "]", sb, stack, hashOver, depth + 1);
                    return;
                }
                var fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
                if (fields.Length == 0)
                {
                    // A table of names (NameTable): no public field, a Count and a name per number.
                    var count = t.GetProperty("Count", typeof(int));
                    var item = t.GetProperty("Item", new[] { typeof(int) });
                    if (count != null && item != null)
                    {
                        int n = (int)count.GetValue(v);
                        sb.Append(path).Append(".count = ").Append(n).Append('\n');
                        for (int i = 0; i < n; i++) Walk(item.GetValue(v, new object[] { i }), path + "[" + i + "]", sb, stack, hashOver, depth + 1);
                        return;
                    }
                    sb.Append(path).Append(" = (").Append(t.Name).Append(")\n");
                    return;
                }
                foreach (var f in fields) Walk(f.GetValue(v), path.Length == 0 ? f.Name : path + "." + f.Name, sb, stack, hashOver, depth + 1);
            }
            finally
            {
                if (!t.IsValueType) stack.RemoveAt(stack.Count - 1);
            }
        }

        static readonly SimOptions keep = TestGame.Options(so => so.FireCannotGoOut = true);
        public static SimOptions Keep => TestGame.Options(so => so.FireCannotGoOut = keep.FireCannotGoOut);

        /// <summary>A game the bot played on a frozen map: most of a day, then a forced night with the wave out. Every event it gave is kept.</summary>
        public static (Hollowtide.Game.Sim sim, List<SimEvent> events, MapData map, string mapText) Played(string mapName, ulong seed)
        {
            string file = Path.Combine(FreezeDir, "maps", mapName + ".json");
            var map = MapData.FromFile(file);
            var sim = Hollowtide.Game.Sim.Create(map, Content(), seed, Keep);
            var bot = new Bot(sim);
            var events = new List<SimEvent>();
            for (int i = 0; i < 20 * 100; i++) { bot.Step(); events.AddRange(sim.Tick().ToArray()); }
            sim.Apply(new DebugSetPhase("Night"));
            for (int i = 0; i < 20 * 30; i++) { bot.Step(); events.AddRange(sim.Tick().ToArray()); }
            return (sim, events, map, File.ReadAllText(file));
        }
    }

    [Trait("Suite", "Regression")]
    public class RefactorNetContentTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetContentTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void The_frozen_content_is_there_and_says_which_commit_it_is()
        {
            Assert.True(File.Exists(Path.Combine(Net.FreezeDir, "FROZEN_FROM")), "run docs/tools/architecture/freeze_content.py");
            Assert.True(Net.MapFiles().Length >= 12, "maps frozen: " + Net.MapFiles().Length);   // 14 since the eight retired maps left the freeze (20 Nov)
        }

        /// <summary>The loader's whole result, rows turned into typed tables: every number of every kind. One content reader must give the same.</summary>
        [Theory]
        [InlineData(3, "desktop")]
        [InlineData(0, "desktop")]
        [InlineData(3, "web")]
        public void The_typed_tables_built_from_the_rows_stay_the_same(int maxRing, string profile)
        {
            var gc = GameContent.Build(Net.Content(), maxRing, profile);
            Net.Golden($"tables-ring{maxRing}-{profile}.txt", Net.Dump(gc), output);
        }

        /// <summary>One file per table, so a diff names the kind: enemies, buildings, shots, units, walls, traps.</summary>
        [Fact]
        public void Each_kind_table_stays_the_same()
        {
            var t = GameContent.Build(Net.Content()).Tables;
            foreach (var f in typeof(Tables).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal))
                Net.Golden("table-" + f.Name + ".txt", Net.Dump(f.GetValue(t)), output);
        }

        /// <summary>Every row of every kind table is read: a kind in the JSON that the typed table does not hold would be a silent drop.</summary>
        [Fact]
        public void Every_enemy_building_unit_and_item_row_reaches_its_typed_table()
        {
            var c = Net.Content();
            var t = GameContent.Build(c).Tables;
            var lines = new List<string>();
            foreach (var p in c.Enemies.Properties().Where(p => p.Value is JObject && !p.Name.StartsWith("_")))
                lines.Add($"enemy {p.Name}: {(t.Enemies.Any(e => e.Name == p.Name) ? "typed" : "NOT typed")}");
            foreach (var p in c.Buildings.Properties().Where(p => p.Value is JObject && !p.Name.StartsWith("_") && p.Name != "walls"))
                lines.Add($"building {p.Name}: {(t.FindBuilding(p.Name) >= 0 ? "typed" : "NOT typed")}");
            foreach (var p in c.Units.Properties().Where(p => p.Value is JObject && !p.Name.StartsWith("_")))
                lines.Add($"unit {p.Name}: {(t.Units.Any(u => u.Name == p.Name) ? "typed" : "NOT typed")}");
            foreach (var p in c.Items.Properties().Where(p => p.Value is JObject && !p.Name.StartsWith("_")))
                lines.Add($"item {p.Name}: {(t.Items.Find(p.Name) >= 0 ? "typed" : "NOT typed")}");
            Net.Golden("rows-typed.txt", string.Join("\n", lines) + "\n", output);
        }
    }

    [Trait("Suite", "Regression")]
    public class RefactorNetMapTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetMapTests(ITestOutputHelper output) { this.output = output; }

        public static IEnumerable<object[]> Maps() => Net.MapFiles().Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

        /// <summary>Each map: what the loader reads from it, whether a game starts on it, and the game's state after ten seconds with nobody playing.</summary>
        [Theory]
        [MemberData(nameof(Maps))]
        public void A_map_loads_and_plays_ten_seconds_the_same(string name)
        {
            string file = Path.Combine(Net.FreezeDir, "maps", name + ".json");
            var sb = new StringBuilder();
            MapData map = null;
            try { map = MapData.FromFile(file); }
            catch (Exception e) { sb.Append("load refused: ").Append(e.GetType().Name).Append('\n'); }
            if (map != null)
            {
                sb.Append("loaded, map hash ").Append(Net.Fnv(Net.Dump(map))).Append('\n');
                try
                {
                    var sim = Hollowtide.Game.Sim.Create(map, Net.Content(), 1, Net.Keep);
                    sb.Append("start hash ").Append(sim.Hash()).Append('\n');
                    var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
                    for (int i = 0; i < 200; i++)
                        foreach (var e in sim.Tick().ToArray()) { string k = Net.EventName(e.Type); counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1; }
                    sb.Append("after 200 ticks hash ").Append(sim.Hash()).Append('\n');
                    foreach (var kv in counts) sb.Append("event ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
                }
                catch (Exception e) { sb.Append("start refused: ").Append(e.GetType().Name).Append('\n'); }
            }
            Net.Golden("map-" + name + ".txt", sb.ToString(), output);
        }

        /// <summary>The map as the loader reads it, field by field, for the maps he plays: a moved or renamed map key shows by name.</summary>
        [Theory]
        [InlineData("abbey")]
        [InlineData("valley")]
        [InlineData("range")]
        [InlineData("first")]
        public void A_played_map_reads_the_same_field_by_field(string name)
        {
            var map = MapData.FromFile(Path.Combine(Net.FreezeDir, "maps", name + ".json"));
            Net.Golden("mapfields-" + name + ".txt", Net.Dump(map), output);
        }

        /// <summary>
        /// The height of the ground (MapView.HeightAt, the one place that works it out): on the maps he plays, each plateau's height, the
        /// heights on a grid of points every 2 m (a dot is the low ground), and a hash of the heights every half metre so a slope that
        /// moved between two printed points shows too.
        /// </summary>
        [Theory]
        [InlineData("abbey")]
        [InlineData("valley")]
        [InlineData("range")]
        [InlineData("mountain-hold")]
        public void The_ground_height_on_a_played_map_stays_the_same(string name)
        {
            string file = Path.Combine(Net.FreezeDir, "maps", name + ".json");
            var map = MapData.FromFile(file);
            var sim = Hollowtide.Game.Sim.Create(map, Net.Content(), 1, Net.Keep);
            var view = new MapView();
            MapFill.Fill(view, sim, map, File.ReadAllText(file));
            var sb = new StringBuilder();
            for (int p = 0; p < view.Plateaus.Count; p++) sb.Append("plateau ").Append(p).Append(" height ").Append(view.PlateauHeight(p).ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            float x0 = view.GridOriginX, y0 = view.GridOriginY, w = view.GridWidth * view.GridCell, h = view.GridHeight * view.GridCell;
            var fine = new StringBuilder();
            for (float y = 0.25f; y < h; y += 0.5f)
                for (float x = 0.25f; x < w; x += 0.5f)
                    fine.Append(view.HeightAt(x0 + x, y0 + y).ToString("0.###", CultureInfo.InvariantCulture)).Append(',');
            sb.Append("every half metre: hash ").Append(Net.Fnv(fine.ToString())).Append('\n');
            sb.Append("off the map: ").Append(view.HeightAt(x0 - 5f, y0 - 5f).ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            for (float y = h - 1f; y > 0; y -= 2f)
            {
                sb.Append("y ").Append((y0 + y).ToString("0.#", CultureInfo.InvariantCulture)).Append(':');
                for (float x = 1f; x < w; x += 2f)
                {
                    float at = view.HeightAt(x0 + x, y0 + y);
                    sb.Append(' ').Append(at == 0f ? "." : at.ToString("0.##", CultureInfo.InvariantCulture));
                }
                sb.Append('\n');
            }
            Net.Golden("height-" + name + ".txt", sb.ToString(), output);
        }

        /// <summary>Save and load on every map that starts: the loaded game is the same game and plays on the same.</summary>
        [Theory]
        [MemberData(nameof(Maps))]
        public void A_game_saved_and_loaded_on_a_map_plays_on_the_same(string name)
        {
            string file = Path.Combine(Net.FreezeDir, "maps", name + ".json");
            Hollowtide.Game.Sim sim;
            try { sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), Net.Content(), 3, Net.Keep); }
            catch (Exception) { output.WriteLine(name + " does not start: pinned as refused by the load test"); return; }
            for (int i = 0; i < 300; i++) sim.Tick();
            var back = Hollowtide.Game.Sim.ResumeState(MapData.FromFile(file), Net.Content(), sim.SaveState(), Net.Keep);
            Assert.Equal(sim.TickCount, back.TickCount);
            Assert.Equal(sim.Hash(), back.Hash());
            for (int i = 0; i < 200; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());
        }
    }

    [Trait("Suite", "Regression")]
    public class RefactorNetPlayedTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetPlayedTests(ITestOutputHelper output) { this.output = output; }

        /// <summary>A bot's game, day then night: how many of each event came out, and the state at the end. The rules, end to end.</summary>
        [Theory]
        [InlineData("first", 7)]
        [InlineData("first", 11)]
        [InlineData("valley", 7)]
        [InlineData("abbey", 7)]
        public void A_bot_game_gives_the_same_events_and_the_same_end(string map, int seed)
        {
            var (sim, events, _, _) = Net.Played(map, (ulong)seed);
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var order = new StringBuilder();
            foreach (var e in events)
            {
                string k = Net.EventName(e.Type);
                counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1;
                order.Append(k).Append(';');
            }
            var sb = new StringBuilder();
            sb.Append("end hash ").Append(sim.Hash()).Append('\n');
            sb.Append("events ").Append(events.Count).Append(", order hash ").Append(Net.Fnv(order.ToString())).Append('\n');
            sb.Append("buildings ").Append(sim.State.Buildings.Count).Append(", enemies ").Append(sim.State.Enemies.Count).Append('\n');
            foreach (var kv in counts) sb.Append("event ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
            Net.Golden($"played-{map}-{seed}.txt", sb.ToString(), output);
        }

        /// <summary>What the screen reads after that game, field by field (named, so a field that moved or stopped being filled shows by its name).</summary>
        [Theory]
        [InlineData("first", 7)]
        [InlineData("valley", 7)]
        public void The_picture_for_the_screen_after_a_bot_game_stays_the_same_field_by_field(string mapName, int seed)
        {
            var (sim, _, map, mapText) = Net.Played(mapName, (ulong)seed);
            var snap = new RenderSnapshot(Caps.FromLimits(Net.Files(), false));
            var filler = new SnapshotFiller(sim);
            filler.Fill(snap);
            sim.Tick();
            filler.Fill(snap);
            Net.Golden($"snapshot-{mapName}-{seed}.txt", Net.Dump(snap, hashOver: 0), output);
            var view = new MapView();
            MapFill.Fill(view, sim, map, mapText);
            Net.Golden($"mapview-{mapName}-{seed}.txt", Net.Dump(view, hashOver: 0), output);
        }

        /// <summary>Filling the picture never changes the game.</summary>
        [Fact]
        public void Filling_the_picture_does_not_change_the_game()
        {
            var (sim, _, _, _) = Net.Played("first", 5);
            ulong before = sim.Hash();
            var snap = new RenderSnapshot(Caps.FromLimits(Net.Files(), false));
            new SnapshotFiller(sim).Fill(snap);
            Assert.Equal(before, sim.Hash());
        }
    }

    /// <summary>
    /// The surface the bridge, the screen and the drawing code stand on: the orders that go in, the event and state numbers that come out, the
    /// fields of the picture, the refusal words. The drawing code still compares some events with bare numbers (e.Type == 83), so a number that
    /// moves breaks it silently. Moving code between folders must leave all of this as it is.
    /// </summary>
    [Trait("Suite", "Regression")]
    public class RefactorNetSurfaceTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetSurfaceTests(ITestOutputHelper output) { this.output = output; }

        static readonly Assembly[] Rules = { typeof(World).Assembly, typeof(Hollowtide.Game.Sim).Assembly, typeof(RenderSnapshot).Assembly };

        static string TypeName(Type t)
        {
            if (t.IsArray) return TypeName(t.GetElementType()) + "[]";
            if (!t.IsGenericType) return t.Name;
            return t.Name.Split('`')[0] + "<" + string.Join(", ", t.GetGenericArguments().Select(TypeName)) + ">";
        }

        [Fact]
        public void Every_number_behind_a_name_stays_the_same()
        {
            var sb = new StringBuilder();
            foreach (var t in Rules.SelectMany(a => a.GetTypes()).Where(t => t.IsEnum && (t.IsPublic || t.IsNestedPublic)).OrderBy(t => t.FullName, StringComparer.Ordinal))
                foreach (var n in Enum.GetNames(t))
                    sb.Append(t.FullName).Append('.').Append(n).Append(" = ").Append(Convert.ToInt64(Enum.Parse(t, n))).Append('\n');
            Net.Golden("surface-enums.txt", sb.ToString(), output);
        }

        [Fact]
        public void Every_order_keeps_its_name_and_its_fields()
        {
            var sb = new StringBuilder();
            foreach (var t in typeof(Command).Assembly.GetTypes().Where(t => typeof(Command).IsAssignableFrom(t) && !t.IsAbstract).OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                var ctor = t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
                sb.Append(t.Name).Append('(').Append(ctor == null ? "" : string.Join(", ", ctor.GetParameters().Select(p => TypeName(p.ParameterType) + " " + p.Name))).Append(')');
                var extra = t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(p => p.Name != "EqualityContract" && (ctor == null || ctor.GetParameters().All(q => q.Name != p.Name)))
                    .Select(p => TypeName(p.PropertyType) + " " + p.Name).OrderBy(s => s, StringComparer.Ordinal).ToArray();
                if (extra.Length > 0) sb.Append(" + ").Append(string.Join(", ", extra));
                sb.Append('\n');
            }
            Net.Golden("surface-commands.txt", sb.ToString(), output);
        }

        [Fact]
        public void Every_word_the_rules_hand_out_stays_the_same()
        {
            var sb = new StringBuilder();
            foreach (var t in Rules.SelectMany(a => a.GetTypes()).Where(t => t.IsPublic || t.IsNestedPublic).OrderBy(t => t.FullName, StringComparer.Ordinal))
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(f => f.IsLiteral).OrderBy(f => f.Name, StringComparer.Ordinal))
                    sb.Append(t.FullName).Append('.').Append(f.Name).Append(" = ").Append(Convert.ToString(f.GetRawConstantValue(), CultureInfo.InvariantCulture)).Append('\n');
            Net.Golden("surface-constants.txt", sb.ToString(), output);
        }

        [Theory]
        [InlineData(typeof(RenderSnapshot), "picture")]
        [InlineData(typeof(MapView), "mapview")]
        [InlineData(typeof(State), "state")]
        [InlineData(typeof(SimEvent), "event")]
        [InlineData(typeof(Result), "result")]
        public void The_fields_a_reader_sees_keep_their_names_and_types(Type type, string name)
        {
            var sb = new StringBuilder();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal))
                sb.Append(TypeName(f.FieldType)).Append(' ').Append(f.Name).Append('\n');
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.Name != "EqualityContract").OrderBy(p => p.Name, StringComparer.Ordinal))
                sb.Append(TypeName(p.PropertyType)).Append(' ').Append(p.Name).Append(" (property)\n");
            Net.Golden("surface-fields-" + name + ".txt", sb.ToString(), output);
        }
    }

    /// <summary>
    /// Target B7, the rules' share: an enemy added as DATA ONLY. Every enemy row of the content, copied under a new id into a copy of the
    /// content, loads, is a kind of its own, spawns and lives 10 seconds without an exception. No code names it. (The drawing side's
    /// share is docs/tools/architecture/pack.py roundtrip: the look, the pose table, the icon.)
    /// </summary>
    [Trait("Suite", "Regression")]
    public class RefactorNetNewThingTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetNewThingTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void Any_enemy_row_dropped_in_under_a_new_id_loads_spawns_and_plays_with_no_code_change()
        {
            string dir = Path.Combine(Path.GetTempPath(), "hollowtide-newthing-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            try
            {
                foreach (var f in Directory.GetFiles(Net.FreezeDir, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
                File.Copy(Path.Combine(Net.FreezeDir, "maps", "first.json"), Path.Combine(dir, "maps", "first.json"));
                var enemies = JObject.Parse(File.ReadAllText(Path.Combine(dir, "enemies.json")));
                var added = new List<string>();
                foreach (var p in enemies.Properties().Where(p => p.Value is JObject && !p.Name.StartsWith("_")).ToList())
                {
                    enemies[p.Name + "_copy"] = p.Value.DeepClone();
                    added.Add(p.Name + "_copy");
                }
                File.WriteAllText(Path.Combine(dir, "enemies.json"), enemies.ToString());

                var content = ContentSet.FromDirectory(dir);
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(dir, "maps", "first.json")), content, 1, TestGame.Options(so => so.FireCannotGoOut = true));
                var tables = sim.Content.Tables;
                var wrong = new List<string>();
                var hero = sim.State.Hero.Pos;
                int n = 0;
                foreach (var id in added)
                {
                    if (!tables.Enemies.Any(e => e.Name == id)) { wrong.Add(id + ": not a kind after loading"); continue; }
                    var r = sim.Apply(new DebugSpawnEnemyAt(id, hero + new Vec2(18 + (n % 6) * 3, (n / 6) * 3 - 6), 1, 1f));
                    n++;
                    if (!r.Ok) wrong.Add(id + ": spawn refused, " + r.Reason);
                }
                for (int i = 0; i < 200; i++) sim.Tick();
                output.WriteLine($"{added.Count} rows added as data, {added.Count - wrong.Count} loaded and spawned; {sim.State.Enemies.Count} enemies alive after 10 s");
                Assert.True(added.Count >= 15, "rows copied: " + added.Count);
                Assert.Empty(wrong);
            }
            finally { Directory.Delete(dir, true); }
        }
    }

    /// <summary>
    /// The "did the buildings change" signal the drawing code waits for (RenderSnapshot.BuildingVersion). 19 Nov: a tier change did not move it,
    /// so the tower kept its old model. Every command that changes how a building is drawn must move it.
    /// </summary>
    [Trait("Suite", "Regression")]
    public class RefactorNetSignalTests
    {
        readonly ITestOutputHelper output;
        public RefactorNetSignalTests(ITestOutputHelper output) { this.output = output; }

        static Dictionary<string, string> LiveFiles()
        {
            var files = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[Path.GetFileName(f)] = File.ReadAllText(f);
            return files;
        }

        [Fact]
        public void Placing_upgrading_moving_and_removing_a_tower_each_move_the_buildings_signal()
        {
            var sim = G.Rich();
            var snap = new RenderSnapshot(Caps.FromLimits(LiveFiles(), false));
            var filler = new SnapshotFiller(sim);
            int Version() { sim.Tick(); filler.Fill(snap); return snap.BuildingVersion; }

            var t = sim.Content.Tables;
            var kind = t.Buildings[t.FindBuilding("arrow_tower")];
            var hero = sim.State.Hero.Pos;
            int v = Version();
            Result placed = null; Vec2 at = default;
            for (int i = 0; i < 60 && (placed == null || !placed.Ok); i++)
            {
                at = sim.SnapBuilding(hero + new Vec2(4 + (i % 10) * 3, (i / 10) * 3 - 6), kind.Size);
                placed = sim.Apply(new PlaceBuilding("arrow_tower", at, 0));
            }
            Assert.True(placed.Ok, "no spot took the tower: " + placed.Reason);
            int v1 = Version();
            Assert.NotEqual(v, v1);

            var did = new List<string> { "place" };
            var tier = sim.Apply(new UpgradeBuilding(placed.Id));
            if (tier.Ok) { int n = Version(); Assert.True(n != v1, "a tier up did not move the buildings signal"); v1 = n; did.Add("tier"); }
            else output.WriteLine("tier up refused: " + tier.Reason);

            var stone = sim.Apply(new UpgradeBuilding(placed.Id));
            if (stone.Ok) { int n = Version(); Assert.True(n != v1, "a reinforce did not move the buildings signal"); v1 = n; did.Add("reinforce"); }
            else output.WriteLine("reinforce refused: " + stone.Reason);

            Result moved = null;
            for (int i = 0; i < 60 && (moved == null || !moved.Ok); i++)
                moved = sim.Apply(new MoveBuilding(placed.Id, sim.SnapBuilding(at + new Vec2(6 + (i % 10) * 3, (i / 10) * 3), kind.Size), 0));
            if (moved.Ok) { int n = Version(); Assert.True(n != v1, "a move did not move the buildings signal"); v1 = n; did.Add("move"); }
            else output.WriteLine("move refused: " + moved.Reason);

            var removed = sim.Apply(new Remove(moved.Ok && moved.Id != 0 ? moved.Id : placed.Id));
            if (removed.Ok) { int n = Version(); Assert.True(n != v1, "a removal did not move the buildings signal"); did.Add("remove"); }
            else output.WriteLine("remove refused: " + removed.Reason);

            output.WriteLine("checked: " + string.Join(", ", did));
            Assert.Contains("remove", did);
            Assert.True(did.Count >= 3, "only " + string.Join(", ", did) + " could be tried");
        }
    }
}
