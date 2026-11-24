#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The gate rule (feed-the-towers-fight; his "maybe make the creation of the gate automatic", the hero stuck at a closed wall): a wall line that
    /// closes the monsters' way always has one gate, whoever laid it, made on the piece nearest the road as soon as the pile pays it.
    /// </summary>
    public sealed partial class PlanBot
    {
        bool IsGate(int wallKind) => T.Walls[wallKind].FixedLength > 0 || T.Walls[wallKind].BeltsCross;

        /// <summary>The lines of standing pieces across the road with no gate: their pieces, nearest the road first.</summary>
        List<List<int>> GatelessLines()
        {
            var w = sim.World; var open = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            var slots = Enumerable.Range(0, w.Walls.High).Where(s => w.Walls.IsAlive(s)).ToList();
            var seen = new HashSet<int>(); var lines = new List<List<int>>();
            foreach (int first in slots)
            {
                if (!seen.Add(first)) continue;
                var line = new List<int> { first };
                for (int i = 0; i < line.Count; i++)
                {
                    var a = w.Walls.items[line[i]];
                    foreach (int s in slots)
                    {
                        if (seen.Contains(s)) continue;
                        var b = w.Walls.items[s];
                        if (Vec2.Dist(a.From, b.From) < 0.1f || Vec2.Dist(a.From, b.To) < 0.1f || Vec2.Dist(a.To, b.From) < 0.1f || Vec2.Dist(a.To, b.To) < 0.1f) { seen.Add(s); line.Add(s); }
                    }
                }
                if (line.Any(s => IsGate(w.Walls.items[s].Kind))) continue;
                float Off(int s) { var m = (w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f; return open.Count == 0 ? 99 : open.Min(q => Vec2.Dist(q, m)); }
                if (line.Min(Off) > 1.5f) continue;   // not across the road
                lines.Add(line.OrderBy(Off).ToList());
            }
            return lines;
        }

        /// <summary>Every line without one gets its gate: the piece nearest the road that the rules let become one.</summary>
        void GateLines()
        {
            foreach (var line in GatelessLines())
                foreach (int s in line.Take(6))
                {
                    var mid = (sim.World.Walls.items[s].From + sim.World.Walls.items[s].To) * 0.5f;
                    var r = sim.Apply(new MakeGate(sim.World.Walls.IdOf(s)));
                    if (r.Ok) { Did("gate", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a gate in the line at ({mid.x:0.#},{mid.y:0.#})"); break; }
                    Blocked("gate", r.Reason ?? "refused");
                    if ((r.Reason ?? "").StartsWith("not_enough")) break;
                }
        }
    }
}
