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
    // The bar's keys against the table in docs/CONTRACT.md section 7a. The rows come from content, the
    // same place the bar gets them, and the keys are read from the contract itself, so a change to either
    // one that the bar does not follow fails here. Yassine, 5 Nov: L did nothing from hero mode.
    [Collection("bar groups")]   // shares BarGroups' order with BarPlanTests: one at a time
    public class BarKeyTests
    {
        static BarKeyTests() => BarPlanContentTests.Apply();   // the letters, group order and best first groups are content's (17 Nov)
        static int Level(string kind) => BarPlanContentTests.LevelOf(kind);

        internal static string Repo
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                return d.FullName;
            }
        }

        static string ContractLine => File.ReadAllLines(Path.Combine(Repo, "docs", "CONTRACT.md")).First(l => l.StartsWith("Bar keys ("));

        // "Belt B, Belt fork F, Unloader K (6 Nov)" as name to key: a bracket after the key is a note.
        static Dictionary<string, string> Pairs(string list)
        {
            var table = new Dictionary<string, string>();
            // A note in brackets may hold commas of its own ("Junction F (7 Nov evening, one piece ...)"): drop notes first.
            foreach (var entry in Regex.Replace(list, @" \([^)]*\)", "").Split(", "))
            {
                var pair = Regex.Replace(entry, @" \([^)]*\)$", "");
                int gap = pair.LastIndexOf(' ');
                string key = pair.Substring(gap + 1);
                table[pair.Substring(0, gap)] = key;
            }
            return table;
        }

        // Display name to letter, from "Bar keys (...): Belt B, ... Take down X (...), Let go V (...). Group keys".
        // Let go is the hero's key, not a bar row, so it is kept apart.
        static Dictionary<string, string> AllKeys() => Pairs(Regex.Match(ContractLine, @"\): (.*?)\. Group keys").Groups[1].Value);
        // Gate leaves the bar (19 Nov: made from a wall's card, Make gate is L on the card); docs/CONTRACT.md still lists its G.
        static Dictionary<string, string> Table() { var t = AllKeys(); t.Remove("Let go"); t.Remove("Gate"); return t; }

        // Every key that picks from the bar: the group numbers and every letter content gives a row, plus Take down and Repair.
        public static List<string> EveryBarKey()
        {
            var keys = new List<string>(GroupTable().Values) { BarKeyMap.TakeDownKey, "Y" };
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            foreach (var p in b.Properties())
            {
                if (p.Value is JObject o && o["key"] != null) keys.Add(((string)o["key"]).ToUpperInvariant());
                if (p.Name == "walls" && p.Value is JObject w)
                    foreach (var wp in w.Properties()) if (wp.Value is JObject wo && wo["key"] != null) keys.Add(((string)wo["key"]).ToUpperInvariant());
            }
            return keys;
        }

        [Fact]
        public void Let_go_has_a_key_no_bar_row_takes()
        {
            Assert.Contains(AllKeys()["Let go"], BarKeyMap.Taken);
            // Attack-move has its own letter: not the camera's A, not a bar row's.
            Assert.Contains(BarKeyMap.AttackMoveKey, BarKeyMap.Taken);
            Assert.NotEqual("A", BarKeyMap.AttackMoveKey);
            Assert.Equal("X", Table()["Take down"]);
        }

        // Group to number, from "Group keys (7 Nov): Belts 1, ... Tools 7."
        static Dictionary<string, string> GroupTable() => Pairs(Regex.Match(ContractLine, @"Group keys \([^)]*\): (.*?)\.").Groups[1].Value);

        // Every row the bar can list, in content's order, as (kind, name).
        static List<(string kind, string name)> Rows()
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            var rows = new List<(string, string)>();
            foreach (var p in b.Properties())
            {
                // The bridge and the belt elevator are never bar rows: a dragged belt lays them by itself (group hidden, as the walls below).
                if (p.Name == "hearthfire" || p.Name == "belt_bridge" || !(p.Value is JObject o) || (string)o["group"] == "hidden" || o["displayName"] == null || (bool?)o["retired"] == true) continue;
                rows.Add((p.Name, (string)o["displayName"]));
            }
            // A retired row and a stone line's own gate are never bar rows: the gate tool becomes it in that wall (8 Nov).
            foreach (var p in ((JObject)b["walls"]).Properties()) if (p.Value is JObject o && o["displayName"] != null && (bool?)o["retired"] != true && (string)o["group"] != "hidden") rows.Add((p.Name, (string)o["displayName"]));
            rows.Add(("dismantle", "Take down"));
            rows.Add(("repair", "Repair"));
            return rows;
        }

        // Reached through their group's number only (Yassine, 7 Nov).
        static readonly string[] NoLetter = { "arrow_tower", "tesla_tower", "catapult", "ballista_mast", "belt_water", "belt_overflow", "palisade", "plank", "stone", "reinforced", "mason", "sawmill", "stick_maker", "point_maker", "belt_gate", "belt_filter", "watcher", "fishery", "repair" };   // sawmill back 17 Nov: every letter is taken, its group number and second pick reach it

        static readonly string[] Towers = { "arrow_tower", "ballista_mast", "catapult", "tesla_tower" };
        static readonly string[] Walls = { "palisade", "stone", "gate" };
        static readonly string[] Belts = { "belt", "belt_junction", "belt_overflow", "belt_water" };

        // The core level that unlocks a row, from content; rows without one are there from the start.
        static int LevelOf(string kind)
        {
            var b = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "buildings.json")));
            var spec = b[kind] ?? b["walls"]?[kind];
            return spec?["level"] != null ? (int)spec["level"] : 1;
        }

        public static IEnumerable<object[]> LetterRows() => Rows().Where(r => !NoLetter.Contains(r.kind)).Select(r => new object[] { r.kind, r.name });

        [Fact]
        public void The_table_and_the_rows_with_a_letter_are_the_same_list()
        {
            Assert.Equal(Table().Keys.OrderBy(x => x), LetterRows().Select(r => (string)r[1]).OrderBy(x => x));
        }

        [Theory]
        [MemberData(nameof(LetterRows))]
        public void The_letter_on_the_icon_is_the_table_letter_and_picks_from_any_mode(string kind, string name)
        {
            string key = BarKeyMap.KeyOf(kind);
            Assert.Equal(Table()[name], key);
            Assert.True(BarKeyMap.Picks(key, true));
            Assert.True(BarKeyMap.Picks(key, false));
        }

        [Fact]
        public void A_row_with_no_letter_has_no_key_of_its_own()
        {
            foreach (var kind in NoLetter) Assert.Null(BarKeyMap.KeyOf(kind));
        }

        [Fact]
        public void No_two_letters_are_the_same_and_none_takes_a_camera_or_hero_key()
        {
            var keys = Rows().Select(r => BarKeyMap.KeyOf(r.kind)).Where(k => k != null).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
            Assert.Empty(keys.Intersect(BarKeyMap.Taken));
            Assert.DoesNotContain(keys, k => char.IsDigit(k[0]));
        }

        [Fact]
        public void The_seven_group_keys_are_the_contract_s()
        {
            Assert.Equal(BarGroups.Order, GroupTable().Keys);
            foreach (var g in BarGroups.Order) Assert.Equal(GroupTable()[g], BarGroups.KeyOf(g));
            Assert.Null(BarGroups.KeyOf("Nothing"));
        }

        [Theory]
        [InlineData("1", false)]
        [InlineData("2", false)]
        [InlineData("3", false)]
        [InlineData("4", false)]
        [InlineData("5", false)]
        [InlineData("6", false)]
        [InlineData("7", false)]
        public void Outside_build_mode_the_numbers_are_the_unit_groups(string key, bool picks)
        {
            Assert.Equal(picks, BarKeyMap.Picks(key, false));
            Assert.True(BarKeyMap.Picks(key, true));
        }

        [Fact]
        public void No_key_picks_nothing()
        {
            Assert.False(BarKeyMap.Picks(null, true));
            Assert.False(BarKeyMap.Picks("", true));
        }

        // 16 Nov, Yassine: "if I press 1 and then 1, I get the belt, 1 and then 2, I get the junction".
        [Fact]
        public void Two_numbers_pick_each_thing_and_the_numbers_never_move()
        {
            Assert.Equal("1 then 1", BarGroups.Chord("Belts", Belts, "belt"));
            Assert.Equal("1 then 2", BarGroups.Chord("Belts", Belts, "belt_junction"));
            Assert.Equal("6 then 3", BarGroups.Chord("Walls", Walls, "gate"));
            Assert.Null(BarGroups.Chord("Belts", Belts, "stone"));
            // A locked item keeps its number and picks nothing; a number past the group's items is not its item.
            Assert.Equal("belt_overflow", BarGroups.SecondPick(Belts, 3, k => true, out bool there));
            Assert.True(there);
            Assert.Null(BarGroups.SecondPick(Belts, 3, k => k != "belt_overflow", out there));
            Assert.True(there);
            Assert.Null(BarGroups.SecondPick(Belts, 5, k => true, out there));
            Assert.False(there);
            Assert.Equal(4, BarGroups.ItemNumber(Belts, "belt_water"));
        }

        [Fact]
        public void A_button_shows_the_best_unlocked_until_one_is_used()
        {
            Assert.Equal("tesla_tower", BarGroups.Current("Towers", Towers, k => true, null, Level));
            Assert.Equal("stone", BarGroups.Current("Walls", Walls, k => true, null, Level));
            Assert.Equal("palisade", BarGroups.Current("Walls", Walls, k => k != "stone", null, Level));
            Assert.Equal("gate", BarGroups.Current("Walls", Walls, k => k == "gate", null, Level));
            Assert.Equal("palisade", BarGroups.Current("Walls", Walls, k => true, "palisade", Level));
            Assert.Null(BarGroups.Current("Walls", Walls, k => false, null, Level));
        }

        [Fact]
        public void A_group_with_no_order_of_its_own_starts_on_its_first_open_row()
        {
            Assert.Equal("belt", BarGroups.Current("Belts", Belts, k => true, null, Level));
            Assert.Equal("belt_junction", BarGroups.Current("Belts", Belts, k => k != "belt", null, Level));
            // The water belt is a member, never the one the button shows first (8 Nov).
            Assert.Equal("belt", BarGroups.Current("Belts", Belts, k => true, null, Level));
        }

        [Fact]
        public void A_last_used_member_that_is_locked_or_foreign_is_ignored()
        {
            Assert.Equal("palisade", BarGroups.Current("Walls", Walls, k => k != "stone", "stone", Level));
            Assert.Equal("stone", BarGroups.Current("Walls", Walls, k => true, "belt", Level));
        }

        [Fact]
        public void A_best_that_is_not_in_this_run_is_skipped()
        {
            Assert.Equal("palisade", BarGroups.Current("Walls", new[] { "palisade", "gate" }, k => true, null));
        }

        [Fact]
        public void The_group_key_picks_what_it_shows_then_steps_round_the_unlocked()
        {
            Func<string, bool> open = k => true;
            Assert.Equal("stone", BarGroups.KeyPick(Walls, open, "stone", null));
            Assert.Equal("stone", BarGroups.KeyPick(Walls, open, "stone", "belt"));
            Assert.Equal("gate", BarGroups.KeyPick(Walls, open, "stone", "stone"));
            Assert.Equal("palisade", BarGroups.KeyPick(Walls, open, "stone", "gate"));
            Assert.Equal("stone", BarGroups.KeyPick(Walls, open, "stone", "palisade"));
        }

        [Fact]
        public void A_group_of_one_gives_itself_back_so_the_key_puts_it_down()
        {
            string picked = BarGroups.KeyPick(Walls, k => k == "palisade", "palisade", "palisade");
            Assert.Null(BarKeyMap.ToolAfter("palisade", picked));
        }

        [Theory]
        [InlineData(500f, 385f)]    // room both sides: centred over the button
        [InlineData(20f, 8f)]       // near the left edge: shifted in
        [InlineData(990f, 762f)]    // near the right edge: shifted in
        public void A_list_sits_over_its_button_and_stays_on_the_screen(float buttonCentre, float left)
        {
            Assert.Equal(left, BarGroups.ListLeft(buttonCentre, 230f, 0f, 1000f));
        }

        [Fact]
        public void A_list_wider_than_the_screen_keeps_its_left_side_on_it()
        {
            Assert.Equal(8f, BarGroups.ListLeft(50f, 300f, 0f, 200f));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void A_group_never_shows_a_row_above_the_core(int coreLevel)
        {
            Func<string, bool> open = k => BarKeyMap.Shown(LevelOf(k), coreLevel);
            Assert.True(LevelOf(BarGroups.Current("Towers", Towers, open, null)) <= coreLevel);
        }

        [Theory]
        [InlineData(1, 1, true)]
        [InlineData(2, 1, false)]
        [InlineData(3, 1, false)]
        [InlineData(1, 2, true)]
        [InlineData(2, 2, true)]
        [InlineData(3, 2, false)]
        public void A_list_holds_only_what_is_unlocked(int rowLevel, int coreLevel, bool inList)
        {
            Assert.Equal(inList, BarKeyMap.InList(rowLevel, coreLevel));
        }

        [Fact]
        public void At_level_one_something_is_locked_and_the_basics_are_there()
        {
            Assert.Contains(Rows(), r => !BarKeyMap.Shown(LevelOf(r.kind), 1));
            foreach (var kind in new[] { "belt", "lumber_camp", "arrow_tower", "dismantle" }) Assert.True(BarKeyMap.Shown(LevelOf(kind), 1));
        }

        // Each step of every guided game (First Night too), from content: what its bar shows, from "bar" or
        // its "bar:<kind>" allow tokens (the guided start, 12 Nov), is a real row.
        public static IEnumerable<object[]> TutorialSteps()
        {
            var t = JObject.Parse(File.ReadAllText(Path.Combine(Repo, "content", "tutorial.json")));
            var games = t["games"] is JArray g ? g.Cast<JObject>() : new[] { t };
            foreach (var game in games)
                foreach (var step in (JArray)game["steps"])
                {
                    var bar = step["bar"] is JArray b ? b.Select(x => (string)x).ToList() : new List<string>();
                    if (step["allow"] is JArray allow)
                        foreach (var a in allow.Select(x => (string)x)) if (a.StartsWith("bar:")) bar.Add(a.Substring(4));
                    yield return new object[] { (string)game["id"] + "/" + (string)step["id"], bar, (string)step["helper"]?["building"] };
                }
        }

        [Theory]
        [MemberData(nameof(TutorialSteps))]
        public void A_tutorial_step_names_real_rows_and_shows_what_it_points_at(string id, List<string> stepBar, string pointedAt)
        {
            foreach (var kind in stepBar) Assert.Contains(Rows(), r => r.kind == kind);
            // A step that names no bar leaves the whole bar on (the plain game's first day, 19 Nov): what it points at is there.
            if (pointedAt != null && stepBar.Count > 0) Assert.Contains(pointedAt, stepBar);
        }

        // 1 Dec, his words: "In the tutorial, I can't use X to remove. We should have it always present". Every step of every
        // tutorial game keeps Take down on the bar under X; the step's own list still decides what can be built.
        [Theory]
        [MemberData(nameof(TutorialSteps))]
        public void Take_down_stays_on_the_bar_under_X_on_every_tutorial_step(string id, List<string> stepBar, string pointedAt)
        {
            // Only once the step shows something to build: a step with no bar (walk the hero) shows no Take down either (1 Dec).
            Assert.Equal(stepBar.Count > 0, BarKeyMap.OnStep(BarKeyMap.TakeDownTool, stepBar));
            Assert.Equal(BarKeyMap.TakeDownKey, BarKeyMap.KeyOf(BarKeyMap.TakeDownTool));
            Assert.False(BarKeyMap.OnStep("a kind no step names", new List<string> { "belt" }), pointedAt);
        }

        [Fact]
        public void The_same_key_twice_puts_the_tool_down()
        {
            Assert.Null(BarKeyMap.ToolAfter("belt", "belt"));
            Assert.Equal("belt", BarKeyMap.ToolAfter("gate", "belt"));
        }
    }
}
