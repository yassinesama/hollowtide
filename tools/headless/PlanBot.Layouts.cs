#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 24 Nov (his "script that actually draw them exactly as they should ... step by step instead of ... let the automatic thing do"): the
    /// planner core. A layout is a list of relative pieces in the order they are laid, its head at the origin, drawn running east: straight
    /// legs of belt, buildings with a rotation, tiles kept free. It is turned and mirrored, every piece is checked with the rules' own
    /// answer before the first is laid, its ground is reserved, and it is laid one piece a call as the pile pays. A belt is always a straight
    /// PlaceBelt, never one the game routes. Nothing here decides what to build: the needs' scripts call it.
    /// </summary>
    public sealed partial class PlanBot
    {
        public enum PieceWhat { Belt, Building, Keep }

        /// <summary>One piece: a straight leg of belt from At to To (one tile when they are the same), a building of a kind with a rotation, or a tile kept free.</summary>
        public readonly struct LayoutPiece
        {
            public readonly PieceWhat What; public readonly Vec2 At, To; public readonly string Kind; public readonly int Rotation;
            LayoutPiece(PieceWhat what, Vec2 at, Vec2 to, string kind, int rotation) { What = what; At = at; To = to; Kind = kind; Rotation = rotation; }
            public static LayoutPiece Belt(Vec2 from, Vec2 to) => new LayoutPiece(PieceWhat.Belt, from, to, "belt", 0);
            public static LayoutPiece Building(string kind, Vec2 at, int rotation = 0) => new LayoutPiece(PieceWhat.Building, at, at, kind, rotation);
            public static LayoutPiece Keep(Vec2 at) => new LayoutPiece(PieceWhat.Keep, at, at, "", 0);
            /// <summary>This piece turned a quarter to the left so many times (mirrored across its run first), then moved to the head.</summary>
            public LayoutPiece Placed(Vec2 head, int quarter, bool mirrored)
            {
                Vec2 Put(Vec2 p) { if (mirrored) p = new Vec2(p.x, -p.y); for (int i = 0; i < (quarter & 3); i++) p = new Vec2(-p.y, p.x); return head + p; }
                // rotation 0 faces south, 90 west, 180 north, 270 east: a quarter to the left is 90 less, the mirror swaps north and south
                int r = mirrored && Rotation % 180 == 0 ? 180 - Rotation : Rotation;
                return new LayoutPiece(What, Put(At), Put(To), Kind, ((r - 90 * quarter) % 360 + 360) % 360);
            }
            public override string ToString() => What == PieceWhat.Building ? $"{Kind} at ({At.x:0.#},{At.y:0.#})" : What == PieceWhat.Belt ? $"belt ({At.x:0.#},{At.y:0.#}) to ({To.x:0.#},{To.y:0.#})" : $"free tile ({At.x:0.#},{At.y:0.#})";
        }

        /// <summary>A layout tried on the ground: its pieces where they would lie, everything that refuses them, what it costs. Nothing is laid by trying.</summary>
        public sealed class LayoutTry
        {
            public readonly List<LayoutPiece> Pieces = new List<LayoutPiece>();
            public readonly List<(LayoutPiece piece, string why)> Refused = new List<(LayoutPiece, string)>();
            /// <summary>The trees that stand in its way and may come down (node ids).</summary>
            public readonly List<int> Trees = new List<int>();
            /// <summary>What it costs, by item, and how many tiles of belt it lays.</summary>
            public readonly Dictionary<int, float> Price = new Dictionary<int, float>(); public int BeltTiles;
            public readonly HashSet<int> Cells = new HashSet<int>();
            /// <summary>Its buildings wait for its own belts while it is laid: the stuck cure leaves them alone (set by the plan that asks it).</summary>
            public bool OwnBelts;
            /// <summary>The next piece to lay.</summary>
            public int Next;
            public bool Ok => Refused.Count == 0;
        }
        const string Backwards = "the rules would lay it the other way round", Bent = "the rules would bend its end into what stands beside it";
        /// <summary>What the rules would make of a leg other than the leg drawn (their answer is Ok all the same): laid backwards, or its end bent into a taker beside it. Null when neither; on into a taker straight ahead is right.</summary>
        static string? LegWrong(LayoutPiece p, Result chk)
        {
            if (p.What != PieceWhat.Belt || !chk.Ok) return null;
            if (chk.Reversed) return Backwards;
            float len = Vec2.Dist(p.At, p.To);
            if (chk.Points == null || chk.Points.Count == 0 || len < 0.5f) return null;
            var last = chk.Points[^1];
            return Vec2.Dist(last, p.To) < 0.1f || Vec2.Dist(last, p.To + (p.To - p.At) * (1 / len)) < 0.1f ? null : Bent;
        }
        public enum LayoutStep { Laid, Waiting, Done, Refused }

        /// <summary>The tiles a piece holds.</summary>
        List<int> CellsOf(LayoutPiece p)
        {
            var grid = sim.World.Grid; var list = new List<int>();
            if (p.What == PieceWhat.Building)
            {
                return FootCells(T.FindBuilding(p.Kind), p.At, p.Rotation);   // FTT-389: its width and depth, turned
            }
            int n = (int)Math.Round(Vec2.Dist(p.At, p.To));
            for (int i = 0; i <= n; i++) { var q = n == 0 ? p.At : p.At + (p.To - p.At) * (i / (float)n); list.Add(grid.InMap(q) ? grid.CellOf(q) : -1); }
            return list;
        }

        /// <summary>The layout at this head, turned and mirrored: every piece checked against the rules, the other pieces and the ground others reserved. Lays nothing.</summary>
        public LayoutTry TryLayout(IReadOnlyList<LayoutPiece> layout, Vec2 head, int quarter, bool mirrored, string owner = "")
        {
            var t = new LayoutTry(); var w = sim.World; var grid = w.Grid; var blockers = new List<Blocker>();
            var taken = new HashSet<int>();
            foreach (var rel in layout)
            {
                var p = rel.Placed(head, quarter, mirrored); t.Pieces.Add(p);
                int k = p.What == PieceWhat.Building ? T.FindBuilding(p.Kind) : -1;
                if (p.What == PieceWhat.Building && k < 0) { t.Refused.Add((p, "no such building")); continue; }
                if (p.What == PieceWhat.Building && Barred(p.Kind)) { t.Refused.Add((p, "barred")); continue; }
                if (p.What == PieceWhat.Belt && Math.Abs(p.At.x - p.To.x) > 0.1f && Math.Abs(p.At.y - p.To.y) > 0.1f) { t.Refused.Add((p, "a leg is straight")); continue; }
                var cells = CellsOf(p);
                if (cells.Contains(-1)) { t.Refused.Add((p, "map_edge")); continue; }
                if (cells.Any(c => taken.Contains(c))) { t.Refused.Add((p, "on another piece of the layout")); continue; }
                taken.UnionWith(cells); t.Cells.UnionWith(cells);
                if (cells.FirstOrDefault(c => reservedBy.TryGetValue(c, out var o) && o != owner, -1) is int held && held >= 0) { t.Refused.Add((p, $"reserved by {reservedBy[held]}")); continue; }
                // what stands there: everything, with its place
                blockers.Clear();
                if (p.What == PieceWhat.Building) blockers.AddRange(sim.PlacementBlockers(k, p.At, p.Rotation));   // FTT-389: turned, its own width and depth
                else
                {
                    w.LineBlockers(p.At, p.To, false, 0, 0, blockers);
                    foreach (int c in cells) if (w.BeltOn(c) >= 0 && !blockers.Any(b => b.Kind == "belt")) blockers.Add(new Blocker { Kind = "belt", Id = w.BeltPieces.items[w.BeltOn(c)].Id, At = grid.CellCentre(c) });
                }
                blockers.RemoveAll(b => b.Kind == "far");   // the hero walks to it
                var trees = blockers.Where(b => b.Kind == "tree" && MayFell(b.At)).ToList();
                foreach (var b in trees) if (!t.Trees.Contains(b.Id)) t.Trees.Add(b.Id);
                blockers.RemoveAll(b => trees.Any(x => x.Id == b.Id));
                if (blockers.Count > 0) { t.Refused.Add((p, string.Join(" and ", blockers))); continue; }
                if (p.What == PieceWhat.Keep) continue;
                // the rules' own answer on clear ground; behind a tree that will be felled it can only be asked once it is down (LayNext asks it again)
                if (trees.Count == 0)
                {
                    var chk = sim.Check(OrderOf(p));
                    if (!chk.Ok && chk.Reason != Reasons.WalkToBuild && !(chk.Reason ?? "").StartsWith("not_enough")) { t.Refused.Add((p, chk.Reason ?? "refused")); continue; }
                    if (LegWrong(p, chk) is string wrong) { t.Refused.Add((p, wrong)); continue; }
                }
                var cost = p.What == PieceWhat.Building ? T.Buildings[k].Cost : T.Belt.CostPerTile; int times = p.What == PieceWhat.Belt ? cells.Count : 1;
                for (int i = 0; i < cost.Items.Length; i++) t.Price[cost.Items[i]] = t.Price.GetValueOrDefault(cost.Items[i]) + cost.Counts[i] * times;
                if (p.What == PieceWhat.Belt) t.BeltTiles += cells.Count;
            }
            if (t.Ok && PlanTurnsLeg(t) is (LayoutPiece leg, LayoutPiece by)) t.Refused.Add((leg, $"{Backwards} once the {Words(by.Kind)} at ({by.At.x:0.#},{by.At.y:0.#}) stands beside it"));
            return t;
        }
        /// <summary>
        /// 27 Nov (FTT-336, the abbey after FTT-285): the rules' answer on a leg is asked on today's ground, before the layout's own buildings stand,
        /// but the rules read the buildings beside a belt's two end tiles when it is laid (World.EndSays). The iron chain's coal belt began beside its own
        /// forge's side and was laid the other way round once the forge stood. A leg whose first tile touches one of the layout's makers (a refiner,
        /// which takes on its sides and gives only out of one) not yet standing, other than the one straight behind it, is refused. Only makers: a
        /// tower beside a leg's first tile is how tower lines start and the rules keep those as drawn (the layout tests). A gatherer (a mine, a camp)
        /// not yet standing counts too, and beside a leg's last tile as well (FTT-504).
        /// </summary>
        (LayoutPiece leg, LayoutPiece by)? PlanTurnsLeg(LayoutTry t)
        {
            var grid = sim.World.Grid;
            var planned = t.Pieces.Where(p => p.What == PieceWhat.Building && T.FindBuilding(p.Kind) is int k && k >= 0 && T.Buildings[k].Role is BuildingRole.Refiner or BuildingRole.Extractor && !StandsAt(p))
                .Select(p => (p, cells: new HashSet<int>(CellsOf(p)), gives: T.Buildings[T.FindBuilding(p.Kind)].Role == BuildingRole.Extractor)).ToList();
            if (planned.Count == 0) return null;
            foreach (var leg in t.Pieces.Where(p => p.What == PieceWhat.Belt))
            {
                float len = Vec2.Dist(leg.At, leg.To); if (len < 0.5f) continue;
                var behind = leg.At - (leg.To - leg.At) * (1 / len);
                int own = grid.CellOf(leg.At), line = grid.InMap(behind) ? grid.CellOf(behind) : -1, end = grid.CellOf(leg.To);
                for (int s = 0; s < 4; s++)
                {
                    int n = sim.World.Neighbour(own, s), m = sim.World.Neighbour(end, s);
                    foreach (var (b, cells, gives) in planned)
                    {
                        if (n >= 0 && cells.Contains(n) && !cells.Contains(line)) return (leg, b);
                        // FTT-504: a mine gives into a leg whose END touches it too, and the rules lay that leg from the mine (a catapult lane folded back under its mine beside its rock)
                        if (gives && m >= 0 && cells.Contains(m)) return (leg, b);
                    }
                }
            }
            return null;
        }
        /// <summary>The order that lays a piece: a straight PlaceBelt (a single tile by PlaceBeltPiece has no way of its own, so a leg is two tiles or more), or PlaceBuilding.</summary>
        static Command OrderOf(LayoutPiece p) => p.What == PieceWhat.Building ? (Command)new PlaceBuilding(p.Kind, p.At, p.Rotation) : new PlaceBelt(new List<Vec2> { p.At, p.To });

        /// <summary>
        /// What the belt leg hands its goods to when it is laid, read from the ground: the building or belt on the tile after its last one, along
        /// its way (building id, 0 for none). A leg ends on the tile BESIDE its taker; the try checks the ground it lies on, not that it has one.
        /// </summary>
        public int TakerAfter(LayoutPiece leg)
        {
            var w = sim.World; var d = leg.To - leg.At; float len = Vec2.Dist(leg.At, leg.To);
            if (leg.What != PieceWhat.Belt || len < 0.5f) return 0;
            var q = leg.To + d * (1 / len);
            if (!w.Grid.InMap(q)) return 0;
            int c = w.Grid.CellOf(q), b = w.BuildingOn(c);
            return b >= 0 ? w.Buildings.items[b].Id : w.BeltOn(c) >= 0 ? w.BeltPieces.items[w.BeltOn(c)].Id : 0;
        }

        /// <summary>The best try over these heads, every turn and mirror, by this score (the caller's); null when none is Ok.</summary>
        public LayoutTry? BestTry(IReadOnlyList<LayoutPiece> layout, IEnumerable<Vec2> heads, Func<LayoutTry, float> score, string owner = "")
        {
            LayoutTry? best = null; float top = float.MinValue;
            foreach (var h in heads)
                for (int turn = 0; turn < 8; turn++)
                {
                    var t = TryLayout(layout, h, turn & 3, turn >= 4, owner);
                    if (!t.Ok) continue;
                    float s = score(t);
                    if (s > top) { best = t; top = s; }
                }
            return best;
        }

        /// <summary>The ground each owner holds (tile to owner), so no other layout lies on it.</summary>
        readonly Dictionary<int, string> reservedBy = new Dictionary<int, string>();
        readonly Dictionary<string, LayoutTry> reservedTry = new Dictionary<string, LayoutTry>();
        public void Reserve(string owner, LayoutTry t) { foreach (int c in t.Cells) reservedBy[c] = owner; reservedTry[owner] = t; }
        public void Release(string owner) { foreach (int c in reservedBy.Where(x => x.Value == owner).Select(x => x.Key).ToList()) reservedBy.Remove(c); reservedTry.Remove(owner); }
        /// <summary>
        /// This tile belongs to a plan that asked for its own belts (OwnBelts) and whose pieces are not all laid yet: a building on it waits for them
        /// (26 Nov, FTT-201: the arrow workshop's mine stood before its belt, was taken for stuck and belted to the fire across the workshop's ground).
        /// Only the workshop asks it: the chains, unloader and outlet lose nights without the early belt to the fire (guard: 9, and 4 to 11 with a one
        /// minute limit).
        /// </summary>
        bool PlanStillLaid(Vec2 at) { var grid = sim.World.Grid; return grid.InMap(at) && reservedBy.TryGetValue(grid.CellOf(at), out var o) && reservedTry.TryGetValue(o, out var t) && t.OwnBelts && t.Next < t.Pieces.Count; }
        /// <summary>A building of this size here would stand on ground another owner reserved.</summary>
        public bool Reserved(Vec2 at, float size, string owner = "")
        {
            var grid = sim.World.Grid;
            for (float x = -size / 2 + 0.5f; x < size / 2; x++) for (float y = -size / 2 + 0.5f; y < size / 2; y++) { var q = at + new Vec2(x, y); if (grid.InMap(q) && reservedBy.TryGetValue(grid.CellOf(q), out var o) && o != owner) return true; }
            return false;
        }

        /// <summary>Every tile of this piece is reserved for this owner (a tree stands on a tile corner, so the piece is asked, not the tree).</summary>
        bool ReservedFor(LayoutPiece p, string owner) => owner != "" && CellsOf(p).All(c => reservedBy.TryGetValue(c, out var o) && o == owner);

        /// <summary>Lays the next piece, one a call, in order. Waiting: the pile does not pay it yet or a tree is coming down (why says which). Refused: the ground changed since the try.</summary>
        public LayoutStep LayNext(LayoutTry t, string concept, out string why)
        {
            why = "";
            while (t.Next < t.Pieces.Count && t.Pieces[t.Next].What == PieceWhat.Keep) t.Next++;
            if (t.Next >= t.Pieces.Count) return LayoutStep.Done;
            var p = t.Pieces[t.Next];
            var blockers = new List<Blocker>();
            if (p.What == PieceWhat.Building) blockers.AddRange(sim.PlacementBlockers(T.FindBuilding(p.Kind), p.At, p.Rotation)); else sim.World.LineBlockers(p.At, p.To, false, 0, 0, blockers);
            var cost = p.What == PieceWhat.Building ? T.Buildings[T.FindBuilding(p.Kind)].Cost : T.Belt.CostPerTile;
            // nothing is felled for a piece the pile does not pay
            if (p.What == PieceWhat.Building && sim.World.MissingReason(cost) is string lacks) { why = lacks; return LayoutStep.Waiting; }
            // one grown since the try too; a tree a camp needs is refused just below, unless it stands on ground this plan reserved before the camp
            // came (26 Nov, FTT-201: a camp the bot put up beside the arrow workshop kept the unloader's tile for good and the workshop was dropped)
            foreach (var tree in blockers.Where(b => b.Kind == "tree"))
            {
                if (!MayFell(tree.At) && !ReservedFor(p, concept)) { why = $"a camp needs the tree at ({tree.At.x:0.#},{tree.At.y:0.#}) now"; return LayoutStep.Refused; }
                var cut = sim.Apply(new Remove(tree.Id));
                if (cut.Ok) Log.Add($"[belts] day {St.Clock.Day} t={St.Clock.Tick / 20}s takes down the tree at ({tree.At.x:0.#},{tree.At.y:0.#}) for the {p}");
                else if (cut.Reason != Reasons.AlreadyComingDown) { why = $"the tree at ({tree.At.x:0.#},{tree.At.y:0.#}): {cut.Reason}"; return LayoutStep.Waiting; }
                why = $"the tree at ({tree.At.x:0.#},{tree.At.y:0.#}) is coming down"; return LayoutStep.Waiting;
            }
            // the rules lay a belt from what gives to what takes: one that would run the other way is not laid at all
            if (p.What == PieceWhat.Belt && LegWrong(p, sim.Check(OrderOf(p))) is string wrong) { why = $"{p}: {wrong}"; return LayoutStep.Refused; }
            var r = sim.Apply(OrderOf(p));
            if (!r.Ok)
            {
                why = $"{p}: {r.Reason}";
                return (r.Reason ?? "").StartsWith("not_enough") || r.Reason == Reasons.WalkToBuild ? LayoutStep.Waiting : LayoutStep.Refused;
            }
            t.Next++;
            if (p.What == PieceWhat.Building)
            {
                string key = concept + "#" + extras.Count;
                extras.Add((key, p.Kind, p.At));
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                builtByConcept++;
            }
            Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lays {p}, piece {t.Next} of {t.Pieces.Count}");
            return LayoutStep.Laid;
        }

        /// <summary>A tree may come down when every camp that reaches it keeps its 4 own trees without it (the fight session's rule).</summary>
        public bool MayFell(Vec2 tree)
        {
            int k = T.FindBuilding("lumber_camp");
            if (k < 0) return true;
            float radius = T.Buildings[k].WorkRadius; var camps = CampsKnown();
            var near = camps.Where(c => Vec2.Dist(c, tree) <= radius).ToList();
            if (near.Count == 0) return true;
            var without = SenseRules.Trees(sim, true).Where(p => Vec2.Dist(p, tree) > 0.1f).ToList();
            return near.All(c => SenseRules.GroveShare(c, without, camps.Where(o => Vec2.Dist(o, c) > 0.5f).ToList(), radius) >= SenseRules.TreesPerCamp - 0.01f);
        }

        /// <summary>
        /// A belt's corners from one tile to another over free tiles, the shortest way, at most so many tiles; null when there is none. Its first
        /// two tiles run straight away from "from" (a branch that turns on its first tile is not fed by its junction), in the way "along" (one tile
        /// long) when it goes on from a leg; "from" itself is not laid. minRun 2: every straight run is two tiles or more, so each is a leg. known: the tiles
        /// whose ground a caller has asked already, kept through the ways of one plan (the game must not change in between). firstRun 3: the first run is a leg of two
        /// tiles too when a leg stops before its corner ("from" is not of it).
        /// </summary>
        public List<Vec2>? BeltWay(Vec2 from, Vec2 to, HashSet<int>? avoid = null, int maxTiles = 40, string owner = "", Vec2? along = null, int minRun = 1, Dictionary<int, bool>? known = null, int firstRun = 2)
        {
            var w = sim.World; var grid = w.Grid; int a = grid.CellOf(from), z = grid.CellOf(to); var blockers = new List<Blocker>();
            bool Free(int c)
            {
                if (c < 0 || !w.TileEmpty(c) || (avoid != null && avoid.Contains(c)) || (reservedBy.TryGetValue(c, out var o) && o != owner)) return false;
                if (known != null && known.TryGetValue(c, out bool clear)) return clear;
                blockers.Clear(); w.LineBlockers(grid.CellCentre(c), grid.CellCentre(c), false, 0, 0, blockers);
                if (known != null) known[c] = blockers.Count == 0;
                return blockers.Count == 0;
            }
            bool Step(int c, int n) => Free(n) && !grid.CliffBetween(c, n) && grid.WallBetween(c, n) == 0;
            if (minRun > 1) return RunsWay(w, a, z, along, minRun, maxTiles, Step, firstRun);
            var back = new Dictionary<int, int> { [a] = -1 }; var depth = new Dictionary<int, int> { [a] = 0 }; var queue = new Queue<int>();
            for (int side = 0; side < 4; side++)
            {
                if (along is Vec2 go && Vec2.Dist(grid.CellCentre(a) + go, w.Neighbour(a, side) is int nb && nb >= 0 ? grid.CellCentre(nb) : new Vec2(-9999, -9999)) > 0.1f) continue;
                int one = w.Neighbour(a, side); if (one < 0 || !Step(a, one)) continue;
                int two = w.Neighbour(one, side); if (two < 0 || !Step(one, two) || back.ContainsKey(two)) continue;
                back[one] = a; depth[one] = 1; back[two] = one; depth[two] = 2; queue.Enqueue(two);
            }
            while (queue.Count > 0 && !back.ContainsKey(z))
            {
                int c = queue.Dequeue();
                if (depth[c] >= maxTiles) continue;
                for (int side = 0; side < 4; side++)
                {
                    int n = w.Neighbour(c, side);
                    if (n < 0 || back.ContainsKey(n) || w.TouchesJunction(n) || !Step(c, n)) continue;
                    back[n] = c; depth[n] = depth[c] + 1; queue.Enqueue(n);
                }
            }
            if (!back.ContainsKey(z) || z == a) return null;
            var tiles = new List<Vec2>(); for (int c = z; c != a; c = back[c]) tiles.Add(grid.CellCentre(c));
            tiles.Reverse();
            return Corners(tiles);
        }
        static List<Vec2> Corners(List<Vec2> tiles)
        {
            var corners = new List<Vec2>();
            for (int i = 0; i < tiles.Count; i++)
                if (i == 0 || i == tiles.Count - 1 || Vec2.Dist(tiles[i] - tiles[i - 1], tiles[i + 1] - tiles[i]) > 0.1f) corners.Add(tiles[i]);
            return corners;
        }
        /// <summary>
        /// The shortest way whose every straight run is so many tiles or more, so each run is laid as a leg (bots: a jog of one tile refused every way to
        /// the fire): searched by tile, way and how long the run is already; never over a tile of itself.
        /// </summary>
        static List<Vec2>? RunsWay(World w, int a, int z, Vec2? along, int minRun, int maxTiles, Func<int, int, bool> step, int firstRun)
        {
            var grid = w.Grid;
            var seen = new HashSet<(int cell, int side, int run)>(); var nodes = new List<(int cell, int side, int run, int from, int depth)>(); var queue = new Queue<int>();
            bool OnWay(int node, int cell) { for (int i = node; i >= 0; i = nodes[i].from) if (nodes[i].cell == cell) return true; return cell == a; }
            void Add(int cell, int side, int run, int from, int depth) { if (seen.Add((cell, side, run))) { nodes.Add((cell, side, run, from, depth)); queue.Enqueue(nodes.Count - 1); } }
            for (int side = 0; side < 4; side++)
            {
                int n = w.Neighbour(a, side);
                if (n < 0 || !step(a, n) || along is Vec2 go && Vec2.Dist(grid.CellCentre(a) + go, grid.CellCentre(n)) > 0.1f) continue;
                Add(n, side, 1, -1, 1);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(); var (c, dir, run, _, depth) = nodes[i];
                // the first run is two tiles at least whatever is asked (a branch that turns on its first tile is not fed)
                if (c == z && run >= minRun)
                {
                    var tiles = new List<Vec2>(); for (int k = i; k >= 0; k = nodes[k].from) tiles.Add(grid.CellCentre(nodes[k].cell));
                    tiles.Reverse(); return Corners(tiles);
                }
                if (depth >= maxTiles || c == z) continue;
                for (int side = 0; side < 4; side++)
                {
                    if (side == World.Opposite(dir) || side != dir && run < (depth == run ? Math.Max(firstRun, minRun) : Math.Max(2, minRun))) continue;   // depth equals run: still the first run
                    int n = w.Neighbour(c, side);
                    if (n < 0 || depth >= 2 && w.TouchesJunction(n) || !step(c, n) || OnWay(i, n)) continue;
                    Add(n, side, side == dir ? Math.Min(run + 1, Math.Max(firstRun, minRun)) : 1, i, depth + 1);
                }
            }
            return null;
        }
    }
}
