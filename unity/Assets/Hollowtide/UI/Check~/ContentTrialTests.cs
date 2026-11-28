using System.Collections.Generic;
using System.IO;
using Hollowtide.Bridge;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-426 (28 Nov, his blue screen at start): a build reads his repo content over its baked copy; when the rules cannot build a game
    // from the result (each file parsed, the set did not load), the build keeps its whole baked set and says why (ContentSource.Pick).
    public class ContentTrialTests
    {
        // The baked set of these checks: the repo's content, maps included, as a build holds it ("maps/abbey"). Not the frozen copy of
        // the rules tests: the commit gate tests the screens in a copy that holds content/ and no sim-tests/.
        static Dictionary<string, string> Baked()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "content", "enemies.json"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var root = Path.Combine(dir.FullName, "content");
            var all = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                if (f.EndsWith("-design.json")) continue;
                var key = Path.GetRelativePath(root, f).Replace('\\', '/');
                all[key.Substring(0, key.Length - ".json".Length)] = File.ReadAllText(f);
            }
            Assert.Contains("buildings", all.Keys);
            return all;
        }

        static Dictionary<string, string> With(Dictionary<string, string> baked, string key, string text)
            => new Dictionary<string, string>(baked) { [key] = text };

        [Fact]
        public void The_content_of_the_repo_builds()
        {
            Assert.Null(ContentSource.Refused(Baked()));
        }

        [Fact]
        public void A_repo_set_the_rules_take_is_used()
        {
            var baked = Baked();
            var repo = new Dictionary<string, string>(baked);
            var picked = ContentSource.Pick(baked, repo, out var reason);
            Assert.Null(reason); Assert.Same(repo, picked);
        }

        [Fact]
        public void A_table_that_parses_but_the_rules_refuse_keeps_the_whole_baked_set()
        {
            var baked = Baked();
            var picked = ContentSource.Pick(baked, With(baked, "items", "[]"), out var reason);
            Assert.Same(baked, picked);
            Assert.NotNull(reason);
        }

        // trial-design-file (28 Nov, his game ignored all his content): the build carries maps/abbey-waves-design (the waves page's sheet, not a
        // map) and the trial read it as a map, threw, and refused the whole folder. The trial starts only what a new game starts: the menu's maps.
        [Fact]
        public void A_design_file_beside_the_maps_is_taken_with_the_rest()
        {
            var baked = Baked();
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "content", "enemies.json"))) dir = dir.Parent;
            var design = Path.Combine(dir.FullName, "content", "maps", "abbey-waves-design.json");
            Assert.True(File.Exists(design), design);
            baked["maps/abbey-waves-design"] = File.ReadAllText(design);
            var repo = new Dictionary<string, string>(baked);
            var picked = ContentSource.Pick(baked, repo, out var reason);
            Assert.Null(reason); Assert.Same(repo, picked);
        }

        // A map the menu offers (Catalog.Offered: the maps a new game can start on).
        static string MenuMap(Dictionary<string, string> content)
        {
            var c = Hollowtide.Game.Catalog.From(content);
            foreach (var id in c.MapIds) if (Hollowtide.Game.Catalog.Offered(c.Map(id))) return "maps/" + id;
            return null;
        }

        [Fact]
        public void A_map_the_rules_refuse_keeps_the_whole_baked_set_and_names_the_map()
        {
            var baked = Baked();
            string map = MenuMap(baked);
            Assert.NotNull(map);
            var picked = ContentSource.Pick(baked, With(baked, map, "[]"), out var reason);
            Assert.Same(baked, picked);
            Assert.NotNull(reason);
        }

        // Codex on FTT-426: every file parses and every map reads, but a menu map names a building the content does not have, so a new
        // game cannot start on it. The trial starts a game the way a new game does (Catalog.LoadsLikeANewGame), so it is refused.
        [Fact]
        public void A_menu_map_naming_a_missing_building_keeps_the_whole_baked_set()
        {
            var baked = Baked();
            string map = MenuMap(baked);
            Assert.NotNull(map);
            var j = Newtonsoft.Json.Linq.JObject.Parse(baked[map]);
            if (!(j["prebuilt"] is Newtonsoft.Json.Linq.JObject pre)) j["prebuilt"] = pre = new Newtonsoft.Json.Linq.JObject();
            if (!(pre["buildings"] is Newtonsoft.Json.Linq.JArray list)) pre["buildings"] = list = new Newtonsoft.Json.Linq.JArray();
            list.Add(new Newtonsoft.Json.Linq.JObject { ["kind"] = "no_such_building", ["pos"] = new Newtonsoft.Json.Linq.JArray(0.0, 0.0), ["rotation"] = 0 });
            var picked = ContentSource.Pick(baked, With(baked, map, j.ToString()), out var reason);
            Assert.Same(baked, picked);
            Assert.NotNull(reason);
            Assert.Contains("no_such_building", reason);
        }
    }
}
