using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Content's own files, read once from Resources/Content (19 Nov, Yassine: content JSON is the one source of every value and every
    // strong or weak line; the UI shows them, never types them). enemies.json, buildings.json, items.json and focus.json, as shift-content
    // writes them. A missing or broken file reads as empty.
    public static class ContentData
    {
        static Dictionary<string, object> enemies, buildings, items, focus, words, nodes;
        static readonly Dictionary<string, object> None = new Dictionary<string, object>();

        static Dictionary<string, object> Load(string name)
        {
            var t = Resources.Load<TextAsset>("Content/" + name);
            return (t != null ? MiniJson.Obj(MiniJson.Parse(t.text)) : null) ?? None;
        }

        public static Dictionary<string, object> Enemies => enemies ??= Load("enemies");
        public static Dictionary<string, object> Buildings => buildings ??= Load("buildings");
        public static Dictionary<string, object> Items => items ??= Load("items");
        public static Dictionary<string, object> Focus => focus ??= Load("focus");
        public static Dictionary<string, object> Words => words ??= Load("words");
        public static Dictionary<string, object> Nodes => nodes ??= Load("nodes");
        // A resource node by its row (21 Nov, check B1f): trees or not, and the item it gives. Screens never type a node kind.
        public static bool NodeIsTrees(string kind) => kind != null && NodePlan.IsTrees(MiniJson.Obj(Nodes, kind));
        public static string NodeItem(string kind) => kind != null ? MiniJson.Str(MiniJson.Obj(Nodes, kind), ContentWords.NodeItem) : null;
        // An alert's line from words.json "alerts" (19 Nov: "air": "Aerial attack spotted"), null when content has none.
        // A checklist row's words from words.json "checklist" (19 Nov), null when content has none.
        // The game's name as the player reads it (19 Nov, Yassine: "Feed the Towers"): words.json "game": {"title", "tagline"}, the ONE place
        // that holds it. The menu, the loading screen, the first question and the window title read it here; nothing else types the name.
        // "Hollowtide" is the code name only (folders, namespaces), never shown.
        public static string GameTitle => MiniJson.Str(MiniJson.Obj(Words, "game"), "title") ?? "Feed the Towers";
        public static string GameTagline => MiniJson.Str(MiniJson.Obj(Words, "game"), "tagline") ?? "";
        // The kind whose picture stands for something that has no thing of its own (19 Nov): words.json "pictures", by use
        // ("hurtUnit", "base"). Null when content has none.
        public static string Picture(string use) => MiniJson.Str(MiniJson.Obj(Words, "pictures"), use);
        public static string ChecklistLine(string id) => id != null ? MiniJson.Str(MiniJson.Obj(Words, "checklist"), id) : null;
        public static string AlertLine(string kind) => kind != null ? MiniJson.Str(MiniJson.Obj(Words, "alerts"), kind) : null;

        public static Dictionary<string, object> Enemy(string id) => id != null ? MiniJson.Obj(Enemies, id) : null;
        public static Dictionary<string, object> Building(string id) => id != null ? MiniJson.Obj(Buildings, id) : null;
        // Any building or wall row: walls and gates sit under buildings.json "walls".
        public static Dictionary<string, object> Row(string id) => Building(id) ?? (id != null ? MiniJson.Obj(MiniJson.Obj(Buildings, ContentWords.WallsSection), id) : null);

        // What the screens ask about a kind (KindTraits), read from its row once and kept. A kind content does not have answers no.
        static readonly Dictionary<string, KindTraits> traits = new Dictionary<string, KindTraits>();
        public static KindTraits Traits(string id)
        {
            if (id == null) return KindTraits.None;
            if (!traits.TryGetValue(id, out var t)) traits[id] = t = KindTraits.From(Row(id), NodeIsTrees);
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
        public static string FirstItem() { foreach (var kv in Items) if (!kv.Key.StartsWith("_")) return kv.Key; return null; }
        public static string FirstEnemy() { var l = EnemyIds(); return l.Count > 0 ? l[0] : null; }
        public static string FirstFlyer() => EnemyIds().Find(id => MiniJson.Bool(Enemy(id), "flies"));
        public static string FirstUnit() { var l = UnitIds(); return l.Count > 0 ? l[0] : null; }

        public static Color Colour(string hex, Color or) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : or;
    }
}
