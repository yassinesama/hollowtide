using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // One key per bar button, shown in the icon's corner and as the highlighted letter in its name.
    // Fixed ones first (Belt B, Belt fork F, Belt merge M, Lumber camp L, Mine I, Storehouse S,
    // Arrow tower A, Wooden wall W, Gate G, Take down Backspace), the towers also 1 to 6 in bar
    // order, then every other button the first free letter of its name. Letters other keys already
    // use are never handed out: R turns, E edits, C and X call and release units, H finds the hero.
    // The full table is in docs/CONTRACT.md section 7a.
    public static class BarKeys
    {
        static readonly HashSet<char> Taken = new HashSet<char> { 'R', 'E', 'C', 'X', 'H' };

        static char Fixed(BarRow r)
        {
            switch (r.kind)
            {
                case "belt": return 'B';
                case "splitter": return 'F';
                case "belt_merge": return 'M';
                case "lumber_camp": return 'L';
                case "mine": return 'I';
                case "drill": return r.label.StartsWith("Lumber") ? 'L' : 'I';
                case "storehouse": return 'S';
                case "arrow_tower": return 'A';
                case "palisade": return 'W';
                case "gate": return 'G';
                default: return '\0';
            }
        }

        // Fills key, keyCode, keyLetter and towerDigit on every row shown, in bar order.
        public static void Assign(List<BarRow> shown)
        {
            var used = new HashSet<char>(Taken);
            foreach (var r in shown) { r.key = null; r.keyLetter = -1; r.towerDigit = 0; r.keyCode = KeyCode.None; }
            foreach (var r in shown)
            {
                if (r.mode == PlaceMode.Dismantle) { r.key = "Bksp"; r.keyCode = KeyCode.Backspace; continue; }
                char f = Fixed(r);
                if (f == '\0' || used.Contains(f)) continue;
                Give(r, f);
                used.Add(f);
            }
            int digit = 1;
            foreach (var r in shown) if (r.isTower && digit <= 6) r.towerDigit = digit++;
            foreach (var r in shown)
            {
                if (r.keyCode != KeyCode.None || r.mode == PlaceMode.Dismantle) continue;
                char pick = '\0';
                foreach (char ch in r.label.ToUpperInvariant()) if (ch >= 'A' && ch <= 'Z' && !used.Contains(ch)) { pick = ch; break; }
                if (pick == '\0' && r.towerDigit > 0) continue;   // a tower without a free letter still has its number
                if (pick == '\0') for (char ch = 'A'; ch <= 'Z'; ch++) if (!used.Contains(ch)) { pick = ch; break; }
                if (pick == '\0') continue;
                Give(r, pick);
                used.Add(pick);
            }
        }

        static void Give(BarRow r, char ch)
        {
            r.key = ch.ToString();
            r.keyCode = KeyCode.A + (ch - 'A');
            r.keyLetter = r.label.ToUpperInvariant().IndexOf(ch);
        }

        // The name with its key letter highlighted ("<color=#ffd34d>L</color>umber camp").
        public static string Highlighted(BarRow r)
        {
            if (r.keyLetter < 0 || r.keyLetter >= r.label.Length) return r.label;
            return r.label.Substring(0, r.keyLetter) + "<color=#ffd34d>" + r.label[r.keyLetter] + "</color>" + r.label.Substring(r.keyLetter + 1);
        }

        // What shows in the icon's corner: the letter, and the tower's number after it ("A 1").
        public static string Corner(BarRow r)
        {
            string s = r.key ?? "";
            if (r.towerDigit > 0) s = s.Length > 0 ? s + " " + r.towerDigit : r.towerDigit.ToString();
            return s;
        }
    }
}
