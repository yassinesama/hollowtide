#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov, his architecture for the concept learner (DESIGN.md): "prioritise what needs to be done ... box a bit the execution cause
    /// it has too much degree of liberty". Three loops:
    /// DECIDE: the learner scores a few NEEDS (plan.Scorer), not placements. EXECUTE: each need has one scripted answer that picks the
    /// spot by rule. OPTIMISE: belts, overflow, junctions, aim, sight and the hero off the road run every round by themselves, never asked.
    /// With a Scorer set the bot works this way: the build:, upgrade: and line: choices are not offered, a building kind reaches the game
    /// through the need it serves.
    /// </summary>
    public sealed partial class PlanBot
    {
        public static readonly (string Name, string What)[] Needs =
        {
            ("need:towers", "the towers the coming night asks for: the kind counter gives (a ballista when a tank comes, a volley tower for a crowd of runners, else an arrow tower), on a supply line with flow to spare, on the spot that covers the most of the monsters' road, high ground first"),
            ("need:supply", "a supply line whose towers use more than its makers give gets one more lumber camp near its start, joined to its belt"),
            ("need:walls", "a wall across the road inside the towers' reach (to come: says so in Skipped)"),
            ("need:income", "one more lumber camp on a tree spot out of the archers' reach (the map's safe grid), nearest the fire; the belts then bring its wood"),
            ("need:repair", "mends by day what is under 60 percent of its life, the most hurt first"),
            ("need:rebuild", "rebuilds wrecked buildings before anything new"),
            ("need:grow", "grows the fire with spare wood"),
            ("need:upgrade", "puts towers up a step with spare planks or wood, and up their stone step when burners come"),
        };
        /// <summary>The needs the learner scores (the storehouse, or any excluded kind, is never built by their scripts).</summary>
        public static List<(string Name, string What)> NeedsOf(Tables T, ICollection<string>? exclude = null) => Needs.ToList();

        /// <summary>The concepts of the loop that serve a need: they run when that need scores above 0.</summary>
        static readonly Dictionary<string, string> NeedOfConcept = new Dictionary<string, string>
        {
            ["repair"] = "need:repair", ["rebuild"] = "need:rebuild", ["grow"] = "need:grow", ["upgrade"] = "need:upgrade", ["stone"] = "need:upgrade",
        };
        /// <summary>OPTIMISE: always on, never scored (his "the optimisation one always kicking in and not depending on priority").</summary>
        static readonly HashSet<string> Always = new HashSet<string> { "belts", "overflow", "junctions", "aim", "sight", "offroad", "stonearrows", "counter", "camps" };

        /// <summary>With a Scorer: a concept of the loop runs when its need scores above 0, the optimising ones always, the others never.</summary>
        bool KnowsByNeed(string concept)
        {
            if (Always.Contains(concept)) return true;
            return NeedOfConcept.TryGetValue(concept, out var need) && plan.Scorer!(this, need) > 0;
        }

        /// <summary>DECIDE then EXECUTE: the scripted needs, highest score first; one act a round, the next when the best cannot act.</summary>
        void RunNeeds()
        {
            foreach (var need in Needs.Select(n => (n.Name, score: plan.Scorer!(this, n.Name))).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.Name))
            {
                int before = Log.Count;
                switch (need)
                {
                    case "need:towers": if (St.Clock.Phase == Phase.Day && !LateDay) Run(need, () => TowersNeed(need)); break;
                    case "need:supply": Run(need, () => LineMaker(need)); break;
                    case "need:income": if (St.Clock.Phase == Phase.Day && !LateDay) Run(need, () => IncomeCamp(need)); break;
                    case "need:walls": Blocked(need, "walls are not scripted yet"); break;
                    default: continue;   // repair, rebuild, grow, upgrade: their concepts run in the loop
                }
                if (Log.Skip(before).Any(l => l.StartsWith("[" + need + "]"))) return;
            }
        }

        /// <summary>
        /// Concept "counter" as the towers' kind (his "the concept of counter should kind of tell what towers should be on that lane"): a
        /// ballista while a tank comes by the next night and fewer than two stand; a volley tower on a night of runners with none standing;
        /// else an arrow tower. Without counter: the arrow tower. An excluded kind falls back to the arrow tower.
        /// </summary>
        string CounterKind()
        {
            int night = Math.Max(1, St.Clock.Day);
            string kind = "arrow_tower";
            if (!off.Contains("counter"))
            {
                if (SenseRules.TankBy(sim, night + 1) && Standing("ballista_mast") < 2) kind = "ballista_mast";
                else if (SenseRules.RunnerNight(sim, night) && Standing("volley_tower") == 0) kind = "volley_tower";
            }
            return plan.Exclude.Contains(kind) || T.FindBuilding(kind) < 0 ? "arrow_tower" : kind;
        }

        /// <summary>Towers the coming night asks for: one for every 8 of its monsters, 2 at least (a first rule, to be tuned).</summary>
        int TowersAsked() => Math.Max(2, (int)Math.Ceiling(SenseRules.WaveOf(sim, Math.Max(1, St.Clock.Day)).Sum(x => x.count) / 8f));

        void TowersNeed(string need)
        {
            string kind = CounterKind();
            int before = Log.Count;
            BuildOnLine(need, T.FindBuilding(kind), RoadNear(45));
            // the kind counter asks cannot be paid yet: an arrow tower now rather than nothing (test need:towers covers-the-most-road)
            if (kind != "arrow_tower" && !Log.Skip(before).Any(l => l.StartsWith("[" + need + "]")))
                BuildOnLine(need, T.FindBuilding("arrow_tower"), RoadNear(45));
        }

        /// <summary>The map's safe cells for a camp, worked out once: within 45 m of the fire and out of the archers' reach of every road the monsters walk (walls aside).</summary>
        HashSet<(int, int)>? safeGrid;
        HashSet<(int, int)> SafeGrid()
        {
            if (safeGrid != null) return safeGrid;
            safeGrid = new HashSet<(int, int)>();
            var fire = St.Hearthfire.Pos; float reach = SenseRules.ArcherReach(sim);
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            // the roads are not worked out in the first moments of a game: no grid until they are (it would call every spot safe)
            if (road.Count == 0) { var none = safeGrid; safeGrid = null; return none; }
            for (int x = -45; x <= 45; x++)
                for (int y = -45; y <= 45; y++)
                {
                    var p = new Vec2((float)Math.Round(fire.x) + x, (float)Math.Round(fire.y) + y);
                    // 3 m to spare: the road bends around what gets built (test need:income camp-on-the-safe-grid)
                    if (Vec2.Dist(p, fire) <= 45 && SenseRules.CampSafe(p, road, reach + 3)) safeGrid.Add(((int)p.x, (int)p.y));
                }
            return safeGrid;
        }

        /// <summary>
        /// need:income: one more lumber camp on a safe cell of the map's grid with trees of its own in reach (his rule of 4 trees a camp:
        /// at least 2 of its own share, the share counted up to 4), most trees first, then nearest the fire. The belts bring its wood.
        /// </summary>
        void IncomeCamp(string need)
        {
            int k = T.FindBuilding("lumber_camp");
            if (k < 0) return;
            var grid = SafeGrid(); var fire = St.Hearthfire.Pos;
            var trees = SenseRules.Trees(sim, true); var camps = SenseRules.Camps(sim); float radius = T.Buildings[k].WorkRadius;
            var spots = grid.Select(c => new Vec2(c.Item1, c.Item2))
                .Select(p => (p, share: Math.Min(4f, SenseRules.GroveShare(p, trees, camps, radius))))
                .Where(x => x.share >= 2f).OrderByDescending(x => x.share).ThenBy(x => Vec2.Dist(x.p, fire)).Take(40);
            string why = "no safe spot with 2 trees of its own";
            foreach (var (p, share) in spots)
            {
                var r = sim.Apply(new PlaceBuilding("lumber_camp", p, 0));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                string key = need + "#" + extras.Count;
                extras.Add((key, "lumber_camp", p));
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a camp at ({p.x:0},{p.y:0}) with {share:0.#} trees of its own, out of the archers' reach");
                return;
            }
            Blocked(need, why);
        }
    }
}
