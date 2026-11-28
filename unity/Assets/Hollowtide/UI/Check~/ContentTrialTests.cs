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
            Assert.Same(repo, ContentSource.Pick(baked, repo, out var reason));
            Assert.Null(reason);
        }

        [Fact]
        public void A_table_that_parses_but_the_rules_refuse_keeps_the_whole_baked_set()
        {
            var baked = Baked();
            var picked = ContentSource.Pick(baked, With(baked, "items", "[]"), out var reason);
            Assert.Same(baked, picked);
            Assert.NotNull(reason);
            Assert.Contains("the tables", reason);
        }

        [Fact]
        public void A_map_the_rules_refuse_keeps_the_whole_baked_set_and_names_the_map()
        {
            var baked = Baked();
            string map = null;
            foreach (var k in baked.Keys) if (k.StartsWith("maps/")) { map = k; break; }
            Assert.NotNull(map);
            var picked = ContentSource.Pick(baked, With(baked, map, "[]"), out var reason);
            Assert.Same(baked, picked);
            Assert.Contains(map, reason);
        }
    }
}
