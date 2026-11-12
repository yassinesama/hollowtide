using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Audit, 12 Nov: every enemy, unit and building in content has a picture and a name, so a new one cannot
    // reach the game showing a coloured square or its bare id. Reads content/*.json and the icon folders.
    // Today's gaps are listed in Known and do not fail; any new gap fails. Remove a line once its gap is filled.
    public class CatalogCoverTests
    {
        static readonly HashSet<string> Known = new HashSet<string>
        {
            "buildings ballista_mast: no icon",
            "buildings harpoon_pier: no icon",
            "buildings hearthfire: no icon",
            "buildings belt_bridge: no icon",
            "buildings gate_plank: no icon",
            "buildings gate_stone: no icon",
        };

        static string Root()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "content", "enemies.json"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }

        static IEnumerable<(string id, JsonElement row)> Rows(JsonElement all, bool wallsInside)
        {
            foreach (var p in all.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object) continue;
                if (wallsInside && p.Name == "walls") { foreach (var w in p.Value.EnumerateObject()) yield return (w.Name, w.Value); continue; }
                yield return (p.Name, p.Value);
            }
        }

        static bool Has(JsonElement row, string field) =>
            row.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String && v.GetString().Length > 0;

        [Fact]
        public void Every_enemy_unit_and_building_has_an_icon_and_a_name()
        {
            string root = Root();
            string icons = Path.Combine(root, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons");
            var gaps = new List<string>();
            foreach (var (file, group, names) in new[]
            {
                ("enemies", "Enemies", new[] { "displayName", "plural" }),
                ("units", "Units", new[] { "displayName", "plural" }),
                ("buildings", "Buildings", new[] { "displayName" }),
            })
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", file + ".json")));
                foreach (var (id, row) in Rows(doc.RootElement, file == "buildings"))
                {
                    foreach (var n in names) if (!Has(row, n)) gaps.Add(file + " " + id + ": no " + n);
                    if (!File.Exists(Path.Combine(icons, group, id + ".png"))) gaps.Add(file + " " + id + ": no icon");
                }
            }
            var fresh = gaps.FindAll(g => !Known.Contains(g));
            Assert.True(fresh.Count == 0, "New catalog gaps: " + string.Join("; ", fresh));
        }
    }
}
