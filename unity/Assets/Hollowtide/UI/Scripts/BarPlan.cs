using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The build bar, from content only (17 Nov, Yassine: "No handwritten plz, have a group based logic"). Each building and
    // wall says its "group"; content/bar.json lists the groups in bar order (that order is the number keys). The order inside
    // a group is content's "barOrder", else level, then total cost. A building whose group is missing or unknown goes in a
    // visible "?" group, never quietly into Tools. "hidden" is for what is never on the bar (the fire, the belt bridge, the
    // stone gate the gate tool becomes). The bridge reads content into these plain lists. No Unity in here (make ui-check).
    public class BarEntry
    {
        public string name, label, hint, group, contentKind;
        public string shape;   // content's shape word (17 Nov, ContentWords): a belt line or a junction; walls know from the walls list
        public string icon;    // content's icon path under Icons, when it has one
        public string key;     // content's bar letter, when it has one
        public int level, ring;
        public float order = float.NaN, costSum;
        public bool wall;   // from content's walls section
        public bool gate;   // a wall kind with a fixed length (content "width"), or named gate
    }

    public class BarGroup { public string id, label, icon; public bool bestFirst; }

    public static class BarPlan
    {
        public const string Unknown = "?", Hidden = "hidden", Tools = "tools";

        static int IndexOf(IList<BarGroup> groups, string id)
        {
            if (groups == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < groups.Count; i++) if (string.Equals(groups[i].id, id, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public static bool IsHidden(BarEntry e) => string.Equals(e.group, Hidden, StringComparison.OrdinalIgnoreCase);

        // The label of the group this entry shows under: the group's label, or "?" when content does not name a known group.
        public static string GroupLabel(BarEntry e, IList<BarGroup> groups)
        {
            int i = IndexOf(groups, e.group);
            return i < 0 ? Unknown : groups[i].label ?? groups[i].id;
        }

        // The entries on the bar, in bar order: group by group as bar.json lists them ("?" last), inside a group by barOrder,
        // then level, then total cost, then name.
        public static List<BarEntry> Ordered(IEnumerable<BarEntry> entries, IList<BarGroup> groups)
        {
            var list = new List<BarEntry>();
            foreach (var e in entries) if (e != null && !IsHidden(e)) list.Add(e);
            int G(BarEntry e) { int i = IndexOf(groups, e.group); return i < 0 ? int.MaxValue : i; }
            list.Sort((a, b) =>
            {
                int c = G(a).CompareTo(G(b)); if (c != 0) return c;
                bool ao = !float.IsNaN(a.order), bo = !float.IsNaN(b.order);
                if (ao != bo) return ao ? -1 : 1;
                if (ao && a.order != b.order) return a.order.CompareTo(b.order);
                if (a.level != b.level) return a.level.CompareTo(b.level);
                if (a.costSum != b.costSum) return a.costSum.CompareTo(b.costSum);
                return string.CompareOrdinal(a.name, b.name);
            });
            return list;
        }

        // The group buttons in bar order: bar.json's labels, and "?" at the end when something has no known group.
        public static List<string> GroupLabels(IEnumerable<BarEntry> entries, IList<BarGroup> groups)
        {
            var labels = new List<string>();
            if (groups != null) foreach (var g in groups) labels.Add(g.label ?? g.id);
            foreach (var e in entries) if (e != null && !IsHidden(e) && IndexOf(groups, e.group) < 0) { labels.Add(Unknown); break; }
            return labels;
        }

        public static string ToolsLabel(IList<BarGroup> groups) { int i = IndexOf(groups, Tools); return i < 0 ? "Tools" : groups[i].label ?? groups[i].id; }

        // How the tool places it, from content: a wall or a gate from the walls list, a belt or a junction from its kind.
        public enum Shape { Point, Belt, Junction, Wall, Gate, Trap }
        public static Shape ShapeOf(BarEntry e)
        {
            if (e.wall) return e.gate ? Shape.Gate : Shape.Wall;
            switch (e.shape ?? e.contentKind)
            {
                case ContentWords.ShapeBelt: return Shape.Belt;
                case ContentWords.ShapeJunction: case "merge": case "split": return Shape.Junction;
                case "trap": return Shape.Trap;   // the stake trap (sim PlaceTrap, 17 Nov): a row of up to 4 tiles
            }
            return Shape.Point;
        }
    }
}
