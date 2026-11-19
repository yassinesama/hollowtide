using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // One at a time with BarKeyTests (19 Nov, a check failed one run in five): both use BarGroups' shared order, which this class
    // loads while the other reads it when xunit runs the two classes side by side.
    [Collection("bar groups")]
    public class BarPlanTests
    {
        static List<BarGroup> Groups() => new List<BarGroup>
        {
            new BarGroup { id = "belts", label = "Belts" }, new BarGroup { id = "refine", label = "Refine" },
            new BarGroup { id = "towers", label = "Towers" }, new BarGroup { id = "tools", label = "Tools" },
        };

        [Fact]
        public void A_made_up_building_with_group_towers_shows_under_towers()
        {
            var e = new List<BarEntry>
            {
                new BarEntry { name = "arrow_tower", group = "towers", level = 1, costSum = 10 },
                new BarEntry { name = "sky_lance", group = "towers", level = 1, costSum = 5 },
                new BarEntry { name = "sawmill", group = "refine", level = 1, costSum = 30 },
            };
            var o = BarPlan.Ordered(e, Groups());
            Assert.Equal(new[] { "sawmill", "sky_lance", "arrow_tower" }, o.ConvertAll(x => x.name).ToArray());
            Assert.Equal("Towers", BarPlan.GroupLabel(e[1], Groups()));
        }

        [Fact]
        public void No_group_is_a_visible_question_mark_never_tools_and_hidden_stays_off()
        {
            var e = new List<BarEntry>
            {
                new BarEntry { name = "lost", group = null },
                new BarEntry { name = "hearthfire", group = "hidden" },
                new BarEntry { name = "belt", group = "belts" },
            };
            Assert.Equal("?", BarPlan.GroupLabel(e[0], Groups()));
            Assert.Equal(new[] { "belt", "lost" }, BarPlan.Ordered(e, Groups()).ConvertAll(x => x.name).ToArray());
            Assert.Equal(new[] { "Belts", "Refine", "Towers", "Tools", "?" }, BarPlan.GroupLabels(e, Groups()).ToArray());
        }

        [Fact]
        public void Bar_order_then_level_then_cost_inside_a_group()
        {
            var e = new List<BarEntry>
            {
                new BarEntry { name = "b", group = "towers", level = 2, costSum = 1 },
                new BarEntry { name = "c", group = "towers", level = 1, costSum = 50 },
                new BarEntry { name = "a", group = "towers", level = 5, order = 0 },
            };
            Assert.Equal(new[] { "a", "c", "b" }, BarPlan.Ordered(e, Groups()).ConvertAll(x => x.name).ToArray());
        }

        [Fact]
        public void The_shape_comes_from_content()
        {
            Assert.Equal(BarPlan.Shape.Gate, BarPlan.ShapeOf(new BarEntry { wall = true, gate = true }));
            Assert.Equal(BarPlan.Shape.Wall, BarPlan.ShapeOf(new BarEntry { wall = true }));
            Assert.Equal(BarPlan.Shape.Belt, BarPlan.ShapeOf(new BarEntry { shape = "belt" }));
            Assert.Equal(BarPlan.Shape.Trap, BarPlan.ShapeOf(new BarEntry { shape = "trap", group = "walls" }));
            Assert.Equal(BarPlan.Shape.Junction, BarPlan.ShapeOf(new BarEntry { shape = "junction" }));
            Assert.Equal(BarPlan.Shape.Junction, BarPlan.ShapeOf(new BarEntry { contentKind = "merge" }));
            Assert.Equal(BarPlan.Shape.Point, BarPlan.ShapeOf(new BarEntry { contentKind = "tower" }));
        }
    }
}

namespace Hollowtide.UI.Check
{
    using System.IO;
    using System.Linq;
    using Newtonsoft.Json.Linq;

