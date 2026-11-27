using System;
using System.IO;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 27 Nov, FTT-379 (his shot: the rift ox's card read RIFT_OX): the rules' card name is the kind's id; the title is the row's displayName.
    public class EnemyCardTitleTests
    {
        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                return d.FullName;
            }
        }

        [Fact]
        public void The_card_of_every_enemy_row_shows_its_display_name_never_its_id()
        {
            var enemies = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "enemies.json")));
            int n = 0;
            foreach (var p in enemies.Properties())
            {
                if (!(p.Value is JObject row) || row["displayName"] == null) continue;
                string shown = EnemyCardPlan.Title(p.Name, p.Name, (string)row["displayName"]);   // the rules' name is the id
                Assert.Equal((string)row["displayName"], shown);
                Assert.DoesNotContain("_", shown);
                n++;
            }
            Assert.True(n > 5);
        }

        [Fact]
        public void A_row_with_no_display_name_gets_its_id_in_words_not_with_underscores()
        {
            Assert.Equal("rift ox", EnemyCardPlan.Title("rift_ox", "rift_ox", null));
            Assert.Equal("Sir Bone", EnemyCardPlan.Title("Sir Bone", "bone_knight", null));   // a name that is not the id stands
        }
    }
}
