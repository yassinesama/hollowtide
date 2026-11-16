using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which key picks what, with no Unity in it so a plain dotnet test can check it against the table in
    // docs/CONTRACT.md section 7a (make ui-check). A letter picks its own row from any mode. The numbers
    // 1 to 7 are the groups (BarGroups); outside build mode the numbers are the saved unit groups, so they pick only in build mode.
    public static class BarKeyMap
    {
        public const string TakeDownKey = "X";   // Backspace still works as a second key (8 Nov, Yassine)
        // Attack-move, then a click (10 Nov). A stays the camera's; F (junction) and G (gate) are bar keys,
        // M is the one letter left. One place to change it.
        public const string AttackMoveKey = "M";

        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            { "belt", "B" }, { "belt_junction", "F" },
            { "lumber_camp", "L" }, { "mine", "I" },
            { "combiner", "O" }, { "forge", "N" }, { "kiln", "P" }, { "pot_maker", "J" },
            { "storehouse", "T" }, { "unloader", "K" }, { "barracks", "U" }, { "outpost", "Z" },
            { "gate", "G" }, { "dismantle", TakeDownKey }, { "repair", "Y" },
        };
        // The keys nothing on the bar may take: the camera's, R (turn), H (find the hero), C and V (units), M (attack-move).
        public static readonly string[] Taken = { "W", "A", "S", "D", "Q", "E", "R", "H", "C", "V", AttackMoveKey };

        // What the core has not unlocked cannot be picked, so its key picks nothing.
        public static bool Shown(int rowLevel, int coreLevel) => rowLevel <= coreLevel;

        // A group's list holds what is unlocked and the very next level, grey; anything further stays hidden (Yassine, 7 Nov).
        public static bool InList(int rowLevel, int coreLevel) => rowLevel <= coreLevel + 1;

        // During First Night a step names the kinds it wants on the bar; stepBar is null outside it.
        public static bool OnStep(string kind, ICollection<string> stepBar) => stepBar == null || stepBar.Contains(kind);

        public static string KeyOf(string kind) => Keys.TryGetValue(kind, out var k) ? k : null;
        // Outside build mode the number keys are the saved unit groups (10 Nov; the speeds moved to F1 F2 F3).
        public static bool IsNumber(string key) => key != null && key.Length == 1 && key[0] >= '0' && key[0] <= '9';
        public static bool Picks(string key, bool buildMode) => !string.IsNullOrEmpty(key) && (buildMode || !IsNumber(key));

        // The tool in hand after picking a row: that row, or none when it was already in hand.
        public static T ToolAfter<T>(T current, T picked) where T : class => ReferenceEquals(current, picked) ? null : picked;
    }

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

    // The bar's seven groups (Yassine, 7 Nov). No Unity here so a plain dotnet test can check it (make ui-check).
    public static class BarGroups
    {
        public static readonly string[] Order = { "Belts", "Gather", "Refine", "Store", "Towers", "Walls", "Tools" };

        // Where the best is not simply the first row: the groups that run from plainest to best.
        static readonly Dictionary<string, string[]> BestFirst = new Dictionary<string, string[]>
        {
            { "Towers", new[] { "catapult", "holy_tower", "tesla_tower", "frost_tower", "flame_tower", "arrow_tower" } },
            { "Walls", new[] { "stone", "palisade", "gate" } },
        };

        // Two numbers per thing (16 Nov, Yassine: "if I press 1 and then 1, I get the belt, 1 and then 2, I get the junction"):
        // the group's number opens it, the second number picks its item. An item's number is its place among every member
        // of its group in this run, locked or not, so it never moves when others unlock; 0 when it is not in the group.
        public static int ItemNumber(IList<string> allMembers, string kind) => allMembers == null ? 0 : allMembers.IndexOf(kind) + 1;

        // "1 then 2", or null when the group or the item has no number.
        public static string Chord(string group, IList<string> allMembers, string kind)
        {
            string g = KeyOf(group);
            int n = ItemNumber(allMembers, kind);
            return g != null && n > 0 ? g + " then " + n : null;
        }

        // The second number with a group open: its item (exists true), or null for an item still locked; exists false
        // when the group has no item with that number (the key then opens that number's group instead).
        public static string SecondPick(IList<string> allMembers, int n, System.Func<string, bool> pickable, out bool exists)
        {
            exists = allMembers != null && n >= 1 && n <= allMembers.Count;
            if (!exists) return null;
            string kind = allMembers[n - 1];
            return pickable(kind) ? kind : null;
        }

        // Its number, the same whichever groups are on the bar right now; null for a group outside the seven.
        public static string KeyOf(string group)
        {
            int at = System.Array.IndexOf(Order, group);
            return at >= 0 ? (at + 1).ToString() : null;
        }

        // What the button shows: the one last used while it is unlocked, else the best unlocked, else nothing.
        public static string Current(string group, IList<string> members, System.Func<string, bool> unlocked, string lastUsed)
        {
            if (lastUsed != null && members.Contains(lastUsed) && unlocked(lastUsed)) return lastUsed;
            if (BestFirst.TryGetValue(group, out var best))
                foreach (var kind in best) if (members.Contains(kind) && unlocked(kind)) return kind;
            foreach (var kind in members) if (unlocked(kind)) return kind;
            return null;
        }

        // Where a group's list starts: centred over its button, shifted in when it would leave the screen.
        public static float ListLeft(float buttonCentre, float listWidth, float screenLeft, float screenRight, float margin = 8f)
        {
            float left = buttonCentre - listWidth / 2f;
            if (left + listWidth > screenRight - margin) left = screenRight - margin - listWidth;
            if (left < screenLeft + margin) left = screenLeft + margin;
            return left;
        }

        // The group's key: what the button shows, or with this group in hand the next unlocked one, round
        // and round. A group of one gives itself back, so the key puts the tool down like any other.
        public static string KeyPick(IList<string> members, System.Func<string, bool> unlocked, string shown, string inHand)
        {
            int at = inHand != null ? members.IndexOf(inHand) : -1;
            if (at < 0) return shown;
            for (int step = 1; step <= members.Count; step++)
            {
                var next = members[(at + step) % members.Count];
                if (unlocked(next)) return next;
            }
            return inHand;
        }
    }
}
