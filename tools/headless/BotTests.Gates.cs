#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// FTT-441 (his order 28 Nov: tests where the bot code is not checked): the gate rule's edges (PlanBot.Gates.cs). The rule itself, "a closed line
    /// gets a gate", is "gate every-closed-line-has-one" in BotTests.Aim.cs; these check where it stops: a wall off the road, a line that has one,
    /// two lines, and which piece becomes the gate.
    /// </summary>
    public static partial class BotTests
    {
        /// <summary>The full line with these walls instead of the start's, planks in the pile, 30 s of the bot (nothing else asked): its gates' middles and its gate log.</summary>
        static (List<Vec2> gates, List<string> log) GatesAfter(ContentSet set, int planks, bool keepStartWalls, params (Vec2 a, Vec2 b)[] palisades)
        {
            var scene = FullLine(100); scene.Pile["plank"] = planks;
            if (!keepStartWalls) scene.Walls.Clear();
            foreach (var p in palisades) scene.Walls.Add((p.a, p.b, "palisade"));
            var sim = scene.Make(set); var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
            for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
            return (GatesOf(sim), bot.Log.Where(l => l.StartsWith("[gate]")).ToList());
        }
        /// <summary>The gates standing, one middle each: a gate is several pieces in a row (its row's fixed length), pieces that touch are one gate.</summary>
        static List<Vec2> GatesOf(Sim sim)
        {
            var w = sim.World; var T = sim.Content.Tables; var gates = new List<List<(Vec2 a, Vec2 b)>>();
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s) || T.Walls[w.Walls.items[s].Kind].FixedLength <= 0) continue;
                var p = (w.Walls.items[s].From, w.Walls.items[s].To);
                var touching = gates.Where(g => g.Any(q => Vec2.Dist(q.a, p.From) < 0.1f || Vec2.Dist(q.a, p.To) < 0.1f || Vec2.Dist(q.b, p.From) < 0.1f || Vec2.Dist(q.b, p.To) < 0.1f)).ToList();
                var into = new List<(Vec2, Vec2)> { p }; foreach (var g in touching) { into.AddRange(g); gates.Remove(g); }
                gates.Add(into);
            }
            return gates.Select(g => g.Aggregate(new Vec2(0, 0), (m, q) => m + (q.a + q.b) * 0.5f) * (1f / g.Count)).ToList();
        }
        static string GatesShow((List<Vec2> gates, List<string> log) g) => $"{g.gates.Count} gates {string.Join(" ", g.gates.Select(v => $"({v.x:0.#},{v.y:0.#})"))}; {string.Join(" | ", g.log)}";

        static readonly (string Name, Func<ContentSet, string?> Run)[] GateTests =
        {
            // A wall that does not cross the monsters' road gets no gate, planks or not: the hero is never shut out by it.
            ("gate none-for-a-wall-off-the-road", set =>
            {
                var g = GatesAfter(set, 20, false, (new Vec2(-30, 20), new Vec2(-24, 20)));
                return g.gates.Count == 0 && g.log.Count == 0 ? null : GatesShow(g);
            }),
            // A line across the road that has a gate already (the start's palisade, gate, palisade) gets no second one.
            ("gate a-line-with-one-gets-no-second", set =>
            {
                var g = GatesAfter(set, 20, true);
                return g.gates.Count == 1 && g.log.Count == 0 ? null : GatesShow(g);
            }),
            // Two lines across the road, one behind the other, each get their own gate.
            ("gate two-closed-lines-get-one-each", set =>
            {
                var g = GatesAfter(set, 40, false, (new Vec2(-2, -16), new Vec2(6, -16)), (new Vec2(-2, -26), new Vec2(6, -26)));
                return g.gates.Count == 2 && g.gates.Any(v => Math.Abs(v.y + 16) < 1) && g.gates.Any(v => Math.Abs(v.y + 26) < 1) ? null : GatesShow(g);
            }),
            // The gate is made on the piece nearest the monsters' open road, measured before the bot acts; not on the first piece it finds.
            ("gate on-the-piece-nearest-the-road", set =>
            {
                var scene = FullLine(100); scene.Pile["plank"] = 20; scene.Walls.Clear(); scene.Walls.Add((new Vec2(-2, -16), new Vec2(6, -16), "palisade"));
                var sim = scene.Make(set); sim.Tick();
                var w = sim.World; var open = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), null);
                var mids = Enumerable.Range(0, w.Walls.High).Where(s => w.Walls.IsAlive(s)).Select(s => (w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f).ToList();
                if (open.Count == 0 || mids.Count < 3) return $"no open road ({open.Count} points) or too few pieces ({mids.Count})";
                var nearest = mids.OrderBy(m => open.Min(q => Vec2.Dist(q, m))).First();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 30 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                string want = $"a gate in the line at ({nearest.x:0.#},{nearest.y:0.#})";
                var said = bot.Log.Where(l => l.StartsWith("[gate]")).ToList();
                return said.Count == 1 && said[0].EndsWith(want) ? null : $"want \"{want}\" (pieces {string.Join(" ", mids.Select(m => m.x.ToString("0.#")))}); said: {string.Join(" | ", said)}";
            }),
        };
    }
}
