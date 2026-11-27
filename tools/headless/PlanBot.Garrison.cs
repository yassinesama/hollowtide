#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-340 (his words: "add reinforcement values and the brain input/output for the new barracks and fish so it might use them as
    /// well. It should respond to a specific case: slow down enemies and kill those that raid"). What the brain sees of the garrisons and what
    /// it can ask of them. Every number is read from the rows (the barracks' garrison list, its ring, its fed item; the pond's fishing machine)
    /// and from the rules' own counts (World.GarrisonInside, GarrisonAlive, FedCount, GarrisonWanted); no kind is named.
    ///
    /// A raider is a monster whose row says it goes for the stocks or gets past walls: it targets stocks, ignores towers, climbs a pile or leaps
    /// walls (the hoard rat, the raider, the runner on the abbey). A stock is a storehouse of ours or the fire's pile.
    ///
    /// Needs: need:barracks (a barracks beside the stock the raiders' road comes nearest to), need:garrison (its wanted counts: enough soldiers
    /// for tonight's raiders, in the list's order), need:fish (a fishing machine on a pond, then its belt to the barracks). The hero's day
    /// choice hero:fish (fish by hand from a pond into the barracks) is in HeroDay.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>A monster that goes for the stocks or gets past the walls, by the words on its row.</summary>
        public static bool Raider(EnemyKind e) => e.Targets == EnemyTarget.Stocks || e.IgnoresTowers || e.PileClimbs || e.LeapsWallLevel > 0;

        /// <summary>The garrison barracks kinds of the rows.</summary>
        static IEnumerable<BuildingKind> GarrisonKinds(Tables T) => Enumerable.Range(0, T.Buildings.Count).Select(k => T.Buildings[k]).Where(k => k.Garrison && !k.Retired);

        /// <summary>How many barracks the facts name: the most the rows allow of one kind (its cap by fire level or per map), at least 1.</summary>
        static int BarracksSlots(Tables T) => Math.Max(1, GarrisonKinds(T).Select(k => { int level = k.MaxByLevel?.DefaultIfEmpty(0).Max() ?? 0; return k.MaxPerMap > 0 && level > 0 ? Math.Min(k.MaxPerMap, level) : Math.Max(k.MaxPerMap, level); }).DefaultIfEmpty(0).Max());

        /// <summary>The garrison units of the rows, in their lists' order, each once (an armed unit counts as the entry it arms).</summary>
        static List<string> GarrisonUnits(Tables T) => GarrisonKinds(T).SelectMany(k => k.Recipes.Select(r => r.UnitKind)).Where(u => u >= 0).Distinct().Select(u => T.Units[u].Name).ToList();

        /// <summary>Our garrison barracks not wrecked (rising ones too: they count as ordered), by id.</summary>
        List<(int id, int slot, BuildingKind k)> OurBarracks()
        {
            var list = new List<(int, int, BuildingKind)>(); var w = sim.World;
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && T.Buildings[w.Buildings.items[s].Kind].Garrison) list.Add((w.Buildings.items[s].Id, s, T.Buildings[w.Buildings.items[s].Kind]));
            return list.OrderBy(x => x.Item1).ToList();
        }

        /// <summary>The stocks raiders go for: our storehouses not wrecked, and the fire's pile.</summary>
        List<Vec2> Stocks()
        {
            var list = new List<Vec2> { St.Hearthfire.Pos };
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && T.Buildings[St.Buildings.Items[s].Kind].Role == BuildingRole.Storehouse) list.Add(St.Buildings.Items[s].Pos);
            return list;
        }

        /// <summary>This barracks' ring in metres (its row's AlertTiles on the map's grid).</summary>
        float RingOf(BuildingKind k) => k.AlertTiles * sim.World.Grid.CellSize;

        // ---------------------------------------------------------------- facts

        static void GarrisonNames(Tables T, List<(string, string)> names)
        {
            var units = GarrisonUnits(T);
            for (int i = 1; i <= BarracksSlots(T); i++)
                foreach (var u in units)
                {
                    names.Add(($"garrison:{i}:{u}:in", $"barracks {i} (by id): its {u} soldiers inside now"));
                    names.Add(($"garrison:{i}:{u}:out", $"barracks {i} (by id): its {u} soldiers out on the map now"));
                }
            names.Add(("garrison:fish-minute", "fish that came into our barracks during their fed window (the last minute)"));
            names.Add(("garrison:fed", "soldiers that fish feeds now (the fish of the window times soldiers per fish), all barracks"));
            names.Add(("garrison:wanted", "soldiers our barracks are asked to keep, the entries open at the fire's level"));
            names.Add(("raider:stock", "metres from the nearest raider (it goes for stocks or gets past walls) to a stock of ours; 99 none"));
            names.Add(("raider:wall", "metres from the nearest raider to a wall piece; 99 none"));
        }

        void MeasureGarrison(List<(string, string, float)> facts)
        {
            var w = sim.World; int fed = 0, fish = 0, wanted = 0, i = 0, slots = BarracksSlots(T);
            foreach (var (id, _, k) in OurBarracks())
            {
                if (++i <= slots)
                    for (int r = 0; r < k.Recipes.Length; r++)
                    {
                        if (k.Recipes[r].UnitKind < 0) continue;
                        string u = T.Units[k.Recipes[r].UnitKind].Name; int inside = w.GarrisonInside(id, r);
                        facts.Add(($"garrison:{i}:{u}:in", "", inside));
                        facts.Add(($"garrison:{i}:{u}:out", "", Math.Max(0, w.GarrisonAlive(id, k.Recipes[r].UnitKind) - inside)));
                    }
                if (k.FedItem >= 0) { int n = w.FedCount(id); fish += n; fed += n * k.SoldiersPerItem; }
                for (int r = 0; r < k.Recipes.Length; r++) if (k.Recipes[r].FromLevel <= w.UnlockLevel) wanted += w.GarrisonWanted(id, r, k);
            }
            facts.Add(("garrison:fish-minute", "", fish));
            facts.Add(("garrison:fed", "", fed));
            facts.Add(("garrison:wanted", "", wanted));
            var (toStock, toWall) = RaiderDistances();
            facts.Add(("raider:stock", "", toStock));
            facts.Add(("raider:wall", "", toWall));
            var ours = OurBarracks();
            facts.Add(("need:barracks", "", ours.Count > 0 ? 1f : 0f));
            facts.Add(("need:garrison", "", ours.Count == 0 ? 1f : ours.Count(b => GarrisonTarget(b.id, b.k) == null) / (float)ours.Count));
            facts.Add(("need:fish", "", wanted == 0 ? 1f : Math.Min(1f, fed / (float)wanted)));
        }

        /// <summary>The nearest raider alive to a stock and to a wall piece, in metres (99 when none).</summary>
        (float stock, float wall) RaiderDistances()
        {
            var w = sim.World; float toStock = 99, toWall = 99; List<Vec2>? stocks = null; List<(Vec2, Vec2)>? walls = null;
            for (int s = 0; s < w.Enemies.High; s++)
            {
                if (!w.Enemies.IsAlive(s) || w.Enemies.hp[s] <= 0 || !Raider(T.Enemies[w.Enemies.kind[s]])) continue;
                var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                stocks ??= Stocks(); walls ??= SenseRules.WallsStanding(sim).ToList();
                foreach (var q in stocks) toStock = Math.Min(toStock, Vec2.Dist(p, q));
                foreach (var (a, b) in walls) toWall = Math.Min(toWall, SegmentDist(p, a, b));
            }
            return (Math.Min(99, toStock), Math.Min(99, toWall));
        }
        static float SegmentDist(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a; float len = Vec2.DistSq(a, b);
            float t = len <= 0 ? 0 : Math.Max(0, Math.Min(1, ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / len));
            return Vec2.Dist(p, a + ab * t);
        }

        // ---------------------------------------------------------------- need:barracks

        /// <summary>
        /// Where a barracks goes: beside the stock the monsters' open road comes nearest to, on the road's side of it, at least 4 m off the road,
        /// the stock and the road both inside its ring. Nearest that road point first. Null: no such spot the rules take now.
        /// </summary>
        Vec2? BarracksSpot(BuildingKind k, out string why)
        {
            why = "no spot beside a stock with the road in its ring";
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) { why = "the monsters' road is not known"; return null; }
            float ring = RingOf(k);
            var stock = Stocks().OrderBy(q => road.Min(r => Vec2.Dist(q, r))).First();
            var near = road.OrderBy(r => Vec2.Dist(r, stock)).First();
            var spots = new List<Vec2>();
            for (int x = -10; x <= 10; x++)
                for (int y = -10; y <= 10; y++)
                {
                    var p = sim.SnapBuilding(stock + new Vec2(x, y), T.FindBuilding(k.Name), 0);   // FTT-389: its width and depth
                    float off = road.Min(r => Vec2.Dist(r, p));
                    if (off < 4 || Vec2.Dist(p, stock) > ring - 2 || Vec2.Dist(p, near) > ring - 2) continue;
                    spots.Add(p);
                }
            foreach (var p in spots.Distinct().OrderBy(p => Vec2.Dist(p, near)).ThenBy(p => Vec2.Dist(p, stock)))
            {
                var c = sim.Check(new PlaceBuilding(k.Name, p, 0));
                if (c.Ok || c.Reason == Reasons.WalkToBuild) return p;
                why = c.Reason ?? "refused";
                if (why.StartsWith("not_enough") || why.StartsWith("locked") || why == Reasons.AtLimit) return null;
            }
            return null;
        }
        BuildingKind? BarracksKind() => GarrisonKinds(T).FirstOrDefault(k => !Barred(k.Name));

        readonly HashSet<int> gearBelted = new HashSet<int>();
        /// <summary>
        /// A standing barracks with no belt from this need yet, and the nearest maker of ours (an extractor or a refiner, standing) that gives an
        /// item its garrison takes: the belt the rules route from it. Null when none.
        /// </summary>
        (int barracks, int from, Sim.BeltRoute way)? GearBelt()
        {
            foreach (var (id, slot, k) in OurBarracks())
            {
                if (gearBelted.Contains(id) || St.Buildings.Items[slot].Rising) continue;
                var takes = new HashSet<int>(k.Recipes.Where(r => r.FromLevel <= sim.World.UnlockLevel).SelectMany(r => r.In));
                var at = St.Buildings.Items[slot].Pos;
                var makers = new List<(int id, float d)>();
                for (int s = 0; s < St.Buildings.High; s++)
                {
                    if (!St.Buildings.IsAlive(s)) continue;
                    var b = St.Buildings.Items[s]; var bk = T.Buildings[b.Kind];
                    if (b.Wrecked || b.Rising || !(bk.Role == BuildingRole.Extractor && b.NodeSlot >= 0 && St.Nodes.IsAlive(b.NodeSlot) && takes.Contains(St.Nodes.Items[b.NodeSlot].Item)
                        || bk.Role == BuildingRole.Refiner && bk.Recipes.Any(r => r.Out.Any(takes.Contains)))) continue;
                    makers.Add((b.Id, Vec2.Dist(b.Pos, at)));
                }
                foreach (var (m, _) in makers.OrderBy(x => x.d))
                {
                    var way = sim.RouteBelt(m, id);
                    if (way.Ok) return (id, m, way);
                }
            }
            return null;
        }

        int BarracksRoom()
        {
            if (GearBelt() != null) return 1;
            var k = BarracksKind();
            if (k == null) return 0;   // not allowed at this stage: nothing to say (a stage list is no fault)
            if (BarracksSpot(k, out var why) == null) { Blocked("need:barracks", why); return 0; }
            return 1;
        }
        void BarracksNeed(string need)
        {
            // a barracks standing: its gear by belt first (nothing else brings it)
            if (GearBelt() is (int bar, int from, Sim.BeltRoute route))
            {
                var laid = sim.Apply(new PlaceBelt(new List<Vec2>(route.Points)));
                if (laid.Ok) { gearBelted.Add(bar); Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a belt from {Words(T.Buildings[St.Buildings.Items[St.Buildings.TryResolve(from, out int fs) ? fs : 0].Kind].Name)} to barracks {bar} for its soldiers' gear"); return; }
            }
            var k = BarracksKind();
            if (k == null) { Blocked(need, "barracks are not allowed"); return; }
            if (BarracksSpot(k, out var why) is not Vec2 p) { Blocked(need, why); return; }
            var r = sim.Apply(new PlaceBuilding(k.Name, p, 0));
            if (!r.Ok) { Blocked(need, r.Reason ?? "refused"); return; }
            string key = need + "#" + extras.Count;
            extras.Add((key, k.Name, p));
            if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
            Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a barracks at ({p.x:0.#},{p.y:0.#}) beside the stock the road comes nearest");
        }

        // ---------------------------------------------------------------- need:garrison

        /// <summary>
        /// The wanted counts this barracks should keep, per garrison entry; null when it keeps them already. Tonight's raiders times the row's
        /// soldiers per monster (at least one monster's worth when the road crosses its ring), given out in the list's order up to each most,
        /// the entries closed at the fire's level left as they are.
        /// </summary>
        int[]? GarrisonTarget(int id, BuildingKind k)
        {
            var w = sim.World; var target = new int[k.Recipes.Length];
            int raiders = WaveRows(sim, Math.Max(1, St.Clock.Day)).Where(r => Raider(T.Enemies[r.Enemy])).Sum(r => r.Count);
            int demand = raiders * Math.Max(1, k.WarriorsPerMonster);
            if (w.Buildings.TryResolve(id, out int bs))
            {
                var door = w.Buildings.items[bs].Rally; float ring = RingOf(k);
                if (demand == 0 && SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live).Any(q => Vec2.Dist(q, door) <= ring)) demand = Math.Max(1, k.WarriorsPerMonster);
            }
            bool same = true;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                int now = w.GarrisonWanted(id, r, k);
                if (k.Recipes[r].FromLevel > w.UnlockLevel || k.Recipes[r].UnitKind < 0) { target[r] = now; continue; }
                target[r] = Math.Min(k.Recipes[r].Max, demand); demand -= target[r];
                if (target[r] != now) same = false;
            }
            return same ? null : target;
        }
        int GarrisonRoom()
        {
            int n = OurBarracks().Count(b => GarrisonTarget(b.id, b.k) != null);
            // no barracks, or each keeps what tonight asks: no room, nothing to say
            return n;
        }
        void GarrisonNeed(string need)
        {
            foreach (var (id, _, k) in OurBarracks())
            {
                if (GarrisonTarget(id, k) is not int[] target) continue;
                var said = new List<string>();
                for (int r = 0; r < target.Length; r++)
                {
                    if (k.Recipes[r].UnitKind < 0 || target[r] == sim.World.GarrisonWanted(id, r, k)) continue;
                    string u = T.Units[k.Recipes[r].UnitKind].Name;
                    var res = sim.Apply(new SetGarrisonWanted(id, u, target[r]));
                    if (res.Ok) said.Add($"{target[r]} {u}");
                }
                if (said.Count > 0) { Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s barracks {id} keeps {string.Join(", ", said)}"); return; }
            }
            Blocked(need, "every barracks keeps what tonight's raiders ask");
        }

        // ---------------------------------------------------------------- need:fish

        readonly HashSet<int> fishBelted = new HashSet<int>();

        /// <summary>The fed item of our first barracks that has one (-1 none) and that barracks.</summary>
        (int item, int barracks) FedNeed()
        {
            foreach (var (id, _, k) in OurBarracks()) if (k.FedItem >= 0) return (k.FedItem, id);
            return (-1, 0);
        }
        /// <summary>The extractor kinds that work a ground giving this item.</summary>
        IEnumerable<BuildingKind> FishersOf(int item) =>
            Enumerable.Range(0, T.Buildings.Count).Select(k => T.Buildings[k]).Where(k => k.Role == BuildingRole.Extractor && !k.Retired && !Barred(k.Name)
                && Enumerable.Range(0, St.Nodes.High).Any(n => St.Nodes.IsAlive(n) && St.Nodes.Items[n].Item == item && k.Works(St.Nodes.Items[n].Kind)));
        /// <summary>Our extractors of the fed item standing with no belt laid by this need yet.</summary>
        IEnumerable<int> FishersUnbelted(int item)
        {
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising || fishBelted.Contains(b.Id) || T.Buildings[b.Kind].Role != BuildingRole.Extractor || b.NodeSlot < 0 || !St.Nodes.IsAlive(b.NodeSlot) || St.Nodes.Items[b.NodeSlot].Item != item) continue;
                yield return b.Id;
            }
        }
        /// <summary>A spot for a fishing machine on a ground of the fed item that the rules take now (or would once paid): its kind and place.</summary>
        (BuildingKind k, Vec2 at)? FisherSpot(int item)
        {
            foreach (var mk in FishersOf(item))
                for (int n = 0; n < St.Nodes.High; n++)
                    if (St.Nodes.IsAlive(n) && St.Nodes.Items[n].Item == item && St.Nodes.Items[n].Remaining >= 1 && mk.Works(St.Nodes.Items[n].Kind))
                        foreach (var p in MineHeads(n, mk)) return (mk, p);
            return null;
        }
        int FishRoom()
        {
            var (item, bar) = FedNeed();
            if (item < 0) return 0;   // no barracks that fish feeds: no room, nothing to say
            if (FishersUnbelted(item).Any()) return 1;
            if (FisherSpot(item) is not (BuildingKind k, Vec2 p)) { Blocked("need:fish", $"no {T.Items[item]} ground a machine the stage allows can work"); return 0; }
            var c = sim.Check(new PlaceBuilding(k.Name, p, 0));
            if (!c.Ok && c.Reason != Reasons.WalkToBuild) { Blocked("need:fish", c.Reason ?? "refused"); return 0; }
            return 1;
        }
        void FishNeed(string need)
        {
            var (item, bar) = FedNeed();
            if (item < 0) { Blocked(need, "no barracks that fish feeds stands"); return; }
            foreach (int f in FishersUnbelted(item))
            {
                var way = sim.RouteBelt(f, bar);
                if (!way.Ok) { Blocked(need, "no belt from the fishing machine to the barracks: " + way.Reason); continue; }
                var r = sim.Apply(new PlaceBelt(new List<Vec2>(way.Points)));
                if (!r.Ok) { Blocked(need, "the fish belt: " + r.Reason); continue; }
                fishBelted.Add(f);
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a {T.Items[item]} belt of {way.Points.Count} corners from the machine to barracks {bar}");
                return;
            }
            if (FisherSpot(item) is not (BuildingKind k, Vec2 p)) { Blocked(need, $"no {T.Items[item]} ground a machine the stage allows can work"); return; }
            var placed = sim.Apply(new PlaceBuilding(k.Name, p, 0));
            if (!placed.Ok) { Blocked(need, placed.Reason ?? "refused"); return; }
            string key = need + "#" + extras.Count;
            extras.Add((key, k.Name, p));
            if (placed.Reason != Reasons.WalkToBuild && placed.Id != 0) ids[key] = placed.Id;
            Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a {Words(k.Name)} at ({p.x:0.#},{p.y:0.#}) on the {T.Items[item]} ground");
        }

        // ---------------------------------------------------------------- hero:fish

        /// <summary>The nearest ground of the fed item the hero may take from by hand (no building on it), 0 none.</summary>
        int NearestFishGround(int item)
        {
            int best = 0; float bd = float.MaxValue; var h = St.Hero.Pos;
            for (int n = 0; n < St.Nodes.High; n++)
            {
                if (!St.Nodes.IsAlive(n)) continue;
                var node = St.Nodes.Items[n];
                if (node.Item != item || node.Remaining < 1 || node.OccupiedBy != 0 && sim.World.Buildings.TryResolve(node.OccupiedBy, out _)) continue;
                float d = Vec2.Dist(h, node.Pos);
                if (d < bd) { bd = d; best = node.Id; }
            }
            return best;
        }
        int FishInHands(int item) { var h = St.Hero; int n = 0; for (int i = 0; i < h.StackItems.Length; i++) if (h.StackItems[i] == item) n += h.StackCounts[i]; return n; }
        /// <summary>hero:fish can act: a standing barracks that fish feeds, and fish in his hands or a ground to take it from.</summary>
        bool CanFish()
        {
            var (item, bar) = FedNeed();
            return item >= 0 && St.Buildings.TryResolve(bar, out int s) && !St.Buildings.Items[s].Rising && (FishInHands(item) > 0 || NearestFishGround(item) != 0);
        }
        /// <summary>hero:fish: fish by hand until his hands are full (or the ground is out), then into the barracks.</summary>
        void HeroFish()
        {
            var (item, bar) = FedNeed(); var h = St.Hero;
            int have = FishInHands(item);
            bool full = h.StackCounts.Where((c, i) => h.StackItems[i] == item).Sum() >= sim.Content.Hero.StackMax;
            int ground = NearestFishGround(item);
            if (have > 0 && (full || ground == 0)) { if (sim.Apply(new HeroUnload(bar)).Ok) Did("hero:fish", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero brings {have} {T.Items[item]} to barracks {bar}"); return; }
            if (ground != 0 && sim.Apply(new HeroGather(ground)).Ok) Did("hero:fish", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero fishes");
        }
    }
}
