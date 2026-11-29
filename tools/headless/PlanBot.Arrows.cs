#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 26 Nov (card bot-storage, A1; his words: "learn to use the combiner, set things properly to have arrows coming ... Use the cache"): an arrow
    /// workshop on safe stone ground. A mine hands the combiner the ground's input (stone), an unloader against the workshop's own storehouse hands it
    /// the pile's (wood), what it makes goes into that storehouse, and one belt out of it joins a tower line. It replaces the chain
    /// beside a line (24 Nov), which found room in 1 or 2 games of 9. Not asked by the brain: it runs with the goods watch, by day, once the stone chain
    /// stands. By the rows: the ammunition, the maker, its two inputs, the unloader and the storehouse are read, no name is typed.
    /// </summary>
    public sealed partial class PlanBot
    {
        const string ArrowsOwner = "arrows";
        // Feed (FTT-397): the junction on the maker's one in belt where the unloader's goods join the ground's, laid after the pieces
        // Filter (FTT-397, the lead's call after FTT-423): the belt filter on the maker's out belt, turned FilterRot, arrows aside into the storehouse,
        // what the maker passes on straight to the base (BaseJoin: the junction onto a base belt there, when the way ends on one)
        sealed class Workshop { public LayoutTry Try = null!; public Vec2 Join, Unloader; public Vec2? Feed, Filter, BaseJoin; public int FilterRot, FilterId; public int Item, PileInput, Ground, Towers, UnloaderRot, Gives = -1; public bool Joined, Running; }
        /// <summary>FTT-397: the row of the belt filter (its word beltFilter), "" when the content has none.</summary>
        string FilterKind => T.Buildings.FirstOrDefault(k => k.BeltFilter && !k.Retired)?.Name ?? "";
        Workshop? arrows; int arrowsTriedAt = -1, arrowsLaidAt = -1; string arrowsWhy = "";
        public string LastArrowsWhy => arrowsWhy;
        public bool ArrowsStand => arrows != null && arrows.Joined;

        /// <summary>The towers goods put on this tile reach, and the first thing on the way that could not take them ("" when none): a maker, a store, a tower whose row does not shoot it, the fire.</summary>
        (HashSet<int> towers, string stuck) ReachOf(int cell, int item)
        {
            var w = sim.World; var towers = new HashSet<int>(); string stuck = ""; var seen = new HashSet<(int, int)>(); var queue = new Queue<(int c, int p)>();
            void Tower(int bo, bool handed)
            {
                if (w.Buildings.items[bo].Wrecked) return;
                if (Takes(T.Buildings[w.Buildings.items[bo].Kind], item)) towers.Add(bo); else if (handed) stuck = $"a {Words(T.Buildings[w.Buildings.items[bo].Kind].Name)} that does not shoot it";
            }
            void Go(int n, int back)
            {
                if (n < 0) return;
                int bo = w.BuildingOn(n);
                if (bo >= 0)
                {
                    var b = w.Buildings.items[bo]; var k = T.Buildings[b.Kind];
                    // the fire burns what it is given: a line that ends there feeds it most of the goods (26 Nov, FTT-205: 468 of the workshop's
                    // stone arrows in 600 s on the abbey's start belt)
                    if (b.Id == St.Hearthfire.Id) { stuck = "the fire"; return; }
                    if (k.Role == BuildingRole.Tower) Tower(bo, true);
                    else if (k.Role == BuildingRole.Merge) { if (seen.Add((n, -1))) queue.Enqueue((n, -1)); }
                    else if (b.Id != St.Hearthfire.Id && k.Role == BuildingRole.Refiner && !k.Recipes.Any(r => r.In.Contains(item)) && back >= 0) stuck = "a " + Words(k.Name);
                    return;
                }
                if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) return;
                int p = w.PieceTouching(n, back);
                if (p < 0 || w.BeltPieces.items[p].Out == back || (w.BeltPieces.items[p].In != back && !w.BeltJoins(n, back))) return;
                if (seen.Add((n, p))) queue.Enqueue((n, p));
            }
            int first = w.BeltOn(cell); if (first < 0) return (towers, "no belt");
            seen.Add((cell, first)); queue.Enqueue((cell, first));
            while (queue.Count > 0 && seen.Count < 4000)
            {
                var (c, p) = queue.Dequeue();
                if (p < 0) { for (int d = 0; d < 4; d++) GoFromJunction(c, d); continue; }
                for (int d = 0; d < 4; d++) { int n = w.Neighbour(c, d), bo = n < 0 ? -1 : w.BuildingOn(n); if (bo >= 0 && T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Tower) Tower(bo, false); }
                int o = w.BeltPieces.items[p].Out; Go(w.Neighbour(c, o), World.Opposite(o));
            }
            return (towers, stuck);
            // a junction passes by a maker that does not take the goods; a belt that runs into it would stop
            void GoFromJunction(int c, int d) { int n = w.Neighbour(c, d); int bo = n < 0 ? -1 : w.BuildingOn(n); if (bo >= 0 && T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Refiner) return; Go(n, World.Opposite(d)); }
        }

        /// <summary>The first row of this role that is not retired (-1 none); a store with its own stock for the storehouse.</summary>
        int RowOf(BuildingRole role) { for (int k = 0; k < T.Buildings.Count; k++) if (T.Buildings[k].Role == role && !T.Buildings[k].Retired && (role != BuildingRole.Storehouse || T.Buildings[k].StoreMax > 0)) return k; return -1; }

        /// <summary>
        /// The ammunition worth a workshop: the item a standing tower shoots that hits hardest an item, made by one refiner of two inputs, one the
        /// pile holds (the most of) and one an extractor digs from this map's ground; its chain (null when none).
        /// </summary>
        (ChainNode root, int pileInput)? ArrowsChain()
        {
            (ChainNode, int)? best = null; float top = 0;
            for (int item = 0; item < T.Items.Count; item++)
            {
                float each = 0;
                for (int s = 0; s < St.Buildings.High; s++)
                {
                    if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked) continue;
                    var k = T.Buildings[St.Buildings.Items[s].Kind];
                    if (k.Role == BuildingRole.Tower && Takes(k, item) && k.FeedByItem[item] is ShotKind f) each = Math.Max(each, f.Damage * Math.Max(1, f.ShotsPerItem));
                }
                if (each <= top) continue;
                var root = PlanChain(sim, item, 1, k => !Barred(T.Buildings[k].Name));
                if (root == null || root.Recipe < 0 || root.Inputs.Count != 2 || root.Inputs.Any(i => i.Recipe >= 0)) continue;
                int pileInput = root.Inputs.OrderByDescending(i => St.PileByItem[i.Item]).First().Item;
                best = (root, pileInput); top = each;
            }
            return best;
        }

        /// <summary>Each second of the goods watch: lays a workshop begun, runs the one that stands, or plans one when all it needs is there.</summary>
        void ArrowsWatch()
        {
            if (arrows != null) { if (!arrows.Joined) LayArrows(arrows); else RunArrows(arrows); return; }
            if (St.Clock.Phase != Phase.Day || SecondsToNight() < 45 || !SenseRules.RoadsKnown(sim)) return;
            if (arrowsTriedAt >= 0 && sim.TickCount - arrowsTriedAt < 30 * SimTime.TicksPerSecond) return;
            int ukind = RowOf(BuildingRole.Unloader), skind = RowOf(BuildingRole.Storehouse);
            if (ukind < 0 || skind < 0 || Barred(T.Buildings[ukind].Name) || Barred(T.Buildings[skind].Name)) return;
            // the blocks first: no workshop before the first stone chain stands, nor while a chain or its next mine is being laid
            if (stone.Try != null && !stone.Done) return;
            if (!stone.First && StoneChain() != null) return;
            arrowsTriedAt = sim.TickCount;
            if (ArrowsChain() is not (ChainNode root, int pileInput)) { arrowsWhy = "no ammunition a tower shoots is made of the pile and the ground here"; return; }
            foreach (var n in root.All().Where(n => n.Item != pileInput).Select(n => n.Kind).Append(ukind).Append(skind))
                if (St.Hearthfire.Level < T.Buildings[n].Level) { Blocked(ArrowsOwner, $"{Words(T.Buildings[n].Name)} opens at fire level {T.Buildings[n].Level}"); return; }
            var plan = PlanArrows(root, pileInput, ukind, skind);
            if (plan == null) { Blocked(ArrowsOwner, arrowsWhy); return; }
            foreach (var it in plan.Try.Price)
                if (St.PileByItem[it.Key] < it.Value) { Blocked(ArrowsOwner, $"not_enough_{T.Items[it.Key]} ({St.PileByItem[it.Key]:0} of {it.Value:0})"); return; }
            arrows = plan; plan.Try.OwnBelts = true; Reserve(ArrowsOwner, plan.Try);   // its mine waits for its own belt, never belted to the fire
            Did(ArrowsOwner, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s plans {T.Items[plan.Item]}: {plan.Try.Pieces.Count} pieces, {plan.Try.BeltTiles} belt tiles, {plan.Towers} towers reached by the {(TowerOn(plan.Join) >= 0 ? "belt's end" : "junction")} at ({plan.Join.x:0.#},{plan.Join.y:0.#})");
            LayArrows(plan);
        }

        /// <summary>
        /// The workshop's plan, the one whose line reaches the most towers, then the least belt. Drawn running east from the extractor on its ground: two
        /// tiles of belt, the maker (its out side east), two tiles, the storehouse; the unloader against the storehouse on the far side from the belt's row,
        /// its belt round into the maker's top; a belt out of the storehouse to a straight tile of a tower line, where the junction goes last. The unloader
        /// is only kept free in the try (the rules refuse it until the storehouse stands) and is laid once it does.
        /// </summary>
        Workshop? PlanArrows(ChainNode root, int pileInput, int ukind, int skind)
        {
            var w = sim.World; var grid = w.Grid; string refusal = "no place by safe ground";
            var ck = T.Buildings[root.Kind]; var uk = T.Buildings[ukind]; var sk = T.Buildings[skind];
            var leaf = root.Inputs.First(i => i.Item != pileInput); var mk = T.Buildings[leaf.Kind];
            float uh = uk.Size / 2, sh = sk.Size / 2, mh = Half(leaf.Kind, 0).x, row = RowShift(Half(leaf.Kind, 0).y);
            var c2 = Half(root.Kind, 270);   // FTT-389: the maker turned out side east, its own width and depth (PlanBot.Foot.cs)
            var joins = LineJoins(root.Item, ref refusal);
            if (joins.Count == 0) { arrowsWhy = refusal == "no place by safe ground" ? "no straight tile of a tower line to join" : refusal; return null; }
            var safe = SafeGrid();
            // FTT-504: where the extractor may stand to work the ground, as the chains ask it (MineHeads: on it before rules 156, beside it since)
            var grounds = Enumerable.Range(0, St.Nodes.High).Where(i => St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == leaf.Item && mk.Works(St.Nodes.Items[i].Kind)).SelectMany(i => MineHeads(i, mk)).Where(q => safe.Contains(((int)Math.Round(q.x), (int)Math.Round(q.y)))).ToList();
            if (grounds.Count == 0) { arrowsWhy = $"no safe ground with {T.Items[leaf.Item]}"; return null; }
            // FTT-397 (rules 150, 154): the maker takes at one entry tile, its back, and passes on what it cannot take. Drawn running east: the ground's
            // belt runs InBelt tiles into the maker; the maker's out belt runs three tiles east with a belt filter on its middle tile (laid after the
            // pieces): arrows turn aside into the storehouse against it, the rest go straight on to the base. The unloader stands west of the storehouse,
            // under the maker; its belt runs west along its bottom row and up to beside the in belt's middle tile, where a junction joins the wood onto
            // it (Workshop.Feed). The storehouse's east and far sides stay free for its belt to the tower line.
            float xe = mh + InBelt + 2 * c2.x, cx = mh + InBelt + c2.x;   // the maker's out edge and middle
            float cy = row + RowShift(c2.y);
            float feedX = mh + 0.5f + (InBelt - 1) / 2;                    // the in belt's middle tile
            var spos0 = new Vec2(xe + 1.5f + (sh - 0.5f), row - 0.5f - sh); // the storehouse, its top edge under the out belt, the filter's tile in its north side
            var u = new Vec2(spos0.x - sh - uh, spos0.y - sh + uh);       // the unloader west of it, top edges in line
            float uRow = u.y - uh + 0.5f;                                   // the unloader's belt leaves it on its bottom row, west
            var layouts = new List<(List<LayoutPiece> pieces, int legsAt)>();
            {
                var pieces = new List<LayoutPiece>
                {
                    LayoutPiece.Building(mk.Name, new Vec2(0, 0)),
                    LayoutPiece.Building(ck.Name, new Vec2(cx, cy), 270),
                    LayoutPiece.Building(sk.Name, spos0),
                };
                for (float x = -uh + 0.5f; x < uh; x++) for (float y = -uh + 0.5f; y < uh; y++) pieces.Add(LayoutPiece.Keep(u + new Vec2(x, y)));
                pieces.Add(LayoutPiece.Building(uk.Name, u));           // a marker: laid by LayArrows, never by LayNext (see below)
                int legsAt = pieces.Count;
                pieces.Add(LayoutPiece.Belt(new Vec2(mh + 0.5f, row), new Vec2(mh + InBelt - 0.5f, row)));
                pieces.Add(LayoutPiece.Belt(new Vec2(u.x - uh - 0.5f, uRow), new Vec2(feedX + 1, uRow)));
                pieces.Add(LayoutPiece.Belt(new Vec2(feedX, uRow), new Vec2(feedX, row - 1)));
                pieces.Add(LayoutPiece.Belt(new Vec2(xe + 0.5f, row), new Vec2(spos0.x + sh + 0.5f, row)));   // the out belt, the filter on its second tile, past the storehouse so its end bends into nothing
                layouts.Add((pieces, legsAt));
            }
            if (layouts.Count == 0) { arrowsWhy = "the unloader's belt cannot reach the maker in this shape"; return null; }
            var tries = new List<(LayoutTry t, int legsAt)>();
            foreach (var head in grounds.OrderBy(g => joins.Min(j => Vec2.Dist(j.beside, g))).Take(6))
                foreach (var (pieces, legsAt) in layouts)
                    for (int turn = 0; turn < 8; turn++)
                    {
                        // the unloader is tried as kept ground only: drop the marker before asking the rules
                        var t = TryLayout(pieces.Where((p, k) => k != legsAt - 1).ToList(), head, turn & 3, turn >= 4, ArrowsOwner);
                        if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        t.Pieces.Insert(legsAt - 1, pieces[legsAt - 1].Placed(head, turn & 3, turn >= 4));
                        tries.Add((t, legsAt));
                    }
            if (tries.Count == 0) { arrowsWhy = refusal; return null; }
            Workshop? best = null; float top = float.MinValue;
            var baseEnds = FireEdge().Concat(BaseJoins()).ToList();
            foreach (var (b, legsAt) in tries.OrderBy(x => joins.Min(j => Vec2.Dist(j.beside, x.t.Pieces[2].At))).Take(8))
            {
                var spos = b.Pieces[2].At; var first = b.Pieces[legsAt]; var east = first.To - first.At; float el = Vec2.Dist(first.At, first.To); var d = new Vec2(east.x / el, east.y / el);
                var upos = b.Pieces[legsAt - 1].At;
                // FTT-397: the out belt (the last piece) goes on to the base: the shortest way to the fire's edge or a base belt
                var outLeg = b.Pieces[b.Pieces.Count - 1]; var ow = LegWay(outLeg); var filterAt = outLeg.At + ow;
                var taken = new HashSet<int>(b.Cells); List<LayoutPiece>? toBase = null; bool grownOut = false; Vec2? baseJoin = null; float baseLen = float.MaxValue;
                foreach (var (beside, away, junction) in baseEnds.OrderBy(e => Vec2.Dist(e.beside, outLeg.To)).Take(6))
                {
                    var corners = BeltWay(outLeg.To, beside + away, taken, 45, ArrowsOwner, ow);
                    if (corners == null) continue;
                    corners.Add(beside); var legs = LegsOn(outLeg, corners, out bool grown);
                    // the shortest way may jog one tile (a leg of one tile, not laid): then the way whose runs are two tiles or more, as WayOutOf does
                    if (legs == null && BeltWay(outLeg.To, beside + away, taken, 45, ArrowsOwner, ow, 2, null, 2) is List<Vec2> runs) { runs.Add(beside); legs = LegsOn(outLeg, runs, out grown); }
                    if (legs == null) continue;
                    float len = legs.Sum(l => Vec2.Dist(l.At, l.To) + 1); if (len >= baseLen) continue;
                    toBase = legs; grownOut = grown; baseJoin = junction; baseLen = len;
                }
                if (toBase == null) { refusal = "no way for what the maker passes on to the base"; continue; }
                var withBase = (grownOut ? b.Pieces.Take(b.Pieces.Count - 1) : b.Pieces).Concat(toBase).ToList();
                var whole = withBase.Where(p => !(p.What == PieceWhat.Building && p.Kind == uk.Name)).ToList();
                var avoid = new HashSet<int>(whole.SelectMany(CellsOf));
                // the storehouse's belt to the tower line: out of its side along the out belt's way, or the one away from the filter
                var farSide = new Vec2(-ow.y, ow.x); if (Vec2.Dist(filterAt + farSide, spos) > Vec2.Dist(filterAt - farSide, spos)) farSide = farSide * -1f;
                if (WayOutOf(spos, sh, new[] { d, farSide }, joins, avoid, legs => whole.Concat(legs).ToList(), ArrowsOwner, top, ref refusal) is (LayoutTry t, Vec2 join, HashSet<int> towers))
                {
                    top = 1000 * towers.Count - t.BeltTiles;
                    t.Pieces.Insert(legsAt - 1, b.Pieces[legsAt - 1]);
                    var inLeg = b.Pieces[legsAt]; var feed = inLeg.At + (inLeg.To - inLeg.At) * 0.5f;   // FTT-397: the in belt's middle tile, placed
                    // the filter's front (south when unturned) faces the storehouse
                    var side = new Vec2(-ow.y, ow.x); if (Vec2.Dist(filterAt + side, spos) > Vec2.Dist(filterAt - side, spos)) side = side * -1f;
                    int rot = ((SideOf(side) - 2 + 4) % 4) * 90;
                    best = new Workshop { Try = t, Join = join, Unloader = upos, UnloaderRot = b.Pieces[legsAt - 1].Rotation, Item = root.Item, PileInput = pileInput, Ground = leaf.Item, Towers = towers.Count, Feed = feed, Filter = filterAt, FilterRot = rot, BaseJoin = baseJoin };
                }
            }
            arrowsWhy = best == null ? refusal : "";
            return best;
        }

        /// <summary>
        /// The straight tiles of the tower lines that take this item where a junction may go (no junction near, both sides free, the rules take one there),
        /// each with the free tile beside it, the way out from it, and the towers goods put there reach (none: a maker on the way would stop them).
        /// </summary>
        List<(Vec2 beside, Vec2 away, Vec2 tile, HashSet<int> towers)> LineJoins(int item, ref string refusal)
        {
            var w = sim.World; var grid = w.Grid; var joins = new List<(Vec2, Vec2, Vec2, HashSet<int>)>();
            foreach (var line in LinesOf(sim).Where(l => l.Towers.Any(t => St.Buildings.TryResolve(t, out int x) && Takes(T.Buildings[St.Buildings.Items[x].Kind], item))))
                foreach (int c in line.Cells)
                {
                    int b = w.BeltOn(c); if (b < 0 || w.Pinned(c) || w.BeltPieces.items[b].In != World.Opposite(w.BeltPieces.items[b].Out) || w.TouchesJunction(c) || !JunctionGoes(c)) continue;
                    HashSet<int>? towers = null;
                    for (int side = 0; side < 4; side++)
                    {
                        if (side == w.BeltPieces.items[b].Out || side == w.BeltPieces.items[b].In) continue;
                        int z = w.Neighbour(c, side), far = w.Neighbour(c, World.Opposite(side)); if (z < 0 || far < 0 || !w.TileEmpty(z) || !w.TileEmpty(far) || w.TouchesJunction(z)) continue;
                        int a2 = w.Neighbour(z, side); if (a2 < 0 || !w.TileEmpty(a2)) continue;
                        if (towers == null) { var (reach, stuck) = ReachOf(c, item); towers = stuck == "" ? reach : new HashSet<int>(); if (stuck != "") refusal = "its goods would run into " + stuck; }
                        if (towers.Count == 0) break;
                        joins.Add((grid.CellCentre(z), grid.CellCentre(a2) - grid.CellCentre(z), grid.CellCentre(c), towers));
                    }
                }
            // 26 Nov, FTT-205: a belt may also end in a tower that shoots the item, at one of its doors, with two free tiles straight out. The
            // abbey's tower lines all run on into the fire, which burned most of the workshop's arrows; a belt into a tower stops when it is full
            // and the storehouse keeps the rest.
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var tb = St.Buildings.Items[s]; var tk = T.Buildings[tb.Kind];
                if (tb.Wrecked || tb.Rising || tk.Role != BuildingRole.Tower || !Takes(tk, item) || !w.Buildings.TryResolve(tb.Id, out int slot)) continue;
                var own = new HashSet<int>(); float h = tk.Size / 2;
                for (float x = -h + 0.5f; x < h; x++) for (float y = -h + 0.5f; y < h; y++) { var q = tb.Pos + new Vec2(x, y); if (grid.InMap(q)) own.Add(grid.CellOf(q)); }
                foreach (int tc in own)
                    for (int side = 0; side < 4; side++)
                    {
                        int z = w.Neighbour(tc, side); if (z < 0 || own.Contains(z) || !w.TileEmpty(z) || w.TouchesJunction(z) || !w.TakesOn(slot, side) || !w.DoorAt(slot, tc, side)) continue;
                        int a2 = w.Neighbour(z, side); if (a2 < 0 || !w.TileEmpty(a2)) continue;
                        joins.Add((grid.CellCentre(z), grid.CellCentre(a2) - grid.CellCentre(z), grid.CellCentre(tc), new HashSet<int> { slot }));
                    }
            }
            return joins;
        }

        /// <summary>The tower standing on this tile (-1 none).</summary>
        int TowerOn(Vec2 at) { var w = sim.World; int bo = w.Grid.InMap(at) ? w.BuildingOn(w.Grid.CellOf(at)) : -1; return bo >= 0 && T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Tower ? bo : -1; }

        /// <summary>
        /// The best belt out of a storehouse (its middle and half size) to one of these joins: two tiles straight out of one of the given sides, then the
        /// shortest way, over none of the avoided tiles. whole(legs) is the layout tried on the ground with them; the best reaches the most towers, then lays
        /// the least belt, and must score above floor. Null when none does (refusal says why).
        /// </summary>
        (LayoutTry t, Vec2 join, HashSet<int> towers)? WayOutOf(Vec2 spos, float sh, IEnumerable<Vec2> sides, List<(Vec2 beside, Vec2 away, Vec2 tile, HashSet<int> towers)> joins, HashSet<int> avoid,
            Func<List<LayoutPiece>, List<LayoutPiece>> whole, string owner, float floor, ref string refusal)
        {
            var grid = sim.World.Grid; (LayoutTry, Vec2, HashSet<int>)? best = null; float top = floor;
            foreach (var e in sides)
            {
                var across = new Vec2(-e.y, e.x);
                for (float o = -sh + 0.5f; o < sh; o++)
                {
                    var edge = spos + e * (sh - 0.5f) + across * o;
                    if (!grid.InMap(edge + e * 3)) continue;
                    foreach (var j in joins.OrderByDescending(j => j.towers.Count).ThenBy(j => Vec2.Dist(j.beside, edge)).Take(10))
                    {
                        if (1000 * j.towers.Count - Vec2.Dist(edge, j.beside) <= top) break;
                        var corners = BeltWay(edge, j.beside + j.away, new HashSet<int>(avoid.Append(grid.CellOf(j.beside))), 45, owner, e);
                        if (corners == null) { refusal = $"no way for the storehouse's belt to the line at ({j.tile.x:0.#},{j.tile.y:0.#})"; continue; }
                        corners.Add(j.beside); var legs = LegsOf(corners);
                        // 27 Nov (FTT-336): the shortest way may turn one tile out of the storehouse, a leg of one tile (on the abbey after FTT-285 every
                        // way did); then the way whose runs are long enough to lay, as the lane asks (a first run of three, then two or more)
                        if (legs == null && BeltWay(edge, j.beside + j.away, new HashSet<int>(avoid.Append(grid.CellOf(j.beside))), 45, owner, e, 2, null, 3) is List<Vec2> runs) { runs.Add(j.beside); legs = LegsOf(runs); }
                        if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                        var t = TryLayout(whole(legs), new Vec2(0, 0), 0, false, owner);
                        if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        if (TurnedRound(t) is LayoutPiece round) { refusal = $"{round}: the rules would lay it the other way"; continue; }
                        float score = 1000 * j.towers.Count - t.BeltTiles; if (score <= top) continue;
                        top = score; best = (t, j.tile, j.towers);
                    }
                }
            }
            return best;
        }

        /// <summary>Its pieces as the pile pays, then the junction on the line; a piece refused a minute after the last one laid drops the plan (what lies stays).</summary>
        void LayArrows(Workshop ws)
        {
            if (St.Clock.Phase == Phase.Night) return;
            for (int guard = 0; guard < 12; guard++)
            {
                // FTT-397: the junction that joins the unloader's goods onto the maker's one in belt first
                if (ws.Try.Next >= ws.Try.Pieces.Count && ws.Feed is Vec2 feed)
                {
                    var fj = sim.Apply(new PlaceBuilding(CommandLog.Junction, feed, 0));
                    if (fj.Ok) { ws.Feed = null; Did(ArrowsOwner, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({feed.x:0.#},{feed.y:0.#}) joins the unloader's goods onto the maker's in belt"); continue; }
                    Blocked(ArrowsOwner, "the junction on the maker's in belt: " + fj.Reason); return;
                }
                // FTT-397: the filter on the maker's out belt, set to the arrows, then the junction where the rest joins a base belt
                if (ws.Try.Next >= ws.Try.Pieces.Count && ws.Filter is Vec2 fat)
                {
                    var fr = sim.Apply(new PlaceBuilding(FilterKind, fat, ws.FilterRot));
                    if (!fr.Ok) { Blocked(ArrowsOwner, "the filter on the maker's out belt: " + fr.Reason); return; }
                    sim.Apply(new SetFilter(fr.Id, T.Items[ws.Item]));
                    ws.FilterId = fr.Id; ws.Filter = null; Did(ArrowsOwner, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a filter at ({fat.x:0.#},{fat.y:0.#}) turns the {T.Items[ws.Item]} into the storehouse, the rest goes on to the base"); continue;
                }
                if (ws.Try.Next >= ws.Try.Pieces.Count && ws.BaseJoin is Vec2 bj)
                {
                    var br = sim.Apply(new PlaceBuilding(CommandLog.Junction, bj, 0));
                    if (!br.Ok) { Blocked(ArrowsOwner, "the junction onto the base belt: " + br.Reason); return; }
                    ws.BaseJoin = null; continue;
                }
                if (ws.Try.Next >= ws.Try.Pieces.Count && TowerOn(ws.Join) >= 0)
                {
                    ws.Joined = true; Release(ArrowsOwner); Did(ArrowsOwner, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the storehouse's belt ends in the tower at ({ws.Join.x:0.#},{ws.Join.y:0.#})");
                    return;
                }
                if (ws.Try.Next >= ws.Try.Pieces.Count)
                {
                    var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, ws.Join, 0));
                    if (j.Ok) { ws.Joined = true; Release(ArrowsOwner); Did(ArrowsOwner, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({ws.Join.x:0.#},{ws.Join.y:0.#}) takes the storehouse's {T.Items[ws.Item]} onto the line"); }
                    else Blocked(ArrowsOwner, "the junction on the line: " + j.Reason);
                    return;
                }
                // a belt drawn out of a building the hero has not built yet counts as drawn from open ground, and the building never gives into it (a
                // storehouse stood full with no way out): such a belt waits until what it starts against stands
                var p = ws.Try.Pieces[ws.Try.Next];
                // the unloader goes only against a storehouse that stands (the rules' no_store)
                if (p.What == PieceWhat.Building && T.FindBuilding(p.Kind) is int pk && pk >= 0 && T.Buildings[pk].Role == BuildingRole.Unloader)
                {
                    var store = ws.Try.Pieces[2]; int sc = sim.World.Grid.CellOf(store.At), so = sim.World.BuildingOn(sc);
                    if (so < 0 || sim.World.Buildings.items[so].Rising) { Blocked(ArrowsOwner, $"the unloader waits for the {Words(store.Kind)} at ({store.At.x:0.#},{store.At.y:0.#})"); return; }
                }
                if (p.What == PieceWhat.Belt && Vec2.Dist(p.At, p.To) > 0.5f)
                {
                    var back = p.At - (p.To - p.At) * (1 / Vec2.Dist(p.At, p.To)); int bc = sim.World.Grid.InMap(back) ? sim.World.Grid.CellOf(back) : -1;
                    var owner = ws.Try.Pieces.Take(ws.Try.Next).Where(q => q.What == PieceWhat.Building && CellsOf(q).Contains(bc)).Select(q => (LayoutPiece?)q).FirstOrDefault();
                    if (owner is LayoutPiece o && sim.World.BuildingOn(bc) < 0) { Blocked(ArrowsOwner, $"the {Words(o.Kind)} at ({o.At.x:0.#},{o.At.y:0.#}) is not built yet"); return; }
                }
                var step = LayNext(ws.Try, ArrowsOwner, out var why);
                if (step == LayoutStep.Laid) { arrowsLaidAt = sim.TickCount; continue; }
                Blocked(ArrowsOwner, why);
                if (step == LayoutStep.Refused && (ws.Try.Next == 0 || sim.TickCount - arrowsLaidAt > 60 * SimTime.TicksPerSecond)) { Release(ArrowsOwner); arrows = null; arrowsTriedAt = sim.TickCount; }
                return;
            }
        }

        /// <summary>
        /// The workshop's unloader gives the pile's input while the pile holds enough of it (the night unloader's floors) and rests below. When the
        /// pile also holds every other input of a better recipe of the maker (26 Nov, card bot-iron-arrows: iron arrows of wood and the forge's iron),
        /// it hands those in turns, whichever the maker holds least of for that recipe; the maker takes the better recipe whose inputs are all in.
        /// </summary>
        void RunArrows(Workshop ws)
        {
            int s = -1; for (int i = 0; i < St.Buildings.High && s < 0; i++) if (St.Buildings.IsAlive(i) && T.Buildings[St.Buildings.Items[i].Kind].Role == BuildingRole.Unloader && Vec2.Dist(St.Buildings.Items[i].Pos, ws.Unloader) < 0.6f) s = i;
            if (s < 0 || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising) return;
            var b = St.Buildings.Items[s];
            int give = PileInputNow(ws);
            if (give != ws.PileInput && give != ws.Gives) Log.Add($"[{ArrowsOwner}] day {St.Clock.Day} t={St.Clock.Tick / 20}s the unloader hands {T.Items[give]} too: {St.PileByItem[give]:0} in the pile");
            ws.Gives = give;
            if (b.UnloaderItem != give) sim.Apply(new SetUnloaderItem(b.Id, give));
            // FTT-397: the filter on the maker's out belt turns aside what the maker makes now (iron arrows once it is handed iron), else it would
            // run on to the base with what the maker passes on
            if (ws.FilterId > 0 && ProductNow(ws) is int made && made >= 0 && sim.World.FilterOf(ws.FilterId) != made && St.Buildings.TryResolve(ws.FilterId, out _))
                sim.Apply(new SetFilter(ws.FilterId, T.Items[made]));
            bool run = St.PileByItem[ws.PileInput] >= (ws.Running ? UnloadUntil : UnloadFrom);
            if (run != ws.Running) { ws.Running = run; Log.Add($"[{ArrowsOwner}] day {St.Clock.Day} t={St.Clock.Tick / 20}s the unloader {(run ? "gives" : "rests")}: {St.PileByItem[ws.PileInput]:0} {T.Items[ws.PileInput]} in the pile"); }
            if (b.Paused == run) sim.Apply(new SetPaused(b.Id, !run));
        }

        /// <summary>
        /// What the unloader hands now: of the maker's most advanced recipe it can make (its output open and shot by a standing tower, every input the
        /// ground's or in the pile), the pile input the maker holds least of against what the recipe asks; the workshop's own pile input otherwise.
        /// </summary>
        /// <summary>FTT-397: what the workshop's maker makes now: the output of its most advanced recipe whose inputs are all in (as PileInputNow picks), else the workshop's item.</summary>
        int ProductNow(Workshop ws)
        {
            var mpos = ws.Try.Pieces[1].At; int m = -1;
            for (int i = 0; i < St.Buildings.High && m < 0; i++) if (St.Buildings.IsAlive(i) && Vec2.Dist(St.Buildings.Items[i].Pos, mpos) < 0.6f && T.Buildings[St.Buildings.Items[i].Kind].Recipes.Length > 0) m = i;
            if (m < 0) return ws.Item;
            var k = T.Buildings[St.Buildings.Items[m].Kind];
            for (int r = k.Recipes.Length - 1; r >= 0; r--)
            {
                var rec = k.Recipes[r];
                if (rec.UnitKind >= 0 || rec.Out.Length == 0 || rec.Out.Any(o => !sim.World.ItemOpen(o) || !TowerShoots(o))) continue;
                if (rec.In.Any(i => i != ws.Ground && St.PileByItem[i] < 1)) continue;
                return rec.Out[0];
            }
            return ws.Item;
        }
        int PileInputNow(Workshop ws)
        {
            var mpos = ws.Try.Pieces[1].At; int m = -1;
            for (int i = 0; i < St.Buildings.High && m < 0; i++) if (St.Buildings.IsAlive(i) && Vec2.Dist(St.Buildings.Items[i].Pos, mpos) < 0.6f && T.Buildings[St.Buildings.Items[i].Kind].Role == BuildingRole.Refiner) m = i;
            if (m < 0) return ws.PileInput;
            var maker = St.Buildings.Items[m]; var k = T.Buildings[maker.Kind];
            for (int r = k.Recipes.Length - 1; r >= 0; r--)
            {
                var rec = k.Recipes[r];
                if (rec.UnitKind >= 0 || rec.Out.Any(o => !sim.World.ItemOpen(o) || !TowerShoots(o))) continue;
                if (rec.In.Any(i => i != ws.Ground && St.PileByItem[i] < 1)) continue;
                int give = -1; float least = float.MaxValue;
                for (int i = 0; i < rec.In.Length; i++)
                {
                    if (rec.In[i] == ws.Ground) continue;
                    float held = maker.Stock[rec.In[i]] / (float)Math.Max(1, rec.InCount[i]);
                    if (held < least) { least = held; give = rec.In[i]; }
                }
                if (give >= 0) return give;
            }
            return ws.PileInput;
        }

        /// <summary>A standing tower shoots this item.</summary>
        bool TowerShoots(int item)
        {
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && T.Buildings[St.Buildings.Items[s].Kind].Role == BuildingRole.Tower && Takes(T.Buildings[St.Buildings.Items[s].Kind], item)) return true;
            return false;
        }
    }
}
