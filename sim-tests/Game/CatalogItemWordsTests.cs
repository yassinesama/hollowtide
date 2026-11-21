using System.Collections.Generic;
using System.IO;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>21 Nov, for the screens: an item's shown name and plural come from the catalog, so no screen reads items.json itself.</summary>
    public class CatalogItemWordsTests
    {
        static Dictionary<string, string> Files()
        {
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[Path.GetFileNameWithoutExtension(path)] = File.ReadAllText(path);
            return files;
        }

        [Fact]
        public void Every_item_row_carries_its_name_and_plural_as_written()
        {
            var files = Files();
            var c = Catalog.From(files);
            var items = JObject.Parse(files["items"]);
            Assert.NotEmpty(c.Items);
            foreach (var row in c.Items)
            {
                var written = (JObject)items[row.Id];
                Assert.Equal((string)written["name"], row.Name);
                Assert.Equal((string)written["plural"], row.Plural);
            }
            Assert.Equal("planks", c.Item("plank").Plural);   // a plural that differs from the name
        }

        [Fact]
        public void A_row_that_writes_no_name_gives_null()
        {
            var files = Files();
            var items = JObject.Parse(files["items"]);
            var wood = (JObject)items["wood"];
            wood.Remove("name"); wood.Remove("plural");
            files["items"] = items.ToString();
            var row = Catalog.From(files).Item("wood");
            Assert.Null(row.Name);
            Assert.Null(row.Plural);
        }

        [Fact]
        public void The_words_file_is_kept_section_by_section_string_lines_only()
        {
            var files = Files();
            var c = Catalog.From(files);
            var words = JObject.Parse(files["words"]);
            var objects = new List<string>();
            foreach (var p in words.Properties()) if (p.Value is JObject) objects.Add(p.Name);
            Assert.Equal(objects, c.WordSections);                     // every object section, in file order
            foreach (var section in objects)
                foreach (var p in ((JObject)words[section]).Properties())
                    if (p.Value.Type == JTokenType.String) Assert.Equal((string)p.Value, c.Word(section, p.Name));
            Assert.Equal((string)words["game"]["title"], c.Words["game"]["title"]);
            Assert.False(c.Words["moons"].ContainsKey("fullMoon"));   // an object value is not a line
            Assert.Null(c.Word("game", "nothing"));
            Assert.Null(c.Word("nothing", "title"));
        }

        [Fact]
        public void No_words_file_gives_no_words()
        {
            var files = Files();
            files.Remove("words");
            var c = Catalog.From(files);
            Assert.Empty(c.Words);
            Assert.Null(c.HeroAuraWhat);
        }
    }
}
