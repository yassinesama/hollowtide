#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-353 (his yes on FTT-344: numbers of enemies, buildings and waves changed online with no new build). Catalog.LayLive says whether a
    /// live rows file may be laid over the built-in content and gives the content to use: all or nothing, never a throw. Catalog.LiveAddress
    /// is content/live.json's address, null when off.
    /// </summary>
    public class LiveRowsTests
    {
        readonly ITestOutputHelper output;
        public LiveRowsTests(ITestOutputHelper o) { output = o; }

        /// <summary>The frozen content as the bridge's ContentSource.LoadAll gives it: name to text, maps as maps/&lt;name&gt;.</summary>
        static Dictionary<string, string> BuiltIn()
        {
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[Path.GetFileNameWithoutExtension(path)] = File.ReadAllText(path);
            foreach (var path in Directory.GetFiles(Path.Combine(Fixtures.ContentDir, "maps"), "*.json"))
                if (!path.EndsWith("-design.json")) files["maps/" + Path.GetFileNameWithoutExtension(path)] = File.ReadAllText(path);
            return files;
        }

        static JObject Live(JObject? files = null, JObject? mapWaves = null) => new JObject
        {
            ["version"] = 1, ["rules_tree"] = SimBuild.RulesTree, ["content_commit"] = "0a1b2c3d", ["content_tree"] = "0123456789ab", ["made"] = "2026-11-27T16:00:00Z",
            ["files"] = files ?? new JObject(), ["map_waves"] = mapWaves ?? new JObject(),
        };

        static string RunnerHp(Dictionary<string, string> builtIn, float hp)
        {
            var enemies = JObject.Parse(builtIn["enemies"]);
            enemies["runner"]!["hp"] = hp;
            return enemies.ToString();
        }

        static string WithoutNightCap(Dictionary<string, string> builtIn)
        {
            var limits = JObject.Parse(builtIn["limits"]);
            limits.Remove("nightCapSeconds");
            return limits.ToString();
        }

        public static IEnumerable<object[]> Refusals() => new[]
        {
            new object[] { "does not parse" },
            new object[] { "wrong version" },
            new object[] { "other rules" },
            new object[] { "unknown file" },
            new object[] { "the name live" },
            new object[] { "unknown map" },
            new object[] { "a file that does not parse" },
            new object[] { "the loader refuses" },
        };

        static string LiveFor(string why, Dictionary<string, string> b) => why switch
        {
            "does not parse" => "{\"version\": 1, \"files\": ",
            "wrong version" => Live().Also(j => j["version"] = 2).ToString(),
            "other rules" => Live().Also(j => j["rules_tree"] = "ffffffffffff").ToString(),
            "unknown file" => Live(new JObject { ["dragons"] = "{}" }).ToString(),
            "the name live" => Live(new JObject { ["live"] = "{\"address\": \"https://elsewhere\"}" }).ToString(),
            "unknown map" => Live(null, new JObject { ["maps/atlantis"] = new JObject() }).ToString(),
            "a file that does not parse" => Live(new JObject { ["enemies"] = "{\"runner\": " }).ToString(),
            _ => Live(new JObject { ["enemies"] = RunnerHp(b, 777), ["limits"] = WithoutNightCap(b) }).ToString(),
        };

        [Theory]
        [MemberData(nameof(Refusals))]
        public void A_refused_live_file_gives_back_exactly_the_built_in_files(string why)
        {
            var b = BuiltIn();
            string? refused = Catalog.LayLive(b, LiveFor(why, b), SimBuild.RulesTree, out var files, out var stamp);
            output.WriteLine($"{why}: {refused ?? "accepted"}");
            Assert.NotNull(refused);
            Assert.Equal(b.Count, files.Count);
            foreach (var kv in b) Assert.Equal(kv.Value, files[kv.Key]);
            Assert.Equal(("", "", ""), stamp);
        }

        [Fact]
        public void A_good_file_with_one_enemy_number_changed_gives_a_loaded_game_with_that_number()
        {
            var b = BuiltIn();
            string? refused = Catalog.LayLive(b, Live(new JObject { ["enemies"] = RunnerHp(b, 777) }).ToString(), SimBuild.RulesTree, out var files, out var stamp);
            Assert.Null(refused);
            Assert.Equal(("0a1b2c3d", "0123456789ab", "2026-11-27T16:00:00Z"), stamp);
            var own = ContentSet.FileNames.Where(files.ContainsKey).ToDictionary(n => n, n => files[n]);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(files["maps/abbey"], "maps/abbey"), ContentSet.FromJson(own), 1, TestGame.Options());
            var t = sim.Content.Tables;
            Assert.Equal(777f, t.Enemies[t.FindEnemy("runner")].Hp);
            foreach (var kv in b) if (kv.Key != "enemies") Assert.Equal(kv.Value, files[kv.Key]);   // nothing else moved
        }

        [Fact]
        public void A_map_waves_entry_changes_night_1_of_that_map_and_leaves_its_ground_equal()
        {
            var b = BuiltIn();
            var waves = (JObject)JObject.Parse(b["maps/abbey"])["waves"]!.DeepClone();
            int was = (int)waves["nights"]![0]!["byRift"]!["rift_b"]![0]!["count"]!;
            waves["nights"]![0]!["byRift"]!["rift_b"]![0]!["count"] = 7;
            string? refused = Catalog.LayLive(b, Live(null, new JObject { ["maps/abbey"] = waves }).ToString(), SimBuild.RulesTree, out var files, out _);
            Assert.Null(refused);
            var night1 = JObject.Parse(MapWaves.NightRow(files["maps/abbey"], 1)!);
            output.WriteLine($"night 1's first group on rift_b: {was} before, {night1["byRift"]!["rift_b"]![0]!["count"]} live");
            Assert.Equal(7, (int)night1["byRift"]!["rift_b"]![0]!["count"]!);
            var before = JObject.Parse(b["maps/abbey"]); var after = JObject.Parse(files["maps/abbey"]);
            before.Remove("waves"); after.Remove("waves");
            Assert.True(JToken.DeepEquals(before, after), "the map's ground, start and nodes are the built-in ones");
            Assert.Equal(b["maps/valley"], files["maps/valley"]);
        }

        // 1 Dec (his words, the two rifts: "the output to be double but still need 4 trees to be infinite during summer ... tweak some numbers
        // without triggering a rebuild"): a live "map_nodes" entry gives that map its own tree numbers; the other maps keep nodes.json's.
        [Fact]
        public void A_map_nodes_entry_makes_that_maps_trees_cut_and_grow_back_twice_as_fast()
        {
            var b = BuiltIn();
            var woods = JObject.Parse(b["nodes"])["woods"]!;
            float sec = (float)woods["secondsPerItem"]!, grow = (float)woods["regrowPerSecond"]!;
            var own = new JObject { ["woods"] = new JObject { ["secondsPerItem"] = sec / 2, ["regrowPerSecond"] = grow * 2 } };
            var live = Live();
            live["map_nodes"] = new JObject { ["maps/abbey"] = own };
            string? refused = Catalog.LayLive(b, live.ToString(), SimBuild.RulesTree, out var files, out _);
            Assert.Null(refused);
            var set = ContentSet.FromJson(ContentSet.FileNames.Where(files.ContainsKey).ToDictionary(n => n, n => files[n]));
            (float sec, float grow) Tree(string map)
            {
                var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(files[map], map), set, 1, TestGame.Options());
                int k = sim.Content.Tables.NodeKinds.Find("woods");
                for (int s = 0; s < sim.World.Nodes.High; s++)
                    if (sim.World.Nodes.IsAlive(s) && sim.World.Nodes.items[s].Kind == k) return (sim.World.Nodes.items[s].SecondsPerItem, sim.World.Nodes.items[s].RegrowPerSecond);
                return (0, 0);
            }
            var abbey = Tree("maps/abbey");
            output.WriteLine($"nodes.json woods: {sec} s a wood, {grow} a second back; the abbey live: {abbey.sec} s, {abbey.grow}");
            Assert.Equal(sec / 2, abbey.sec, 3);
            Assert.Equal(grow * 2, abbey.grow, 3);
            Assert.Equal((sec, grow), Tree("maps/valley"));   // another map keeps nodes.json's
        }

        [Fact]
        public void The_same_call_twice_gives_the_same_answer()
        {
            var b = BuiltIn();
            var live = Live(new JObject { ["enemies"] = RunnerHp(b, 555) }).ToString();
            var r1 = Catalog.LayLive(b, live, SimBuild.RulesTree, out var f1, out var s1);
            var r2 = Catalog.LayLive(b, live, SimBuild.RulesTree, out var f2, out var s2);
            Assert.Equal(r1, r2);
            Assert.Equal(s1, s2);
            Assert.Equal(f1.OrderBy(kv => kv.Key), f2.OrderBy(kv => kv.Key));
        }

        [Fact]
        public void The_live_address_is_one_typed_value_of_the_catalog_null_when_empty_or_missing()
        {
            var b = BuiltIn();
            b.Remove(Catalog.LiveFile);
            Assert.Null(Catalog.From(b).LiveAddress);
            b[Catalog.LiveFile] = "{\"address\": \"\"}";
            Assert.Null(Catalog.From(b).LiveAddress);
            b[Catalog.LiveFile] = "{\"address\": \"https://example.org/live.json\"}";
            Assert.Equal("https://example.org/live.json", Catalog.From(b).LiveAddress);
        }

        /// <summary>FTT-426 (his blue screen at start): content whose every file parses but whose menu map names a building the content does not
        /// have is refused by the new game loader, with the reason; the same content without it loads.</summary>
        [Fact]
        public void Content_whose_menu_map_names_a_missing_building_is_refused_and_the_same_content_without_it_loads()
        {
            var b = BuiltIn();
            Assert.Null(Catalog.LoadsLikeANewGame(b));
            var c = Catalog.From(b);
            var id = c.MapIds.First(m => c.Map(m)?.InMenu == true);
            var map = JObject.Parse(b["maps/" + id]);
            if (!(map["prebuilt"] is JObject pre)) map["prebuilt"] = pre = new JObject();
            if (!(pre["buildings"] is JArray list)) pre["buildings"] = list = new JArray();
            list.Add(new JObject { ["kind"] = "no_such_building", ["pos"] = new JArray(0.0, 0.0), ["rotation"] = 0 });
            b["maps/" + id] = map.ToString();
            var refused = Catalog.LoadsLikeANewGame(b);
            output.WriteLine($"{id}: {refused}");
            Assert.NotNull(refused);
        }
    }

    static class JObjectAlso
    {
        public static JObject Also(this JObject j, System.Action<JObject> change) { change(j); return j; }
    }
}
