using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // A member's own letter, from Yassine's table of 4 Nov (docs/CONTRACT.md section 7a), shown on the
    // icon's corner in its group's list and, when the name has that letter, highlighted in the name. The
    // camera keeps W A S D and Q E, so no row takes those, nor R (turn), H (find the hero), Tab, C or X
    // (hero). A row with no letter is reached through its group's number (BarGroups).
    public static class BarKeys
    {
        // Fills key, keyCode and keyLetter on every row.
        public static void Assign(List<BarRow> rows)
        {
            foreach (var r in rows)
            {
                r.key = null; r.keyLetter = -1; r.keyCode = KeyCode.None;
                if (r.mode == PlaceMode.Dismantle) { r.key = BarKeyMap.TakeDownKey; r.keyCode = KeyCode.Backspace; continue; }
                string key = BarKeyMap.KeyOf(r.kind);
                if (key == null) continue;
                char ch = key[0];
                r.key = key;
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

        // What shows in the icon's corner.
        public static string Corner(BarRow r) => r.key ?? "";
    }
}
