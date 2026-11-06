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
            { "combiner", "O" }, { "forge", "N" }, { "fletcher", "K" }, { "kiln", "P" }, { "pot_maker", "J" },
            { "storehouse", "T" }, { "barracks", "U" }, { "outpost", "Z" },
            { "palisade", "V" }, { "stone", "Y" }, { "gate", "G" },
            { "arrow_tower", "1" }, { "flame_tower", "2" }, { "frost_tower", "3" }, { "tesla_tower", "4" }, { "holy_tower", "5" }, { "catapult", "6" },
            // Every letter was taken, so these three are numbers too, and like the towers they pick in build mode.
            { "sawmill", "7" }, { "mason", "8" }, { "plank", "9" },
            { "dismantle", TakeDownKey },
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

    public class BarMap<T> where T : class
    {
        readonly List<(string key, T row)> slots = new List<(string, T)>();

        public int Count => slots.Count;
        public void Add(string key, T row) => slots.Add((key, row));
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
