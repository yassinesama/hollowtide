using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-217 (sawmill) and the combiner's twin of it: the maker card flickered to Idle for the one tick between two cycles. One rule holds
    // for every building that has recipes (MakerCardPlan.WorkHold, with ActiveRecipe), proved over every such row in content/buildings.json.
    public class MakerIdleTests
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

        // Every building row with item recipes (a barracks' unit recipes are not a maker's), as kind to its recipes' outputs.
        static Dictionary<string, List<IDictionary<string, int>>> Makers()
        {
            var rows = new Dictionary<string, List<IDictionary<string, int>>>();
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            foreach (var p in b.Properties())
            {
                if (!(p.Value is JObject o) || !(o["recipes"] is JArray recipes)) continue;
                var outs = new List<IDictionary<string, int>>();
                foreach (var r in recipes)
                {
                    if (!(r is JObject ro) || ro["unit"] != null || !(ro["out"] is JObject outObj)) continue;
                    var d = new Dictionary<string, int>();
                    foreach (var kv in outObj.Properties()) d[kv.Name] = (int)kv.Value;
                    outs.Add(d);
                }
                if (outs.Count > 0) rows[p.Name] = outs;
            }
            return rows;
        }

        [Fact]
        public void Content_has_makers_including_the_combiner_with_several_recipes()
        {
            var rows = Makers();
            Assert.NotEmpty(rows);
            Assert.True(rows.ContainsKey("combiner") && rows["combiner"].Count > 1, "the combiner has several recipes");
        }

        [Fact]
        public void Every_maker_row_reads_working_through_the_one_tick_between_two_cycles_on_any_of_its_recipes()
        {
            foreach (var row in Makers())
            {
                for (int recipe = 0; recipe < row.Value.Count; recipe++)
                {
                    string made = null; foreach (var kv in row.Value[recipe]) { made = kv.Key; break; }
                    var active = new MakerCardPlan.ActiveRecipe();
                    var hold = new MakerCardPlan.WorkHold();
                    string key = row.Key + "|" + recipe;
                    // Cooking this recipe: it is the shown one and it works.
                    int shown = active.Pick(row.Value, made);
                    Assert.Equal(recipe, shown);
                    Assert.True(hold.Feed(key, MakerCardPlan.ShownWorking(shown == recipe, true, null, false, true), 0.1f), row.Key + " recipe " + recipe + " cooking");
                    // The tick between two cycles: nothing cooking, no reason to wait, inputs held. Still that recipe, still working.
                    for (int tick = 0; tick < 3; tick++)
                    {
                        shown = active.Pick(row.Value, null);
                        Assert.Equal(recipe, shown);
                        bool working = MakerCardPlan.ShownWorking(shown == recipe, false, null, false, false);   // even with the held count dipping for a tick
                        Assert.True(hold.Feed(key, working, 0.1f), row.Key + " recipe " + recipe + " flickered to Idle between two cycles");
                    }
                    // Cooking again: still working, and a real stop (nothing for longer than the grace) does read Idle.
                    Assert.True(hold.Feed(key, true, 0.1f));
                    bool last = true;
                    for (float t = 0f; t < MakerCardPlan.WorkHold.Grace + 0.5f; t += 0.1f) last = hold.Feed(key, false, 0.1f);
                    Assert.False(last, row.Key + " never reads Idle after a real stop");
                }
            }
        }

        [Fact]
        public void A_card_that_was_never_seen_working_does_not_read_working_and_a_new_building_starts_again()
        {
            var hold = new MakerCardPlan.WorkHold();
            Assert.False(hold.Feed("a", false, 0.1f));
            Assert.True(hold.Feed("a", true, 0.1f));
            Assert.True(hold.Feed("a", false, 0.1f));
            Assert.False(hold.Feed("b", false, 0.1f));   // another building: no memory of the first
        }
    }
}
