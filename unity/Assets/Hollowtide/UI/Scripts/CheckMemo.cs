using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The game's last answer to each command, kept on our side (15 Nov, Yassine's group panel shake: for one frame in a
    // few, every answer went back to "no answer yet" at once, so prices emptied and buttons disabled for that frame).
    // A command the game has answered before keeps showing that answer while the game has none; only a first ever ask
    // shows as waiting. Commands are told apart by their type and every field. Answers not asked for a few seconds are
    // let go two lists at a time, never all at once, so nothing that is on screen blinks when old ones go.
    public static class CheckMemo
    {
        const float Keep = 4f;
        static Dictionary<string, UiResult> now = new Dictionary<string, UiResult>(), before = new Dictionary<string, UiResult>();
        static float swappedAt;

        // The command as text: its type, then every public field in order, lists item by item.
        static readonly Dictionary<System.Type, System.Reflection.FieldInfo[]> fieldsOf = new Dictionary<System.Type, System.Reflection.FieldInfo[]>();
        static readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
        public static string Key(UiCommand cmd)
        {
            var type = cmd.GetType();
            if (!fieldsOf.TryGetValue(type, out var fields))
            {
                fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                System.Array.Sort(fields, (x, y) => string.CompareOrdinal(x.Name, y.Name));
                fieldsOf[type] = fields;
            }
            sb.Clear();
            sb.Append(type.Name);
            foreach (var f in fields) { sb.Append('|').Append(f.Name).Append('='); Add(f.GetValue(cmd)); }
            return sb.ToString();
        }
        static void Add(object v)
        {
            if (v == null) { sb.Append('~'); return; }
            if (v is string str) { sb.Append('"').Append(str).Append('"'); return; }
            if (v is Vector2 p) { sb.Append(p.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); return; }
            if (v is float fl) { sb.Append(fl.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); return; }
            if (v is System.Collections.IDictionary d)
            {
                var keys = new List<string>();
                foreach (System.Collections.DictionaryEntry e in d) keys.Add(e.Key + ":" + e.Value);
                keys.Sort(string.CompareOrdinal);
                sb.Append('{').Append(string.Join(";", keys)).Append('}');
                return;
            }
            if (v is System.Collections.IEnumerable list) { sb.Append('['); foreach (var x in list) { Add(x); sb.Append(';'); } sb.Append(']'); return; }
            sb.Append(System.Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture));
        }

        // True with the game's answer, or the last one it gave for the same command; false only before any answer.
        public static bool TryCheck(IUiGame game, UiCommand cmd, out UiResult result)
        {
            if (Time.unscaledTime - swappedAt > Keep)
            {
                var t = before; before = now; now = t; now.Clear();
                swappedAt = Time.unscaledTime;
            }
            string key = Key(cmd);
            bool known = game.TryCheck(cmd, out result) && result.reason != "unchecked";
            if (known) { now[key] = result; return true; }
            if (now.TryGetValue(key, out result)) return true;
            if (before.TryGetValue(key, out result)) { now[key] = result; return true; }
            result = default;
            return false;
        }

        // Shots: how many answers are kept.
        public static int Count => now.Count + before.Count;
    }
}
