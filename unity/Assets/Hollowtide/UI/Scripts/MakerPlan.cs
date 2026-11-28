using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Makers that make sense (docs/DESIGN.md, 10 Nov): the maker card shows one rectangle per thing
    // it makes, the item picture with its progress over it, the stocks in and out as "7/10", and why
    // it is stopped in plain words. Pure, tested in Check~.
    public static class MakerPlan
    {
        public const int QueueShown = 5;

        // "7/10", or "7" when the game gives no cap.
        public static string Stock(int count, int cap) => cap > 0 ? count + "/" + cap : count.ToString();

        // The number over a storehouse (26 Nov, his words): what THIS store holds over its most, "72 / 150", never the town total.
        // Its one kind's icon when it holds something, else the store's own picture (itemIcon false) and 0.
        public static (bool itemIcon, string text) StoreCounter(string item, int count, int max) =>
            (item != null, Math.Max(0, count) + (max > 0 ? " / " + max : ""));

        // FTT-455 (his picture of the gallery: the big "22 / 60" boxes covered the stores beside and behind): a store's counter is drawn at the
        // biggest size that lies over no OTHER building. A building is its upright line on the screen, from its foot to its top. The label
        // stands on bottom and is width wide and height tall at scale 1; the sizes are tried big first, then smaller, and never below the last.
        public static readonly float[] StoreLabelSteps = { 1.7f, 1.35f, 1f, 0.75f };

        public static float StoreLabelScale(int selfId, float cx, float bottom, float width, float height, IList<(int id, float x, float foot, float top)> others)
        {
            foreach (var scale in StoreLabelSteps)
            {
                float half = width * scale * 0.5f, top = bottom + height * scale;
                bool covers = false;
                if (others != null)
                    foreach (var o in others)
                        if (o.id != selfId && o.x >= cx - half && o.x <= cx + half && Math.Max(o.foot, bottom) <= Math.Min(o.top, top)) { covers = true; break; }
                if (!covers) return scale;
            }
            return StoreLabelSteps[StoreLabelSteps.Length - 1];
        }

        // A stock at its cap is full (drawn amber: the belt backs up there).
        public static bool Full(int count, int cap) => cap > 0 && count >= cap;

        // Why one thing is not being made, in plain words; null while it runs or the reason is unknown.
        // missing (item to how many short) names the first item for "Waiting for coal".
        public static string Stall(string stall, IDictionary<string, int> missing, Func<string, string> itemName)
        {
            string first = null;
            if (missing != null) foreach (var kv in missing) if (kv.Value > 0) { first = kv.Key; break; }
            string name = first == null ? null : itemName != null ? itemName(first) : first;
            switch (stall)
            {
                case null:
                case "":
                case "none":
                    return name != null ? "Waiting for " + name : null;
                case "no_input":
                case "waiting_for_input":
                    return name != null ? "Waiting for " + name : "Waiting for its inputs";
                case "output_full": return "Output full";
                case "paused": return "Paused";
                case "input_full": return "Inputs full";
                case "node_empty": return "Nothing left to gather here";
                case "frozen": return "Frozen";
                case "no_recipe": return "Nothing to make";
                case "nothing_picked": return "Pick what it takes";
                case "pile_empty": return "The pile is empty";
                case "unit_cap": return "At the unit cap";
                case "queue_full": return "Queue full";
                default: return "Stopped";
            }
        }

        // The queue row: the first five unit kinds and "+3" for the rest, oldest first.
        public static (List<string> shown, int more) Queue(IList<string> queue)
        {
            var shown = new List<string>();
            if (queue == null) return (shown, 0);
            for (int i = 0; i < queue.Count && i < QueueShown; i++) shown.Add(queue[i]);
            return (shown, Math.Max(0, queue.Count - QueueShown));
        }

        // How many rectangles fit on one row of the card (each 52 wide with a 6 gap), at least one.
        public static int PerRow(float width) => Math.Max(1, (int)((width + 6f) / 58f));
    }
}
