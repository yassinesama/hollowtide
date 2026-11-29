using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Every refusal the sim can give has its own sentence (12 Nov: a wrong reason on screen is worse than none).
    // The list is the sim's own Reasons class, read here, so a new code fails this check until it has words.
    public class ReasonCoverageTests
    {
        // Not refusals: "unchecked" means no answer yet, belt_water is a belt kind kept beside the reasons.
        static readonly HashSet<string> NotRefusals = new HashSet<string> { "unchecked", "belt_water" };

        // Content's own refusal lines (words.json "reasons", card gather-place-help), handed in as the bridge does, through the rules'
        // one reading of words.json: a sentence that lives there is counted from there.
        public ReasonCoverageTests()
        {
            var d = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "words.json"))) d = d.Parent;
            var files = new Dictionary<string, string>();
            foreach (var name in Hollowtide.Game.ContentSet.FileNames.Append("words"))
            {
                var path = Path.Combine(d.FullName, "content", name + ".json");
                if (File.Exists(path)) files[name] = File.ReadAllText(path);
            }
            var cat = Hollowtide.Game.Catalog.From(files);
            ReasonWords.HandContent(cat.Words.TryGetValue(ContentWords.ReasonsSection, out var lines) ? lines : null);
        }

        [Fact]
        public void Not_a_node_says_where_from_content() => Assert.Contains("green tile", ReasonWords.Knows("not_a_node") ? new ReasonWords(i => i).Text("not_a_node") : "");

        public static IEnumerable<object[]> SimReasons() =>
            typeof(Hollowtide.Game.Reasons).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (string)f.GetRawConstantValue())
                .Where(r => !NotRefusals.Contains(r))
                .Distinct()
                .Select(r => new object[] { r });

        [Theory]
        [MemberData(nameof(SimReasons))]
        public void Every_sim_reason_has_its_own_sentence(string reason) => Assert.True(ReasonWords.Knows(reason), "no words for " + reason);

        [Fact]
        public void No_two_reasons_share_a_sentence()
        {
            var shared = ReasonWords.All.GroupBy(kv => kv.Value).Where(g => g.Count() > 1).Select(g => string.Join(", ", g.Select(kv => kv.Key)) + ": " + g.Key).ToList();
            Assert.True(shared.Count == 0, string.Join("\n", shared));
        }
    }
}
