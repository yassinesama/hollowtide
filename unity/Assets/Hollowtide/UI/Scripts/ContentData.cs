using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Content as the screens see it (19 Nov, Yassine: content JSON is the one source of every value and every strong or weak line; the UI
    // shows them, never types them). 21 Nov (check B5c, one reader per content file): the screens read no content file the rules also
    // read. The bridge hands in what they need from the rules' one reading: words.json (HandWords), the kind traits (HandTraits), and
    // the enemies and buildings texts it loaded for the rules (HandRows) for the words only the screens use (displayName, specialName,
    // beats, counter lines, passives, plural, colour). A fact the rules know (a class, a "vs", flies, belt flags, recipes) never comes
    // from those rows: it comes from the rules' Catalog through UiCatalog or KindTraits. focus.json has no other reader and stays here.
    public static class ContentData
    {
        static Dictionary<string, object> enemies = new Dictionary<string, object>(), buildings = new Dictionary<string, object>(), focus;
        static readonly Dictionary<string, object> None = new Dictionary<string, object>();

        static Dictionary<string, object> Load(string name)
        {
            var t = Resources.Load<TextAsset>("Content/" + name);
            return (t != null ? MiniJson.Obj(MiniJson.Parse(t.text)) : null) ?? None;
        }

        public static Dictionary<string, object> Focus => focus ??= Load("focus");

        // The enemies.json and buildings.json texts the bridge loaded for the rules (one load), for the screens' own words.
        public static void HandRows(string enemiesText, string buildingsText)
        {
            enemies = (enemiesText != null ? MiniJson.Obj(MiniJson.Parse(enemiesText)) : null) ?? new Dictionary<string, object>();
            buildings = (buildingsText != null ? MiniJson.Obj(MiniJson.Parse(buildingsText)) : null) ?? new Dictionary<string, object>();
        }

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

        // A row, for its words only (see the header).
        public static Dictionary<string, object> Enemy(string id) => id != null ? MiniJson.Obj(enemies, id) : null;
        public static Dictionary<string, object> Building(string id) => id != null ? MiniJson.Obj(buildings, id) : null;
        // Any building or wall row: walls and gates sit under buildings.json "walls".
        public static Dictionary<string, object> Row(string id) => Building(id) ?? (id != null ? MiniJson.Obj(MiniJson.Obj(buildings, ContentWords.WallsSection), id) : null);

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
        public static List<(string icon, string line)> Passives(string id)
        {
            var l = new List<(string, string)>();
            var row = Row(id);
            if (row != null && row.TryGetValue("passives", out var v) && v is List<object> list)
                foreach (var o in list)
                {
                    var p = o as Dictionary<string, object>;
                    string line = MiniJson.Str(p, "line");
                    if (!string.IsNullOrEmpty(line)) l.Add((MiniJson.Str(p, "icon"), line));
                }
            return l;
        }

        public static Color Colour(string hex, Color or) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : or;
    }
}
