#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>
        /// 27 Nov, rules 149 (FTT-391): the row's "handoverSeconds", how long a thing it makes waits at its out edge before it goes onto a belt:
        /// the time its drawn move takes to reach the belt. 0 (not written): at once, as before.
        /// </summary>
        [SaveAdded(50)] public float HandoverSeconds;
    }

    // 27 Nov, rules 149, FTT-391 (his rule of 27 Nov: no building hides a belt item; you see it go in, through and out every step). The rules
    // used to put a made thing on the belt the same tick it was made, while the drawing still showed it inside the machine (a fishing hut's dip
    // and slide), so the drawing hid the belt item until it caught up. Now each thing made by a kind whose row says handoverSeconds is held:
    // it counts in the building's output at once (so the pace and the output cap are as before) but may leave only that many seconds after it
    // was made, onto the belt at the out edge, where AppendItem has always put it. One hook: the things made this tick are read from the
    // tick's ItemProduced events, so every way of making something (a recipe, a gatherer, a lane) is held alike. No kind is named.
    public sealed partial class World
    {
        public const int RulesHandover = 149;

        /// <summary>The things one building made that may not leave yet: item and the tick it may, oldest first.</summary>
        public struct HandoverQueue
        {
            public int[] Item, Ready;
            public int Count;
        }

        /// <summary>Building id to the things it holds back.</summary>
        [SaveAdded(50)] Dictionary<int, HandoverQueue>? handover;

        /// <summary>After the makers' step: each thing made this tick (the events from index from on) by a kind with a handover time is held for it.</summary>
        void HoldMade(EventBuffer events, int from)
        {
            if (Rules < RulesHandover) return;
            for (int i = from; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type != CoreEvents.ItemProduced || !Buildings.TryResolve(e.Id, out int s)) continue;
                float secs = Tables.Buildings[Buildings.items[s].Kind].HandoverSeconds;
                if (secs <= 0f) continue;
                int ready = Tick + (int)Math.Ceiling(secs * SimTime.TicksPerSecond - 1e-4f);
                for (int n = 0; n < (int)e.Amount; n++) Hold(e.Id, e.Kind, ready);
            }
        }

        void Hold(int id, int item, int ready)
        {
            handover ??= new Dictionary<int, HandoverQueue>();
            if (!handover.TryGetValue(id, out var q)) q = new HandoverQueue { Item = new int[4], Ready = new int[4] };
            if (q.Count == q.Item.Length) { Array.Resize(ref q.Item, q.Count * 2); Array.Resize(ref q.Ready, q.Count * 2); }
            q.Item[q.Count] = item; q.Ready[q.Count] = ready; q.Count++;
            handover[id] = q;
        }

        /// <summary>How many of this item the building holds back now (made less than its handover time ago). Drops the ones whose time has come.</summary>
        int HeldBack(int id, int item)
        {
            if (handover == null || !handover.TryGetValue(id, out var q)) return 0;
            int k = 0;
            while (k < q.Count && q.Ready[k] <= Tick) k++;
            if (k > 0)
            {
                Array.Copy(q.Item, k, q.Item, 0, q.Count - k); Array.Copy(q.Ready, k, q.Ready, 0, q.Count - k);
                q.Count -= k;
                if (q.Count == 0) handover.Remove(id); else handover[id] = q;
            }
            int held = 0;
            for (int i = 0; i < q.Count; i++) if (q.Item[i] == item) held++;
            return held;
        }

        /// <summary>The first item of this building's output that may leave now (none held back for it), -1 none.</summary>
        int FirstGiveable(in Building b)
        {
            if (handover == null || handover.Count == 0) return FirstStocked(b.Out);
            for (int i = 0; i < b.Out.Length; i++) if (b.Out[i] > HeldBack(b.Id, i)) return i;
            return -1;
        }

        /// <summary>For the drawing: how far the oldest held thing of this building is through its handover, 0 to 1; -1 when none is held.</summary>
        public float HandoverShare(int buildingId)
        {
            if (handover == null || !handover.TryGetValue(buildingId, out var q) || q.Count == 0 || !Buildings.TryResolve(buildingId, out int s)) return -1f;
            float secs = Tables.Buildings[Buildings.items[s].Kind].HandoverSeconds;
            if (secs <= 0f) return -1f;
            float left = (q.Ready[0] - Tick) / (float)SimTime.TicksPerSecond;
            return Math.Max(0f, Math.Min(1f, 1f - left / secs));
        }
    }
}
