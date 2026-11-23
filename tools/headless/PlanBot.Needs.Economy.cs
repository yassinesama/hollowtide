#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The economy part of the needs (feed-the-towers-bots): camps (need:income), the sawmill (need:planks), the hero's day carrying.
    /// </summary>
    public sealed partial class PlanBot
    {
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
