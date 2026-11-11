using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Focus first (docs/DESIGN.md, 11 Nov): a selected group (units, towers, the hero, or a mix) picks
    // which enemies it shoots before the others. The sim's words (sim FocusWords): nearest, boss,
    // flyers, ranged, lowest_hp; a bare enemy kind also works; null clears. Pure, tested in Check~.
    public static class FocusPlan
    {
        public static readonly string[] Words = { "nearest", "boss", "flyers", "ranged", "lowest_hp" };

        // The button's word.
        public static string Label(string word)
        {
            switch (word)
            {
                case "nearest": return "Nearest";
                case "boss": return "Boss";
                case "flyers": return "Flyers";
                case "ranged": return "Archers";
                case "lowest_hp": return "Weakest";
                default: return string.IsNullOrEmpty(word) ? "Off" : word.Replace('_', ' ');
            }
        }

        // The hover words.
        public static string Tip(string word)
        {
            switch (word)
            {
                case "nearest": return "Shoot the nearest enemy first";
                case "boss": return "Shoot the boss first";
                case "flyers": return "Shoot flying enemies first";
                case "ranged": return "Shoot archers and other enemies that shoot from afar first";
                case "lowest_hp": return "Finish off the enemy with the least health first";
                default: return "Click the lit button again to go back to the normal choice";
            }
        }

        // What the row lights for a selection: the one word they all share, or null when none is set.
        // mixed is true when they do not agree (then nothing is lit and a click sets them all).
        public static string Common(IList<string> focuses, out bool mixed)
        {
            mixed = false;
            if (focuses == null || focuses.Count == 0) return null;
            string first = Norm(focuses[0]);
            for (int i = 1; i < focuses.Count; i++)
                if (Norm(focuses[i]) != first) { mixed = true; return null; }
            return first;
        }

        // A click on a button: the lit one clears, any other sets.
        public static string Click(string lit, string clicked) => lit != null && lit == clicked ? null : clicked;

        // A tower's card has one row that merges its target rules and the focus words (design, 11 Nov):
        // Nearest, Strongest, Furthest along, Weakest, Boss, Flyers, Archers. Each slot is a target rule
        // (its UiTargetRule number, focus null) or a focus word (rule -1).
        public static readonly (int rule, string focus)[] TowerRow =
        {
            (4, null), (0, null), (1, null), (2, null), (-1, "boss"), (3, null), (-1, "ranged"),
        };

        // Which slot is lit: the focus when one is set (nearest, weakest and flyers share the rule's
        // slot), else the target rule. -1 when the focus is an enemy kind with no slot of its own.
        public static int TowerLit(int targetRule, string focus)
        {
            if (!string.IsNullOrEmpty(focus))
            {
                if (focus == "nearest") return 0;
                if (focus == "lowest_hp") return 3;
                if (focus == "flyers") return 5;
                for (int i = 0; i < TowerRow.Length; i++) if (TowerRow[i].focus == focus) return i;
                return -1;
            }
            for (int i = 0; i < TowerRow.Length; i++) if (TowerRow[i].rule == targetRule) return i;
            return -1;
        }

        static string Norm(string w) => string.IsNullOrEmpty(w) ? null : w;
    }
}
