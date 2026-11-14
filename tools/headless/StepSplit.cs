using System;
using System.Linq;

namespace Hollowtide.Headless
{
    /// <summary>14 Nov evening (performance tracked in every build): the sim step's parts at the end of a replay or a tournament game, in ms per 1000 ticks, so a slow commit shows in bot runs too.</summary>
    static class StepSplit
    {
        static readonly object gate = new object();
        static readonly float[] sum = new float[8], worst = new float[8];
        static long ticks;
        static int relinks;
        static float relinkMs, relinkWorst;

        /// <summary>One game's parts into the tournament's total (games run on several threads).</summary>
        public static void Add(Hollowtide.Game.Sim sim)
        {
            var parts = sim.TakeStepParts();
            var r = sim.TakeRelinks();
            lock (gate)
            {
                for (int i = 0; i < parts.Count; i++) { sum[i] += parts[i].sumMs; worst[i] = Math.Max(worst[i], parts[i].worstMs); }
                if (parts.Count > 0) ticks += parts[0].count;
                relinks += r.count; relinkMs += r.sumMs; relinkWorst = Math.Max(relinkWorst, r.worstMs);
            }
        }

        /// <summary>The tournament's step split, one line: ms per 1000 ticks per part, the worst tick of any game in brackets.</summary>
        public static string Total()
        {
            lock (gate)
            {
                if (ticks == 0) return "step split: no ticks";
                var names = Hollowtide.Game.Sim.StepPartNames;
                return $"step split over {ticks} ticks, ms per 1000 ticks (worst tick ms): " + string.Join(", ", names.Select((n, i) => $"{n} {sum[i] * 1000f / ticks:0.0} ({worst[i]:0.00})")) + $"; relinks {relinks}, {relinkMs:0.0} ms, worst {relinkWorst:0.00}";
            }
        }

        public static void Print(Hollowtide.Game.Sim sim)
        {
            var parts = sim.TakeStepParts();
            int ticks = parts.Count > 0 ? parts[0].count : 0;
            if (ticks == 0) return;
            var relinks = sim.TakeRelinks();
            Console.WriteLine($"step split over {ticks} ticks, ms per 1000 ticks (worst tick ms): " + string.Join(", ", parts.Select(p => $"{p.name} {p.sumMs * 1000f / ticks:0.0} ({p.worstMs:0.00})")) + $"; relinks {relinks.count}, {relinks.sumMs:0.0} ms, worst {relinks.worstMs:0.00}");
        }
    }
}
