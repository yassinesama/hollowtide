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
            ("need:walls", "a wall across the road where the most towers shoot (none where no tower reaches): wood, stone from the day before burners come, iron as soon as the pile pays it; a gate in its middle once planks allow"),
            ("need:income", "one more lumber camp on a spot out of the archers' reach (the map's safe grid) with 4 trees of its own (his minimum), nearest the fire; the belts then bring its wood"),
            ("need:planks", "a sawmill beside the belt of a lumber camp that feeds the base (never a tower line), through a junction: it takes wood from that belt and its planks go on to the base"),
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
            foreach (var need in Needs.Where(n => SpotsLeft(n.Name) > 0).Select(n => (n.Name, score: plan.Scorer!(this, n.Name))).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.Name))
            {
                int before = Log.Count;
                switch (need)
                {
                    // his "Build the towers at dusk maybe. That's ok": the needs build through the day and the dusk, the learner reads
                    // nightfall against towers:firstshot to know when a tower is too late
                    case "need:towers": Run(need, () => TowersNeed(need)); break;
                    case "need:supply": Run(need, () => LineMaker(need)); break;
                    case "need:income": Run(need, () => IncomeCamp(need)); break;
                    case "need:walls": Run(need, () => WallNeed(need)); break;
                    case "need:planks": Run(need, () => PlanksNeed(need)); break;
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
            if (!Barred(kind) && T.FindBuilding(kind) >= 0) return kind;
            // his stage 1 allows the arrow tower only: the first tower kind allowed, the arrow tower first
            if (!Barred("arrow_tower")) return "arrow_tower";
            return Enumerable.Range(0, T.Buildings.Count).Where(k => T.Buildings[k].Role == BuildingRole.Tower && !T.Buildings[k].Retired && !Barred(T.Buildings[k].Name)).Select(k => T.Buildings[k].Name).FirstOrDefault() ?? "";
        }


        void TowersNeed(string need)
        {
            // his coverage: the kind of damage with the largest gap tonight (else tomorrow's), and the tower the stage allows that deals it best
            // per wood; with no gap, counter's kind as before
            string kind = CounterKind();
            foreach (var cv in new[] { CoverNight(0), CoverNight(1) })
            {
                var dk = cv.ByKind.Where(x => x.Value.gap > 0.125f * x.Value.need).OrderByDescending(x => x.Value.gap).Select(x => x.Key).FirstOrDefault();
                if (dk == null) continue;
                var (bk, _) = BestFor(T, cv, dk, TowerKinds());
                if (bk >= 0) { kind = T.Buildings[bk].Name; break; }
            }
            if (kind == "") { Blocked(need, "no tower kind allowed"); return; }
            int before = Log.Count;
            BuildOnLine(need, T.FindBuilding(kind), RoadNear(45));
            // the kind counter asks cannot be paid yet: an arrow tower now rather than nothing (test need:towers covers-the-most-road)
            if (kind != "arrow_tower" && !Barred("arrow_tower") && !Log.Skip(before).Any(l => l.StartsWith("[" + need + "]")))
                BuildOnLine(need, T.FindBuilding("arrow_tower"), RoadNear(45));
        }

        /// <summary>
        /// need:walls (his "you have to have towers shooting otherwise the wall only slow"): on the open road (up to the first wall), 6 to 40 m
        /// from the fire, the point the most of our towers reach, at least one, not within 6 m of a wall already standing; a wall 8 m across
        /// the road there (square to its way), the material by his rule: reinforced when the pile pays it, else stone from the day before the
        /// first burners, else wood. Its middle piece becomes a gate when planks allow (the hero's way through).
        /// </summary>
        static readonly string[] WallKinds = { "palisade", "stone", "reinforced" };
        void WallNeed(string need)
        {
            var w = sim.World; var fire = St.Hearthfire.Pos;
            if (WallKinds.All(Barred)) { Blocked(need, "this stage allows no wall kind (" + string.Join(", ", WallKinds) + ")"); return; }
            var walls = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var road = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live);
            var towers = new List<(Vec2 at, float reach)>();
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && !w.Buildings.items[s].Rising && St.IsTower(w.Buildings.items[s]))
                    towers.Add((w.Buildings.items[s].Pos, w.TowerReach(w.Buildings.items[s])));
            if (towers.Count == 0) { Blocked(need, "no tower stands to shoot at what a wall would hold"); return; }
            // a spot counts the towers that reach the whole wall (both its ends), so what it holds is shot all along it (test need:walls inside-the-towers-reach)
            (Vec2 a, Vec2 b, Vec2 c) Across(int i)
            {
                var dir = road[i + 1] - road[i - 1]; bool alongX = Math.Abs(dir.x) > Math.Abs(dir.y);
                var c = new Vec2((float)Math.Round(road[i].x), (float)Math.Round(road[i].y));
                return alongX ? (c + new Vec2(0, -4), c + new Vec2(0, 4), c) : (c + new Vec2(-4, 0), c + new Vec2(4, 0), c);
            }
            var spots = new List<(int i, int n, float near)>();
            for (int i = 1; i < road.Count - 1; i++)
            {
                var q = road[i]; float d = Vec2.Dist(q, fire);
                if (d < 6 || d > 40 || walls.Any(m => Vec2.Dist(m, q) < 6)) continue;
                var (a, b, _) = Across(i);
                var reaching = towers.Where(t => Vec2.Dist(t.at, a) <= t.reach && Vec2.Dist(t.at, b) <= t.reach).ToList();
                if (reaching.Count > 0) spots.Add((i, reaching.Count, reaching.Min(t => Vec2.Dist(t.at, q))));
            }
            if (spots.Count == 0) { Blocked(need, "no point of the open road inside a tower's reach"); return; }
            if (burnNight == 0) burnNight = SenseRules.BurnNight(sim);
            foreach (var (i, n, _) in spots.OrderByDescending(x => x.n).ThenByDescending(x => Vec2.Dist(road[x.i], fire)).Take(20))
            {
                var (a, b, c) = Across(i);
                foreach (var kind in new[] { "reinforced", St.Clock.Day >= burnNight - 1 ? "stone" : null, "palisade" })
                {
                    if (kind == null || Barred(kind) || sim.Check(new PlaceWall(a, b, kind)) is var chk && !chk.Ok && chk.Reason != Reasons.WalkToBuild) continue;
                    if (!sim.Apply(new PlaceWall(a, b, kind)).Ok) continue;
                    pendingGates.Add(c);
                    Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a {kind} wall across the road at ({c.x:0},{c.y:0}), {n} towers reach it");
                    return;
                }
            }
            Blocked(need, "no wall fits across the road where the towers reach");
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

        /// <summary>
        /// plan.Hero "aside" (his "take the hero as an extra so the game really learns"): at night the hero stands where his bow (12 m, and
        /// 6 m to spare) reaches no road the monsters walk and 12 m or more from the fire they go for, the nearest such spot to the fire.
        /// </summary>
        Vec2 Aside()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            Vec2? best = null; float bd = float.MaxValue;
            for (int x = -40; x <= 40; x += 2)
                for (int y = -40; y <= 40; y += 2)
                {
                    var p = new Vec2((float)Math.Round(fire.x) + x, (float)Math.Round(fire.y) + y);
                    float d = Vec2.Dist(p, fire);
                    // 22 m from the fire: the runners crowd round it, and his bow reaches 12 m (concept learner, fault G: 9 and 21 kills aside)
                    if (d < 22 || d >= bd || road.Any(q => Vec2.DistSq(q, p) < 18 * 18) || !sim.Check(new HeroMove(p)).Ok) continue;
                    best = p; bd = d;
                }
            if (best is Vec2 b) Did("offroad", $"day {St.Clock.Day} the hero stands aside at ({b.x:0},{b.y:0}), out of the fight");
            return best ?? fire;
        }

        /// <summary>
        /// The spots need:income may take next, best first (nearest the fire): on the map's safe grid, the ground free, 4 trees of its own
        /// with the camps given (standing and ordered) and leaving each of them 4. Pure: places nothing.
        /// </summary>
        public List<(Vec2 p, float share)> IncomeSpots(List<Vec2> camps, List<Vec2>? deliver = null)
        {
            int k = T.FindBuilding("lumber_camp");
            if (k < 0 || Barred("lumber_camp")) return new List<(Vec2, float)>();
            var fire = St.Hearthfire.Pos; float radius = T.Buildings[k].WorkRadius, size = T.Buildings[k].Size;
            var trees = SenseRules.Trees(sim, true);
            deliver ??= BaseBelts();
            // his "never one belt per maker" (concept learner, fault I: 12 camps, two with nowhere to send wood, 322 belt pieces): a camp's
            // spot is within JoinReach of where it delivers (a belt going to its purpose, or the base), the nearest first; the default order
            // (nearest the fire) only breaks ties. Score terms: own trees (a floor), distance to where it delivers, distance to the fire.
            float Connect(Vec2 p) => deliver.Count == 0 ? float.MaxValue : deliver.Min(d => Vec2.Dist(d, p));
            return SafeGrid().Select(c => new Vec2(c.Item1, c.Item2))
                .Where(p => trees.Count(t => Vec2.Dist(t, p) <= radius) >= SenseRules.TreesPerCamp && camps.All(c => Vec2.Dist(c, p) >= size + 1) && Connect(p) <= JoinReach)
                .Select(p => (p, share: SenseRules.GroveShare(p, trees, camps, radius)))
                .Where(x => x.share >= SenseRules.TreesPerCamp - 0.01f && !Starves(x.p, trees, camps, radius) && sim.World.CheckBuilding(k, x.p, out _) == null)
                .OrderBy(x => Math.Round(Connect(x.p))).ThenBy(x => Vec2.Dist(x.p, fire))
                // a camp that could not be joined is not built (concept learner: 4 of 13 camps joined to nothing; test abbey-camps-all-joined-at-dusk)
                .Where(x => Joinable(x.p, size, deliver)).ToList();
        }
        /// <summary>
        /// A belt could run from a building at p to one of the 3 nearest points it delivers to: an L shaped belt (either corner first) from
        /// its edge to the tile beside that point, as the rules would lay it now. Only a first check; the belts concept lays the real route.
        /// </summary>
        bool Joinable(Vec2 p, float size, List<Vec2> deliver)
        {
            foreach (var d in deliver.OrderBy(d => Vec2.Dist(d, p)).Take(3))
            {
                var to = d - p; float half = size / 2 + 0.5f;
                foreach (bool xFirst in new[] { true, false })
                {
                    var dir = xFirst ? new Vec2(Math.Sign(to.x), 0) : new Vec2(0, Math.Sign(to.y));
                    if (dir.x == 0 && dir.y == 0) continue;
                    var a = p + dir * half;
                    var corner = xFirst ? new Vec2(d.x, a.y) : new Vec2(a.x, d.y);
                    var end = d - new Vec2(Math.Sign(d.x - corner.x), Math.Sign(d.y - corner.y));
                    var pts = new List<Vec2> { a, corner, end };
                    var c = sim.Check(new PlaceBelt(pts));
                    if (c.Ok || c.Reason == Reasons.WalkToBuild) return true;
                }
            }
            return false;
        }

        /// <summary>Camps the rules still allow at this fire level (core's rules 109, a row's "maxByLevel"; State.BuildCap counts frames and ruins); 99 without a cap.</summary>
        int CampRoom() { var (have, cap, _) = St.BuildCap("lumber_camp"); return cap <= 0 ? 99 : Math.Max(0, cap - have); }

        /// <summary>Seconds to the night: the day's rest plus the dusk (its length from the first dusk seen, 0 before).</summary>
        float SecondsToNight() => St.Clock.Phase == Phase.Night ? 0 : St.Clock.Phase == Phase.Dusk ? St.Clock.SecondsLeftInPhase : St.Clock.SecondsLeftInPhase + duskSeconds;

        /// <summary>The longest belt a new camp may need to reach where it delivers (metres).</summary>
        public const float JoinReach = 20;
        /// <summary>Where a camp for the base delivers: every tile of a belt network standing (they all end at the fire or a tower) and the fire's edge.</summary>
        List<Vec2> BaseBelts()
        {
            var grid = sim.World.Grid;
            var l = LinesOf(sim).SelectMany(x => x.Cells).Select(c => grid.CellCentre(c)).ToList();
            l.Add(St.Hearthfire.Pos);
            return l;
        }
        /// <summary>
        /// need:income is the base's (storage) camp: it asks while the pile holds under StorageFloor wood, one camp at a time (a camp counts
        /// from the moment it is ordered: his "it shouldn't have 12 camps to start with"). A line's camps are need:supply's.
        /// </summary>
        public const int StorageFloor = 100;
        bool StorageWants() => St.PileByItem[St.ItemIndex("wood")] < StorageFloor && !extras.Any(x => x.kind == "lumber_camp" && x.key.StartsWith("need:income") && !(ids.TryGetValue(x.key, out int id) && St.Buildings.TryResolve(id, out int s) && !St.Buildings.Items[s].Rising));

        /// <summary>The camps need:income would still put up, in order, if asked again and again (his "once we reached the max, it should say no"): the next spot taken each time, until none is left.</summary>
        public List<(Vec2 p, float share)> IncomeOrder(int most = 40)
        {
            var camps = CampsKnown(); var order = new List<(Vec2, float)>();
            var deliver = BaseBelts();
            while (order.Count < most)
            {
                var next = IncomeSpots(camps, deliver).FirstOrDefault();
                if (next.p.x == 0 && next.p.y == 0 && next.share == 0) break;
                order.Add(next); camps.Add(next.p); deliver.Add(next.p);   // its own belt then joins the next camps
            }
            return order;
        }

        int availTick = -1; readonly Dictionary<string, int> availCache = new Dictionary<string, int>();
        /// <summary>
        /// His "it should say no": how many more times each need can act now (0: not available, so it is never scored and the next need
        /// acts; Facts "spots:&lt;need&gt;"). Worked out at most every 10 s.
        /// </summary>
        public int SpotsLeft(string need)
        {
            if (sim.TickCount - availTick >= 10 * SimTime.TicksPerSecond || availTick < 0) { availCache.Clear(); availTick = sim.TickCount; }
            if (availCache.TryGetValue(need, out int n)) return n;
            n = need switch
            {
                // a camp ordered under 45 s before the night has no time to be built and joined (test abbey-camps-all-joined-at-dusk: camps at
                // 190 and 200 s stood unjoined at nightfall)
                "need:income" => StorageWants() && SecondsToNight() >= 45 && CampRoom() > 0 ? Math.Min(1, IncomeSpots(CampsKnown()).Count) : 0,
                "need:towers" => TowerRoom(),
                // a line already getting a camp is covered from the moment it is ordered
                "need:supply" => joining.Count > 0 || CampRoom() == 0 ? 0 : LinesOf(sim).Count(l => l.Spare < UsesPerMinute(T, T.Buildings[Math.Max(0, T.FindBuilding("arrow_tower"))]) && IncomeSpots(CampsKnown(), l.Cells.Select(c => sim.World.Grid.CellCentre(c)).ToList()).Count > 0),
                "need:walls" => WallRoom(),
                "need:planks" => Barred("sawmill") || T.FindBuilding("sawmill") < 0 ? 0 : StorageLines().Count(l => !RefinerBeside(l)),
                "need:repair" => CountBuildings(b => !b.Wrecked && b.Hp < SenseRules.RepairBelow * b.MaxHp && T.Buildings[b.Kind].Role != BuildingRole.Sink),
                "need:rebuild" => CountBuildings(b => b.Wrecked),
                "need:grow" => sim.Check(new GrowHearthfire()).Ok ? 1 : 0,
                "need:upgrade" => CountBuildings(b => !b.Wrecked && !b.Rising && St.IsTower(b) && T.Buildings[b.Kind].Tiers != null && sim.World.TierCount(b.Id) < T.Buildings[b.Kind].Tiers.Length),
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
        /// <summary>Towers the lines can still take: each line's flow to spare over what one tower of the kind counter gives uses.</summary>
        int TowerRoom()
        {
            string kind = CounterKind();
            int k = T.FindBuilding(kind == "" ? "arrow_tower" : kind);
            if (k < 0) return 0;
            float use = Math.Max(0.1f, UsesPerMinute(T, T.Buildings[k]));
            return LinesOf(sim).Sum(l => (int)Math.Floor(Math.Max(0, l.Spare) / use));
        }
        /// <summary>Places a wall may still go: open road points inside a tower's reach, one per 6 m of road.</summary>
        int WallRoom()
        {
            if (WallKinds.All(Barred)) return 0;   // the stage allows no wall kind (test need:walls stage-without-walls-says-so)
            var road = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live); var fire = St.Hearthfire.Pos;
            var towers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.IsTower(St.Buildings.Items[s])) towers.Add((St.Buildings.Items[s].Pos, sim.World.TowerReach(St.Buildings.Items[s])));
            return road.Count(q => Vec2.Dist(q, fire) >= 6 && Vec2.Dist(q, fire) <= 40 && towers.Any(t => Vec2.Dist(t.at, q) <= t.r)) / 6;
        }

        /// <summary>A new camp here would leave a camp near it with fewer than 4 trees of its own (test need:income eight-trees-two-camps: the third took the first two's share).</summary>
        static bool Starves(Vec2 p, List<Vec2> trees, List<Vec2> camps, float radius)
        {
            foreach (var c in camps.Where(c => Vec2.Dist(c, p) <= 2 * radius))
            {
                var others = camps.Where(o => Vec2.Dist(o, c) > 0.5f).Append(p).ToList();
                if (SenseRules.GroveShare(c, trees, others, radius) < SenseRules.TreesPerCamp - 0.01f) return true;
            }
            return false;
        }

        /// <summary>The camps standing and the ones ordered that the hero is still walking to (test need:income eight-trees-two-camps: a third went up on a grove of 8 while the second was only ordered).</summary>
        List<Vec2> CampsKnown()
        {
            var camps = SenseRules.Camps(sim);
            foreach (var (key, kind, at) in extras) if (kind == "lumber_camp" && !ids.ContainsKey(key) && !camps.Any(c => Vec2.Dist(c, at) < 0.6f)) camps.Add(at);
            return camps;
        }

        /// <summary>His "the sawmill ... on the line of a lumberjack to storage", "not lumberjack that feed towers": the lines that feed the base only (no tower takes from them).</summary>
        List<SupplyLine> StorageLines() => LinesOf(sim).Where(l => l.Towers.Count == 0 && l.Makers.Count > 0 && l.Makers.All(m => St.Buildings.TryResolve(m, out int s) && T.Buildings[St.Buildings.Items[s].Kind].Role == BuildingRole.Extractor)).ToList();
        /// <summary>A refiner already stands beside one of this line's junctions (it takes from it).</summary>
        bool RefinerBeside(SupplyLine l)
        {
            var w = sim.World;
            foreach (int j in l.Junctions)
            {
                if (!w.Buildings.TryResolve(j, out int js)) continue;
                var jp = w.Buildings.items[js].Pos;
                for (int s = 0; s < w.Buildings.High; s++)
                    if (w.Buildings.IsAlive(s) && T.Buildings[w.Buildings.items[s].Kind].Role == BuildingRole.Refiner && Vec2.Dist(w.Buildings.items[s].Pos, jp) <= 2.6f) return true;
            }
            return extras.Any(x => x.kind == "sawmill" && !ids.ContainsKey(x.key));   // one on its way
        }

        /// <summary>
        /// need:planks: a sawmill beside a straight tile of a storage line, a junction on that tile; turned so its output faces away from the
        /// belt (the belts then take its planks to the base). No storage line: it says no (the plan can ask for a storage camp first).
        /// </summary>
        void PlanksNeed(string need)
        {
            var w = sim.World; var grid = w.Grid; int k = T.FindBuilding("sawmill");
            var lines = StorageLines().Where(l => !RefinerBeside(l)).ToList();
            if (lines.Count == 0) { Blocked(need, "no belt from a lumber camp to the base without a sawmill (tower lines are never used)"); return; }
            float half = T.Buildings[k].Size / 2; var fire = St.Hearthfire.Pos;
            string why = "no free place beside a storage belt";
            foreach (var line in lines)
            {
                var set = new HashSet<int>(line.Cells);
                foreach (var at in line.Cells.Where(c => !w.TouchesJunction(c) && Straight(grid, c, set)).Select(c => grid.CellCentre(c)).OrderBy(c => Vec2.Dist(c, fire)))
                    foreach (var (side, rot) in new[] { (new Vec2(1, 0), 270), (new Vec2(-1, 0), 90), (new Vec2(0, 1), 180), (new Vec2(0, -1), 0) })
                    {
                        if (set.Contains(grid.CellOf(at + side)) || set.Contains(grid.CellOf(at - side))) continue;   // beside the run only
                        // one tile off the belt, fed through the junction by one belt piece: touching the belt it took all the wood from it (test
                        // sawmill-on-the-storage-belt: the start camp alone brings 235 wood in 240 s, with the sawmill beside its belt 2)
                        var p = at + side * (half + 1.5f);
                        var gap = at + side;
                        int toSide = side.y > 0 ? 0 : side.x > 0 ? 1 : side.y < 0 ? 2 : 3;
                        if (set.Contains(grid.CellOf(gap))) continue;
                        var chk = sim.Check(new PlaceBuilding("sawmill", p, rot));
                        if (!chk.Ok && chk.Reason != Reasons.WalkToBuild) { if ((chk.Reason ?? "").StartsWith("not_enough")) { Blocked(need, chk.Reason!); return; } continue; }
                        var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0));
                        if (!j.Ok) { why = "junction: " + j.Reason; continue; }
                        var r = sim.Apply(new PlaceBuilding("sawmill", p, rot));
                        if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                        sim.Apply(new PlaceBeltPiece(gap, toSide));
                        string key = need + "#" + extras.Count;
                        extras.Add((key, "sawmill", p));
                        if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                        Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a sawmill at ({p.x:0.#},{p.y:0.#}) on the storage belt (junction at ({at.x:0.#},{at.y:0.#}))");
                        return;
                    }
            }
            Blocked(need, why);
        }

        /// <summary>
        /// The hero's night stand (design, from the hero bench: parked by the fire the runners reach his 12 m bow only at the fire; behind the
        /// gate on the road 19 of 20 died): on the monsters' road, 5 m on the base side of the innermost wall across it, so the wall holds every
        /// group inside his reach and none slips past him; 8 m further back while his life is under 40 percent. No wall across the road: 10 m
        /// out from the fire on the road. Checked every second at night; he only walks when the spot changes by 2 m or more.
        /// </summary>
        void StackStand()
        {
            PickWeapon();
            var fire = St.Hearthfire.Pos; var h = St.Hero;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            float want = crossing is Vec2 c ? Vec2.Dist(c, fire) - 5 : 10;
            // hurt: back from 60 percent until 85 again (the hero bench: 40 runners drained his whole life with a 40 percent step back), to the
            // fire's far side from the road, out of the crowd's way
            if (h.MaxHp > 0) { if (h.Hp < 0.6f * h.MaxHp) heroBack = true; else if (h.Hp > 0.85f * h.MaxHp) heroBack = false; }
            Vec2 at;
            if (heroBack)
            {
                var from = road.OrderBy(q => Vec2.Dist(q, fire)).First();
                var away = fire - from; float len = Math.Max(0.1f, (float)Math.Sqrt(away.x * away.x + away.y * away.y));
                at = fire + away * (8f / len);
            }
            else
            {
                at = road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - Math.Max(3, want))).First();
                // design for him: when monsters get past the wall, he moves onto their way between them and the fire (a player's own move;
                // the rules choose his target): the one past the wall nearest the fire, 3 m on its fire side
                if (crossing is Vec2 cr)
                {
                    var e = sim.World.Enemies; float wallD = Vec2.Dist(cr, fire) - 2; Vec2? past = null; float pd = float.MaxValue;
                    for (int s = 0; s < e.High; s++)
                    {
                        if (!e.IsAlive(s) || T.Enemies[e.kind[s]].Flies) continue;
                        var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, fire);
                        if (d < wallD && d < pd) { pd = d; past = ep; }
                    }
                    if (past is Vec2 pp) { var to = fire - pp; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y)); at = pp + to * (Math.Min(3, l) / l); }
                }
            }
            if (lastStand is Vec2 ls && Vec2.Dist(ls, at) < 2 && Vec2.Dist(h.Pos, at) < 3) return;
            if (sim.Apply(new HeroMove(at)).Ok) { lastStand = at; Did("offroad", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero stands at ({at.x:0},{at.y:0}) behind the wall"); }
        }
        Vec2? lastStand; bool heroBack;

        /// <summary>
        /// His "once he's at melee with any enemy, should switch weapon": the weapon that deals more to the monsters where they stand, from
        /// hero.json: the sword's damage a second on every monster in its reach (its arc takes the crowd, capped at what the arc covers of a
        /// ring round him), against the bow's on one monster in its reach. Pure, so a changed number moves the choice by itself.
        /// </summary>
        public static Weapon WeaponFor(HeroConfig h, int inSword, int inBow)
        {
            if (inSword == 0) return Weapon.Bow;
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            float sword = h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, inSword * arcShare * 2);   // monsters crowd his front: twice the arc's share of the ring
            float bow = inBow > 0 ? h.BowDamage * h.BowShotsPerSecond : 0;
            return sword >= bow ? Weapon.Sword : Weapon.Bow;
        }

        /// <summary>Each second at night for a hero who fights: the weapon WeaponFor gives, toggled when he holds the other.</summary>
        void PickWeapon()
        {
            var h = sim.Content.Hero; var pos = St.Hero.Pos; var e = sim.World.Enemies;
            int sword = 0, bow = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), pos);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
            }
            heroInSword = sword; heroInBow = bow;
            var want = WeaponFor(h, sword, bow);
            if (St.Hero.Weapon != want && sim.Apply(new HeroToggleWeapon()).Ok) Did("offroad", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero takes the {(want == Weapon.Sword ? "sword" : "bow")} ({sword} in its reach, {bow} in the bow's)");
        }
        int heroInSword, heroInBow;

        /// <summary>
        /// His "no hero behaviour is automatic": the hero's night moves are needs the brain ranks each second; the scripts only carry them out.
        /// Masked when they cannot act: guard with nothing past the walls, sword and bow when already in hand, carry with nothing carried.
        /// </summary>
        public static readonly (string Name, string What)[] HeroNeedList =
        {
            ("hero:stand", "stand and shoot at the stack point: on the road 5 m inside the innermost wall"),
            ("hero:guard", "guard the fire: 3 m on the fire's side of the monster nearest it, once one is past the walls"),
            ("hero:back", "step back: the fire's far side from the road, out of the crowd's way"),
            ("hero:forward", "toward the rift: on the monsters' road just past the outermost tower's reach, to shoot them before the towers do (no wall protects him there)"),
            ("hero:wall", "the inside of the wall piece where the most monsters are piled, within his sword's reach"),
            ("hero:carry", "carry what he holds to the emptiest tower in reach"),
            ("hero:gather", "by day: gather wood by hand into the pile (unloading at the fire when his hands are full)"),
            ("hero:sword", "take the sword"),
            ("hero:bow", "take the bow"),
        };

        void HeroNeeds()
        {
            PickWeaponFacts();
            var fire = St.Hearthfire.Pos; var h = St.Hero;
            bool past = PastTheWall() != null;
            bool Available(string n) => n switch
            {
                "hero:guard" => past,
                "hero:wall" => WallSpot() != null,
                "hero:forward" => ForwardSpot() is Vec2 fp && MonstersNear(fp, sim.Content.Hero.BowRange + 6) > 0,
                "hero:sword" => h.Weapon != Weapon.Sword,
                "hero:bow" => h.Weapon != Weapon.Bow,
                "hero:carry" => h.StackCount > 0,
                _ => SenseRules.RoadsKnown(sim),
            };
            // the weapon is its own choice beside the move
            var wpn = new[] { "hero:sword", "hero:bow" }.Where(Available).Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            if (wpn.n != null && sim.Apply(new HeroToggleWeapon()).Ok) Did(wpn.n, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero takes the {(wpn.n == "hero:sword" ? "sword" : "bow")}");
            var move = new[] { "hero:stand", "hero:guard", "hero:back", "hero:carry", "hero:wall", "hero:forward" }.Where(Available).Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            if (move.n == null) return;
            Vec2? at = move.n switch
            {
                "hero:stand" => StackSpot(),
                "hero:guard" => GuardSpot(),
                "hero:back" => BackSpot(),
                "hero:wall" => WallSpot(),
                "hero:forward" => ForwardSpot(),
                _ => null,
            };
            if (move.n == "hero:carry")
            {
                int best = 0; int least = int.MaxValue;
                for (int s = 0; s < St.Buildings.High; s++)
                {
                    if (!St.Buildings.IsAlive(s) || !St.IsTower(St.Buildings.Items[s])) continue;
                    var b = St.Buildings.Items[s]; int shots = b.Shots?.Sum() ?? 0;
                    if (shots < least) { least = shots; best = b.Id; }
                }
                if (best != 0 && sim.Apply(new HeroUnload(best)).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero carries to the emptiest tower");
                return;
            }
            if (at is Vec2 p && !(lastStand is Vec2 ls && Vec2.Dist(ls, p) < 2 && Vec2.Dist(h.Pos, p) < 3) && sim.Apply(new HeroMove(p)).Ok) { lastStand = p; Did(move.n, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero goes to ({p.x:0},{p.y:0})"); }
        }

        /// <summary>
        /// The concept learner, his ask: by day the hero's own work is the brain's choice too: hero:gather (wood by hand into the pile) or
        /// hero:carry (to the emptiest tower: what he holds, or wood loaded from the pile first). Nothing scored: he waits by the fire.
        /// </summary>
        void HeroDay()
        {
            var h = St.Hero;
            var (tower, _, _) = EmptiestTower();
            bool CanGather() => NearestWoods(h.Pos) != 0;
            bool CanCarry() => tower != 0 && (h.StackCount > 0 || St.PileByItem[St.ItemIndex("wood")] > 0);
            var pick = new[] { "hero:gather", "hero:carry" }.Where(n => n == "hero:gather" ? CanGather() : CanCarry())
                .Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            if (pick.n == "hero:gather")
            {
                if (h.StackCount >= sim.Content.Hero.StackMax) { if (sim.Apply(new HeroUnload(St.Hearthfire.Id)).Ok) Did("hero:gather", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero unloads {h.StackCount} into the pile"); return; }
                int node = NearestWoods(h.Pos);
                if (node != 0 && sim.Apply(new HeroGather(node)).Ok) Did("hero:gather", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero gathers wood");
            }
            else if (pick.n == "hero:carry")
            {
                if (h.StackCount == 0) { if (sim.Apply(new HeroLoad(St.Hearthfire.Id, "wood")).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero loads wood from the pile"); return; }
                if (sim.Apply(new HeroUnload(tower)).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero carries {h.StackCount} to the emptiest tower");
            }
            else if (h.StackCount > 0) sim.Apply(new HeroUnload(St.Hearthfire.Id));   // nothing chosen: what he holds goes into the pile
        }
        /// <summary>The tower of ours holding the fewest shots, its shots and the hero's walk to it in seconds (0, 0, 99 without one).</summary>
        (int id, int shots, float walk) EmptiestTower()
        {
            int best = 0, least = int.MaxValue; Vec2 at = default;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising || !St.IsTower(St.Buildings.Items[s])) continue;
                int shots = St.Buildings.Items[s].Shots?.Sum() ?? 0;
                if (shots < least) { least = shots; best = St.Buildings.Items[s].Id; at = St.Buildings.Items[s].Pos; }
            }
            return best == 0 ? (0, 0, 99) : (best, least, Vec2.Dist(St.Hero.Pos, at) / Math.Max(0.1f, sim.Content.Hero.Speed));
        }

        /// <summary>The monster on foot past the innermost wall nearest the fire, or null.</summary>
        Vec2? PastTheWall()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            if (crossing is not Vec2 cr) return null;
            var e = sim.World.Enemies; float wallD = Vec2.Dist(cr, fire) - 2; Vec2? past = null; float pd = float.MaxValue;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || T.Enemies[e.kind[s]].Flies) continue;
                var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, fire);
                if (d < wallD && d < pd) { pd = d; past = ep; }
            }
            return past;
        }
        Vec2? StackSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            float want = Math.Max(3, crossing is Vec2 c ? Vec2.Dist(c, fire) - 5 : 10);
            return road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - want)).First();
        }
        Vec2? GuardSpot()
        {
            if (PastTheWall() is not Vec2 pp) return null;
            var to = St.Hearthfire.Pos - pp; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y));
            return pp + to * (Math.Min(3, l) / l);
        }
        Vec2? BackSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var from = road.OrderBy(q => Vec2.Dist(q, fire)).First();
            var away = fire - from; float len = Math.Max(0.1f, (float)Math.Sqrt(away.x * away.x + away.y * away.y));
            return fire + away * (8f / len);
        }

        /// <summary>His "the hero could go towards the rift and already shoot down the enemy": the first point of the monsters' road, going out
        /// from the fire, that no tower reaches; with no tower, 20 m out on the road.</summary>
        Vec2? ForwardSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live).OrderBy(q => Vec2.Dist(q, fire)).ToList();
            if (road.Count == 0) return null;
            var towers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.IsTower(St.Buildings.Items[s])) towers.Add((St.Buildings.Items[s].Pos, sim.World.TowerReach(St.Buildings.Items[s])));
            if (towers.Count == 0) return road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - 20)).First();
            bool reached = false;
            foreach (var q in road)
            {
                bool inReach = towers.Any(t => Vec2.Dist(t.at, q) <= t.r);
                if (inReach) reached = true;
                else if (reached) return q;
            }
            return null;
        }
        int MonstersNear(Vec2 p, float r)
        {
            var e = sim.World.Enemies; int n = 0;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && Vec2.Dist(new Vec2(e.x[s], e.y[s]), p) <= r) n++;
            return n;
        }

        /// <summary>The inside of the standing wall piece with the most monsters within sword's reach of its outside, 1.2 m on the fire's side.</summary>
        Vec2? WallSpot()
        {
            var h = sim.Content.Hero; var fire = St.Hearthfire.Pos; var e = sim.World.Enemies;
            Vec2? best = null; int most = 0;
            foreach (var (a, b) in SenseRules.WallsStanding(sim))
            {
                var mid = (a + b) * 0.5f; int n = 0;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !T.Enemies[e.kind[s]].Flies && Vec2.Dist(new Vec2(e.x[s], e.y[s]), mid) <= h.SwordRange + 1.2f) n++;
                if (n <= most) continue;
                var to = fire - mid; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y));
                most = n; best = mid + to * (1.2f / l);
            }
            return best;
        }

        /// <summary>
        /// His arithmetic for the hero, per place (stand, wall, guard, back): the monsters he would have within the sword's and the bow's reach
        /// there, what each weapon would deal a second there, and what he would take a second there (a monster that strikes in melee counts
        /// only when no standing wall piece is between them; one that shoots from afar always counts). Facts, not the decision.
        /// </summary>
        (int sword, int bow, float dpsSword, float dpsBow, float taken) AtPlace(Vec2? place)
        {
            if (place is not Vec2 p) return (0, 0, 0, 0, 0);
            var h = sim.Content.Hero; var e = sim.World.Enemies; var walls = SenseRules.WallsStanding(sim);
            int sword = 0, bow = 0; float taken = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = T.Enemies[e.kind[s]]; var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, p);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
                bool ranged = k.AttackRange > 3;
                if (d > k.AttackRange + k.Radius + 0.5f) continue;
                if (!ranged && walls.Any(w => Crosses(ep, p, w.Item1, w.Item2))) continue;
                taken += k.Damage * k.AttacksPerSecond;
            }
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            return (sword, bow, sword == 0 ? 0 : h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, sword * arcShare * 2), bow == 0 ? 0 : h.BowDamage * h.BowShotsPerSecond, taken);
        }
        static bool Crosses(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            float Cross(Vec2 o, Vec2 p, Vec2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return ((d1 > 0) != (d2 > 0)) && ((d3 > 0) != (d4 > 0));
        }
        public (int sword, int bow, float dpsSword, float dpsBow, float taken) HeroAt(string place) => place switch
        {
            "stand" => AtPlace(StackSpot()), "wall" => AtPlace(WallSpot()), "forward" => AtPlace(ForwardSpot()), "guard" => AtPlace(GuardSpot()), "back" => AtPlace(BackSpot()), _ => (0, 0, 0, 0, 0),
        };

        /// <summary>The weapon facts (no decision): monsters in each reach and the damage a second each weapon would deal where they stand.</summary>
        void PickWeaponFacts()
        {
            var h = sim.Content.Hero; var pos = St.Hero.Pos; var e = sim.World.Enemies;
            int sword = 0, bow = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), pos);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
            }
            heroInSword = sword; heroInBow = bow;
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            heroDpsSword = sword == 0 ? 0 : h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, sword * arcShare * 2);
            heroDpsBow = bow == 0 ? 0 : h.BowDamage * h.BowShotsPerSecond;
        }
        float heroDpsSword, heroDpsBow;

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
            if (k < 0 || Barred("lumber_camp")) { Blocked(need, "lumber camps are not allowed"); return; }
            var spots = IncomeSpots(CampsKnown()).Take(40);
            string why = $"no safe spot with {SenseRules.TreesPerCamp:0} trees of its own (his minimum)";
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
