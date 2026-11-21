using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // What the screens need to know about a building kind, read in ONE place from its content row (19 Nov, the refactor's
    // rule: no kind's name typed in screen code). A screen asks a question ("does R turn it?", "does it make units?") and the
    // answer is a value of the row. A kind with no row answers no to everything. No Unity in here (make ui-check).
    public class KindTraits
    {
        public static readonly KindTraits None = new KindTraits();

        public string role;        // content's "kind": tower, extractor, refiner... null when the row has none
        public string shape;       // content's "shape": belt, junction, trap; null for a building placed with one click
        public string placement;   // content's "placement": "water" for a belt laid over water; null for the usual ground
        public bool front;         // the row names a "front": it has a facing

        // The belt blocks, each from its own flag on the row.
        public bool gate;          // "beltGate": opened and closed from its card
        public bool filter;        // "beltFilter": turns one picked item out to its side
        public bool overflow;      // "overflow": sends on what its front cannot take
        public bool watcher;       // the watcher flag (ContentWords.FlagWatcher): on while the belt in front of it is empty

        public bool makesUnits;    // one of its "recipes" makes a "unit"
        public bool worksTrees;    // its "nodeKinds" hold trees
        public bool digsDeposits;  // it works nodes, and they are not trees: several of it can share one deposit

        // A junction with free sides: R changes nothing on it, and a saved stamp's fork comes back as one.
        public bool FreeJunction => shape == ContentWords.ShapeJunction && !front;
        // The belt a plain belt command lays: the belt shape on the usual ground.
        public bool PlainBelt => shape == ContentWords.ShapeBelt && placement == null;
        // R turns its side: the overflow's front, the filter's side arrow, the watcher's facing. A gate follows its belt.
        public bool TurnsWithR => overflow || filter || watcher;
        // Its card picks one item: the unloader gives it out, the filter turns it aside.
        public bool GivesPick => role == ContentWords.RoleUnloader;
        public bool PicksItem => GivesPick || filter;
        public bool IsStore => role == ContentWords.RoleStore;
        public bool SightIsJob => role == ContentWords.RoleOutpost;

        // nodeIsTrees: a node kind's row says trees (ContentData.NodeIsTrees); null knows no trees.
        public static KindTraits From(Dictionary<string, object> row, Func<string, bool> nodeIsTrees = null)
        {
            if (row == null) return None;
            var t = new KindTraits
            {
                role = MiniJson.Str(row, "kind"), shape = MiniJson.Str(row, "shape"), placement = MiniJson.Str(row, "placement"),
                front = MiniJson.Str(row, "front") != null,
                gate = MiniJson.Bool(row, "beltGate"), filter = MiniJson.Bool(row, "beltFilter"), overflow = MiniJson.Bool(row, "overflow"),
                watcher = MiniJson.Bool(row, ContentWords.FlagWatcher),
            };
            if (row.TryGetValue("recipes", out var rv) && rv is List<object> recipes)
                foreach (var r in recipes) if (MiniJson.Str(r as Dictionary<string, object>, "unit") != null) t.makesUnits = true;
            if (row.TryGetValue("nodeKinds", out var nv) && nv is List<object> nodes && nodes.Count > 0)
            {
                foreach (var n in nodes) if (nodeIsTrees != null && nodeIsTrees(n as string)) t.worksTrees = true;
                t.digsDeposits = !t.worksTrees;
            }
            return t;
        }
    }
}
