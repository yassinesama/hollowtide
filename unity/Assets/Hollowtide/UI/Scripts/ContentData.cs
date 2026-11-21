using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Content's own files, read once from Resources/Content (19 Nov, Yassine: content JSON is the one source of every value and every
    // strong or weak line; the UI shows them, never types them). enemies.json, buildings.json, items.json and focus.json, as shift-content
    // writes them. A missing or broken file reads as empty.
    public static class ContentData
    {
        static Dictionary<string, object> enemies, buildings, focus;
        static readonly Dictionary<string, object> None = new Dictionary<string, object>();

        static Dictionary<string, object> Load(string name)
        {
            var t = Resources.Load<TextAsset>("Content/" + name);
            return (t != null ? MiniJson.Obj(MiniJson.Parse(t.text)) : null) ?? None;
        }

        public static Dictionary<string, object> Enemies => enemies ??= Load("enemies");
        public static Dictionary<string, object> Buildings => buildings ??= Load("buildings");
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

        public static Dictionary<string, object> Enemy(string id) => id != null ? MiniJson.Obj(Enemies, id) : null;
        public static Dictionary<string, object> Building(string id) => id != null ? MiniJson.Obj(Buildings, id) : null;
        // Any building or wall row: walls and gates sit under buildings.json "walls".
        public static Dictionary<string, object> Row(string id) => Building(id) ?? (id != null ? MiniJson.Obj(MiniJson.Obj(Buildings, ContentWords.WallsSection), id) : null);

        // What the screens ask about a kind (KindTraits), read from its row once and kept. A kind content does not have answers no.
        static readonly Dictionary<string, KindTraits> traits = new Dictionary<string, KindTraits>();
        public static KindTraits Traits(string id)
        {
            if (id == null) return KindTraits.None;
            if (!traits.TryGetValue(id, out var t)) traits[id] = t = KindTraits.From(Row(id));
            return t;
        }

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

        // Enemy ids in content's order, notes left out.
        public static List<string> EnemyIds()
        {
            var l = new List<string>();
            foreach (var k in Enemies.Keys) if (!k.StartsWith("_")) l.Add(k);
            return l;
        }

        // Unit ids in content's order (units.json), notes left out.
        static Dictionary<string, object> units;
        public static List<string> UnitIds()
        {
            var l = new List<string>();
            foreach (var k in (units ??= Load("units")).Keys) if (!k.StartsWith("_")) l.Add(k);
            return l;
        }

        // The kind that stands for its family where a screen needs one picture and no thing is in hand: content's first
        // monster, its first monster that flies, its first unit. Null when content has none.
        public static string FirstEnemy() { var l = EnemyIds(); return l.Count > 0 ? l[0] : null; }
        public static string FirstFlyer() => EnemyIds().Find(id => MiniJson.Bool(Enemy(id), "flies"));
        public static string FirstUnit() { var l = UnitIds(); return l.Count > 0 ? l[0] : null; }

        public static Color Colour(string hex, Color or) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : or;
    }
}
