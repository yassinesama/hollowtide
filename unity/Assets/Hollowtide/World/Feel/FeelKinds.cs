using System.Collections.Generic;

namespace Hollowtide.World
{
    // What the feel code asks about a building kind (19 Nov, the refactor's rule: no kind's name typed in drawing code). The
    // answers are the words on the kind's row of the look table (Looks.json "buildings": maker, smoke, fireGlow, gather, store,
    // crew, flash...), read through LookTable and kept here, so a question asked every frame costs one dictionary look.
    // A kind with no row, or a row without the word, answers null.
    public static class FeelKinds
    {
        static readonly Dictionary<(string kind, string key), string> words = new Dictionary<(string, string), string>();
        static readonly Dictionary<(string key, string value), HashSet<string>> sets = new Dictionary<(string, string), HashSet<string>>();

        /// <summary>The word a kind's row gives for a key ("maker" gives saw, wheel, smith, kiln or joiner); null when it has none.</summary>
        public static string Word(string kind, string key)
        {
            if (kind == null) return null;
            if (!words.TryGetValue((kind, key), out var w)) words[(kind, key)] = w = LookTable.BuildingIs(kind, key) ? LookTable.BuildingWord(kind, key) : null;
            return w;
        }

        /// <summary>Whether the kind's row has the key at all (a yes, or any word).</summary>
        public static bool Has(string kind, string key) => Word(kind, key) != null;

        /// <summary>Whether the kind's row gives exactly this word for the key.</summary>
        public static bool Is(string kind, string key, string value) => Word(kind, key) == value;

        /// <summary>The kinds whose row has the key (with this word, when one is given).</summary>
        public static HashSet<string> With(string key, string value = null)
        {
            if (!sets.TryGetValue((key, value), out var s)) sets[(key, value)] = s = new HashSet<string>(LookTable.BuildingsWith(key, value));
            return s;
        }
    }
}
