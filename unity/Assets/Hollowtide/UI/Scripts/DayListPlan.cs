using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The first day's checklist in the plain game (19 Nov, Yassine via design): the guided opening as a short list the player may
    // follow, blocking nothing. Pure, tested in Check~.
    public static class DayListPlan
    {
        // A row's words: content's line for its id, else the id in plain words.
        public static string Line(string id, string contentLine)
        {
            if (!string.IsNullOrEmpty(contentLine)) return contentLine;
            if (string.IsNullOrEmpty(id)) return "";
            var w = id.Replace('_', ' ');
            return char.ToUpperInvariant(w[0]) + w.Substring(1);
        }

        // Its number in front ("1. "), only on a row that can tick (a note like "Tonight: runners and bats" has none).
        public static string Numbered(int n, string line, bool ticks) => ticks ? n + ". " + line : line;

        // What it still needs, "Needs wood 120/200, planks 4/10", or null when the price is met or none is given.
        public static string Needs(IDictionary<string, int> price, Func<string, int> pile, Func<string, string> name)
        {
            if (price == null || price.Count == 0) return null;
            var parts = new List<string>();
            bool short_ = false;
            foreach (var r in PricePlan.Rows(price, pile))
            {
                parts.Add(name(r.item) + " " + r.have + "/" + r.need);
                if (!r.enough) short_ = true;
            }
            return short_ ? "Needs " + string.Join(", ", parts) : null;
        }
    }
}
