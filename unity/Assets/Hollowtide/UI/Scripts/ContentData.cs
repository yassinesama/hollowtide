using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Content's own files, read once from Resources/Content (19 Nov, Yassine: content JSON is the one source of every value and every
    // strong or weak line; the UI shows them, never types them). enemies.json, buildings.json, items.json and focus.json, as shift-content
    // writes them. A missing or broken file reads as empty.
    public static class ContentData
    {
        static Dictionary<string, object> enemies, buildings, items, focus;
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

        public static Dictionary<string, object> Enemy(string id) => id != null ? MiniJson.Obj(Enemies, id) : null;
        public static Dictionary<string, object> Building(string id) => id != null ? MiniJson.Obj(Buildings, id) : null;

        // Enemy ids in content's order, notes left out.
        public static List<string> EnemyIds()
        {
            var l = new List<string>();
            foreach (var k in Enemies.Keys) if (!k.StartsWith("_")) l.Add(k);
            return l;
        }

        public static Color Colour(string hex, Color or) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : or;
    }
}
