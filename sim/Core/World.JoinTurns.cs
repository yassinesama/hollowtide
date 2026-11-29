#nullable enable

namespace Hollowtide.Core
{
    // 28 Nov, rules 155, FTT-450 (the guided stone game, after the quarry dug ten times faster: the stone belt stood full into the junction before the
    // arrow maker, the maker's stone store was full and it had no exit yet, so the stone at the junction had no way and the junction kept offering it:
    // the wood belt beside it was never asked, no arrow was made, and the step waited for ever). The lead's rule of 28 Nov: a full belt must never
    // starve the one joining it at a junction. A junction takes from its inputs in turn when the way ahead has room for each: it never takes more
    // of an item for a refiner than the refiner has room for (the stone at its exit could not go in until the wood came, and the wood stood
    // behind it), and the input it kept back loses its turn to the next one.
    public sealed partial class World
    {
        public const int RulesJoinTurns = 155;

        /// <summary>
        /// From rules 155: the way is a refiner, and as many of this item are crossing the junction towards it as it has room for. Taking one more
        /// would leave a thing at the junction's exit that the refiner cannot take until it has its other input, and that input stands behind it.
        /// </summary>
        bool WayRoomTaken(ref Building m, int way, int item)
        {
            if (Rules < RulesJoinTurns) return false;
            var to = m.OutWays[way];
            if (to.Kind != OutWayKind.Building || IntoJunction(to) || !Buildings.IsAlive(to.Slot)) return false;
            ref readonly Building b = ref Buildings.items[to.Slot];
            var k = Tables.Buildings[b.Kind];
            if (k.Role != BuildingRole.Refiner || k.Garrison) return false;
            int crossing = 0;
            for (int i = 0; i < m.CrossCount; i++) if (m.Crossing[i].Way == way && m.Crossing[i].Item == item) crossing++;
            int room = k.CapOf(item) - b.Stock[item];
            return room > 0 && crossing >= room;   // no room at all: the refiner lets it ride through (rules 154), nothing to keep back
        }

        /// <summary>
        /// From rules 155 (Codex finding, FTT-466): the way OwnOpenWay chose is a refiner whose room for the item is taken (WayRoomTaken). A plain
        /// junction offers the item to its other open ways in turn, never down a dead end while another way takes it; -1 when none can (the
        /// feeder then loses its turn, PassOverFeeder). Gates, filters and switches choose their way by their own rule: -1 as before.
        /// </summary>
        int OtherWayWithRoom(ref Building m, int taken, int item, float spacing)
        {
            if (!PlainJunction(m)) return -1;
            bool avoid = AvoidsDeadEnds(ref m, item);
            for (int tries = 0; tries < m.OutWayCount; tries++)
            {
                int w = (m.OutRoundRobin + tries) % m.OutWayCount;
                if (w == taken || (avoid && DeadEndFor(m.OutWays[w], item))) continue;
                if (WayOpen(ref m, m.OutWays[w], item, spacing, false) && !WayRoomTaken(ref m, w, item)) return w;
            }
            return -1;
        }

        /// <summary>
        /// From rules 155: the item waiting at this feeder found no way, and the reason is a refiner of the junction: its room for the item is taken
        /// (WayRoomTaken) or it takes none now. The turn moves on to the next feeder, so the other input is asked (the refiner needs it).
        /// </summary>
        void PassOverFeeder(ref Building m, int feeder, int item)
        {
            if (Rules < RulesJoinTurns) return;
            for (int w = 0; w < m.OutWayCount; w++)
            {
                var to = m.OutWays[w];
                if (to.Kind != OutWayKind.Building || IntoJunction(to) || !Buildings.IsAlive(to.Slot)) continue;
                ref readonly Building b = ref Buildings.items[to.Slot];
                var k = Tables.Buildings[b.Kind];
                if (k.Role != BuildingRole.Refiner || k.Garrison) continue;
                if (WayRoomTaken(ref m, w, item) || !Accepts(b, item)) { m.InRoundRobin = feeder + 1; return; }
            }
        }
    }
}
