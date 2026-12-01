using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which key picks what, with no Unity in it so a plain dotnet test can check it against the table in
    // docs/CONTRACT.md section 7a (make ui-check). A letter picks its own row from any mode. The numbers
    // 1 to 7 are the groups (BarGroups); outside build mode the numbers are the saved unit groups, so they pick only in build mode.
    public static class BarKeyMap
    {
        public const string TakeDownKey = "X";   // Backspace still works as a second key (8 Nov, Yassine)
        public const string TakeDownTool = "dismantle";   // the Take down tool's row on the bar (UiCatalog)
        // Attack-move, then a click (10 Nov). A stays the camera's; F (junction) and G (gate) are bar keys,
        // M is the one letter left. One place to change it.
        public const string AttackMoveKey = "M";
        // Turns the building or trap in hand a quarter (UiInput reads it, the ghost's hint says it, card rotate-hint).
        public const string RotateKey = "R";

        // A building's letter is content's "key" (17 Nov, Yassine: no handwritten list); the UI's own tools keep theirs here.
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string> { { TakeDownTool, TakeDownKey } };   // the Repair tool has no letter since 18 Nov: R on a card is Restore
        public static void LoadKeys(IEnumerable<(string kind, string key)> keys)
        {
            Keys.Clear(); Keys[TakeDownTool] = TakeDownKey;
            foreach (var (kind, key) in keys) if (!string.IsNullOrEmpty(kind) && !string.IsNullOrEmpty(key)) Keys[kind] = key.ToUpperInvariant();
        }
        // The letters kept off the bar, named once (FTT-485: the Keys list reads them here): the camera's pan and turn (the camera reads its
        // own keys; these are their names), find the hero, call units and let them go.
        public static readonly string[] CameraPan = { "W", "A", "S", "D" }, CameraTurn = { "Q", "E" };
        public const string FindHeroKey = "H", CallKey = "C", LetGoKey = "V";
        // The keys nothing on the bar may take: the camera's, R (turn), H (find the hero), C and V (units), M (attack-move).
        public static readonly string[] Taken = { CameraPan[0], CameraPan[1], CameraPan[2], CameraPan[3], CameraTurn[0], CameraTurn[1], RotateKey, FindHeroKey, CallKey, LetGoKey, AttackMoveKey };
        // Every building's letter from content, by kind (FTT-485, the Keys list).
        public static IEnumerable<KeyValuePair<string, string>> AllKeys => Keys;

        // What the core has not unlocked cannot be picked, so its key picks nothing.
        public static bool Shown(int rowLevel, int coreLevel) => rowLevel <= coreLevel;

        // A group's list holds only what is unlocked (19 Nov, Yassine: "what is greyed is what you've unlocked but can't buy; you no
        // longer see what the level above offers"). The next level's offer lives on the base's card and in the Tech window.
        public static bool InList(int rowLevel, int coreLevel) => rowLevel <= coreLevel;

        // During First Night a step names the kinds it wants on the bar; stepBar is null outside it. Take down stays on every step,
        // under its X (1 Dec, his words: "I can't use X to remove. We should have it always present"): a step limits what is built, never what is removed.
        // But only once the step shows something to build (1 Dec, his words: "can be displayed once you display the menu bar, not when we move the
        // hero at the beginning just to not confuse").
        public static bool OnStep(string kind, ICollection<string> stepBar) => stepBar == null || stepBar.Contains(kind) || (kind == TakeDownTool && stepBar.Count > 0);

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
        // The groups in bar order, their number keys 1, 2, 3..., and the ones whose button shows their best member: all from
        // content/bar.json (LoadBar, 17 Nov).
        public static readonly List<string> Order = new List<string>();
        static readonly HashSet<string> BestFirst = new HashSet<string>();
        public static void Load(IEnumerable<string> order, IEnumerable<string> bestFirst)
        {
            Order.Clear(); BestFirst.Clear();
            if (order != null) Order.AddRange(order);
            if (bestFirst != null) foreach (var g in bestFirst) BestFirst.Add(g);
        }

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
            int at = Order.IndexOf(group);
            return at >= 0 ? (at + 1).ToString() : null;
        }

        // What the button shows: the one last used while it is unlocked, else the best unlocked, else nothing.
        // A best first group (bar.json "bestFirst") shows its highest level unlocked member, ties in bar order.
        public static string Current(string group, IList<string> members, System.Func<string, bool> unlocked, string lastUsed, System.Func<string, int> level = null)
        {
            if (lastUsed != null && members.Contains(lastUsed) && unlocked(lastUsed)) return lastUsed;
            if (BestFirst.Contains(group) && level != null)
            {
                string best = null;
                foreach (var kind in members) if (unlocked(kind) && (best == null || level(kind) > level(best))) best = kind;
                if (best != null) return best;
            }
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
