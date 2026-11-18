using System.Collections.Generic;
using System.Globalization;

namespace Hollowtide.UI
{
    // One monster's page in the book (18 Nov): world fills these from content (enemies.json, counters.json, words), the UI
    // only writes them out. what and special are content's own sentences; beatenBy is counters' best tower label.
    public class UiBookEnemy
    {
        public string kind, name, what, special, beatenBy;
        public float hp, speed, damage, attacksPerSecond;
        public bool flies, boss;
    }

    // The words of the book: a monster's lines, a price, a recipe. No Unity in here (make ui-check).
    public static class BookPlan
    {
        static string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        public static List<string> EnemyLines(UiBookEnemy e)
        {
            var l = new List<string>();
            l.Add("Health " + N(e.hp) + (e.boss ? ", a boss" : "") + (e.flies ? ", flies" : ""));
            string hits = e.damage > 0 ? ", hits for " + N(e.damage) + (e.attacksPerSecond > 0 ? ", " + N(e.attacksPerSecond) + " times a second" : "") : "";
            l.Add((e.flies ? "Flies " : "Walks ") + N(e.speed) + " m a second" + hits);
            if (!string.IsNullOrEmpty(e.what)) l.Add(e.what);
            if (!string.IsNullOrEmpty(e.special)) l.Add("Special: " + e.special);
            if (!string.IsNullOrEmpty(e.beatenBy)) l.Add("Beaten by: " + e.beatenBy);
            return l;
        }

        public static string Bill(IDictionary<string, int> items, System.Func<string, string> name)
        {
            var parts = new List<string>();
            if (items != null) foreach (var kv in items) parts.Add(kv.Value + " " + name(kv.Key).ToLowerInvariant());
            return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
        }

        public static string RecipeLine(string building, IDictionary<string, int> input, IDictionary<string, int> output, System.Func<string, string> name) =>
            Bill(input, name) + " into " + Bill(output, name) + " (" + building + ")";
    }
}
