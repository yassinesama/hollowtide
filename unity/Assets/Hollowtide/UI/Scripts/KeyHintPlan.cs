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

        public struct Hint
        {
            public string key;      // the drawn key: "B", "Tab"
            public string point;    // what the arrow points at: "bar:belt", or WeaponPoint
            public string kind;     // the bar kind it picks, null for the weapon
            public string words;    // the line beside the key
            public bool beltExample;   // also play a short belt being drawn
        }

        // The hint for this step, or null when it brings in nothing with a key.
        public static Hint? For(IList<string> allowNow, IList<string> allowBefore, string text, Func<string, string> kindName)
        {
            bool New(string token) => allowNow != null && allowNow.Contains(token) && (allowBefore == null || !allowBefore.Contains(token));
            if (NamesTab(text) || New(WeaponPoint))
                return new Hint { key = "Tab", point = WeaponPoint, words = "Press Tab to swap: the bow shoots by itself from afar, the sword hits hard up close" };
            if (allowNow == null) return null;
            foreach (var token in allowNow)
            {
                if (!New(token)) continue;
                string kind = token == "belt" ? "belt" : token.StartsWith("bar:") ? token.Substring(4) : null;
                if (kind == null) continue;
                string key = BarKeyMap.KeyOf(kind);
                if (key == null) continue;
                string name = kindName != null ? kindName(kind) : kind.Replace('_', ' ');
                if (string.IsNullOrEmpty(name)) name = kind.Replace('_', ' ');
                return new Hint { key = key, point = "bar:" + kind, kind = kind, words = "Press " + key + ", that is " + Article(name) + name.ToLowerInvariant(), beltExample = kind == "belt" };
            }
            return null;
        }

        // "Tab gives the sword": the step talks about the Tab key itself.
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
    }
}
