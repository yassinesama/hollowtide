using System.Collections.Generic;

namespace Hollowtide.UI
{
    // 1 Dec (his ask: "bullet points so the data is formated with beginner friendly bits and use icon instead of words so people can hover"):
    // a building's "what" (content/buildings.json, written by content/building_about.py) is its one sentence summary on the first line, then
    // one "<tag>: <fact>" per line. The bar's tooltip and the Book show the summary; the card draws each fact as an icon whose hover says it.
    // Pure, tested in Check~ (AboutPlanTests).
    public static class AboutPlan
    {
        public struct Fact { public string tag, icon, title, line; }

        // The tags, their icon (group/name) and what the hover calls them, in the order the card shows them.
        static readonly (string tag, string icon, string title)[] Tags =
        {
            ("in", "Controls/call", "Goes in"), ("out", "Controls/letgo", "Comes out"), ("place", "Controls/map", "Where it goes"),
            ("range", "Controls/circle", "Reach"), ("targets", "Controls/strongest", "Good against"), ("night", "Controls/moon", "At night"),
            ("hero", "Units/hero", "Your hero"), ("limit", "Controls/lock", "Limits"), ("tip", "Controls/star", "Tip"),
        };

        public static string Summary(string what)
        {
            if (string.IsNullOrEmpty(what)) return what ?? "";
            int nl = what.IndexOf('\n');
            return nl < 0 ? what : what.Substring(0, nl);
        }

        public static List<Fact> Facts(string what)
        {
            var list = new List<Fact>();
            if (string.IsNullOrEmpty(what)) return list;
            var lines = what.Split('\n');
            foreach (var (tag, icon, title) in Tags)
                for (int i = 1; i < lines.Length; i++)
                {
                    int colon = lines[i].IndexOf(':');
                    if (colon <= 0 || lines[i].Substring(0, colon).Trim() != tag) continue;
                    list.Add(new Fact { tag = tag, icon = icon, title = title, line = lines[i].Substring(colon + 1).Trim() });
                }
            return list;
        }
    }
}
