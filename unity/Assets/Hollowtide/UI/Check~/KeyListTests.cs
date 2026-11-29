using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Card FTT-485: the Keys list in the pause menu names every key of the one key table: the bar's letters from content, the group
    // numbers from bar.json, the letters kept off the bar, the card keys and the hero's. Red if one is missing.
    [Collection("bar groups")]   // BarKeyMap's letters and BarGroups' order are shared state
    public class KeyListTests
    {
        static List<KeyList.Row> RowsFromContent()
        {
            var cat = RepoContent.Catalog();
            var keys = new List<(string, string)>();
            foreach (var b in cat.Buildings) if (!string.IsNullOrEmpty(b.Key)) keys.Add((b.Id, b.Key));
            BarKeyMap.LoadKeys(keys);
            BarGroups.Load(cat.BarGroups.Select(g => g.Label ?? g.Id), null);
            return KeyList.Rows(k => cat.Building(k)?.DisplayName);
        }

        static IEnumerable<string> CardKeys() =>
            typeof(CardKeyPlan).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()).Where(k => !string.IsNullOrEmpty(k));

        // Each key of the table in the section that says what it does there (L is the lumber camp on the bar and the gate on a card).
        [Fact]
        public void Every_key_of_the_key_table_is_listed_in_its_section()
        {
            var rows = RowsFromContent();
            var hero = new[] { CardKeyPlan.Weapon, CardKeyPlan.Call, CardKeyPlan.LetGo };
            var want = new List<(string section, string key)>();
            foreach (var k in BarKeyMap.CameraPan.Concat(BarKeyMap.CameraTurn).Append(BarKeyMap.FindHeroKey)) want.Add((KeyList.Camera, k));
            foreach (var k in hero) want.Add((KeyList.Hero, k));
            foreach (var kv in BarKeyMap.AllKeys) want.Add((KeyList.Build, kv.Value));
            want.Add((KeyList.Build, BarKeyMap.TakeDownKey)); want.Add((KeyList.Build, BarKeyMap.RotateKey));
            for (int i = 1; i <= BarGroups.Order.Count; i++) want.Add((KeyList.Build, i.ToString()));
            foreach (var k in CardKeys().Except(hero)) want.Add((KeyList.Selected, k));
            var missing = want.Distinct().Where(w => !KeyList.KeysNamed(rows, w.section).Contains(w.key)).Select(w => w.key + " in " + w.section).ToList();
            Assert.True(missing.Count == 0, "not in the Keys list: " + string.Join(", ", missing));
            Assert.True(BarKeyMap.AllKeys.Count() > 5 && BarGroups.Order.Count >= 5, "content's letters and groups were not read");
            Assert.Subset(KeyList.KeysNamed(rows), new HashSet<string>(BarKeyMap.Taken));   // every letter kept off the bar is listed somewhere
        }

        [Fact]
        public void A_building_letter_reads_its_name_from_content()
        {
            var rows = RowsFromContent();
            var cat = RepoContent.Catalog();
            var lettered = cat.Buildings.First(b => !string.IsNullOrEmpty(b.Key) && !string.IsNullOrEmpty(b.DisplayName));
            Assert.Contains(rows, r => r.key == lettered.Key.ToUpperInvariant() && r.what == lettered.DisplayName);
        }

        [Fact]
        public void Every_row_sits_in_a_known_section_with_words()
        {
            foreach (var r in RowsFromContent())
            {
                Assert.Contains(r.section, KeyList.Sections);
                Assert.False(string.IsNullOrWhiteSpace(r.what), r.key);
            }
        }
    }
}
