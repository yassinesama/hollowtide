using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Every action on a selected thing's card has a key, shown on its button as a keycap (17 Nov, Yassine: "When clicking on a
    // building, all actions should have a shortcut that you show also on the button itself. Like Rebuild (R)"). One table: the
    // same action has the same key on every card. A card's key works only while that card is open and no tool is in hand, and
    // then it wins over the bar's letter and the global key. The number keys always stay the bar's (17 Nov evening, Yassine:
    // "Take that off, I said letter for building"): the choice rows (a tower's targets, a unit's focus) are clicks, no key.
    // The hero's card is always there, so card keys work only for a thing clicked on purpose (a building, a unit, an enemy).
    // No Unity in here (make ui-check).
    public static class CardKeyPlan
    {
        // R is Restore (18 Nov, Yassine: "easier when you are in a rush during the night"): one press repairs what is hurt and
        // rebuilds what is a ruin, on one thing or a group. Y is free.
        public const string Edit = "E", TakeDown = BarKeyMap.TakeDownKey, Restore = "R", Rebuild = Restore, Upgrade = "U", Pause = "P",
            Keep = "K", Pick = "G", Find = "F", Attack = BarKeyMap.AttackMoveKey, Gate = "L",
            TierUp = "Y";   // a tower's Upgrade, a tier up (19 Nov; U is its Reinforce)   // Open / Close on a belt gate (O is the bar's combiner, so L)
        // The hero's keys work everywhere already; his buttons only show them.
        public const string Weapon = "Tab", Call = "C", LetGo = "V", Recall = "Shift+H";

        // Which actions each card can show at once. The check keeps every card free of two actions on one key.
        public static readonly Dictionary<string, List<string>> Cards = new Dictionary<string, List<string>>
        {
            ["building"] = new List<string> { Edit, TakeDown, Keep, Pause, Find, Pick, Rebuild },
            ["tower"] = new List<string> { Edit, TakeDown, Keep, Upgrade, Rebuild, TierUp },
            ["wall"] = new List<string> { TakeDown, Restore, Upgrade },
            ["base"] = new List<string> { Upgrade },
            ["unit"] = new List<string> { TakeDown },
            ["hero"] = new List<string> { Weapon, Call, LetGo, Recall },
            ["enemy"] = new List<string> { Attack },
            ["gate"] = new List<string> { Gate, Edit, TakeDown },
            ["filter"] = new List<string> { Pick, Edit, TakeDown },
            ["group"] = new List<string> { Restore, Upgrade, TakeDown, Edit },   // a box of buildings: each key acts on every member that can
        };

        // Does a card key win this frame? Only with a thing clicked on purpose; never a number; the hero's card never does.
        public static bool Wins(string key, bool thingSelected) =>
            thingSelected && !string.IsNullOrEmpty(key) && key.Length == 1 && char.IsLetter(key[0]);

        // What the key does when no card is open: the clash a card key wins while its card shows.
        public static string Elsewhere(string key)
        {
            switch (key)
            {
                case Edit: return "Edit (the same action)";
                case TakeDown: return "the Take down tool (the same action)";
                case Restore: return "turns a piece while placing (no tool is in hand while a card works)";
                case Attack: return "attack-move (the same action)";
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
