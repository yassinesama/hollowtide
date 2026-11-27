using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A ruined belt piece (FTT-317, rules 142): it shows the same ruin label as a building ruin and is rebuilt by the same Rebuild and
    // RebuildAll commands, with the gap's own id. No Unity in here (make ui-check). A gap is (id, middle x, middle y).
    public static class BeltRuinPlan
    {
        public const string Tag = "gap";   // the member type after the ruin tag: a gap is no kind

        // The gaps that carry a ruin label: those in sight.
        public static List<(int id, float x, float y)> Labelled(IEnumerable<(int id, float x, float y)> gaps, Func<float, float, bool> seen)
        {
            var list = new List<(int, float, float)>();
            foreach (var g in gaps) if (seen == null || seen(g.x, g.y)) list.Add(g);
            return list;
        }

        // The ids of the gaps a box holds (by their middle).
        // A gap under fog is never picked (seen false), as a building under fog is not.
        public static List<int> InBox(IEnumerable<(int id, float x, float y)> gaps, Func<float, float, bool> inBox, Func<float, float, bool> seen = null)
        {
            var ids = new List<int>();
            foreach (var g in gaps) if (inBox(g.x, g.y) && (seen == null || seen(g.x, g.y))) ids.Add(g.id);
            return ids;
        }

        // The one RebuildAll's ids: the building ruins, then the belt gaps.
        public static List<int> RebuildIds(IEnumerable<int> buildingRuins, IEnumerable<int> gapIds)
        {
            var ids = new List<int>(buildingRuins);
            ids.AddRange(gapIds);
            return ids;
        }
    }
}
