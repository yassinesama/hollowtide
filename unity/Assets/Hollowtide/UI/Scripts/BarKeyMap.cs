using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which key and which click picks which bar button, with no Unity in it so a plain dotnet test can
    // check it against the table in docs/CONTRACT.md section 7a (make ui-check). Every bar letter picks
    // its tool from any mode. The bar numbers pick only in build mode: 1 2 3 are the speeds outside it.
    public static class BarKeyMap
    {
        public const string TakeDownKey = "Bksp";

        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            { "belt", "B" }, { "splitter", "F" }, { "belt_merge", "M" },
            { "lumber_camp", "L" }, { "mine", "I" },
            { "combiner", "O" }, { "forge", "N" }, { "kiln", "P" }, { "pot_maker", "J" },
            { "storehouse", "T" }, { "unloader", "K" }, { "barracks", "U" }, { "outpost", "Z" },
            { "palisade", "V" }, { "plank", "V" }, { "stone", "V" }, { "gate", "G" },
            { "arrow_tower", "1" }, { "flame_tower", "1" }, { "frost_tower", "1" }, { "tesla_tower", "1" }, { "holy_tower", "1" }, { "catapult", "1" },
            // Every letter was taken, so these two are numbers too, and like the towers they pick in build mode.
            { "sawmill", "7" }, { "mason", "8" },
            { "dismantle", TakeDownKey }, { "repair", "Y" },
        };

        // The keys nothing on the bar may take: the camera's, R (turn), H (find the hero), C and X (units).
        public static readonly string[] Taken = { "W", "A", "S", "D", "Q", "E", "R", "H", "C", "X" };

        // What the core has not unlocked is not on the bar at all, so its key picks nothing.
        public static bool Shown(int rowLevel, int coreLevel) => rowLevel <= coreLevel;

        // During First Night a step names the kinds it wants on the bar; stepBar is null outside it.
        public static bool OnStep(string kind, ICollection<string> stepBar) => stepBar == null || stepBar.Contains(kind);

        public static string KeyOf(string kind) => Keys.TryGetValue(kind, out var k) ? k : null;
        public static bool IsDigit(string key) => key != null && key.Length == 1 && char.IsDigit(key[0]);
        public static bool Picks(string key, bool buildMode) => !string.IsNullOrEmpty(key) && (buildMode || !IsDigit(key));
    }

    // The buttons of the bar in order. A key press and a click both come through here, so they cannot
    // pick different rows.
    // Does this run have a unit? The map's ring can be higher than the run's (First Night runs ring 0
    // on a bigger map), and the run's building kinds tell its real ring: a unit needs one of its ring.
    public static class RunRing
    {
        public static bool HasUnit(int unitRing, int mapRing, IEnumerable<int> loadedRings)
        {
            if (unitRing > mapRing) return false;
            bool any = false;
            int top = 0;
            foreach (var r in loadedRings) { any = true; if (r > top) top = r; }
            return !any || unitRing <= top;
        }
    }

    // How the bar's groups fall into lines. With a mouse, all on one line. On a phone two lines:
    // what makes things, then what defends and the tools, so the buttons can be big.
    public static class BarLayout
    {
        static readonly HashSet<string> Second = new HashSet<string> { "Towers", "Walls", "Tools" };

        public static List<List<string>> Lines(IEnumerable<string> groups, bool touch)
        {
            var first = new List<string>(); var second = new List<string>();
            foreach (var g in groups) (touch && Second.Contains(g) ? second : first).Add(g);
            var lines = new List<List<string>>();
            if (first.Count > 0) lines.Add(first);
            if (second.Count > 0) lines.Add(second);
            return lines;
        }
    }

    // Variants that share one bar button: the Walls and the Towers (Yassine, 6 Nov). Each list runs
    // from plainest to best, and no Unity here so a plain dotnet test can check it (make ui-check).
    public static class BarFamilies
    {
        static readonly string[][] All =
        {
            new[] { "palisade", "plank", "stone" },
            new[] { "arrow_tower", "flame_tower", "frost_tower", "tesla_tower", "holy_tower", "catapult" },
        };

        // The family a kind belongs to, or null for a kind with a button of its own.
        public static string[] Of(string kind)
        {
            foreach (var f in All) if (System.Array.IndexOf(f, kind) >= 0) return f;
            return null;
        }

        // What the slot shows: the one last used while it is unlocked, else the best unlocked, else nothing.
        public static string Current(string[] family, System.Func<string, bool> unlocked, string lastUsed)
        {
            if (lastUsed != null && System.Array.IndexOf(family, lastUsed) >= 0 && unlocked(lastUsed)) return lastUsed;
            for (int i = family.Length - 1; i >= 0; i--) if (unlocked(family[i])) return family[i];
            return null;
        }

        // The family key: what the slot shows, or with this family in hand the next unlocked one, round
        // and round. A family of one gives itself back, so the key puts the tool down like any other.
        public static string KeyPick(string[] family, System.Func<string, bool> unlocked, string shown, string inHand)
        {
            int at = inHand != null ? System.Array.IndexOf(family, inHand) : -1;
            if (at < 0) return shown;
            for (int step = 1; step <= family.Length; step++)
            {
                var next = family[(at + step) % family.Length];
                if (unlocked(next)) return next;
            }
            return inHand;
        }
    }

    public class BarMap<T> where T : class
    {
        readonly List<(string key, T row)> slots = new List<(string, T)>();

        public int Count => slots.Count;
        public void Add(string key, T row) => slots.Add((key, row));
        public void Set(int index, string key, T row) => slots[index] = (key, row);   // a family slot changed variant
        public T Click(int index) => slots[index].row;

        public T Press(string key, bool buildMode)
        {
            if (!BarKeyMap.Picks(key, buildMode)) return null;
            foreach (var s in slots) if (s.key == key) return s.row;
            return null;
        }

        // The tool in hand after picking a row: that row, or none when it was already in hand.
        public static T ToolAfter(T current, T picked) => ReferenceEquals(current, picked) ? null : picked;
    }
}
