using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // One key per bar button, Yassine's final table of 4 Nov (docs/CONTRACT.md section 7a), shown in
    // the icon's corner and, when the name has that letter, highlighted in the name. The camera keeps
    // W A S D and Q E, so no button takes those, nor R (turn), H (find the hero), Tab, C or X (hero).
    // The towers go by number, 1 to 6.
    public static class BarKeys
    {
        static readonly Dictionary<string, char> Letters = new Dictionary<string, char>
        {
            { "belt", 'B' }, { "splitter", 'F' }, { "belt_merge", 'M' },
            { "lumber_camp", 'L' }, { "mine", 'I' },
            { "combiner", 'O' }, { "forge", 'N' }, { "fletcher", 'K' }, { "kiln", 'P' }, { "pot_maker", 'J' },
            { "storehouse", 'T' }, { "barracks", 'U' }, { "outpost", 'Z' },
            { "palisade", 'V' }, { "stone", 'Y' }, { "gate", 'G' },
        };

        static readonly Dictionary<string, int> Digits = new Dictionary<string, int>
        {
            { "arrow_tower", 1 }, { "flame_tower", 2 }, { "frost_tower", 3 }, { "tesla_tower", 4 }, { "holy_tower", 5 }, { "catapult", 6 },
        };

        // Fills key, keyCode, keyLetter and towerDigit on every row shown.
        public static void Assign(List<BarRow> shown)
        {
            foreach (var r in shown)
            {
                r.key = null; r.keyLetter = -1; r.towerDigit = 0; r.keyCode = KeyCode.None;
                if (r.mode == PlaceMode.Dismantle) { r.key = "Bksp"; r.keyCode = KeyCode.Backspace; continue; }
                if (Digits.TryGetValue(r.kind, out int d)) { r.towerDigit = d; continue; }
                char ch;
                if (r.kind == "drill") ch = r.label.StartsWith("Lumber") ? 'L' : 'I';   // the old one-kind drill
                else if (!Letters.TryGetValue(r.kind, out ch)) continue;
                r.key = ch.ToString();
                r.keyCode = KeyCode.A + (ch - 'A');
                r.keyLetter = r.label.ToUpperInvariant().IndexOf(ch);
            }
        }

        // The name with its key letter highlighted ("<color=#ffd34d>L</color>umber camp"), when it has one.
        public static string Highlighted(BarRow r)
        {
            if (r.keyLetter < 0 || r.keyLetter >= r.label.Length) return r.label;
            return r.label.Substring(0, r.keyLetter) + "<color=#ffd34d>" + r.label[r.keyLetter] + "</color>" + r.label.Substring(r.keyLetter + 1);
        }

        // What shows in the icon's corner: the letter, or the tower's number.
        public static string Corner(BarRow r) => r.towerDigit > 0 ? r.towerDigit.ToString() : r.key ?? "";
    }
}
