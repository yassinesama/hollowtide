using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.UI.Check
{
    // Audit, 12 Nov: every enemy, unit and building in content has a name, so none reaches the game as its bare id.
    // Pictures (16 Nov, Yassine: "placeholder should be ?"): a kind with no picture of its own shows the "?" tile, so a
    // missing one does not fail; the list of kinds still on "?" is printed (dotnet test with a detailed logger, or
    // Check~/missing_icons.py), and the "?" tile itself must be there.
    public class CatalogCoverTests
    {
        readonly ITestOutputHelper output;
        public CatalogCoverTests(ITestOutputHelper output) { this.output = output; }

        static string Root()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "content", "enemies.json"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }

        static string Icons(string root) => Path.Combine(root, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons");

        static IEnumerable<(string id, JsonElement row)> Rows(JsonElement all, bool wallsInside)
        {
            foreach (var p in all.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object) continue;
                if (wallsInside && p.Name == "walls") { foreach (var w in p.Value.EnumerateObject()) if (w.Value.ValueKind == JsonValueKind.Object) yield return (w.Name, w.Value); continue; }
                yield return (p.Name, p.Value);
            }
        }

        static bool Has(JsonElement row, string field) =>
            row.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String && v.GetString().Length > 0;

        static readonly (string file, string group, string[] names)[] Tables =
        {
            ("enemies", "Enemies", new[] { "displayName", "plural" }),
            ("units", "Units", new[] { "displayName", "plural" }),
            ("buildings", "Buildings", new[] { "displayName" }),
            ("items", "Items", new string[0]),
        };

        [Fact]
        public void Every_enemy_unit_and_building_has_a_name()
        {
            string root = Root();
            var gaps = new List<string>();
            foreach (var (file, _, names) in Tables)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", file + ".json")));
                foreach (var (id, row) in Rows(doc.RootElement, file == "buildings"))
                    foreach (var n in names) if (!Has(row, n)) gaps.Add(file + " " + id + ": no " + n);
            }
            Assert.True(gaps.Count == 0, "Kinds with no name: " + string.Join("; ", gaps));
        }

        // Every kind still on the "?" tile, for the eye; never fails on them.
        public static List<string> OnQuestionMark(string root)
        {
            var list = new List<string>();
            foreach (var (file, group, _) in Tables)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", file + ".json")));
                foreach (var (id, _) in Rows(doc.RootElement, file == "buildings"))
                    if (!File.Exists(Path.Combine(Icons(root), group, id + ".png"))) list.Add(group + "/" + id);
            }
            return list;
        }

        [Fact]
        public void Kinds_with_no_picture_show_the_question_mark_and_are_listed()
        {
            string root = Root();
            Assert.True(File.Exists(Path.Combine(Icons(root), "unknown.png")), "the ? tile Icons/unknown.png is missing");
            var missing = OnQuestionMark(root);
            output.WriteLine(missing.Count == 0 ? "every kind has its own picture" : missing.Count + " kinds still show the ? tile: " + string.Join(", ", missing));
        }
    }
}
