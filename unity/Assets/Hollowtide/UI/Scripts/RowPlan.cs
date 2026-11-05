using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Drag to lay a row (forks every metre, towers every 2 m), worked out with no Unity in it so a
    // plain dotnet test can check it (make ui-check). The row is one straight line from the first
    // spot, north, south, east or west, whichever way the drag went furthest.
    public static class RowPlan
    {
        public const float ForkStep = 1f, TowerStep = 2f;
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
        // whole drag moves with the snap, so a click 0.9 m off a socket stays one spot.
        public static List<(float x, float y)> Dragged(float snappedX, float snappedY, float pressedX, float pressedY, float releasedX, float releasedY, float step) =>
            Spots(snappedX, snappedY, releasedX + snappedX - pressedX, releasedY + snappedY - pressedY, step);

        // Adds a spot's cost to what the row has spent so far, when the pile still covers it. Each
        // spot alone may pass the game's check while the row as a whole runs out; those are skipped.
        // missing names the item that ran out.
        public static bool Pay(Dictionary<string, int> spent, IEnumerable<KeyValuePair<string, int>> cost, Func<string, int> pile, out string missing)
        {
            missing = null;
            foreach (var kv in cost)
                if ((spent.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value > pile(kv.Key)) { missing = kv.Key; return false; }
            foreach (var kv in cost) spent[kv.Key] = (spent.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
            return true;
        }

        // The sim's side (0 north, 1 east, 2 south, 3 west) of the neighbour, like its SideToward.
        public static int SideToward(float fromX, float fromY, float toX, float toY)
        {
            float dx = toX - fromX, dy = toY - fromY;
            return Math.Abs(dx) >= Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 0 : 2);
        }

        // The game checks each spot against the world as it is, so it cannot know about the row's
        // earlier forks. This adds that one link, by the sim's rule: a fork already fed feeds this
        // one, otherwise this one feeds it. own is what the game said for the spot alone; fed comes
        // back for the next spot in the row. neighbourSide is -1 for the first fork of the row.
        public static List<PlanLink> ForkInRow(IList<PlanLink> own, int neighbourSide, bool neighbourFed, out bool fed)
        {
            var list = new List<PlanLink>(own);
            fed = neighbourSide >= 0 && neighbourFed;
            bool sideTaken = false;
            foreach (var l in list)
            {
                if (!l.outFlow) fed = true;
                if (l.side == neighbourSide) sideTaken = true;
            }
            if (neighbourSide >= 0 && !sideTaken) list.Add(new PlanLink(neighbourSide, !neighbourFed));
            return list;
        }
    }
}
