using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Hollowtide.UI.Check
{
    // The repo's live content read once through the rules' one reading (Catalog.From), as the bridge reads it: the rules' files plus
    // words.json and bar.json. One home for every screen test that needs content's own words, letters or groups.
    static class RepoContent
    {
        static Hollowtide.Game.Catalog catalog;

        public static Hollowtide.Game.Catalog Catalog()
        {
            if (catalog != null) return catalog;
            var d = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "words.json"))) d = d.Parent;
            var files = new Dictionary<string, string>();
            foreach (var name in Hollowtide.Game.ContentSet.FileNames.Append("words").Append("bar"))
            {
                var path = Path.Combine(d.FullName, "content", name + ".json");
                if (File.Exists(path)) files[name] = File.ReadAllText(path);
            }
            return catalog = Hollowtide.Game.Catalog.From(files);
        }
    }
}
