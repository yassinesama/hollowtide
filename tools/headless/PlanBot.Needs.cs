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
            ("need:damage", "adds damage where the gap is biggest, tonight's first, then the next night's (the damage a second the wave needs less what the fed towers deal): the allowed tower kind that deals the most on that gap's hardest group per wood, the next best when it cannot go up now (it says so), beside a supply line with flow to spare, where it covers the most of the monsters' road"),
            ("need:supply", "a supply line whose towers use more than its makers give gets one more lumber camp near its start, joined to its belt"),
            ("need:walls", "a wall across the road where the most towers shoot (none where no tower reaches): wood, stone from the day before burners come, iron as soon as the pile pays it; a gate in its middle once planks allow"),
            ("need:income", "one more lumber camp on a spot out of the archers' reach (the map's safe grid) with 4 trees of its own (his minimum), nearest the fire; the belts then bring its wood"),
            ("need:planks", "a sawmill beside the belt of a lumber camp that feeds the base (never a tower line), through a junction: it takes wood from that belt and its planks go on to the base"),
            ("need:repair", "mends by day what is under 60 percent of its life, the most hurt first"),
            ("need:rebuild", "rebuilds wrecked buildings before anything new"),
            ("need:grow", "grows the fire with spare wood"),
            ("need:upgrade", "puts towers up a step that adds damage, with goods left over"),
            ("need:reinforce", "puts what stands on the road (walls, towers) to a stronger material, with goods left over: what burns first"),
            ("need:stone", "a stone chain to the pile: a mine on a safe quarry, a mason, straight belts to the fire, planned whole before the first piece (the fire's level opens it)"),
            ("need:barracks", "a barracks beside the stock the monsters' road comes nearest to, the road and the stock in its ring, 4 m off the road (FTT-340)"),
            ("need:garrison", "sets each barracks' wanted soldiers: tonight's raiders times the row's soldiers per monster, in the garrison list's order (FTT-340)"),
            ("need:fish", "a fishing machine on a pond, then its belt to the barracks fish feeds (FTT-340)"),
        };
        /// <summary>The needs the learner scores (the storehouse, or any excluded kind, is never built by their scripts).</summary>
        public static List<(string Name, string What)> NeedsOf(Tables T, ICollection<string>? exclude = null) => Needs.ToList();

        /// <summary>The concepts of the loop that serve a need: they run when that need scores above 0.</summary>
        static readonly Dictionary<string, string> NeedOfConcept = new Dictionary<string, string>
        {
            ["repair"] = "need:repair", ["rebuild"] = "need:rebuild", ["grow"] = "need:grow", ["upgrade"] = "need:upgrade",
        };
        /// <summary>OPTIMISE: always on, never scored (his "the optimisation one always kicking in and not depending on priority").</summary>
        static readonly HashSet<string> Always = new HashSet<string> { "belts", "overflow", "junctions", "aim", "sight", "offroad", "stonearrows", "counter", "camps" };

        /// <summary>With a Scorer: a concept of the loop runs when its need scores above 0, the optimising ones always, the others never.</summary>
        bool KnowsByNeed(string concept)
        {
            if (Always.Contains(concept)) return true;
            return NeedOfConcept.TryGetValue(concept, out var need) && SpotsLeft(need) > 0 && plan.Scorer!(this, need) > 0;
        }

        /// <summary>DECIDE then EXECUTE: the scripted needs, highest score first; one act a round, the next when the best cannot act.</summary>
        void RunNeeds()
        {
            // an unavailable need is never scored (his "it should say no"): the highest available need acts
            // the monsters' roads are not worked out in the first moments of a game: every script reads them, so none acts before
            // (second fault of the kind: the safe grid made from no road, then a line lengthened because every tower spot "saw no road")
            if (!SenseRules.RoadsKnown(sim)) return;
            // with the hero aside nothing is built at night: every build walks him back into the fight (fault G)
            if (plan.Hero == "aside" && St.Clock.Phase == Phase.Night) return;
            TakeBackDeadBelts();
            RedWatch();
            // a camp ordered for a line is joined each round, not only when need:supply acts: need:supply has no spot while a camp waits
            // (SpotsLeft), so its join and its new junction never came, the camp was taken down and the line stayed short (26 Nov, FTT-197,
            // test abbey-more-towers-reach-the-stack-point: since rules 129 the tower on the ramp top closed the junction side it reached)
            JoinMakers("need:supply");
            foreach (var need in Needs.Where(n => SpotsLeft(n.Name) > 0).Select(n => (n.Name, score: plan.Scorer!(this, n.Name))).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.Name))
            {
                int before = Log.Count;
                switch (need)
                {
                    // his "Build the towers at dusk maybe. That's ok": the needs build through the day and the dusk, the learner reads
                    // nightfall against towers:firstshot to know when a tower is too late
                    case "need:damage": Run(need, () => TowersNeed(need)); break;
                    case "need:supply": Run(need, () => LineMaker(need)); break;
                    case "need:income": Run(need, () => IncomeCamp(need)); break;
                    case "need:walls": Run(need, () => WallNeed(need)); break;
                    case "need:planks": Run(need, () => PlanksNeed(need)); break;
                    case "need:reinforce": Run(need, () => ReinforceNeed(need)); break;
                    case "need:stone": Run(need, () => StoneNeed(need)); break;
                    case "need:barracks": Run(need, () => BarracksNeed(need)); break;
                    case "need:garrison": Run(need, () => GarrisonNeed(need)); break;
                    case "need:fish": Run(need, () => FishNeed(need)); break;
                    default: continue;   // repair, rebuild, grow, upgrade: their concepts run in the loop
                }
                if (Log.Skip(before).Any(l => l.StartsWith("[" + need + "]"))) return;
            }
        }

        /// <summary>
        /// A kind this bot may not build: its file excludes it, or its "allow" list (his stages) leaves it out. Junctions are never barred
        /// (they are a line's belt).
        /// </summary>
        bool Barred(string kind)
        {
            if (plan.Exclude.Contains(kind)) return true;
            if (plan.Allow == null || plan.Allow.Contains(kind)) return false;
            int k = T.FindBuilding(kind);
            return !(k >= 0 && T.Buildings[k].Role == BuildingRole.Merge);
        }
        /// <summary>Every kind the bot may not build, for ConceptsOf and FactNames.</summary>
        HashSet<string> BarredKinds()
        {
            var all = Enumerable.Range(0, T.Buildings.Count).Select(k => T.Buildings[k].Name).Concat(T.Traps.Select(t => t.Name));
            return new HashSet<string>(all.Where(Barred));
        }

        int availTick = -1; (bool roads, int ordered) availFor; readonly Dictionary<string, int> availCache = new Dictionary<string, int>();
        /// <summary>
        /// His "it should say no": how many more times each need can act now (0: not available, so it is never scored and the next need
        /// acts; Facts "spots:&lt;need&gt;"). Worked out at most every 10 s.
        /// </summary>
        public int SpotsLeft(string need)
        {
            // an answer from before the monsters' roads were known ends when they are (test need:income offered-at-the-first-ask)
            // and any answer ends when the bot orders something (test need:income full-pile-asks-none: a second camp on the answer from before the first)
            var now = (SenseRules.RoadsKnown(sim), extras.Count);
            if (sim.TickCount - availTick >= 10 * SimTime.TicksPerSecond || availTick < 0 || now != availFor) { availCache.Clear(); availTick = sim.TickCount; availFor = now; }
            if (availCache.TryGetValue(need, out int n)) return n;
            n = need switch
            {
                // a camp ordered under 45 s before the night has no time to be built and joined (test abbey-camps-all-joined-at-dusk: camps at
                // 190 and 200 s stood unjoined at nightfall)
                "need:income" => StorageWants() && SecondsToNight() >= 45 && CampRoom() > 0 ? (IncomeSpotsLazy(CampsKnown()).Any() ? 1 : 0) : 0,
                "need:damage" => TowerRoom(),
                // a line already getting a camp is covered from the moment it is ordered
                "need:supply" => joining.Count > 0 || CampRoom() == 0 ? 0 : LinesOf(sim).Count(l => l.Spare < UsesPerMinute(T, T.Buildings[Math.Max(0, T.FindBuilding("arrow_tower"))]) && IncomeSpotsLazy(CampsKnown(), l.Cells.Select(c => sim.World.Grid.CellCentre(c)).ToList()).Any()),
                "need:walls" => WallRoom(),
                "need:planks" => PlanksRoom(),
                "need:repair" => CountBuildings(b => !b.Wrecked && b.Hp < SenseRules.RepairBelow * b.MaxHp && T.Buildings[b.Kind].Role != BuildingRole.Sink) + HurtWalls(),
                "need:rebuild" => CountBuildings(b => b.Wrecked) + WallRuinsPayable().Count,
                "need:grow" => GrowRoom(),
                "need:upgrade" => UpgradeRoom(),
                "need:reinforce" => ReinforceRoom(),
                "need:stone" => StoneRoom(),
                "need:barracks" => BarracksRoom(),
                "need:garrison" => GarrisonRoom(),
                "need:fish" => FishRoom(),
                _ => 1,
            };
            return availCache[need] = n;
        }
        int CountBuildings(Func<Building, bool> f)
        {
            int n = 0;
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && f(St.Buildings.Items[s])) n++;
            return n;
        }
    }
}
