#nullable enable

namespace Hollowtide.Core
{
    // 27 Nov, rules 152, FTT-421 (the bots measured a lumber camp at 27 wood a minute instead of 60). From rules 149 (World.Handover.cs) a thing
    // a building holds during its hand-over counts in its output at once, and so it counted against outputCap: a camp with outputCap 1 and a
    // 1.2 s hand-over waited for it before starting the next wood, one every 2.2 s. The hand-over is only the picture of the thing moving out;
    // it must never slow a building. Now the cap counts only what may leave: the held things ride on top of it, at most what the building
    // makes during one hand-over.
    public sealed partial class World
    {
        public const int RulesHoldNotSlow = 152;

        /// <summary>
        /// The building's output as the output cap counts it: from rules 152, without the things it holds back for their hand-over. A thing
        /// whose hand-over ends this tick is still left out: the makers step before the belts, and the belts take it this same tick, so it never
        /// makes a gatherer stall for one tick (a stall throws away the progress on its next thing).
        /// </summary>
        int CountedOut(in Building b)
        {
            if (Rules < RulesHoldNotSlow || handover == null || !handover.TryGetValue(b.Id, out var q)) return b.OutTotal;
            int held = 0;
            for (int i = 0; i < q.Count; i++) if (q.Ready[i] >= Tick) held++;
            return System.Math.Max(0, b.OutTotal - held);
        }
    }
}
