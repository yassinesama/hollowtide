using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // One kind a garrison barracks keeps (FTT-311): what is wanted (0 to max), how many of it are alive (inside or out), the fire level it opens at.
    public class UiGarrisonLine
    {
        public string unit;                  // the unit kind as the rules name it (the icon and words come from the catalog)
        public int wanted, max, here, fromLevel;
    }

    // What a press sends: the rules' SetGarrisonWanted, as plain numbers (the bridge maps it to the command).
    public class GarrisonOrder { public int id; public string unit; public int count; }

    // The barracks card's words and presses (FTT-311, his words: the barracks shows how many are inside, he selects how many of each, it says how
    // much must come). Every number comes from the bridge; nothing is worked out here. No Unity in here (make ui-check).
    public static class BarracksCardPlan
    {
        // First line: the fish of the last minute and how many soldiers that feeds; the warning colour when it feeds fewer than are alive.
        public static (string text, bool warn) Fish(int fedLastMinute, int feeds, int alive, string fedItem) =>
            (fedLastMinute + (string.IsNullOrEmpty(fedItem) ? "" : " " + fedItem) + " a minute: " + feeds + " can fight", feeds < alive);   // fedItem: the name of the item its row says it is fed

        // The lines the fire level allows now, in the list's order.
        public static List<UiGarrisonLine> Shown(IEnumerable<UiGarrisonLine> lines, int fireLevel)
        {
            var list = new List<UiGarrisonLine>();
            foreach (var l in lines) if (l.fromLevel <= fireLevel) list.Add(l);
            return list;
        }

        // The wanted number after a press of minus (-1) or plus (+1); -1 when the press does nothing (the button is off).
        public static int Step(UiGarrisonLine l, int delta)
        {
            int to = l.wanted + delta;
            return to < 0 || to > l.max ? -1 : to;
        }

        public static GarrisonOrder Order(int barracksId, UiGarrisonLine l, int delta)
        {
            int to = Step(l, delta);
            return to < 0 ? null : new GarrisonOrder { id = barracksId, unit = l.unit, count = to };
        }

        // The presses not yet drawn (Codex review of the final build): five quick minus presses from 10 send 9, 8, 7, 6, 5, not 9 five times.
        // A pending number per row stands until the drawn one reaches it (Settle) or another barracks is picked.
        public class PressTracker
        {
            readonly List<int> pending = new List<int>();   // one per row, as many rows as the garrison lists
            int barracks;
            void Room(int row) { while (pending.Count <= row) pending.Add(-1); }
            public int Wanted(int row, UiGarrisonLine l) { Room(row); return pending[row] >= 0 ? pending[row] : l.wanted; }
            public void Settle(int row, UiGarrisonLine l) { Room(row); if (pending[row] == l.wanted) pending[row] = -1; }
            public GarrisonOrder Press(int row, int barracksId, UiGarrisonLine l, int delta)
            {
                if (barracksId != barracks) { barracks = barracksId; for (int i = 0; i < pending.Count; i++) pending[i] = -1; }
                Room(row);
                int to = Wanted(row, l) + delta;
                if (to < 0 || to > l.max) return null;
                pending[row] = to;
                return new GarrisonOrder { id = barracksId, unit = l.unit, count = to };
            }
        }

        // "30 wood still to come, 10 coal still to come", or "Full" when nothing is missing (the bridge's numbers, per item).
        public static string ToCome(IDictionary<string, int> missing, Func<string, string> itemName)
        {
            var parts = new List<string>();
            foreach (var kv in missing) if (kv.Value > 0) parts.Add(kv.Value + " " + itemName(kv.Key) + " still to come");
            return parts.Count == 0 ? "Full" : string.Join(", ", parts);
        }
    }
}
