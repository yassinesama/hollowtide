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

        // 26 Nov, FTT-266: the start menu lists maps from the map files' own words, so a new file needs no code.
        [Fact]
        public void A_map_row_carries_its_menu_line_whether_it_shows_and_where()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "test-flat-arena.json")));
            foreach (var word in new[] { "menuLine", "menu", "menuOrder" }) j.Remove(word);   // FTT-266 gave this map its own words: a map that writes none
            var plain = MapRow.Of(MapData.FromJson(j.ToString(), "maps/test-menu-plain"));
            Assert.True(plain.InMenu);
            Assert.Null(plain.MenuLine);
            Assert.Equal(100f, plain.MenuOrder);
            j["menuLine"] = "A new map with its own words.";
            j["menu"] = false;
            j["menuOrder"] = 3;
            var shown = MapRow.Of(MapData.FromJson(j.ToString(), "maps/test-menu"));
            Assert.Equal("A new map with its own words.", shown.MenuLine);
            Assert.False(shown.InMenu);
            Assert.Equal(3f, shown.MenuOrder);
        }

        // 26 Nov, FTT-251: his game showed a belt card with no Upgrade because the belt row came out of the catalog with no steps.
        [Fact]
        public void The_belt_row_carries_its_ladder_with_each_step_s_price()
        {
            var files = Files();
            var b = JObject.Parse(files["buildings"]);
            b["belt"]["tiers"] = JArray.Parse("[{\"name\": \"Plank\", \"price\": {\"plank\": 0.25}, \"hp\": 60, \"burnScale\": 0.5}]");
            files["buildings"] = b.ToString();
            var row = Catalog.From(files).Building("belt");
            Assert.Single(row.Steps);
            Assert.Equal("Plank", row.Steps[0].Name);
            Assert.Equal(0.25f, row.Steps[0].Price["plank"]);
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
        public void A_monster_carries_its_class_name()
        {
            var files = Files();
            var c = Catalog.From(files);
            var enemies = JObject.Parse(files["enemies"]);
            foreach (var e in c.Enemies) Assert.Equal((string)enemies[e.Id]["class"], e.Class);   // null where the row writes none
            Assert.Equal("swarm", c.Enemy("runner").Class);
        }

        [Fact]
        public void Vs_reaches_the_rows_and_feeds_as_the_rules_read_it()
        {
            var files = Files();
            var c = Catalog.From(files);
            var buildings = JObject.Parse(files["buildings"]);

            var arrow = c.Building("arrow_tower");
            // the row's own numbers, whatever they are today (23 Nov: armour went from 0.25 to whole on the live content)
            var row = (JObject)buildings["arrow_tower"];
            float rowArmoured = row["vs"]?["armoured"] != null ? (float)row["vs"]["armoured"] : 1f;
            Assert.Equal(rowArmoured, arrow.Vs["armoured"]);
            Assert.Equal(1f, arrow.Vs["giant"]);                                         // a class the row does not list: 1
            Assert.Equal(c.Tables.EnemyClasses.Count, arrow.Vs.Count);                   // every class listed
            var ironVs = row["feeds"]?["iron_arrow"]?["vs"]?["armoured"];
            Assert.Equal(ironVs != null ? (float)ironVs : rowArmoured, arrow.Feeds.Find(f => f.Item == "iron_arrow").Vs["armoured"]);   // the feed's own
            Assert.Equal(rowArmoured, arrow.Feeds.Find(f => f.Item == "arrow").Vs["armoured"]);       // else the tower's

            Assert.Equal(0.5f, c.Building("stake_trap").Vs["giant"]);                    // a trap's, from its shot

            foreach (var b in c.Buildings)
                if (!b.IsWall && !(((JObject)buildings[b.Id])["vs"] is JObject))
                {
                    Assert.Null(b.Vs);
                    foreach (var f in b.Feeds) Assert.Equal(((JObject)buildings[b.Id]["feeds"][f.Item])["vs"] is JObject, f.Vs != null);
                }
        }

        [Fact]
        public void Placement_is_kept_as_written_belt_rows_too()
        {
            var files = Files();
            var c = Catalog.From(files);
            Assert.Equal("water", c.Building("belt_water").Placement);
            Assert.Null(c.Building("arrow_tower").Placement);

            var buildings = JObject.Parse(files["buildings"]);
            ((JObject)buildings["arrow_tower"])["placement"] = "shore";
            files["buildings"] = buildings.ToString();
            var shore = Catalog.From(files).Building("arrow_tower");
            Assert.Equal("shore", shore.Placement);
            Assert.True(shore.Kind.ShorePlacement);                                      // the same word the rules read
        }

        [Fact]
        public void A_monsters_words_come_through_as_written()
        {
            var files = Files();
            var c = Catalog.From(files);
            var enemies = JObject.Parse(files["enemies"]);
            foreach (var e in c.Enemies)
            {
                var row = (JObject)enemies[e.Id];
                Assert.Equal((string)row["plural"], e.Plural);
                Assert.Equal((string)row["colour"], e.Colour);
                Assert.Equal((string)row["counter"], e.CounterLine);
                Assert.Equal((string)row["beats"], e.Beats);
                Assert.Equal((string)row["specialName"], e.SpecialName);
            }
            Assert.Equal("Skull throw", c.Enemy("bone_clogger").SpecialName);
        }

        [Fact]
        public void A_buildings_counter_and_passives_come_through_walls_too()
        {
            var files = Files();
            var c = Catalog.From(files);
            var tesla = c.Building("tesla_tower");
            Assert.StartsWith("Lightning for flyers", tesla.CounterLine);
            Assert.Equal(new[] { ("Enemies/bat", "Hits flyers"), ("Enemies/shield_husk", "Lightning ignores shield domes") }, tesla.Passives);
            Assert.Equal(4, c.Building("reinforced").Passives.Count);                  // a wall row
            Assert.Empty(c.Building("belt_water").Passives);                           // none written: empty
            Assert.Null(c.Building("belt_water").CounterLine);

            var buildings = JObject.Parse(files["buildings"]);
            ((JArray)buildings["arrow_tower"]["passives"]).Add(JObject.Parse("{\"icon\": \"Enemies/bat\", \"line\": \"\"}"));
            files["buildings"] = buildings.ToString();
            Assert.Single(Catalog.From(files).Building("arrow_tower").Passives);      // an empty line is skipped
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
