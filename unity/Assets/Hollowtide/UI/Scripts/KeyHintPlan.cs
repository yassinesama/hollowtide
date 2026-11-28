using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The tutorial's key lesson (16 Nov, Yassine: "make the first 5 min amazing and understandable"): on a
    // step that brings in something with a shortcut, a drawn key is pressed over and over next to an arrow
    // at the button, with one line ("Press B, that is a belt"). What is new on a step is what it allows that
    // the step before did not; the hero's weapon is the step that names Tab. No Unity in here so a plain
    // dotnet test checks it (make ui-check).
    public static class KeyHintPlan
    {
        public const string WeaponPoint = "hero:weapon";

        // FTT-479 (his play, 28 Nov: step 13 says "under Focus first, pick Flyers" and the Focus first box was not on the screen): a panel the
        // guided spotlight hides whole stays when the step allows the token that names it. The panel, then its token.
        static readonly KeyValuePair<string, string>[] PanelTokens = { new KeyValuePair<string, string>("FocusRow", "focus") };

        public static bool StepKeepsPanel(string panel, ICollection<string> allow)
        {
            if (allow == null) return false;
            foreach (var kv in PanelTokens) if (kv.Key == panel && allow.Contains(kv.Value)) return true;
            return false;
        }

        public struct Hint
        {
            public string key;      // the drawn key: "Tab", or a bar item's group number "1"
            public string key2;     // a bar item's second number (16 Nov: "1 then 1"), null for one key
            public string point;    // what the arrow points at: "bar:belt", or WeaponPoint
            public string kind;     // the bar kind it picks, null for the weapon
            public string words;    // the line beside the key
            public bool beltExample;   // also play a short belt being drawn
        }

        // The hint for this step, or null when it brings in nothing with a key.
        // A token with no colon is a bar kind by its own name (the tutorial allows drawing belts with the belt's name); one
        // that names no button has no key and gives no hint. plainBelt says whether a kind is the belt drawn as a line.
        public static Hint? For(IList<string> allowNow, IList<string> allowBefore, string text, Func<string, string> kindName, Func<string, string> chordOf = null, Func<string, bool> plainBelt = null)
        {
            bool New(string token) => allowNow != null && allowNow.Contains(token) && (allowBefore == null || !allowBefore.Contains(token));
            if (NamesTab(text) || New(WeaponPoint))
                return new Hint { key = "Tab", point = WeaponPoint, words = "Press Tab to swap: the bow shoots by itself from afar, the axe hits hard up close" };
            if (allowNow == null) return null;
            foreach (var token in allowNow)
            {
                if (!New(token)) continue;
                string kind = token.IndexOf(':') < 0 ? token : token == "wall:repair" ? "repair" : token.StartsWith("bar:") ? token.Substring(4) : null;   // the Repair tool, Y (17 Nov, content's repair step)
                if (kind == null) continue;
                // Its two numbers (16 Nov, "1 then 1"), else its own letter.
                string chord = chordOf?.Invoke(kind);
                string key = BarKeyMap.KeyOf(kind), key2 = null;
                if (chord != null) { var parts = chord.Split(new[] { " then " }, StringSplitOptions.None); key = parts[0]; key2 = parts.Length > 1 ? parts[1] : null; }
                if (key == null) continue;
                string name = kindName != null ? kindName(kind) : kind.Replace('_', ' ');
                if (string.IsNullOrEmpty(name)) name = kind.Replace('_', ' ');
                return new Hint { key = key, key2 = key2, point = "bar:" + kind, kind = kind, words = "Press " + key + (key2 != null ? " then " + key2 : "") + ", that is " + Article(name) + name.ToLowerInvariant(), beltExample = plainBelt != null && plainBelt(kind) };
            }
            return null;
        }

        // "Tab gives the axe": the step talks about the Tab key itself.
        static bool NamesTab(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            int i = text.IndexOf("Tab", StringComparison.Ordinal);
            if (i < 0) return false;
            bool before = i == 0 || !char.IsLetter(text[i - 1]);
            bool after = i + 3 >= text.Length || !char.IsLetter(text[i + 3]);
            return before && after;
        }

        static string Article(string name)
        {
            if (string.IsNullOrEmpty(name)) return "a ";
            return "aeiouAEIOU".IndexOf(name[0]) >= 0 ? "an " : "a ";
        }

        // What a guided step lights (16 Nov, Yassine: "the lumber jack and gather are still blinking when I finished"): only
        // the controls this step brings in, never what it merely still allows from earlier steps, and nothing once the step
        // is done or the guided game is over.
        public static List<string> Lit(IList<string> allowNow, IList<string> allowBefore, bool done)
        {
            var list = new List<string>();
            if (done || allowNow == null) return list;
            foreach (var token in allowNow)
                if (token != "hero:move" && !token.StartsWith("place:") && !token.StartsWith("select:") && (allowBefore == null || !allowBefore.Contains(token)) && !list.Contains(token)) list.Add(token);
            return list;
        }

        // The key's press cycle: down for the first part of every period, up the rest. t in seconds.
        public const float Period = 1.2f, Down = 0.22f;
        public static bool Pressed(float t) => t >= 0 && (t % Period) < Down;
        // Two keys pressed in turn: the first in the first half of each period, the second in the second half.
        public static bool PressedFirst(float t) => t >= 0 && (t % Period) < Down;
        public static bool PressedSecond(float t) => t >= 0 && (t % Period) >= Period / 2f && (t % Period) < Period / 2f + Down;
    }
}
