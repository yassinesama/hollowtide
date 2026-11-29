using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // What the screens need to know about a kind (a building, or a monster's words), read in ONE place from its content row (19 Nov, the refactor's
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

        // Its words, as the rules' content reader kept them on its EnemyRow or BuildingRow (null where the row writes none).
        // Monsters are handed in here too (their ids never meet a building's), so a monster answers no to every building question.
        public string displayName, plural, colour, counter, beats, specialName;
        public readonly List<(string icon, string line)> passives = new List<(string, string)>();   // content's "passives"

        public bool makesUnits;    // one of its "recipes" makes a "unit"
        readonly List<string> nodeKinds = new List<string>();   // its "nodeKinds"
        // Asked when needed, since the bridge hands the node facts in after the rows are read (NodePlan.Hand).
        public bool worksTrees => nodeKinds.Exists(NodePlan.IsTrees);   // its "nodeKinds" hold trees
        public bool digsDeposits => nodeKinds.Count > 0 && !worksTrees;  // it works nodes, and they are not trees: several of it can share one deposit
        public bool worksNodes => nodeKinds.Count > 0;                   // its "nodeKinds" name any: a gatherer (its good spots light up while placed)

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

        // 21 Nov (check B5c): built by the bridge from the rules' Catalog row and typed kind (ContentData.HandTraits), never from a
        // parse of buildings.json here.
        public static KindTraits Of(string role, string shape, string placement, bool front, bool gate, bool filter, bool overflow, bool watcher,
            bool makesUnits, IEnumerable<string> nodeKinds)
        {
            var t = new KindTraits
            {
                role = role, shape = shape, placement = placement, front = front,
                gate = gate, filter = filter, overflow = overflow, watcher = watcher, makesUnits = makesUnits,
            };
            if (nodeKinds != null) foreach (var k in nodeKinds) if (k != null) t.nodeKinds.Add(k);
            return t;
        }
    }
}
