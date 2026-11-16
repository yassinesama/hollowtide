using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The next level's price as the chapter's goal, always on screen beside "Level N" (16 Nov, design: "300 wood to level 2"
    // is the main goal of each chapter). Pictures of each item with "180 / 300" and one bar for the whole price.
    // No Unity in here so a plain dotnet test checks it (make ui-check).
    public static class LevelGoalPlan
    {
        // "180 / 300": what the pile holds, capped at the need, over the need.
        public static string Words(int have, int need) => Math.Min(Math.Max(have, 0), need) + " / " + need;

        // The whole price filled, 0 to 1: every item's part counted up to its need, over the sum of the needs.
        public static float Fill(IList<(string item, int need)> bill, Func<string, int> pile)
        {
            int total = 0, got = 0;
            if (bill == null) return 0f;
            foreach (var (item, need) in bill)
            {
                if (need <= 0) continue;
                total += need;
                got += Math.Min(Math.Max(pile(item), 0), need);
            }
            return total == 0 ? 1f : got / (float)total;
        }
    }
}
