using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Every action on a selected thing's card has a key, shown on its button as a keycap (17 Nov, Yassine: "When clicking on a
    // building, all actions should have a shortcut that you show also on the button itself. Like Rebuild (R)"). One table: the
    // same action has the same key on every card. A card's key works only while that card is open and no tool is in hand, and
    // then it wins over the bar's letter or number and the global key. No Unity in here (make ui-check).
    public static class CardKeyPlan
    {
        public const string Edit = "E", TakeDown = BarKeyMap.TakeDownKey, Repair = "Y", Rebuild = "R", Upgrade = "U", Pause = "P",
            Keep = "K", Pick = "G", Find = "F", Attack = BarKeyMap.AttackMoveKey, Lever = "L";
        // The hero's keys work everywhere already; his buttons only show them.
        public const string Weapon = "Tab", Call = "C", LetGo = "V", Recall = "Shift+H";

        // A choice row (a tower's targets, a unit's focus): the first choice is 1, the next 2, and so on.
        public static string Slot(int i) => (i + 1).ToString();
        public const int TowerSlots = 7, UnitSlots = 5;

        // Which actions each card can show at once. The check keeps every card free of two actions on one key.
        public static readonly Dictionary<string, List<string>> Cards = new Dictionary<string, List<string>>
        {
            ["building"] = new List<string> { Edit, TakeDown, Keep, Pause, Find, Pick, Rebuild },
            ["tower"] = WithSlots(TowerSlots, Edit, TakeDown, Keep, Upgrade, Rebuild),
            ["wall"] = new List<string> { TakeDown, Repair, Upgrade, Rebuild },
            ["base"] = new List<string> { Upgrade },
            ["unit"] = WithSlots(UnitSlots, TakeDown),
            ["hero"] = new List<string> { Weapon, Call, LetGo, Recall },
            ["enemy"] = new List<string> { Attack },
            ["lever"] = new List<string> { Lever, Edit, TakeDown },
        };

        static List<string> WithSlots(int n, params string[] keys)
        {
            var l = new List<string>(keys);
            for (int i = 0; i < n; i++) l.Add(Slot(i));
            return l;
        }

        // What the key does when no card is open: the clash a card key wins while its card shows.
        public static string Elsewhere(string key)
        {
            switch (key)
            {
                case Edit: return "Edit (the same action)";
                case TakeDown: return "the Take down tool (the same action)";
                case Repair: return "the Repair tool (the same action)";
                case Rebuild: return "turns a piece while placing (no tool is in hand while a card works)";
                case Attack: return "attack-move (the same action)";
                case "1": case "2": case "3": case "4": case "5": case "6": case "7": return "the bar's group " + key;
                default: return "a bar letter";
            }
        }

        // Keys used twice on one card, empty when none.
        public static List<string> Twice(IEnumerable<string> keys)
        {
            var seen = new HashSet<string>(); var twice = new List<string>();
            foreach (var k in keys) if (!seen.Add(k) && !twice.Contains(k)) twice.Add(k);
            return twice;
        }
    }
}
