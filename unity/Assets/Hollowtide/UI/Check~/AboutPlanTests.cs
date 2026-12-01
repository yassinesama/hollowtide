using System.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // A building's description: the summary line for the tooltip and the Book, one icon per fact on its card.
    public class AboutPlanTests
    {
        const string Store = "A small store.\nin: Takes the first kind.\ntip: Put one in front of a tower.\nlimit: Upgrades let it hold more.";

        [Fact]
        public void The_summary_is_the_first_line_only() => Assert.Equal("A small store.", AboutPlan.Summary(Store));

        [Fact]
        public void An_old_one_line_text_is_its_own_summary_with_no_facts()
        {
            Assert.Equal("Carries things.", AboutPlan.Summary("Carries things."));
            Assert.Empty(AboutPlan.Facts("Carries things."));
        }

        [Fact]
        public void Facts_come_in_the_card_order_with_their_words()
        {
            var f = AboutPlan.Facts(Store);
            Assert.Equal(new[] { "in", "limit", "tip" }, f.Select(x => x.tag).ToArray());
            Assert.Equal("Put one in front of a tower.", f[2].line);
            Assert.Equal("Controls/star", f[2].icon);
        }

        [Fact]
        public void Every_building_with_facts_in_the_content_has_a_known_tag_on_each_line()
        {
            var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
            Assert.NotNull(d);
            var rows = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(d!.FullName, "content", "buildings.json")));
            foreach (var kv in rows)
            {
                if (!(kv.Value is Newtonsoft.Json.Linq.JObject row) || !(row["what"]?.ToString() is string what)) continue;
                int lines = what.Split('\n').Length - 1;
                Assert.True(AboutPlan.Facts(what).Count == lines, kv.Key + ": a line with an unknown tag");
            }
        }
    }
}
