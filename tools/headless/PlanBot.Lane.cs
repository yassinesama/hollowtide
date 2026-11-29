#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The tower lane (design, 24 Nov: "a chain that ends at towers"): from a tile a maker's goods leave by, a belt to a straight lane with towers shoulder to shoulder
    /// along both sides, each taking from the belt beside it, the lane's last tile a junction that touches its last tower only (PlanOutlet's end), and free tiles straight on for the outlet.
    /// PlanTowerLane only reads: the same game state gives the same plan. LayNext on its Try lays exactly it. Fight says which towers and what they must reach, the
    /// chain (bots) says from where, which goods and how many a minute.
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class TowerLanePlan
        {
            /// <summary>What to lay with LayNext, in order; null when no tower can be placed (Why, Has, Needs).</summary>
            public LayoutTry? Try; public readonly List<Vec2> Places = new List<Vec2>(); public readonly List<string> Pieces = new List<string>();
            /// <summary>Price per item, all included.</summary>
            public Dictionary<int, float> Price = new Dictionary<int, float>();
            /// <summary>How many of the count asked stand in this plan.</summary>
            public int Count;
            /// <summary>Why not (all of) them: locked (the fire's level, or the stage), no_ground, no_way, gives_too_little, not_enough_&lt;item&gt;, not_enough_time; the number there is and the number it takes.</summary>
            public string Why = ""; public float Has, Needs;
            /// <summary>Items a minute: what comes down the lane, what its towers shoot, what is left past them (arithmetic, not a measure).</summary>
            public float Gives, TowersUse, LeavesFire;
            /// <summary>Seconds until each tower can shoot, an estimate: laying and rising, and its goods' way down the belt; not what the towers before it drink.</summary>
            public readonly List<float> FirstShot = new List<float>();
        }

        /// <summary>Items a minute a tower row shoots of this item.</summary>
        public static float UsesOf(BuildingKind k, int item) => Takes(k, item) ? 60f * k.FeedByItem![item]!.ShotsPerSecond / Math.Max(1, k.FeedByItem[item]!.ShotsPerItem) : 0;

        /// <summary>The tiles kept free straight on from the lane's end, where the outlet starts (PlanOutlet goes up to so many straight on).</summary>
        const int OutletTiles = 3;
        /// <summary>The longest belt from the maker to the lane, tiles.</summary>
        const int MaxLaneWay = 60;
        (int tick, string ask, TowerLanePlan plan)? laneKept;
        /// <summary>
        /// The lane for so many towers of a kind. from, along: the tile the goods leave by, a maker's own edge tile or a belt's last tile, not laid itself, and the way they run (one tile long); item, perMinute: the goods; points:
        /// the places to reach, a tower place is good when one of them is in its reach and sight and not nearer than its row's minRange; secondsLeft: to the night (no
        /// limit when negative); keep: what must stay in the pile.
        /// </summary>
        public TowerLanePlan PlanTowerLane(int kind, int count, Vec2 from, Vec2 along, int item, float perMinute, IReadOnlyList<Vec2> points, float secondsLeft = -1, IReadOnlyDictionary<int, int>? keep = null, string owner = "lane", IReadOnlyCollection<int>? touch = null)
        {
            string ask = $"{kind}|{count}|{from.x},{from.y}|{along.x},{along.y}|{item}|{perMinute}|{secondsLeft}|{owner}|{(touch == null ? "" : string.Join(",", touch))}|" + string.Join(";", points.Select(p => $"{p.x},{p.y}")) + "|" + (keep == null ? "" : string.Join(";", keep.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}")));
            if (laneKept is var (at, was, plan) && at == sim.TickCount && was == ask) return plan;
            var made = MakeLane(kind, count, from, along, item, perMinute, points, secondsLeft, keep, owner, touch);
            laneKept = (sim.TickCount, ask, made);
            return made;
        }

        TowerLanePlan MakeLane(int kind, int count, Vec2 from, Vec2 along, int item, float perMinute, IReadOnlyList<Vec2> points, float secondsLeft, IReadOnlyDictionary<int, int>? keep, string owner, IReadOnlyCollection<int>? touch)
        {
            var p = new TowerLanePlan { Gives = perMinute }; var k = T.Buildings[kind]; float use = UsesOf(k, item);
            if (use <= 0) { p.Why = "gives_too_little"; p.Has = 0; p.Needs = 1; return p; }   // it does not shoot this
            if (St.Hearthfire.Level < k.Level || Barred(k.Name)) { p.Why = "locked"; p.Has = St.Hearthfire.Level; p.Needs = k.Level; return p; }
            int fed = (int)Math.Floor(perMinute / use + 0.001f);
            // what the pile pays after what must stay: the towers, their belt comes on top below
            int paid = count;
            for (int i = 0; i < k.Cost.Items.Length; i++)
                if (k.Cost.Counts[i] > 0) paid = Math.Min(paid, (int)Math.Floor((St.PileByItem[k.Cost.Items[i]] - Keep(k.Cost.Items[i])) / k.Cost.Counts[i]));
            int want = Math.Min(count, Math.Min(fed, Math.Max(0, paid)));
            if (want < 1)
            {
                if (fed < 1) { p.Why = "gives_too_little"; p.Has = perMinute; p.Needs = use; return p; }
                int short1 = Enumerable.Range(0, k.Cost.Items.Length).First(i => St.PileByItem[k.Cost.Items[i]] - Keep(k.Cost.Items[i]) < k.Cost.Counts[i]);
                return Lacks(k.Cost.Items[short1], k.Cost.Counts[short1]);
            }
            string why = "no_ground"; float has = 0, needs = 1; var scan = new LaneScan();
            for (int n = want; n >= 1; n--)
            {
                var t = BestLane(kind, n, from, along, points, owner, scan, out bool ground, touch);
                if (t == null) { if (ground) { why = "no_way"; has = 0; needs = n; } else if (n == want) { has = 0; needs = n; } continue; }
                float time = LaneSeconds(t, k);
                string? lack = null; float there = 0, takes = 0;
                foreach (var (i, c) in t.Price) if (St.PileByItem[i] - Keep(i) < c) { lack = T.Items[i].ToString(); there = St.PileByItem[i] - Keep(i); takes = c; }
                if (lack != null) { why = "not_enough_" + lack; has = there; needs = takes; continue; }
                if (secondsLeft >= 0 && time > secondsLeft) { why = "not_enough_time"; has = secondsLeft; needs = time; continue; }
                p.Try = t; p.Count = n; p.Price = new Dictionary<int, float>(t.Price); p.TowersUse = n * use; p.LeavesFire = Math.Max(0, perMinute - n * use);
                foreach (var x in t.Pieces) { if (x.What != PieceWhat.Keep) p.Pieces.Add(x.ToString()); if (x.What == PieceWhat.Building && x.Kind == k.Name) { p.Places.Add(x.At); p.FirstShot.Add(time); } }
                if (n < count)
                {
                    p.Why = fed < count && n == fed ? "gives_too_little" : paid < count && n == paid ? "not_enough_" + T.Items[k.Cost.Items[0]] : why;
                    p.Has = fed < count && n == fed ? perMinute : paid < count && n == paid ? n : has; p.Needs = fed < count && n == fed ? count * use : paid < count && n == paid ? count : needs;
                }
                return p;
            }
            p.Why = why; p.Has = has; p.Needs = needs;
            return p;

            int Keep(int i) => keep != null && keep.TryGetValue(i, out int v) ? v : 0;
            TowerLanePlan Lacks(int i, float takes) { p.Why = "not_enough_" + T.Items[i]; p.Has = St.PileByItem[i] - Keep(i); p.Needs = takes; return p; }
        }

        /// <summary>Seconds until the lane's towers can shoot: the longest to rise, and the goods' way down its belt at the belt's speed.</summary>
        float LaneSeconds(LayoutTry t, BuildingKind k) => k.BuildSeconds + t.BeltTiles / Math.Max(0.1f, T.Belt.Speed);

        /// <summary>What one plan has asked of the ground already, kept through its counts and ways.</summary>
        sealed class LaneScan
        {
            public readonly Dictionary<(int, int), bool> Good = new Dictionary<(int, int), bool>(); public readonly Dictionary<int, bool> Free = new Dictionary<int, bool>(), Known = new Dictionary<int, bool>();
            /// <summary>Tiles a belt from the start can reach at all, and in how many tiles (no bends counted).</summary>
            public Dictionary<int, int>? Steps;
        }
        /// <summary>The lane of exactly n towers with the shortest belt, every place good; ground: some ground was found, only no way to it.</summary>
        LayoutTry? BestLane(int kind, int n, Vec2 from, Vec2 along, IReadOnlyList<Vec2> points, string owner, LaneScan scan, out bool ground, IReadOnlyCollection<int>? touch = null)
        {
            ground = false;
            var w = sim.World; var grid = w.Grid; var k = T.Buildings[kind]; int size = (int)Math.Round(k.Size), rows = (n + 1) / 2, tiles = rows * size + 1;
            int reach = (int)Math.Ceiling(k.Range) + tiles; var good = scan.Good; var blockers = new List<Blocker>(); var free = scan.Free; var known = scan.Known;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            bool Good(Vec2 at)
            {
                var key = ((int)Math.Round(at.x * 2), (int)Math.Round(at.y * 2));
                if (good.TryGetValue(key, out bool g)) return g;
                return good[key] = Asked(at);
            }
            // the cheap questions first and the rules' own full check last, in TryLayout, on the few that are left
            bool Asked(Vec2 at)
            {
                if (!grid.InMap(at)) return false;
                var probe = new Building { Kind = kind, Pos = at }; float r = w.TowerReach(probe), far = w.HighestReach(probe, r);
                if (!points.Any(q => { float d = Vec2.Dist(q, at); return d >= k.MinRange && d <= far; })) return false;
                int level = grid.level[grid.CellOf(at)];
                for (float dx = -k.Size / 2 + 0.5f; dx < k.Size / 2; dx++)
                    for (float dy = -k.Size / 2 + 0.5f; dy < k.Size / 2; dy++)
                    {
                        var v = at + new Vec2(dx, dy); if (!Free(v)) return false;
                        int c = grid.CellOf(v); if (grid.ramp[c] || grid.level[c] != level) return false;
                    }
                if (road.Any(q => Vec2.Dist(q, at) < 3 + k.Size / 2)) return false;   // never beside the monsters' road (the tower spots' own rule)
                return points.Any(q => { float d = Vec2.Dist(q, at); return d >= k.MinRange && d <= w.ReachAt(probe, r, q) && w.InSightAt(probe, q); });
            }
            bool Free(Vec2 at)
            {
                if (!grid.InMap(at)) return false;
                int c = grid.CellOf(at);
                if (free.TryGetValue(c, out bool f)) return f;
                if (!w.TileEmpty(c) || reservedBy.TryGetValue(c, out var o) && o != owner) return free[c] = false;
                blockers.Clear(); w.LineBlockers(grid.CellCentre(c), grid.CellCentre(c), false, 0, 0, blockers);
                return free[c] = blockers.All(b => b.Kind == "tree" && MayFell(b.At));
            }
            if (scan.Steps == null)
            {
                scan.Steps = new Dictionary<int, int>(); int a = grid.CellOf(from); scan.Steps[a] = 0; var queue = new Queue<int>(); queue.Enqueue(a);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(); if (scan.Steps[c] >= MaxLaneWay) continue;
                    for (int side = 0; side < 4; side++)
                    {
                        int m = w.Neighbour(c, side);
                        if (m < 0 || scan.Steps.ContainsKey(m) || !w.TileEmpty(m) || reservedBy.TryGetValue(m, out var o) && o != owner || grid.CliffBetween(c, m) || grid.WallBetween(c, m) != 0) continue;
                        if (!known.TryGetValue(m, out bool clear)) { blockers.Clear(); w.LineBlockers(grid.CellCentre(m), grid.CellCentre(m), false, 0, 0, blockers); known[m] = clear = blockers.Count == 0; }
                        if (!clear) continue;
                        scan.Steps[m] = scan.Steps[c] + 1; queue.Enqueue(m);
                    }
                }
            }
            var heads = new SortedDictionary<(float, float, float, int), (Vec2 head, int quarter, int flip)>();
            var layouts = new Dictionary<int, List<LayoutPiece>>();
            foreach (var q in points)
                for (int x = -reach; x <= reach; x++)
                    for (int y = -reach; y <= reach; y++)
                    {
                        var head = grid.CellCentre(grid.CellOf(q + new Vec2(x, y)));
                        for (int quarter = 0; quarter < 4; quarter++)
                        {
                            Vec2 Put(Vec2 v) { for (int i = 0; i < quarter; i++) v = new Vec2(-v.y, v.x); return head + v; }
                            // a belt from the start reaches the lane's second tile (no bends counted): nearest by that way first
                            if (!grid.InMap(Put(new Vec2(1, 0))) || !scan.Steps.TryGetValue(grid.CellOf(Put(new Vec2(1, 0))), out int steps)) continue;
                            bool ok = true;
                            for (int i = 0; i < tiles + OutletTiles && ok; i++) ok = Free(Put(new Vec2(i, 0)));   // straight on, for the outlet
                            if (!ok) continue;
                            // either side may be the one that stands a tile on (and holds the odd tower)
                            for (int flip = 0; flip < 2; flip++)
                                if (LanePlaces(n, size, flip).All(v => Good(Put(v)))) heads[(steps, head.x, head.y, quarter * 2 + flip)] = (head, quarter, flip);
                        }
                    }
            ground = heads.Count > 0;
            LayoutTry? best = null; int tried = 0;
            foreach (var ((steps, _, _, _), (head, quarter, flip)) in heads)
            {
                if (best != null && steps + tiles - 3 > best.BeltTiles || ++tried > 20) break;   // none further off has a shorter belt
                Vec2 Put(Vec2 v) { for (int i = 0; i < quarter; i++) v = new Vec2(-v.y, v.x); return head + v; }
                var dir = Put(new Vec2(1, 0)) - head; var avoid = new HashSet<int>();
                foreach (var v in LanePlaces(n, size, flip)) for (float dx = -k.Size / 2 + 0.5f; dx < k.Size / 2; dx++) for (float dy = -k.Size / 2 + 0.5f; dy < k.Size / 2; dy++) avoid.Add(grid.CellOf(Put(v) + new Vec2(dx, dy)));
                for (int i = 1; i < tiles + OutletTiles; i++) avoid.Add(grid.CellOf(Put(new Vec2(i, 0))));
                // the way goes on to the lane's second tile, so its last run goes straight into the lane and is one leg with it
                for (int i = 0; i < 2; i++) avoid.Remove(grid.CellOf(Put(new Vec2(i, 0))));
                if (touch != null) avoid.UnionWith(touch);   // FTT-504: never along the source mine's sides, only out of its way out
                var way = BeltWay(from, Put(new Vec2(1, 0)), avoid, MaxLaneWay, owner, along, 2, known, 3); if (way == null || way.Count < 2) continue;
                if (Vec2.Dist((way[^1] - way[^2]) * (1 / Vec2.Dist(way[^1], way[^2])), dir) > 0.1f) continue;
                var corners = way.Take(way.Count - 1).ToList();
                corners.Add(Put(new Vec2(tiles - 2, 0)));
                var legs = LegsOf(corners); if (legs == null || legs.Count == 0) continue;
                var layout = new List<LayoutPiece>(legs);
                layout.Add(LayoutPiece.Building(CommandLog.Junction, Put(new Vec2(tiles - 1, 0))));
                foreach (var v in LanePlaces(n, size, flip)) layout.Add(LayoutPiece.Building(k.Name, Put(v)));
                for (int i = tiles; i < tiles + OutletTiles; i++) layout.Add(LayoutPiece.Keep(Put(new Vec2(i, 0))));
                var t = TryLayout(layout, new Vec2(0, 0), 0, false, owner);
                if (t.Ok && (best == null || t.BeltTiles < best.BeltTiles)) best = t;
            }
            return best;
        }
        /// <summary>
        /// The centres of n towers along a lane, from its head on, in pairs across it. One side stands a tile on, so the lane's last tile touches one tower only: the
        /// outlet's junction gives to a tower and to the outlet, never to two towers.
        /// </summary>
        static IEnumerable<Vec2> LanePlaces(int n, int size, int flip)
        {
            for (int i = 0; i < n; i++)
            {
                int row = i / 2, on = i % 2 == 0 ? 1 : 0;
                yield return new Vec2(row * size + (size - 1) / 2f + on, (on == 1 ? 1 : -1) * (flip == 0 ? 1 : -1) * (size + 1) / 2f);
            }
        }
    }
}
