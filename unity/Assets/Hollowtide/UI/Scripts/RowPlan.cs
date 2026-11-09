using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Drag to lay a row, one piece per tile, worked out with no Unity in it so a plain dotnet test
    // can check it (make ui-check). The row is one straight line from the first spot, north, south,
    // east or west, whichever way the drag went furthest. step is the tile's size in world units.
    public static class RowPlan
    {
        public const int MaxSpots = 40;   // a row longer than this stops there: every spot asks the game each frame

        public static List<(float x, float y)> Spots(float fromX, float fromY, float toX, float toY, float step, int max = MaxSpots)
        {
            float dx = toX - fromX, dy = toY - fromY;
            bool across = Math.Abs(dx) >= Math.Abs(dy);
            float len = across ? dx : dy;
            int n = Math.Min((int)Math.Floor(Math.Abs(len) / step + 0.5f), max - 1);
            float sign = len < 0 ? -step : step;
            var list = new List<(float x, float y)>(n + 1);
            for (int i = 0; i <= n; i++) list.Add(across ? (fromX + i * sign, fromY) : (fromX, fromY + i * sign));
            return list;
        }

        // The spots of a drag from pressed to released whose first spot snapped somewhere else: the
        // whole drag moves with the snap, so a click anywhere on a tile stays one spot.
        public static List<(float x, float y)> Dragged(float snappedX, float snappedY, float pressedX, float pressedY, float releasedX, float releasedY, float step) =>
            Spots(snappedX, snappedY, releasedX + snappedX - pressedX, releasedY + snappedY - pressedY, step);

        // Adds a spot's cost to what the row has spent so far, when the pile still covers it. Each
        // spot alone may pass the game's check while the row as a whole runs out; those are skipped.
        // missing names the item that ran out.
        public static bool Pay(Dictionary<string, int> spent, IEnumerable<KeyValuePair<string, int>> cost, Func<string, int> pile, out string missing)
        {
            // Planks stand in for wood (WoodPay, 8 Nov).
            var total = new Dictionary<string, double>();
            foreach (var kv in spent) total[kv.Key] = kv.Value;
            foreach (var kv in cost) total[kv.Key] = (total.TryGetValue(kv.Key, out var t) ? t : 0) + kv.Value;
            missing = WoodPay.FirstShort(total, pile);
            if (missing != null) return false;
            foreach (var kv in cost) spent[kv.Key] = (spent.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
            return true;
        }
    }
}
