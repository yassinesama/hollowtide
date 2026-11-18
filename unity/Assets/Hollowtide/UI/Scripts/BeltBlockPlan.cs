namespace Hollowtide.UI
{
    // The belt blocks (17 Nov, sim 627ca758, in place of the lever and switch): a gate opened or closed from its card, a filter
    // that turns one item out to the side of the yellow arrow while the rest goes straight on, and a watcher that is on while
    // the belt in front of it is empty. A gate touching a watcher follows it. No Unity in here (make ui-check).
    public static class BeltBlockPlan
    {
        public const string Gate = "belt_gate", Filter = "belt_filter", Watcher = "watcher";

        // Junctions with a side R turns: the overflow's front, the filter's side arrow and the watcher's facing.
        public static bool TurnsWithR(string kind) => kind == "belt_overflow" || kind == Filter || kind == Watcher;
        // Placed blocks that keep a gold arrow on their card: the overflow's front and the filter's side.
        public static bool ShowsFront(string kind) => kind == "belt_overflow" || kind == Filter;

        public static string GateLine(bool open, bool watched) =>
            (open ? "Open: items pass" : "Closed: items wait") + (watched ? "\nDriven by a watcher" : "");
        public static string GateButton(bool open) => open ? "Close" : "Open";

        public static string WatcherLine(bool on) => on ? "On: the belt in front is empty" : "Off: items are passing";

        public static string FilterLine(string itemName) => itemName == null
            ? "Turns nothing aside; everything goes straight on"
            : "Turns " + itemName + " out to the side; the rest goes straight on";
    }
}