    // The real content: every building and wall has a known group, and the abbey at level 1 (ring 2) offers the arrow tower,
    // the ballista and the sawmill (17 Nov, Yassine: "Still only one type of tower level 1... The sawmill isn't there too").
    public class BarPlanContentTests
    {
        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(System.AppContext.BaseDirectory);
                while (d != null && !File.Exists(Path.Combine(d.FullName, "content", "bar.json"))) d = d.Parent;
                return d.FullName;
            }
        }

        // As the bridge reads them.
        public static (List<BarEntry> entries, List<BarGroup> groups) Load()
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            var bar = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "bar.json")));
            var groups = ((JArray)bar["groups"]).Select(g => new BarGroup { id = (string)g["id"], label = (string)g["label"], icon = (string)g["icon"], bestFirst = (bool?)g["bestFirst"] == true }).ToList();
            var entries = new List<BarEntry>();
            void Add(string name, JObject o, bool wall)
            {
                if ((bool?)o["retired"] == true) return;
                float cost = 0; if (o["cost"] is JObject c) foreach (var p in c.Properties()) cost += (float)p.Value;
                entries.Add(new BarEntry
                {
                    name = name, label = (string)o["displayName"], group = (string)o["group"], contentKind = (string)o["kind"], shape = (string)o["shape"],
                    level = (int?)o["level"] ?? 1, ring = (int?)o["ring"] ?? 0, order = (float?)o["barOrder"] ?? float.NaN, costSum = cost,
                    wall = wall, gate = wall && o["width"] != null, key = (string)o["key"],
                });
            }
            foreach (var p in b.Properties()) if (p.Name != "walls" && p.Value is JObject o) Add(p.Name, o, false);
            foreach (var p in ((JObject)b["walls"]).Properties()) if (p.Value is JObject o) Add(p.Name, o, true);
            return (entries, groups);
        }

        // What LoadBar does with them for the key tables (the game's bar loads through the bridge).
        public static void Apply()
        {
            var (entries, groups) = Load();
            var best = groups.Where(g => g.bestFirst).Select(g => g.label).ToList();
            BarGroups.Load(BarPlan.GroupLabels(entries, groups), best);
            BarKeyMap.LoadKeys(entries.Where(e => e.key != null).Select(e => (e.name, e.key)));
        }
        public static int LevelOf(string kind) { var e = Load().entries.Find(x => x.name == kind); return e != null ? e.level : 0; }

        [Fact]
        public void Every_building_and_wall_has_a_known_group()
        {
            var (entries, groups) = Load();
            foreach (var e in entries) if (!BarPlan.IsHidden(e)) Assert.True(BarPlan.GroupLabel(e, groups) != BarPlan.Unknown, e.name + " has no known group");
            Assert.DoesNotContain(BarPlan.Unknown, BarPlan.GroupLabels(entries, groups));
        }

        [Fact]
        public void The_abbey_at_level_1_offers_the_arrow_tower_the_ballista_and_the_sawmill()
        {
            var (entries, groups) = Load();
            var abbey = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "maps", "abbey.json")));
            int ring = (int?)abbey["maxRing"] ?? 0;
            var open = BarPlan.Ordered(entries, groups).Where(e => e.ring <= ring && e.level <= 1).ToList();
            var towers = open.Where(e => BarPlan.GroupLabel(e, groups) == "Towers").Select(e => e.name).ToList();
            Assert.Contains("arrow_tower", towers);
            Assert.Contains("ballista_mast", towers);
            Assert.Contains("sawmill", open.Where(e => BarPlan.GroupLabel(e, groups) == "Refine").Select(e => e.name));
        }

        [Fact]
        public void Belts_and_junctions_take_their_shape_from_content()
        {
            var (entries, _) = Load();
            Assert.Equal(BarPlan.Shape.Belt, BarPlan.ShapeOf(entries.Find(e => e.name == "belt")));
            Assert.Equal(BarPlan.Shape.Junction, BarPlan.ShapeOf(entries.Find(e => e.name == "belt_junction")));
            Assert.Equal(BarPlan.Shape.Gate, BarPlan.ShapeOf(entries.Find(e => e.name == "gate")));
            Assert.Equal(BarPlan.Shape.Wall, BarPlan.ShapeOf(entries.Find(e => e.name == "palisade")));
        }
    }
}
