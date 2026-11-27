#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>27 Nov, rules 148 (FTT-369): the row's "lanes", one per tile across its front (1: no lanes, the old sides).</summary>
        [SaveAdded(49)] public int Lanes = 1;
        /// <summary>The step of its ladder that opens the second cutter (the row's "laneTwoStep", a step's name: 3 for its third); 0 never.</summary>
        [SaveAdded(49)] public int LaneTwoStep;
    }

    // 27 Nov, rules 148, FTT-369 (his words: "the sawmill ... should have 2 entry, 2 exit so maybe one of its upgrade when iron is to double the
    // thing that cut and produce twice by using the other lane as well? right now belt and sawmill can't be aligned. I told you I wanted them
    // integrated"; then "same for mason, arrow maker etc"). A row with "lanes" has one lane per tile across its front: lane i takes at back tile i
    // and gives at front tile i, in a straight line, so a straight belt meets it with no offset (its other sides take nothing). Lane one is the
    // building's own stock, cutter and output, as before. Lane two is a second set of the same (LaneTwo, kept here), opened by the row's
    // laneTwoStep; below it a belt into lane two's entry waits. Both cutters run the one StepRecipe: lane two's state is swapped into the
    // building for the call (SwapLaneTwo), so there is one recipe rule. No refiner is named: the words are on the rows.
    public sealed partial class World
    {
        public const int RulesRefinerLanes = 148;

        /// <summary>Lane two of a laned building: its own stock, cutter and output.</summary>
        public struct LaneTwo
        {
            public int[] Stock, Out;
            public int StockTotal, OutTotal, Recipe;
            public float Progress;
            public StallReason Stall;
        }

        /// <summary>Building id to its lane two, made when that lane first opens.</summary>
        [SaveAdded(49)] Dictionary<int, LaneTwo>? laneTwo;
        [NotSaved] bool inLaneTwo;

        /// <summary>This kind has lanes in these rules.</summary>
        bool Laned(BuildingKind k) => Rules >= RulesRefinerLanes && k.Lanes > 1;

        /// <summary>This building's second cutter works: its kind has lanes and it stands at the step that opens lane two or above.</summary>
        public bool LaneTwoOpen(in Building b)
        {
            var k = Tables.Buildings[b.Kind];
            return Laned(k) && k.LaneTwoStep > 0 && TierCount(b.Id) >= k.LaneTwoStep;
        }

        /// <summary>
        /// The lane of a laned building a cell outside it meets: the index of the foot tile it lines up with, across the building's width (0 the
        /// west or south end). 0 for a cell inside the building or a kind without lanes.
        /// </summary>
        public int LaneOf(in Building b, int cell)
        {
            var k = Tables.Buildings[b.Kind];
            if (!Laned(k) || cell < 0 || buildingAt[cell] > 0 && Buildings.items[buildingAt[cell] - 1].Id == b.Id) return 0;
            FootTiles(b, out int x0, out int y0, out int x1, out int y1);
            bool alongX = x1 - x0 >= y1 - y0;
            int span = alongX ? x1 - x0 + 1 : y1 - y0 + 1, at = alongX ? cell % Grid.Width - x0 : cell / Grid.Width - y0;
            if (at < 0 || at >= span) return 0;
            return Math.Min(k.Lanes - 1, at * k.Lanes / span);
        }

        LaneTwo LaneTwoOf(in Building b)
        {
            laneTwo ??= new Dictionary<int, LaneTwo>();
            if (!laneTwo.TryGetValue(b.Id, out var l))
            {
                l = new LaneTwo { Stock = new int[b.Stock.Length], Out = new int[b.Out.Length], Recipe = -1 };
                laneTwo[b.Id] = l;
            }
            return l;
        }

        /// <summary>Lane two's state and the building's own change places (twice: back as they were).</summary>
        static void SwapLaneTwo(ref Building b, ref LaneTwo l)
        {
            (b.Stock, l.Stock) = (l.Stock, b.Stock);
            (b.Out, l.Out) = (l.Out, b.Out);
            (b.StockTotal, l.StockTotal) = (l.StockTotal, b.StockTotal);
            (b.OutTotal, l.OutTotal) = (l.OutTotal, b.OutTotal);
            (b.Recipe, l.Recipe) = (l.Recipe, b.Recipe);
            (b.Progress, l.Progress) = (l.Progress, b.Progress);
            (b.Stall, l.Stall) = (l.Stall, b.Stall);
        }

        /// <summary>
        /// Insert, an item coming from a belt tile at from: null when it is for lane one (or the kind has no lanes), the building's own way;
        /// else whether lane two took it (false while lane two is shut: the belt waits).
        /// </summary>
        bool? LaneTwoTakes(ref Building b, int item, EventBuffer events, Vec2 from)
        {
            if (inLaneTwo || LaneOf(b, Grid.CellOf(from)) == 0) return null;
            if (!LaneTwoOpen(b)) return false;
            var l = LaneTwoOf(b);
            SwapLaneTwo(ref b, ref l);
            inLaneTwo = true;
            bool took;
            try { took = Insert(ref b, item, events, from); }
            finally { inLaneTwo = false; SwapLaneTwo(ref b, ref l); laneTwo![b.Id] = l; }
            return took;
        }

        /// <summary>After the building's own cutter: the second one, when lane two is open (one recipe rule for both, StepRecipe).</summary>
        void StepLaneTwo(ref Building b, BuildingKind k, EventBuffer events)
        {
            if (!LaneTwoOpen(b)) return;
            var l = LaneTwoOf(b);
            SwapLaneTwo(ref b, ref l);
            try { StepRecipe(ref b, k, events); }
            finally { SwapLaneTwo(ref b, ref l); laneTwo![b.Id] = l; }
        }

        /// <summary>Lane two holds output waiting to go.</summary>
        bool LaneTwoHolds(in Building b) => laneTwo != null && laneTwo.TryGetValue(b.Id, out var l) && l.OutTotal > 0;

        /// <summary>This way out of a laned building leaves from lane two (its belt, fork or building lines up with the second tile).</summary>
        bool WayIsLaneTwo(in Building b, in OutWay way)
        {
            if (!Laned(Tables.Buildings[b.Kind])) return false;
            int cell = way.Kind == OutWayKind.BeltStart ? BeltPieces.items[way.Slot].Cell : way.Kind == OutWayKind.Fork ? Splitters.items[way.Slot].Cell : -1;
            return cell >= 0 && LaneOf(b, cell) == 1;
        }

        /// <summary>The first item waiting in lane two's output, -1 none.</summary>
        int LaneTwoFirst(in Building b) => laneTwo != null && laneTwo.TryGetValue(b.Id, out var l) ? FirstStocked(l.Out) : -1;

        /// <summary>One item of lane two's output has left.</summary>
        void TakeLaneTwoOut(in Building b, int item)
        {
            var l = laneTwo![b.Id];
            l.Out[item]--;
            l.OutTotal--;
            laneTwo[b.Id] = l;
        }

        /// <summary>Taken down: what lane two holds goes to the pile with the rest, and the lane is forgotten.</summary>
        void RefundLaneTwo(in Building b)
        {
            if (laneTwo == null || !laneTwo.TryGetValue(b.Id, out var l)) return;
            for (int i = 0; i < l.Stock.Length; i++) if (l.Stock[i] + l.Out[i] > 0) AddToPile(i, l.Stock[i] + l.Out[i], b.Id, b.Pos);
            laneTwo.Remove(b.Id);
        }

        /// <summary>For the drawing and the card: lane two's stock, output and cutter, or false when it has none.</summary>
        public bool LaneTwoState(int buildingId, out int stockTotal, out int outTotal, out float progress, out StallReason stall)
        {
            stockTotal = outTotal = 0; progress = 0; stall = StallReason.None;
            if (laneTwo == null || !laneTwo.TryGetValue(buildingId, out var l)) return false;
            stockTotal = l.StockTotal; outTotal = l.OutTotal; progress = l.Recipe >= 0 ? l.Progress : 0f; stall = l.Stall;
            return true;
        }
    }
}
