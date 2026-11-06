using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Every bar button against the table in docs/CONTRACT.md section 7a. The rows come from content, the
    // same place the bar gets them, and the key table is read from the contract itself, so a change to
    // either one that the bar does not follow fails here. Yassine, 5 Nov: L did nothing from hero mode.
    public class BarKeyTests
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

        // Display name to key, from "Bar keys (...): Belt B, Belt fork F, ... Take down Backspace."
        static Dictionary<string, string> Table()
        {
            var line = File.ReadAllLines(Path.Combine(Repo, "docs", "CONTRACT.md")).First(l => l.StartsWith("Bar keys ("));
            var list = Regex.Match(line, @"\): (.*?Backspace)\.").Groups[1].Value;
            var table = new Dictionary<string, string>();
            foreach (var entry in list.Split(", "))
            {
                var pair = Regex.Replace(entry, @" \([^)]*\)$", "");   // "Unloader K (6 Nov)": the date is a note
                int gap = pair.LastIndexOf(' ');
                string key = pair.Substring(gap + 1);
                table[pair.Substring(0, gap)] = key == "Backspace" ? BarKeyMap.TakeDownKey : key;
            }
            return table;
        }

        // Every row the bar can show, in content's order, as (kind, name).
        static List<(string kind, string name)> Rows()
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            var rows = new List<(string, string)>();
            foreach (var p in b.Properties())
            {
                if (p.Name == "hearthfire" || !(p.Value is JObject o) || o["displayName"] == null) continue;
                rows.Add((p.Name, (string)o["displayName"]));
            }
            foreach (var p in ((JObject)b["walls"]).Properties()) if (p.Value is JObject o && o["displayName"] != null) rows.Add((p.Name, (string)o["displayName"]));
            rows.Add(("dismantle", "Take down"));
            rows.Add(("repair", "Repair"));
            return rows;
        }

        // The core level that unlocks a row, from content; rows without one are there from the start.
        static int LevelOf(string kind)
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            var spec = b[kind] ?? b["walls"]?[kind];
            return spec?["level"] != null ? (int)spec["level"] : 1;
        }

        // What a kind's slot holds: the kind itself, or for a family what the family shows. Null when off the bar.
        static string SlotFor(string kind, Func<string, bool> open)
        {
            var family = BarFamilies.Of(kind);
            return family != null ? BarFamilies.Current(family, open, null) : open(kind) ? kind : null;
        }

        static string SlotAt(string kind, int coreLevel = 99) => SlotFor(kind, k => BarKeyMap.Shown(LevelOf(k), coreLevel));

        // One slot per key, in order, as BuildBar folds a family into one button.
        static BarMap<string> BarOf(Func<string, bool> open)
        {
            var map = new BarMap<string>();
            foreach (var (kind, _) in Rows())
            {
                var slot = SlotFor(kind, open);
                if (slot != null && map.Press(BarKeyMap.KeyOf(kind), true) == null) map.Add(BarKeyMap.KeyOf(kind), slot);
            }
            return map;
        }

        static BarMap<string> Bar(int coreLevel = 99) => BarOf(k => BarKeyMap.Shown(LevelOf(k), coreLevel));

        public static IEnumerable<object[]> EveryRow() => Rows().Select(r => new object[] { r.kind, r.name });

        [Fact]
        public void The_table_and_the_rows_are_the_same_list()
        {
            Assert.Equal(Table().Keys.OrderBy(x => x), Rows().Select(r => r.name).OrderBy(x => x));
        }

        [Theory]
        [MemberData(nameof(EveryRow))]
        public void The_key_drawn_on_the_icon_is_the_table_key(string kind, string name)
        {
            Assert.Equal(Table()[name], BarKeyMap.KeyOf(kind));
        }

        [Theory]
        [MemberData(nameof(EveryRow))]
        public void Its_key_picks_it_in_build_mode(string kind, string name)
        {
            Assert.Equal(SlotAt(kind), Bar().Press(Table()[name], true));
        }

        [Theory]
        [MemberData(nameof(EveryRow))]
        public void A_letter_picks_it_from_hero_mode_and_a_number_stays_a_speed(string kind, string name)
        {
            string key = Table()[name];
            Assert.Equal(BarKeyMap.IsDigit(key) ? null : SlotAt(kind), Bar().Press(key, false));
        }

        [Theory]
        [MemberData(nameof(EveryRow))]
        public void Its_key_swaps_the_tool_in_hand(string kind, string name)
        {
            string other = kind == "belt" ? "gate" : "belt";
            string picked = Bar().Press(Table()[name], true);
            Assert.Equal(SlotAt(kind), BarMap<string>.ToolAfter(other, picked));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void A_row_above_the_core_is_off_the_bar_and_its_key_does_nothing(int coreLevel)
        {
            var bar = Bar(coreLevel);
            foreach (var (kind, _) in Rows()) Assert.Equal(SlotAt(kind, coreLevel), bar.Press(BarKeyMap.KeyOf(kind), true));
        }

        [Fact]
        public void At_level_one_something_is_hidden_and_the_basics_are_there()
        {
            var bar = Bar(1);
            Assert.True(bar.Count < Rows().Count);
            foreach (var kind in new[] { "belt", "lumber_camp", "arrow_tower", "dismantle" }) Assert.Equal(kind, bar.Press(BarKeyMap.KeyOf(kind), true));
        }

        // Each step of First Night, from content: what it names is a real row with a key, and a key off
        // the step's bar does nothing.
        public static IEnumerable<object[]> TutorialSteps()
        {
            var t = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "tutorial.json")));
            foreach (var step in (JArray)t["steps"]) yield return new object[] { (string)step["id"], ((JArray)step["bar"]).Select(x => (string)x).ToList(), (string)step["helper"]?["building"] };
        }

        [Theory]
        [MemberData(nameof(TutorialSteps))]
        public void A_tutorial_step_shows_only_its_rows(string id, List<string> stepBar, string pointedAt)
        {
            System.Func<string, bool> onStep = k => BarKeyMap.OnStep(k, stepBar);
            var bar = BarOf(onStep);
            foreach (var (kind, _) in Rows()) Assert.Equal(SlotFor(kind, onStep), bar.Press(BarKeyMap.KeyOf(kind), true));
            if (pointedAt != null) Assert.Contains(pointedAt, stepBar);
        }

        [Fact]
        public void The_same_key_twice_puts_the_tool_down()
        {
            string row = "belt";
            Assert.Null(BarMap<string>.ToolAfter(row, row));
        }

        [Fact]
        public void A_click_picks_the_same_row_as_its_key()
        {
            var bar = Bar();
            for (int i = 0; i < bar.Count; i++) Assert.Equal(bar.Press(BarKeyMap.KeyOf(bar.Click(i)), true), bar.Click(i));
        }

        [Fact]
        public void Only_a_family_shares_a_key_and_none_takes_a_camera_or_hero_key()
        {
            var slots = Rows().GroupBy(r => BarFamilies.Of(r.kind)?[0] ?? r.kind).ToList();
            Assert.All(slots, s => Assert.Single(s.Select(r => BarKeyMap.KeyOf(r.kind)).Distinct()));
            var keys = slots.Select(s => BarKeyMap.KeyOf(s.Key)).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
            Assert.Empty(keys.Intersect(BarKeyMap.Taken));
        }

        static readonly string[] Walls = BarFamilies.Of("palisade");

        [Fact]
        public void A_slot_shows_the_best_unlocked_until_one_is_used()
        {
            Assert.Equal("stone", BarFamilies.Current(Walls, k => true, null));
            Assert.Equal("plank", BarFamilies.Current(Walls, k => k != "stone", null));
            Assert.Equal("palisade", BarFamilies.Current(Walls, k => true, "palisade"));
            Assert.Null(BarFamilies.Current(Walls, k => false, null));
        }

        [Fact]
        public void A_last_used_variant_that_is_locked_or_foreign_is_ignored()
        {
            Assert.Equal("plank", BarFamilies.Current(Walls, k => k != "stone", "stone"));
            Assert.Equal("stone", BarFamilies.Current(Walls, k => true, "belt"));
        }

        [Fact]
        public void The_family_key_picks_the_slot_then_steps_round_the_unlocked()
        {
            Func<string, bool> open = k => k != "plank";
            Assert.Equal("stone", BarFamilies.KeyPick(Walls, open, "stone", null));
            Assert.Equal("stone", BarFamilies.KeyPick(Walls, open, "stone", "belt"));
            Assert.Equal("palisade", BarFamilies.KeyPick(Walls, open, "stone", "stone"));
            Assert.Equal("stone", BarFamilies.KeyPick(Walls, open, "stone", "palisade"));
        }

        [Fact]
        public void A_family_of_one_gives_itself_back_so_the_key_puts_it_down()
        {
            string picked = BarFamilies.KeyPick(Walls, k => k == "palisade", "palisade", "palisade");
            Assert.Null(BarMap<string>.ToolAfter("palisade", picked));
        }

        [Fact]
        public void A_kind_outside_a_family_has_none()
        {
            Assert.Null(BarFamilies.Of("gate"));
            Assert.Null(BarFamilies.Of("belt"));
            Assert.Same(BarFamilies.Of("catapult"), BarFamilies.Of("arrow_tower"));
        }
    }
}
