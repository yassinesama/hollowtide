using System.IO;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class BarGroupPlanTests
    {
        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(System.AppContext.BaseDirectory);
                while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "buildings.json"))) d = d.Parent;
                return d.FullName;
            }
        }

        [Fact]
        public void Every_content_building_with_a_kind_has_a_real_group()
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            foreach (var p in b.Properties())
            {
                if (!(p.Value is JObject o) || o["kind"] == null || p.Name == "hearthfire" || (bool?)o["retired"] == true) continue;
                Assert.True(BarGroupPlan.GroupFor((string)o["kind"], p.Name) != "Tools", p.Name + " (kind " + o["kind"] + ") would go to Tools");
            }
            Assert.Equal("Towers", BarGroupPlan.GroupFor((string)b["ballista_mast"]["kind"], "ballista_mast"));
            Assert.Equal("Refine", BarGroupPlan.GroupFor((string)b["sawmill"]["kind"], "sawmill"));
        }

        // The UI's own list names every content tower and refiner, so they never wait on the bridge to be grouped.
        [Fact]
        public void The_ui_list_names_every_level_one_tower_and_refiner()
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            string src = File.ReadAllText(Path.Combine(Repo, "unity", "Assets", "Hollowtide", "UI", "Scripts", "UiCatalog.cs"));
            foreach (var p in b.Properties())
            {
                if (!(p.Value is JObject o) || (bool?)o["retired"] == true) continue;
                string k = (string)o["kind"];
                if ((k == "tower" || k == "refiner") && ((int?)o["level"] ?? 0) <= 1) Assert.Contains("\"" + p.Name + "\"", src);
            }
        }
    }
}
