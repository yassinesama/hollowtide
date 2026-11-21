using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Content as the screens see it (19 Nov, Yassine: content JSON is the one source of every value and every strong or weak line; the UI
    // shows them, never types them). 21 Nov (check B5c, one reader per content file, one parser per file): the screens read and parse no
    // content file the rules also read. The bridge hands in what they need from the rules' one reading: words.json (HandWords), the kind
    // traits (HandTraits), and each monster's and building's words (HandEnemyWords, HandRowWords) from the rules' EnemyRow and BuildingRow.
    // A fact the rules know (a class, a "vs", flies, belt flags, recipes) comes from the rules' Catalog through UiCatalog or KindTraits.
    // focus.json has no other reader and stays here.
    public static class ContentData
    {
        static Dictionary<string, object> focus;
        static readonly Dictionary<string, object> None = new Dictionary<string, object>();

        // A monster's or a building's words, as the rules' content reader kept them (null where the row writes none).
        public sealed class Words
        {
            public string displayName, plural, colour, counter, beats, specialName;
            public readonly List<(string icon, string line)> passives = new List<(string, string)>();
        }
        static readonly Dictionary<string, Words> enemyWords = new Dictionary<string, Words>(), rowWords = new Dictionary<string, Words>();
        static void Fill(Dictionary<string, Words> into, IEnumerable<KeyValuePair<string, Words>> all)
        {
            into.Clear();
            if (all != null) foreach (var kv in all) if (kv.Key != null && kv.Value != null) into[kv.Key] = kv.Value;
        }
        public static void HandEnemyWords(IEnumerable<KeyValuePair<string, Words>> all) => Fill(enemyWords, all);
        // Every building, wall and gate row's words.
        public static void HandRowWords(IEnumerable<KeyValuePair<string, Words>> all) => Fill(rowWords, all);

        static Dictionary<string, object> Load(string name)
        {
            var t = Resources.Load<TextAsset>("Content/" + name);
            return (t != null ? MiniJson.Obj(MiniJson.Parse(t.text)) : null) ?? None;
        }

        public static Dictionary<string, object> Focus => focus ??= Load("focus");

        // words.json, as the rules read it (21 Nov, check B5c: one reader per content file): the bridge hands every section's string
        // lines in with HandWords, sections in file order. The screens ask Word(section, key); null when content has none.
        static readonly Dictionary<string, Dictionary<string, string>> words = new Dictionary<string, Dictionary<string, string>>();
        static readonly List<string> wordSections = new List<string>();
        public static void HandWords(IDictionary<string, Dictionary<string, string>> all, IEnumerable<string> order)
        {
            words.Clear(); wordSections.Clear();
            if (all != null) foreach (var kv in all) if (kv.Key != null && kv.Value != null) words[kv.Key] = kv.Value;
            if (order != null) foreach (var s in order) if (words.ContainsKey(s)) wordSections.Add(s);
        }
        public static string Word(string section, string key) => section != null && key != null && words.TryGetValue(section, out var s) && s.TryGetValue(key, out var line) ? line : null;
        public static IReadOnlyList<string> WordSections => wordSections;
        // An alert's line from words.json "alerts" (19 Nov: "air": "Aerial attack spotted"), null when content has none.
        // A checklist row's words from words.json "checklist" (19 Nov), null when content has none.
        // The game's name as the player reads it (19 Nov, Yassine: "Feed the Towers"): words.json "game": {"title", "tagline"}, the ONE place
        // that holds it. The menu, the loading screen, the first question and the window title read it here; nothing else types the name.
        // "Hollowtide" is the code name only (folders, namespaces), never shown.
        public static string GameTitle => Word("game", "title") ?? "Feed the Towers";
        public static string GameTagline => Word("game", "tagline") ?? "";
        // The kind whose picture stands for something that has no thing of its own (19 Nov): words.json "pictures", by use
        // ("hurtUnit", "base"). Null when content has none.
        public static string Picture(string use) => Word("pictures", use);
        public static string ChecklistLine(string id) => Word("checklist", id);
        public static string AlertLine(string kind) => Word("alerts", kind);

        // A monster's words, or a building's, wall's or gate's; null for a kind the bridge did not hand in.
        public static Words Enemy(string id) => id != null && enemyWords.TryGetValue(id, out var w) ? w : null;
        public static Words Row(string id) => id != null && rowWords.TryGetValue(id, out var w) ? w : null;

        // What the screens ask about a kind (KindTraits), built by the bridge from the rules' Catalog. A kind it did not hand in answers no.
        static readonly Dictionary<string, KindTraits> traits = new Dictionary<string, KindTraits>();
        public static void HandTraits(IEnumerable<KeyValuePair<string, KindTraits>> all)
        {
            traits.Clear();
            if (all != null) foreach (var kv in all) if (kv.Key != null && kv.Value != null) traits[kv.Key] = kv.Value;
        }
        public static KindTraits Traits(string id) => id != null && traits.TryGetValue(id, out var t) ? t : KindTraits.None;

        // A row's passives (19 Nov, Yassine: "a new passive in its card saying that it blocks runners"): content's "passives" list,
        // each a picture ("icon": "Controls/climb") and one short line. Empty when the row has none.
        public static List<(string icon, string line)> Passives(string id) => new List<(string, string)>(Row(id)?.passives ?? NoPassives);
        static readonly List<(string, string)> NoPassives = new List<(string, string)>();

        public static Color Colour(string hex, Color or) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : or;
    }
}
