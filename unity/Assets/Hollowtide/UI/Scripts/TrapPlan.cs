using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A trap row lays its free tiles and skips the blocked ones (sim rules 37, 18 Nov): the words say how many are skipped and why.
    public static class TrapPlan
    {
        // ". 2 skipped: a trap is already here, pick another tile"; "" when none is skipped.
        public static string Skipped(int n, IList<string> reasons)
        {
            if (n <= 0) return "";
            string why = reasons != null && reasons.Count > 0 ? ": " + string.Join("; ", reasons).ToLowerInvariant() : "";
            return ". " + n + " skipped" + why;
        }
    }
}
