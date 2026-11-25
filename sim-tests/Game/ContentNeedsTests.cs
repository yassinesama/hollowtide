#nullable enable
using System;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 25 Nov (his "every number with one source of truth and also editable dynamically"): the numbers the rules once typed are read from the
    // rows. A row of a kind that needs one and does not write it stops the load, naming the row and the field; a number edited in a row is
    // the one the rules play by.
    public class ContentNeedsTests
    {
        static ContentSet Frozen() => ContentSet.FromDirectory(Fixtures.FrozenContentDir);

        static string LoadError(Action<ContentSet> edit)
        {
            var c = Frozen();
            edit(c);
            return Assert.Throws<ContentException>(() => GameContent.Build(c)).Message;
        }

        static JObject Row(JObject file, string name) => (JObject)file[name]!;
        static JObject Feed(ContentSet c, string tower, string item) => (JObject)Row(c.Buildings, tower)["feeds"]![item]!;

        [Theory]
        [InlineData("feed", "projectileSpeed", "arrow_tower feeds.wood")]
        [InlineData("camp", "fewNodes", "lumber_camp")]
        [InlineData("camp", "outputCap", "lumber_camp")]
        [InlineData("building", "repairShare", "storehouse")]
        [InlineData("hearthfire", "heroHealPerSecond", "hearthfire")]
        [InlineData("chain", "chainRangeTiles", "tesla_tower feeds.copper")]
        [InlineData("rock", "fullUpToFloor", "catapult feeds.stone")]
        [InlineData("limits", "corpseSeconds", "limits.json")]
        [InlineData("limits", "firstDayCamps", "limits.json")]
        [InlineData("waves", "dayTrickleFromShare", "waves.json")]
        [InlineData("hero", "recallSeconds", "hero.json")]
        [InlineData("seasons", "duskSeconds", "seasons.json")]
        [InlineData("wall", "pileMaxRows", "walls.stone")]
        public void A_row_that_does_not_write_a_number_its_kind_needs_stops_the_load_naming_row_and_field(string where, string field, string named)
        {
            string message = LoadError(c =>
            {
                JObject row = where switch
                {
                    "feed" => Feed(c, "arrow_tower", "wood"),
                    "chain" => Feed(c, "tesla_tower", "copper"),
                    "rock" => Feed(c, "catapult", "stone"),
                    "camp" => Row(c.Buildings, "lumber_camp"),
                    "building" => Row(c.Buildings, "storehouse"),
                    "hearthfire" => Row(c.Buildings, "hearthfire"),
                    "wall" => (JObject)Row(c.Buildings, "walls")["stone"]!,
                    "limits" => c.Limits,
                    "waves" => c.Waves,
                    "hero" => c.Hero,
                    _ => c.Seasons,
                };
                Assert.NotNull(row[field]);
                row.Remove(field);
            });
            Assert.Contains(named, message);
            Assert.Contains("\"" + field + "\"", message);
        }

        [Fact]
        public void A_store_smaller_than_one_items_shots_stops_the_load()
        {
            string message = LoadError(c => { var f = Feed(c, "arrow_tower", "wood"); f["storeMax"] = (int)f["shotsPerItem"]! - 1; });
            Assert.Contains("arrow_tower feeds.wood", message);
            Assert.Contains("storeMax", message);
        }

        [Fact]
        public void A_gate_with_other_hit_points_than_its_wall_stops_the_load()
        {
            string message = LoadError(c => { var gate = (JObject)Row(c.Buildings, "walls")["gate_stone"]!; gate["hp"] = (float)gate["hp"]! + 1; });
            Assert.Contains("gate_stone", message);
        }

        [Fact]
        public void The_numbers_the_rules_play_by_are_the_rows_and_an_edit_reaches_them()
        {
            var c = Frozen();
            var g = GameContent.Build(c);
            var t = g.Tables;
            int camp = t.FindBuilding("lumber_camp"), tower = t.FindBuilding("arrow_tower"), wood = t.Items.Find("wood");
            Assert.Equal((int)Row(c.Buildings, "lumber_camp")["fewNodes"]!, t.Buildings[camp].FewNodes);
            Assert.Equal((float)Feed(c, "arrow_tower", "wood")["projectileSpeed"]!, t.Buildings[tower].FeedByItem[wood].ProjectileSpeed);
            Assert.Equal((float)c.Limits["corpseSeconds"]!, t.CorpseSeconds);
            Assert.Equal((int)c.Limits["firstDayCamps"]!, g.FirstDayCamps);

            Row(c.Buildings, "lumber_camp")["fewNodes"] = 5;
            Feed(c, "arrow_tower", "wood")["projectileSpeed"] = 30;
            c.Limits["corpseSeconds"] = 45;
            c.Hero["recallSeconds"] = 4;
            var edited = GameContent.Build(c);
            Assert.Equal(5, edited.Tables.Buildings[camp].FewNodes);
            Assert.Equal(30f, edited.Tables.Buildings[tower].FeedByItem[wood].ProjectileSpeed);
            Assert.Equal(45f, edited.Tables.CorpseSeconds);
            Assert.Equal(4f, edited.Hero.RecallSeconds);
        }

        [Fact]
        public void A_kind_treads_trees_down_by_its_row_not_by_its_size()
        {
            var c = Frozen();
            foreach (var p in c.Enemies.Properties())
                if (p.Value is JObject e && e["tramples"] != null) Assert.True((float)e["size"]! >= 4f, p.Name + " tramples but is small");
            var t = GameContent.Build(c).Tables;
            foreach (var k in t.Enemies) Assert.Equal(c.Enemies[k.Name]?["tramples"] != null, k.Tramples);
        }
    }
}
