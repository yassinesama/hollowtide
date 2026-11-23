#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "they should have all the choices", for the concept learner): one concept per thing a player can build or upgrade,
    /// generated from the content rows so a new building arrives by itself. "build:&lt;kind&gt;" puts up one more of that kind where its kind
    /// word says it is useful, found on the map (no fixed spots): a tower beside the road the monsters walk, seeing it; a trap on that
    /// road; an extractor on its own node out of an archer's shot; a storehouse by the towers and an unloader touching a store; a refiner,
    /// barracks or anything else near the fire, off the road; an outpost beside the road further out. "upgrade:&lt;kind&gt;" takes the
    /// least upgraded one of that kind up its next step. Each acts at most once a 5 s round, by day, when the chooser says yes; the belts
    /// concept then feeds what was built. A plan of no moves leaves the whole game to these.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>Every concept of this content: the fixed ones (Concepts), then build:&lt;kind&gt; and upgrade:&lt;kind&gt; from the rows.</summary>
        public static List<(string Name, string What)> ConceptsOf(Tables T, ICollection<string>? exclude = null)
        {
            var list = new List<(string, string)>(Concepts);
            // a kind the plan excludes has no concept, and "depot" (which puts up storehouses) goes when the storehouse is excluded
            if (exclude != null && exclude.Contains("storehouse")) list.RemoveAll(c => c.Item1 == "depot");
            foreach (var k in Buildable(T).Where(k => exclude == null || !exclude.Contains(T.Buildings[k].Name)))
                list.Add(("build:" + T.Buildings[k].Name, $"puts up one more {Words(T.Buildings[k].Name)} {WhereText(T, k)}"));
            foreach (var t in T.Traps.Where(t => exclude == null || !exclude.Contains(t.Name)))
                list.Add(("build:" + t.Name, $"lays a {Words(t.Name)} on the road the monsters walk, in front of the towers"));
            foreach (var k in Buildable(T).Where(k => (exclude == null || !exclude.Contains(T.Buildings[k].Name)) && T.Buildings[k].Tiers != null && T.Buildings[k].Tiers.Length > 0))
                list.Add(("upgrade:" + T.Buildings[k].Name, $"takes the least upgraded {Words(T.Buildings[k].Name)} up its next step"));
            list.Add(("line:maker", "a supply line that gives less than its towers use gets one more lumber camp at its start, joined to its belt"));
            return list;
        }
        /// <summary>A generated concept's name (build: or upgrade:), not in the fixed list: known to every content.</summary>
        public static bool IsGenerated(string name) => name.StartsWith("build:") || name.StartsWith("upgrade:") || name.StartsWith("line:");

        static string Words(string kind) => kind.Replace('_', ' ');
        static string? Word(Tables T, int k) => (T.Buildings[k] as GameBuildingKind)?.ContentKind;

        /// <summary>The rows a player builds by hand: not retired, with a kind word, not the fire (grown, not built) nor a junction (the belts' job).</summary>
        static IEnumerable<int> Buildable(Tables T)
        {
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var b = T.Buildings[k];
                if (b.Retired || Word(T, k) == null || b.Role == BuildingRole.Sink || b.Role == BuildingRole.Merge) continue;
                yield return k;
            }
        }

        static string WhereText(Tables T, int k) => T.Buildings[k].Role switch
        {
            BuildingRole.Tower => "beside a supply line with flow to spare (a junction on its belt), nearest the road where it sees it",
            BuildingRole.Extractor => "on its own node nearest the fire, out of an archer's shot of the road",
            BuildingRole.Storehouse => "by the towers, off the road",
            BuildingRole.Unloader => "touching a storehouse",
            _ => Word(T, k) == "outpost" ? "beside the road, 12 to 35 m out" : "near the fire, off the road",
        };

        List<(string Name, string What)>? generated;
        int builtByConcept;

        /// <summary>Each round (Mend): every generated concept the bot knows and the chooser picks, one act each.</summary>
        void Generated()
        {
            generated ??= ConceptsOf(T, plan.Exclude).Where(c => IsGenerated(c.Name)).ToList();
            // with a Scorer: highest score first, and once one has acted the round is over (one act a round, the next best when the best cannot)
            var order = plan.Scorer == null ? generated.Select(g => g.Name).ToList()
                : generated.Select(g => (g.Name, score: plan.Scorer(this, g.Name))).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.Name).ToList();
            foreach (var name in order)
            {
                if (!Knows(name)) continue;
                int before = Log.Count;
                if (name == "line:maker") Run(name, () => LineMaker(name));
                else if (name.StartsWith("upgrade:")) Run(name, () => UpgradeKind(name, name.Substring(8)));
                else if (St.Clock.Phase == Phase.Day && !LateDay) Run(name, () => BuildKind(name, name.Substring(6)));
                if (plan.Scorer != null && Log.Skip(before).Any(l => l.StartsWith("[" + name + "]"))) return;
            }
        }

        void UpgradeKind(string concept, string kind)
        {
            int k = T.FindBuilding(kind);
            if (k < 0) return;
            var mine = new List<int>();
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && !St.Buildings.Items[s].Wrecked && !St.Buildings.Items[s].Rising) mine.Add(St.Buildings.Items[s].Id);
            foreach (int id in mine.OrderBy(i => sim.World.TierCount(i)))
                if (sim.Apply(new UpgradeBuilding(id)).Ok)
                {
                    Credit.Touched(id, concept);
                    St.Buildings.TryResolve(id, out int s);
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(kind)} at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) up a step");
                    return;
                }
        }

        void BuildKind(string concept, string kind)
        {
            int trap = T.FindTrap(kind);
            if (trap >= 0) { BuildTrap(concept, kind); return; }
            int k = T.FindBuilding(kind);
            if (k < 0) return;
            var fire = St.Hearthfire.Pos;
            var road = RoadNear(T.Buildings[k].Role == BuildingRole.Extractor ? 70 : 45);
            // map, 23 Nov (the rules bot's night 1 on seeds 2 and 9): the day 1 wood ran dry before the first camp; while no camp of ours
            // stands, nothing else spends the wood the first camp needs (SenseRules.FirstCampWood)
            if (T.Buildings[k].Name != "lumber_camp" && SenseRules.FirstCampWood(sim) is int keep && T.Buildings[k].Cost.Count(St.ItemIndex("wood")) > 0
                && St.PileByItem[St.ItemIndex("wood")] - T.Buildings[k].Cost.Count(St.ItemIndex("wood")) < keep) { Blocked(concept, $"keeps {keep} wood for the first lumber camp"); return; }
            // 23 Nov (his "one belt should feed many towers"): a tower goes only beside a supply line with flow to spare
            if (T.Buildings[k].Role == BuildingRole.Tower) { BuildOnLine(concept, k, road); return; }
            IEnumerable<Vec2> spots = T.Buildings[k].Role switch
            {
                BuildingRole.Extractor => NodeSpots(k, road),
                BuildingRole.Storehouse => Ring(TowersCentre() ?? fire, 3, 10).Where(p => OffRoad(p, road, 4)).OrderBy(p => Vec2.Dist(p, TowersCentre() ?? fire)),
                BuildingRole.Unloader => StoreSpots(),
                _ => Word(T, k) == "outpost"
                    ? Ring(fire, 12, 35).Where(p => OffRoad(p, road, 2) && road.Any(q => Vec2.DistSq(q, p) < 36)).OrderBy(p => Vec2.Dist(p, fire))
                    : Ring(fire, 4, 16).Where(p => OffRoad(p, road, 5)).OrderBy(p => Vec2.Dist(p, fire)),
            };
            int tries = 0; string why = "no spot";
            foreach (var p in spots)
            {
                if (++tries > 60) break;
                foreach (int rot in T.Buildings[k].Role == BuildingRole.Unloader ? new[] { 0, 90, 180, 270 } : new[] { 0 })
                {
                    var r = sim.Apply(new PlaceBuilding(kind, p, rot));
                    if (!r.Ok) { if (why == "no spot" || (r.Reason ?? "").StartsWith("not_enough")) why = r.Reason ?? "refused"; continue; }
                    string key = concept + "#" + extras.Count;
                    extras.Add((key, kind, p));
                    if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                    builtByConcept++;
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(kind)} at ({p.x:0.#},{p.y:0.#})");
                    return;
                }
            }
            Blocked(concept, why);
        }

        /// <summary>The road the monsters walk up to the first wall, within so many metres of the fire.</summary>
        List<Vec2> RoadNear(float within)
        {
            var fire = St.Hearthfire.Pos;
            return SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live).Where(q => Vec2.Dist(q, fire) <= within).ToList();
        }
        static bool OffRoad(Vec2 p, List<Vec2> road, float gap) => road.All(q => Vec2.DistSq(q, p) >= gap * gap);
        static IEnumerable<Vec2> Ring(Vec2 c, float rMin, float rMax)
        {
            int n = (int)Math.Ceiling(rMax);
            for (int x = -n; x <= n; x++)
                for (int y = -n; y <= n; y++)
                {
                    float r = (float)Math.Sqrt(x * x + y * y);
                    if (r >= rMin && r <= rMax) yield return new Vec2((float)Math.Round(c.x) + x, (float)Math.Round(c.y) + y);
                }
        }
        Vec2? TowersCentre()
        {
            var at = new List<Vec2>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && St.IsTower(St.Buildings.Items[s])) at.Add(St.Buildings.Items[s].Pos);
            return at.Count == 0 ? null : new Vec2(at.Average(p => p.x), at.Average(p => p.y));
        }

        /// <summary>Its nodes within 45 m of the fire, out of an archer's shot of the road first, nearest the fire first (a lumber camp: the grove spot with the most trees of its own).</summary>
        IEnumerable<Vec2> NodeSpots(int k, List<Vec2> road)
        {
            var fire = St.Hearthfire.Pos; var bk = T.Buildings[k];
            float reach = SenseRules.ArcherReach(sim);
            // 23 Nov (concept learner, loss 1, sense rule "safe"): a camp went up 13 m from the open road while a safe grove was free; only
            // spots out of an archer's shot now, a lumber camp among the trees (the most trees of its own first), never on one
            if (bk.Name == "lumber_camp")
            {
                foreach (float least in new[] { SenseRules.TreesPerCamp, 2f, 1f })
                    if (SenseRules.SafeCampSpot(sim, fire, 45, least, road, reach) is Vec2 grove) { yield return grove; yield break; }
                yield break;
            }
            var nodes = new List<Vec2>();
            for (int s = 0; s < St.Nodes.High; s++)
            {
                if (!St.Nodes.IsAlive(s)) continue;
                var n = St.Nodes.Items[s];
                if (n.Kind < 0 || n.Remaining < 1 || !bk.Works(n.Kind) || Vec2.Dist(n.Pos, fire) > 45) continue;
                nodes.Add(sim.SnapBuilding(n.Pos, bk.Size));
            }
            foreach (var p in nodes.Distinct().Where(p => SenseRules.CampSafe(p, road, reach)).OrderBy(p => Vec2.Dist(p, fire))) yield return p;
        }

        /// <summary>Spots touching a storehouse of ours, the one nearest the towers first.</summary>
        IEnumerable<Vec2> StoreSpots()
        {
            var mid = TowersCentre() ?? St.Hearthfire.Pos;
            var stores = new List<Vec2>();
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && T.Buildings[St.Buildings.Items[s].Kind].Role == BuildingRole.Storehouse && !St.Buildings.Items[s].Rising) stores.Add(St.Buildings.Items[s].Pos);
            foreach (var c in stores.OrderBy(p => Vec2.Dist(p, mid)))
                foreach (var off in Around(4)) yield return c + off;
        }

        /// <summary>A trap two metres long on the open road, 8 to 30 m from the fire, nearest the fire first.</summary>
        void BuildTrap(string concept, string kind)
        {
            var fire = St.Hearthfire.Pos;
            var road = RoadNear(30).Where(q => Vec2.Dist(q, fire) >= 8).OrderBy(q => Vec2.Dist(q, fire)).ToList();
            int tries = 0; string why = "no open road 8 to 30 m from the fire";
            foreach (var a in road)
            {
                if (++tries > 40) break;
                var b = road.Where(q => Math.Abs(Vec2.Dist(q, a) - 2) < 0.6f).OrderByDescending(q => Vec2.Dist(q, fire)).FirstOrDefault();
                if (Vec2.Dist(a, b) < 1) continue;
                var tr = sim.Apply(new PlaceTrap(kind, a, b));
                if (!tr.Ok) { why = tr.Reason ?? "refused"; continue; }
                builtByConcept++;
                Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(kind)} from ({a.x:0},{a.y:0}) to ({b.x:0},{b.y:0})");
                return;
            }
            Blocked(concept, why);
        }

        readonly HashSet<(string, string, int)> blockedSaid = new HashSet<(string, string, int)>();
        /// <summary>Why a build concept placed nothing (no spot, or the price: the game's refusal), in Skipped once a day per concept and reason.</summary>
        void Blocked(string concept, string why)
        {
            if (blockedSaid.Add((concept, why, St.Clock.Day))) Skipped.Add($"day {St.Clock.Day} {concept}: {why}");
        }
    }
}
