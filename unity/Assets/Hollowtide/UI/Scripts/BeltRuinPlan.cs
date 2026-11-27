using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A ruined belt piece (FTT-317, rules 142): it shows the same ruin label as a building ruin and is rebuilt by the same Rebuild and
    // RebuildAll commands, with the gap's own id. No Unity in here (make ui-check). A gap is (id, middle x, middle y).
    public static class BeltRuinPlan
    {
        public const string Tag = "gap";   // the member type after the ruin tag: a gap is no kind

        // The gaps that carry a ruin label: every one (there is no fog).
        public static List<(int id, float x, float y)> Labelled(IEnumerable<(int id, float x, float y)> gaps) => new List<(int id, float x, float y)>(gaps);

        // The ids of the gaps a box holds (by their middle).
        public static List<int> InBox(IEnumerable<(int id, float x, float y)> gaps, Func<float, float, bool> inBox)
        {
            var ids = new List<int>();
            foreach (var g in gaps) if (inBox(g.x, g.y)) ids.Add(g.id);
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
