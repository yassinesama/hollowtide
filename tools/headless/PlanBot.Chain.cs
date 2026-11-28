#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 24 Nov (his "no ratio typed anywhere"): what it takes to make an item at a rate, as a tree of makers, read from the rows at each ask: a
    /// refiner's recipe (in, out, seconds), an extractor's seconds per item, the ground this map has. Numbers only, it lays nothing: where the
    /// makers and their belts go is the layout planner's (feed-the-towers-belts).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>Count makers of one kind giving Item, together up to Rate a minute, fed by Inputs (an extractor: none, its ground holds Item).</summary>
        public sealed class ChainNode
        {
            public int Kind, Count, Item, Recipe = -1;
            /// <summary>What these makers give a minute, all working (at least what was asked).</summary>
            public float Rate;
            public readonly List<ChainNode> Inputs = new List<ChainNode>();
            public IEnumerable<ChainNode> All() => new[] { this }.Concat(Inputs.SelectMany(i => i.All()));
        }

        /// <summary>
        /// The tree that gives this item at this rate a minute, the fewest makers of all ways; null when no row makes it or no ground of this map
        /// holds what it needs. allowed: the kinds that may be built (null: every one not retired).
        /// </summary>
        public static ChainNode? PlanChain(Sim sim, int item, float perMinute, Func<int, bool>? allowed = null) => PlanChain(sim, item, perMinute, allowed, new HashSet<int>());
        static ChainNode? PlanChain(Sim sim, int item, float perMinute, Func<int, bool>? allowed, HashSet<int> making)
        {
            if (item < 0 || perMinute <= 0 || !making.Add(item)) return null;   // a recipe that needs its own good is no way to make it
            var T = sim.Content.Tables; ChainNode? best = null;
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var row = T.Buildings[k];
                if (row.Retired || (allowed != null && !allowed(k))) continue;
                if (row.Role == BuildingRole.Extractor && GroundGives(sim, row, item) is float each && each > 0)
                {
                    Keep(new ChainNode { Kind = k, Item = item, Count = Times(perMinute, each), Rate = each * Times(perMinute, each) });
                }
                if (row.Role != BuildingRole.Refiner) continue;
                for (int r = 0; r < row.Recipes.Length; r++)
                {
                    var rec = row.Recipes[r]; int o = Array.IndexOf(rec.Out, item);
                    if (o < 0 || rec.UnitKind >= 0) continue;
                    float gives = 60f * sim.World.RefinerSpeedScale / Math.Max(0.1f, rec.Seconds) * rec.OutCount[o];
                    var n = new ChainNode { Kind = k, Item = item, Recipe = r, Count = Times(perMinute, gives), Rate = gives * Times(perMinute, gives) };
                    bool all = true;
                    // the inputs feed what is asked, not what the makers could give at most
                    for (int i = 0; i < rec.In.Length && all; i++)
                    {
                        var child = PlanChain(sim, rec.In[i], perMinute / rec.OutCount[o] * rec.InCount[i], allowed, making);
                        if (child == null) all = false; else n.Inputs.Add(child);
                    }
                    if (all) Keep(n);
                }
            }
            making.Remove(item);
            return best;
            void Keep(ChainNode n) { if (best == null || n.All().Sum(x => x.Count) < best.All().Sum(x => x.Count)) best = n; }
        }
        public enum ChainEnd { Pile, Street }
        /// <summary>A chain as it lies on the ground: the try, and the owner its ground is reserved under.</summary>
        /// <summary>
        /// One chain of makers to the pile as it is planned and laid (FTT-116: the stone chain and the iron chain are two of these): its try, the junction
        /// on the base belt it ends on, why it waits, its clocks, whether its first chain stands, what it ordered and has not paid for. Owner: the name its
        /// ground is kept under and its acts are logged under.
        /// </summary>
        sealed class Chain
        {
            public readonly string Owner; public readonly int MaxBelt; public Chain(string owner, int maxBelt = 45) { Owner = owner; MaxBelt = maxBelt; }   // MaxBelt: the most belt tiles a leg's way may take
            // Feeds (FTT-397): the junctions where another input joins the refiner's one in belt, laid after the pieces
            public LayoutTry? Try; public Vec2? Join; public readonly List<Vec2> Feeds = new List<Vec2>(); public string Why = ""; public int TriedAt = -1, LateAt = -1, RefusedAt = -1; public bool Done, First;
            public readonly List<int> Ordered = new List<int>();
        }
        readonly Chain stone = new Chain("need:stone");
        public string LastChainWhy => stone.Why;
        /// <summary>For a test: the plan lists no tree.</summary>
        public void ChainForgetTrees() => stone.Try?.Trees.Clear();
        /// <summary>Where the plan has the first building of this kind (for a test).</summary>
        public Vec2? ChainPieceAt(string kind) => stone.Try?.Pieces.Where(p => p.What == PieceWhat.Building && p.Kind == kind).Select(p => (Vec2?)p.At).FirstOrDefault();

        /// <summary>
        /// A first chain of one extractor and one refiner to the pile (more makers and the street's end come in later landings): the extractor on
        /// the ground that holds the refiner's input, two tiles of belt, the refiner with its out side the way the belt goes on, then straight legs to
        /// the fire's edge. Every piece is checked before the first is laid (TryLayout); the shortest way over all grounds, turns and mirrors.
        /// </summary>
        LayoutTry? PlanFirstChain(Chain chain, ChainNode root, string owner)
        {
            if (root.Recipe < 0 || root.Inputs.Count == 0 || root.Inputs.Any(i => i.Recipe >= 0)) { chain.Why = "only extractors into one refiner so far"; return null; }
            var rk = T.Buildings[root.Kind]; var w = sim.World; var grid = w.Grid; var fire = St.Hearthfire.Pos; var safe = SafeGrid();
            var ends = FireEdge().Concat(BaseJoins()).ToList();
            chain.Join = null; chain.Feeds.Clear(); LayoutTry? best = null; float bestLen = float.MaxValue; string refusal = "";
            // FTT-116: a refiner of two inputs (the forge's ore and coal) is drawn from each input's extractor in turn, the others fed into its free sides
            foreach (var leaf in root.Inputs)
            {
            var mk = T.Buildings[leaf.Kind];
            if (Barred(mk.Name) || Barred(rk.Name)) { refusal = "barred"; continue; }
            float mh = Half(leaf.Kind, 0).x;
            // drawn running east: the extractor's centre at the origin, the belt on the half tile row just above its middle, the refiner behind two tiles
            // FTT-389: the refiner's footprint turned (its depth may differ from its width), its belt row inside its back and out faces
            float row = RowShift(Half(leaf.Kind, 0).y); var rh = Half(root.Kind, 270);
            var lane = new List<LayoutPiece>
            {
                LayoutPiece.Building(mk.Name, new Vec2(0, 0)),
                LayoutPiece.Building(rk.Name, new Vec2(mh + InBelt + rh.x, row + RowShift(rh.y)), 270),          // its out side east, its back side (in) west
                LayoutPiece.Belt(new Vec2(mh + 0.5f, row), new Vec2(mh + InBelt - 0.5f, row)),
                LayoutPiece.Belt(new Vec2(mh + InBelt + 2 * rh.x + 0.5f, row), new Vec2(mh + InBelt + 2 * rh.x + 1.5f, row)),
            };
            var heads = new List<Vec2>();
            for (int i = 0; i < St.Nodes.High; i++)
                if (St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == leaf.Item && mk.Works(St.Nodes.Items[i].Kind)) heads.AddRange(MineHeads(i, mk).Where(q => safe.Contains(((int)Math.Round(q.x), (int)Math.Round(q.y)))));
            if (heads.Count == 0) { refusal = $"no safe ground with {T.Items[leaf.Item]}"; continue; }
            foreach (var head in heads.OrderBy(h => Vec2.Dist(h, fire)).Take(8))
                for (int turn = 0; turn < 8; turn++)
                {
                    var first = TryLayout(lane, head, turn & 3, turn >= 4, owner);
                    if (!first.Ok) { refusal = $"{first.Refused[0].piece}: {first.Refused[0].why}"; continue; }
                    var outLeg = first.Pieces[3];
                    // FTT-116: each other input's extractor and its belt into a free side of the refiner, planned before the way to the fire takes the ground
                    var placed = first.Pieces.ToList(); var feeds = new List<Vec2>();
                    foreach (var other in root.Inputs.Where(i => i != leaf))
                    {
                        var feed = FeedInto(chain, placed, other, first.Pieces[1], first.Pieces[2], outLeg, owner, ref refusal, out var feedAt);
                        if (feed == null) { placed = null; break; }
                        placed.AddRange(feed); feeds.Add(feedAt);
                    }
                    if (placed == null) { continue; }
                   
                    var taken = new HashSet<int>(placed.SelectMany(CellsOf));
                    foreach (var (beside, away, junction) in ends.OrderBy(e => Vec2.Dist(e.beside, outLeg.To)).Take(6))
                    {
                        float straight = Math.Abs(beside.x - outLeg.To.x) + Math.Abs(beside.y - outLeg.To.y);
                        if (straight >= bestLen) continue;
                        // the last tile before the fire's edge runs into it, so the way ends one tile out and goes on straight
                        var corners = BeltWay(outLeg.To, beside + away, taken, chain.MaxBelt, owner, LegWay(outLeg));   // on straight from the out leg: a turn on its first tile is not fed
                        if (corners == null) { refusal = "no way for the belt to the fire"; continue; }
                        corners.Add(beside);
                        var legs = LegsOn(outLeg, corners, out bool grown);
                        if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                        float len = 0; foreach (var l in legs) len += Vec2.Dist(l.At, l.To) + 1;
                        if (len >= bestLen) continue;
                        var all = (grown ? placed.Where((p, k) => k != 3) : placed).Concat(legs).ToList();   // grown: the out leg (piece 3) runs on in the first of them
                        var t = TryLayout(all, new Vec2(0, 0), 0, false, owner);
                        if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        best = t; bestLen = len; chain.Join = junction; chain.Feeds.Clear(); chain.Feeds.AddRange(feeds);
                    }
                }
            }
            chain.Why = best == null ? (refusal == "" ? "no place" : refusal) : "";
            return best;
        }
        /// <summary>
        /// One more input of a refiner planned with it (the forge's coal beside its ore): the input's extractor on its ground, two tiles of belt, then the
        /// shortest way to the tile beside the middle of the first input's belt (FTT-397, rules 150: the refiner takes at one entry tile, so a junction
        /// there, laid after the pieces, merges both onto it), over none of the tiles already planned.
        /// Null when none goes (refusal says why).
        /// </summary>
        List<LayoutPiece>? FeedInto(Chain chain, List<LayoutPiece> placed, ChainNode leaf, LayoutPiece refiner, LayoutPiece inLeg, LayoutPiece outLeg, string owner, ref string refusal, out Vec2 feedAt)
        {
            feedAt = default;
            var grid = sim.World.Grid; var mk = T.Buildings[leaf.Kind]; float mh = Half(leaf.Kind, 0).x, row = RowShift(Half(leaf.Kind, 0).y);
            var rh = Half(refiner.Kind, refiner.Rotation); var o = LegWay(outLeg);
            // the out leg's way on stays free: its first run goes straight (BeltWay's along)
            var taken = new HashSet<int>(placed.SelectMany(CellsOf).Concat(new[] { 1f, 2f, 3f }.Where(k => grid.InMap(outLeg.To + o * k)).Select(k => grid.CellOf(outLeg.To + o * k)))); var safe = SafeGrid();
            var heads = Enumerable.Range(0, St.Nodes.High).Where(i => St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == leaf.Item && mk.Works(St.Nodes.Items[i].Kind)).SelectMany(i => MineHeads(i, mk))
                .Where(q => safe.Contains(((int)Math.Round(q.x), (int)Math.Round(q.y)))).OrderBy(q => Vec2.Dist(q, refiner.At)).Take(6).ToList();
            if (heads.Count == 0) { refusal = $"no safe ground with {T.Items[leaf.Item]}"; return null; }
            List<LayoutPiece>? best = null; float bestLen = float.MaxValue;
            foreach (var head in heads)
                for (int turn = 0; turn < 8; turn++)
                {
                    var m = TryLayout(new List<LayoutPiece> { LayoutPiece.Building(mk.Name, new Vec2(0, 0)), LayoutPiece.Belt(new Vec2(mh + 0.5f, row), new Vec2(mh + 1.5f, row)) }, head, turn & 3, turn >= 4, owner);
                    if (!m.Ok) { refusal = $"{m.Refused[0].piece}: {m.Refused[0].why}"; continue; }
                    if (m.Cells.Any(taken.Contains)) continue;
                    var leg = m.Pieces[1];
                    var join = inLeg.At + LegWay(inLeg) * (Vec2.Dist(inLeg.At, inLeg.To) / 2);   // the in belt's middle tile
                    foreach (var side in new[] { new Vec2(-LegWay(inLeg).y, LegWay(inLeg).x), new Vec2(LegWay(inLeg).y, -LegWay(inLeg).x) })
                    {
                        var beside = join + side; if (!grid.InMap(beside) || !grid.InMap(beside + side)) continue;   // FTT-397: into the junction on the in belt, from this side
                        if (Math.Abs(beside.x - leg.To.x) + Math.Abs(beside.y - leg.To.y) >= bestLen) continue;
                        var corners = BeltWay(leg.To, beside + side, new HashSet<int>(taken.Concat(m.Cells).Concat(Beside(leg)).Append(grid.CellOf(beside))), chain.MaxBelt, owner, LegWay(leg));
                        if (corners == null) { refusal = $"no way for the {T.Items[leaf.Item]} belt to the {Words(refiner.Kind)}"; continue; }
                        corners.Add(beside); var legs = LegsOn(leg, corners, out bool grown); if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                        float len = legs.Sum(l => Vec2.Dist(l.At, l.To) + 1); if (len >= bestLen) continue;
                        var mine = m.Pieces.Take(grown ? 1 : 2).Concat(legs).ToList();
                        var t = TryLayout(placed.Concat(mine).ToList(), new Vec2(0, 0), 0, false, owner);
                        if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        best = mine; bestLen = len; feedAt = join;
                    }
                }
            return best;
        }
        /// <summary>
        /// Legs for a way that goes on from this leg (BeltWay with along): LegsOf, or, when the way's first straight stretch is a tile short, the leg run on
        /// into it (grown: the first leg returned takes the leg's place). Null when neither goes.
        /// </summary>
        static List<LayoutPiece>? LegsOn(LayoutPiece leg, List<Vec2> corners, out bool grown)
        {
            grown = false; var legs = LegsOf(corners); if (legs != null) return legs;
            if (corners.Count < 2 || !Straight(leg.At, corners[0], corners[1])) return null;
            legs = LegsOf(corners.Skip(1).Prepend(leg.At).ToList()); grown = legs != null; return legs;
        }
        /// <summary>The way a leg runs, one tile long.</summary>
        static Vec2 LegWay(LayoutPiece leg) { var d = leg.To - leg.At; float l = Vec2.Dist(leg.At, leg.To); return l < 0.01f ? d : new Vec2(d.x / l, d.y / l); }
        bool StandsAt(LayoutPiece p)
        {
            int k = T.FindBuilding(p.Kind);
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && Vec2.Dist(St.Buildings.Items[s].Pos, p.At) < 0.6f) return true;
            return false;
        }
        /// <summary>
        /// One more extractor for the refiner that stands, while those that feed it give less than its recipe takes (three mines a mason where the ground
        /// gives a third each: both read from the rows and the ground, no number typed): on safe ground, its belt to a free in side of the refiner or by
        /// a junction onto the belt that brings the first one's goods. The shortest way.
        /// </summary>
        LayoutTry? PlanNextMine(Chain chain, ChainNode root, string owner)
        {
            var w = sim.World; var grid = w.Grid; chain.Join = null;
            if (root.Recipe < 0 || root.Inputs.Count == 0 || root.Inputs.Any(i => i.Recipe >= 0)) { chain.Why = "only extractors into one refiner so far"; return null; }
            var rk = T.Buildings[root.Kind];
            int refiner = -1; var js = new List<int>(); var cells = new List<int>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.Buildings.Items[s].Kind == root.Kind && refiner < 0) refiner = s;
            if (refiner < 0) { chain.Why = $"no {Words(rk.Name)} stands"; return null; }
            var rb = St.Buildings.Items[refiner]; var rec = rk.Recipes[root.Recipe];
            // FTT-116: of the refiner's inputs, the one its extractors give the smallest share of what the recipe takes (one input: as before)
            var leaf = root.Inputs.OrderBy(i => Given(i) / Takes(i)).First();
            float Takes(ChainNode i) => 60f * w.RefinerSpeedScale / Math.Max(0.1f, rec.Seconds) * rec.InCount[Math.Max(0, Array.IndexOf(rec.In, i.Item))];
            float Given(ChainNode i)
            {
                float g = 0; var mi = T.Buildings[i.Kind];
                for (int s = 0; s < St.Buildings.High; s++)
                    if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.Buildings.Items[s].Kind == i.Kind && St.Buildings.Items[s].NodeSlot is int ns && ns >= 0 && St.Nodes.IsAlive(ns) && St.Nodes.Items[ns].Item == i.Item) g += MineGives(mi, St.Nodes.Items[ns]);
                return g;
            }
            var mk = T.Buildings[leaf.Kind]; float mh = Half(leaf.Kind, 0).x, row = RowShift(Half(leaf.Kind, 0).y); var rh = Half(rb.Kind, rb.Rotation);
            float given = 0, takes = Takes(leaf);
            var ends = new List<(Vec2 beside, Vec2 away, Vec2? junction)>();
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Kind != leaf.Kind) continue;
                var m = St.Buildings.Items[s]; if (m.NodeSlot < 0 || !St.Nodes.IsAlive(m.NodeSlot) || St.Nodes.Items[m.NodeSlot].Item != leaf.Item) continue;
                given += MineGives(mk, St.Nodes.Items[m.NodeSlot]); w.OutputNetwork(m.Id, js, cells);
                foreach (int c in cells)
                {
                    int b = w.BeltOn(c); if (b < 0 || w.Pinned(c) || w.BeltPieces.items[b].In != World.Opposite(w.BeltPieces.items[b].Out) || w.TouchesJunction(c)) continue;
                    // only a belt that leads to the refiner: its own tile ahead chain ends there
                    if (!LeadsTo(c, rb.Id)) continue;
                    for (int side = 0; side < 4; side++)
                    {
                        if (side == w.BeltPieces.items[b].Out || side == w.BeltPieces.items[b].In) continue;
                        int z = w.Neighbour(c, side), far = w.Neighbour(c, World.Opposite(side)); if (z < 0 || !w.TileEmpty(z) || w.TouchesJunction(z) || far < 0 || !w.TileEmpty(far)) continue;   // the far side free too: a junction gives there
                        int out2 = w.Neighbour(z, side); if (out2 < 0 || !w.TileEmpty(out2)) continue;
                        var j = sim.Check(new PlaceBuilding(CommandLog.Junction, grid.CellCentre(c), 0));
                        if (j.Ok || j.Reason == Reasons.WalkToBuild || (j.Reason ?? "").StartsWith("not_enough")) ends.Add((grid.CellCentre(z), grid.CellCentre(out2) - grid.CellCentre(z), grid.CellCentre(c)));
                    }
                }
            }
            if (given >= takes - 0.01f) { chain.Why = $"{Words(rk.Name)} takes {takes:0} a minute, its {Words(mk.Name)}s give {given:0}"; return null; }
            foreach (var d in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) })
            {
                var across = new Vec2(-d.y, d.x);
                var beside = EntryTile(rb.Kind, rb.Rotation, rb.Pos, d * -1f); if (!grid.InMap(beside) || !grid.InMap(beside + d)) continue;   // FTT-397: its entry port (rules 150)
                int z = grid.CellOf(beside); if (w.TileEmpty(z) && w.TileEmpty(grid.CellOf(beside + d)) && w.TakesOn(refiner, SideTo(z, grid.CellOf(beside - d)))) ends.Add((beside, d, null));
            }
            if (ends.Count == 0) { chain.Why = "no free side of the refiner and no straight belt to join"; return null; }
            var safe = SafeGrid(); LayoutTry? best = null; float bestLen = float.MaxValue; string refusal = "no free ground"; Vec2? bestJoin = null;
            var heads = Enumerable.Range(0, St.Nodes.High).Where(i => St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == leaf.Item && mk.Works(St.Nodes.Items[i].Kind)).SelectMany(i => MineHeads(i, mk)).Where(q => safe.Contains(((int)Math.Round(q.x), (int)Math.Round(q.y)))).OrderBy(q => Vec2.Dist(q, rb.Pos)).Take(6).ToList();
            foreach (var head in heads)
                for (int turn = 0; turn < 8; turn++)
                {
                    var first = TryLayout(new List<LayoutPiece> { LayoutPiece.Building(mk.Name, new Vec2(0, 0)), LayoutPiece.Belt(new Vec2(mh + 0.5f, row), new Vec2(mh + 1.5f, row)) }, head, turn & 3, turn >= 4, owner);
                    if (!first.Ok) { refusal = $"{first.Refused[0].piece}: {first.Refused[0].why}"; continue; }
                    var leg = first.Pieces[1];
                    foreach (var (beside, away, junction) in ends.OrderBy(e => e.junction == null ? 0 : 1).ThenBy(e => Vec2.Dist(e.beside, leg.To)).Take(12))
                    {
                        if (Math.Abs(beside.x - leg.To.x) + Math.Abs(beside.y - leg.To.y) >= bestLen) continue;
                        var corners = BeltWay(leg.To, beside + away, new HashSet<int>(first.Cells.Concat(Beside(leg)).Append(grid.CellOf(beside))), chain.MaxBelt, owner, LegWay(leg));
                        if (corners == null) { refusal = "no way for the belt to the refiner"; continue; }
                        corners.Add(beside); var legs = LegsOn(leg, corners, out bool grown); if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                        float len = legs.Sum(l => Vec2.Dist(l.At, l.To) + 1); if (len >= bestLen) continue;
                        var t = TryLayout(first.Pieces.Take(grown ? 1 : 2).Concat(legs).ToList(), new Vec2(0, 0), 0, false, owner);
                        if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        if (TurnedRound(t) is LayoutPiece round) { refusal = $"{round}: the rules would lay it the other way, a maker stands beside its end"; continue; }
                        best = t; bestLen = len; bestJoin = junction;
                    }
                }
            chain.Join = bestJoin; chain.Why = best == null ? refusal : "";
            return best;
        }
        /// <summary>
        /// FTT-397 (rules 150): tiles of belt between an extractor and its refiner in a first chain: the refiner takes at one entry tile, so another
        /// input (the forge's coal) or a second mine joins this belt by a junction on a tile of it that touches neither building (2 before).
        /// </summary>
        const int InBelt = 5;
        /// <summary>The first leg the rules would turn round, null when none: they lay a belt from what gives to what takes, so one that ends beside another maker runs away from its taker.</summary>
        LayoutPiece? TurnedRound(LayoutTry t)
        {
            foreach (var p in t.Pieces) if (p.What == PieceWhat.Belt && sim.Check(OrderOf(p)).Reversed) return p;
            // FTT-397: the rules see only what stands; a building of the same plan, not laid yet, that gives on the side facing a leg's last tile
            // turns that leg round as soon as it stands (the abbey's third mine: its belt looped back to end beside the mine itself)
            var grid = sim.World.Grid;
            foreach (var p in t.Pieces.Where(q => q.What == PieceWhat.Belt))
            {
                int end = grid.CellOf(p.To);
                foreach (var b in t.Pieces.Where(q => q.What == PieceWhat.Building))
                {
                    int k = T.FindBuilding(b.Kind); if (k < 0) continue;
                    var cells = CellsOf(b); if (cells.Contains(end)) continue;
                    for (int side = 0; side < 4; side++)
                    {
                        int n = sim.World.Neighbour(end, side);
                        if (n < 0 || !cells.Contains(n)) continue;
                        var facing = grid.CellCentre(end) - grid.CellCentre(n);
                        if (GivesOnSide(k, b.Rotation, facing) && !TakesOnSide(k, b.Rotation, facing)) return p;
                    }
                }
            }
            return null;
        }
        /// <summary>The side of the second tile the first one touches.</summary>
        int SideTo(int from, int to) { for (int d = 0; d < 4; d++) if (sim.World.Neighbour(to, d) == from) return d; return 0; }
        float MineGives(BuildingKind k, Node g) => 60f * (k.FewNodes > 0 ? 1f : sim.World.ExtractSpeedScale) * g.Purity / Math.Max(0.01f, g.SecondsPerItem > 0 ? g.SecondsPerItem : k.SecondsPerItem);
        /// <summary>The belt from this tile runs straight into that building, past nothing else.</summary>
        bool LeadsTo(int cell, int building)
        {
            var w = sim.World; var seen = new HashSet<int>();
            for (int c = cell; c >= 0 && seen.Add(c); )
            {
                int bo = w.BuildingOn(c); if (bo >= 0 && w.Buildings.items[bo].Id == building) return true;
                int p = bo >= 0 ? -1 : w.BeltOn(c); if (p >= 0) { c = w.Neighbour(c, w.BeltPieces.items[p].Out); continue; }
                if (bo < 0 || T.Buildings[w.Buildings.items[bo].Kind].Role != BuildingRole.Merge) return false;
                // a junction: the one way on that is no way in
                int next = -1; for (int d = 0; d < 4; d++) { int n = w.Neighbour(c, d); if (n < 0 || seen.Contains(n)) continue; int np = w.BeltOn(n); if (np >= 0 && w.BeltPieces.items[np].Out != World.Opposite(d)) next = n; }
                c = next;
            }
            return false;
        }
        /// <summary>The tiles at both sides of a leg's end: a way on from it goes straight ahead, or the leg points elsewhere.</summary>
        IEnumerable<int> Beside(LayoutPiece leg)
        {
            var d = leg.To - leg.At; float len = Vec2.Dist(leg.At, leg.To); var side = new Vec2(-d.y / len, d.x / len);
            foreach (var q in new[] { leg.To + side, leg.To - side }) if (sim.World.Grid.InMap(q)) yield return sim.World.Grid.CellOf(q);
        }
        /// <summary>
        /// The free tiles beside a belt that carries goods to the fire and past no tower and no refiner (so no block stops in a sawmill's junction), each
        /// with the way out from it and the belt's own tile, where a junction goes (a belt end does not join another belt's side by itself): his "merge them".
        /// </summary>
        List<(Vec2 beside, Vec2 away, Vec2? junction)> BaseJoins()
        {
            var w = sim.World; var grid = w.Grid; var list = new List<(Vec2, Vec2, Vec2?)>(); var known = new Dictionary<int, bool>();
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                // a straight tile with no junction near: a junction on a corner or beside another cuts or doubles the split
                var b = w.BeltPieces.items[s]; if (w.Pinned(b.Cell) || w.BeltOn(b.Cell) != s || b.In != World.Opposite(b.Out) || w.TouchesJunction(b.Cell)) continue;
                for (int side = 0; side < 4; side++)
                {
                    if (side == b.Out || side == b.In) continue;                       // a side join only: never head on, never from behind into another's end
                    int z = w.Neighbour(b.Cell, side); if (z < 0 || !w.TileEmpty(z) || w.TouchesJunction(z)) continue;
                    int away = w.Neighbour(z, side); if (away < 0 || !w.TileEmpty(away)) continue;
                    if (!known.TryGetValue(s, out bool ok)) known[s] = ok = OnlyFireAfter(b.Cell, s);
                    if (!ok) continue;
                    var j = sim.Check(new PlaceBuilding(CommandLog.Junction, grid.CellCentre(b.Cell), 0));
                    if (j.Ok || j.Reason == Reasons.WalkToBuild || (j.Reason ?? "").StartsWith("not_enough")) list.Add((grid.CellCentre(z), grid.CellCentre(away) - grid.CellCentre(z), grid.CellCentre(b.Cell)));
                }
            }
            return list;
        }
        /// <summary>Goods on this belt piece reach the fire, and no tower or refiner is on the way, by the rules' own pieces (a crossed tile: the one ridden).</summary>
        bool OnlyFireAfter(int cell, int piece)
        {
            var w = sim.World; bool fire = false, other = false; var seen = new HashSet<(int, int)>(); var queue = new Queue<(int c, int p)>();
            seen.Add((cell, piece)); queue.Enqueue((cell, piece));
            void Go(int n, int back)
            {
                if (n < 0) return;
                int bo = w.BuildingOn(n);
                if (bo >= 0)
                {
                    var b = w.Buildings.items[bo]; var role = T.Buildings[b.Kind].Role;
                    if (b.Id == St.Hearthfire.Id) fire = true;
                    else if (role == BuildingRole.Merge) { if (b.Wrecked || b.Rising) other = true; else if (seen.Add((n, -1))) queue.Enqueue((n, -1)); }
                    else other = true;
                    return;
                }
                if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) return;
                int p = w.PieceTouching(n, back);
                if (p < 0 || w.BeltPieces.items[p].Out == back || (w.BeltPieces.items[p].In != back && !w.BeltJoins(n, back))) return;
                if (seen.Add((n, p))) queue.Enqueue((n, p));
            }
            while (queue.Count > 0 && seen.Count < 600 && !other)
            {
                var (c, p) = queue.Dequeue();
                if (p < 0) { for (int d = 0; d < 4; d++) Go(w.Neighbour(c, d), World.Opposite(d)); continue; }
                int o = w.BeltPieces.items[p].Out; Go(w.Neighbour(c, o), World.Opposite(o));
            }
            return fire && !other;
        }
        /// <summary>The free tiles along the fire's edge, each with the way out from it.</summary>
        List<(Vec2 beside, Vec2 away, Vec2? junction)> FireEdge()
        {
            var w = sim.World; var grid = w.Grid; var list = new List<(Vec2, Vec2, Vec2?)>(); var fire = St.Hearthfire;
            for (int x = -8; x <= 8; x++)
                for (int y = -8; y <= 8; y++)
                {
                    var c = grid.CellCentre(grid.CellOf(fire.Pos + new Vec2(x, y))); int cell = grid.CellOf(c);
                    if (!w.TileEmpty(cell)) continue;
                    for (int side = 0; side < 4; side++)
                    {
                        int n = w.Neighbour(cell, side); if (n < 0) continue;
                        if (w.BuildingOn(n) < 0 || w.Buildings.items[w.BuildingOn(n)].Id != fire.Id) continue;
                        if (!w.DoorAt(w.BuildingOn(n), n, World.Opposite(side))) continue;   // FTT-397 (rules 150): the fire takes at its doors only
                        int away = w.Neighbour(cell, World.Opposite(side)); if (away < 0 || !w.TileEmpty(away)) continue;
                        list.Add((c, grid.CellCentre(away) - c, null));
                    }
                }
            return list;
        }
        /// <summary>Straight legs for these corners: each leg ends on the tile before the next corner, the next one starts on it; null when one is a single tile.</summary>
        static List<LayoutPiece>? LegsOf(List<Vec2> corners)
        {
            var legs = new List<LayoutPiece>(); var tiles = new List<Vec2>();
            for (int i = 0; i + 1 < corners.Count; i++)
            {
                var d = corners[i + 1] - corners[i]; float len = Vec2.Dist(corners[i], corners[i + 1]); if (len < 0.5f) continue;
                var u = new Vec2(d.x / len, d.y / len);
                var end = i + 2 < corners.Count ? corners[i + 1] - u : corners[i + 1];
                if (Vec2.Dist(corners[i], end) < 0.5f) return null;
                legs.Add(LayoutPiece.Belt(corners[i], end));
            }
            return legs;
        }

        /// <summary>The stone chain the brain asks: blocks to the pile, as the rows make them, one mine and one mason first.</summary>
        ChainNode? StoneChain() => PlanChain(sim, T.Items.Find("block"), 1, k => !Barred(T.Buildings[k].Name));
        bool ChainStands() => stone.Try != null && stone.Done;

        /// <summary>need:stone can start now: by day, 45 s or more before the night, its kinds allowed and open at this fire level, ground for it, the pile pays the first chain's buildings.</summary>
        int StoneRoom()
        {
            if (stone.Try != null && !stone.Done && stone.Try.Next > 0) return 0;   // it is being laid to its end
            if (St.Clock.Phase != Phase.Day || SecondsToNight() < 45) return 0;
            var root = StoneChain();
            if (root == null) return 0;
            // the rules' own word on the level: locked kinds are no plan yet, and nothing is planned for them
            foreach (var n in root.All()) if (St.Hearthfire.Level < T.Buildings[n.Kind].Level) { Blocked("need:stone", $"{Words(T.Buildings[n.Kind].Name)} opens at fire level {T.Buildings[n.Kind].Level}"); return 0; }
            if (ChainRoom(root, ChainEnd.Pile) == 0) { Blocked("need:stone", stone.Why); return 0; }
            foreach (var it in stone.Try!.Price)
            {
                float have = St.PileByItem[it.Key];
                if (have >= it.Value) continue;
                Blocked("need:stone", $"not_enough_{T.Items[it.Key]} ({have:0} of {it.Value:0})"); return 0;
            }
            return 1;
        }
        void StoneNeed(string need) { var step = LayChain(need, StoneChain(), ChainEnd.Pile, out var why); if (step != LayoutStep.Laid && step != LayoutStep.Done) Blocked(need, why); }
        /// <summary>A chain begun is laid to its end, by day and dusk, whatever the scores say now: half a chain brings nothing.</summary>
        void StoneOn()
        {
            if (stone.Try == null || stone.Done || stone.Try.Next == 0 || St.Clock.Phase == Phase.Night) return;
            Run("need:stone", () => StoneNeed("need:stone"));
        }

        /// <summary>How many of the root's makers a plan finds ground for now (0 none, why in LastChainWhy; 1 the first chain). Lays nothing. Kept 10 s.</summary>
        /// <summary>
        /// Where an extractor may stand to work this ground: on it when the rules take it there (a quarry), else on a ring just off its rock, as near as
        /// its size allows and one tile further, eight ways, each within its work radius and taken by the rules (FTT-116: the abbey's ore is 2.5 m wide).
        /// </summary>
        IEnumerable<Vec2> MineHeads(int node, BuildingKind mk)
        {
            var n = St.Nodes.Items[node];
            bool Goes(Vec2 at) { var r = sim.Check(new PlaceBuilding(mk.Name, at, 0)); return r.Ok || r.Reason == Reasons.WalkToBuild || (r.Reason ?? "").StartsWith("not_enough"); }
            // a rock no wider than the extractor and a tile: on it (its belt starts off the rock); a wider one: beside it
            if (n.Radius <= mk.Size / 2 + 1) { if (Goes(n.Pos)) yield return n.Pos; yield break; }
            int k = T.FindBuilding(mk.Name);
            if (OnNode(k)) { foreach (var q in OnNodeSpots(k, n.Pos, 0)) if (Goes(q)) yield return q; yield break; }   // FTT-397: rules 146, a wide rock too: on it, not beside it
            float near = (float)Math.Ceiling(n.Radius + mk.Size / 2 + 0.5f);
            for (float d = near; d <= near + 1 && d <= mk.WorkRadius; d++)
                foreach (var u in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1), new Vec2(1, 1), new Vec2(1, -1), new Vec2(-1, 1), new Vec2(-1, -1) })
                    if (sim.World.Grid.InMap(n.Pos + u * d) && NearestNode(n.Pos + u * d, mk) == node && Goes(n.Pos + u * d)) yield return n.Pos + u * d;
        }
        /// <summary>The ground this extractor works that is nearest this point: the rules give an extractor the nearest ground to its middle, so a spot beside one rock may work another.</summary>
        int NearestNode(Vec2 at, BuildingKind mk)
        {
            int best = -1; float d = float.MaxValue;
            for (int i = 0; i < St.Nodes.High; i++) if (St.Nodes.IsAlive(i) && mk.Works(St.Nodes.Items[i].Kind) && Vec2.Dist(St.Nodes.Items[i].Pos, at) < d) { d = Vec2.Dist(St.Nodes.Items[i].Pos, at); best = i; }
            return best;
        }
        int ChainRoom(Chain chain, ChainNode? root, ChainEnd to)
        {
            if (root == null) { chain.Why = "no row makes it or no ground of this map holds it"; return 0; }
            if (to != ChainEnd.Pile) { chain.Why = "only the pile so far"; return 0; }
            if (chain.Try != null && !chain.Done) return 1;
            // what the last plan ordered stands before more is planned (the hero may still be walking to it): ordered again once a minute
            if (chain.Try != null && chain.Try.Pieces.Where(p => p.What == PieceWhat.Building && !StandsAt(p)).Select(p => (LayoutPiece?)p).FirstOrDefault() is LayoutPiece late)
            {
                chain.Why = $"{Words(late.Kind)} at ({late.At.x:0.#},{late.At.y:0.#}) is not built yet";
                if (St.Clock.Phase != Phase.Night && sim.TickCount - chain.LateAt >= 60 * SimTime.TicksPerSecond) { if (chain.LateAt >= 0) sim.Apply(OrderOf(late)); chain.LateAt = sim.TickCount; }
                return 0;
            }
            chain.LateAt = -1;
            if (chain.TriedAt >= 0 && sim.TickCount - chain.TriedAt < 10 * SimTime.TicksPerSecond) return 0;
            chain.TriedAt = sim.TickCount;
            var plan = chain.First ? PlanNextMine(chain, root, chain.Owner) : PlanFirstChain(chain, root, chain.Owner);
            if (plan == null) return 0;
            chain.Try = plan; chain.Done = false;
            Reserve(chain.Owner, chain.Try); chain.Ordered.Clear();
            foreach (var p in chain.Try.Pieces.Where(p => p.What == PieceWhat.Building)) chain.Ordered.Add(T.FindBuilding(p.Kind));
            return 1;
        }
        /// <summary>The stone chain's room (tests and need:stone).</summary>
        public int ChainRoom(ChainNode? root, ChainEnd to) => ChainRoom(stone, root, to);
        /// <summary>One piece of the stone chain laid.</summary>
        public LayoutStep LayChain(string need, ChainNode? root, ChainEnd to, out string why) => LayChain(stone, need, root, to, out why);
        /// <summary>One piece of the chain laid (LayoutStep: Laid, Waiting with why, Done, Refused: the plan is dropped and made again).</summary>
        LayoutStep LayChain(Chain chain, string need, ChainNode? root, ChainEnd to, out string why)
        {
            if (ChainRoom(chain, root, to) == 0 || chain.Try == null) { why = chain.Why; return LayoutStep.Refused; }
            // FTT-397: all its pieces lie: first the junctions where another input joins the refiner's one in belt
            if (chain.Try.Next >= chain.Try.Pieces.Count && chain.Feeds.Count > 0)
            {
                var feed = chain.Feeds[0]; var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, feed, 0));
                if (!j.Ok) { why = "the junction on the in belt: " + j.Reason; return (j.Reason ?? "").StartsWith("not_enough") || j.Reason == Reasons.WalkToBuild ? LayoutStep.Waiting : LayoutStep.Refused; }
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({feed.x:0.#},{feed.y:0.#}) joins a second input onto the refiner's in belt");
                chain.Feeds.RemoveAt(0); why = ""; return LayoutStep.Laid;
            }
            // all its pieces lie: the junction on the base belt last, then goods run on
            if (chain.Try.Next >= chain.Try.Pieces.Count && chain.Join is Vec2 join)
            {
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, join, 0));
                if (!j.Ok) { why = "the junction on the base belt: " + j.Reason; return (j.Reason ?? "").StartsWith("not_enough") || j.Reason == Reasons.WalkToBuild ? LayoutStep.Waiting : LayoutStep.Refused; }
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({join.x:0.#},{join.y:0.#}) takes the chain onto the base belt");
                chain.Join = null; why = ""; return LayoutStep.Laid;
            }
            // a tree that was cut bare when the chain was planned may have grown back on its ground since: felled too when no camp needs it
            for (int i = chain.Try.Next; i < chain.Try.Pieces.Count; i++)
            {
                var p = chain.Try.Pieces[i]; var trees = new List<Blocker>();
                if (p.What == PieceWhat.Building) trees.AddRange(sim.PlacementBlockers(T.FindBuilding(p.Kind), p.At, p.Rotation)); else if (p.What == PieceWhat.Belt) sim.World.LineBlockers(p.At, p.To, false, 0, 0, trees);
                foreach (var b in trees) if (b.Kind == "tree" && !chain.Try.Trees.Contains(b.Id) && MayFell(b.At)) chain.Try.Trees.Add(b.Id);
            }
            var step = LayNext(chain.Try, need, out why);
            if (step == LayoutStep.Laid) { var p = chain.Try.Pieces[chain.Try.Next - 1]; if (p.What == PieceWhat.Building) chain.Ordered.Remove(T.FindBuilding(p.Kind)); }
            if (step == LayoutStep.Done) { chain.Done = chain.First = true; chain.Ordered.Clear(); }
            if (step == LayoutStep.Laid) chain.RefusedAt = -1;
            // a refusal once something lies waits: a tree still falling or a unit passing reads "blocked" for a moment (round 90: a lone mine was left)
            if (step == LayoutStep.Refused && chain.Try.Next > 0)
            {
                if (chain.RefusedAt < 0) chain.RefusedAt = sim.TickCount;
                if (sim.TickCount - chain.RefusedAt < 60 * SimTime.TicksPerSecond) return LayoutStep.Waiting;
            }
            // the ground changed: the plan is dropped and made again (what was laid stays, the red watch sees to a maker with no way out)
            if (step == LayoutStep.Refused) { chain.RefusedAt = -1; Release(chain.Owner); chain.Try = null; chain.Join = null; chain.Feeds.Clear(); chain.Ordered.Clear(); chain.TriedAt = sim.TickCount; }
            return step;
        }

        /// <summary>What the ordered makers of the stone chain still have to pay of this item: nothing else may spend it (fight's LeftOver asks).</summary>
        public int StoneKept(int item) => stone.Ordered.Sum(k => T.Buildings[k].Cost.Count(item));

        static void StoneNames(List<(string, string)> names)
        {
            names.Add(("stone:blocks:rate", "blocks a minute the standing masons give, held to what the standing mines bring"));
            names.Add(("stone:blocks:seconds", "seconds until the pile holds the blocks the fire's next level asks, at that rate (0: it holds them or asks none, 999: never)"));
            names.Add(("stone:mines:spots", "quarries in reach of the camps' ground, out of the archers' reach, that could take a mine now (the fire's level counts)"));
            names.Add(("wood:rate:now", "wood a minute the standing camps can make this season: their trees' regrowth by the rows, held to a camp's pace"));
            names.Add(("wood:rate:next", "the same at the first night of the next season (equal when none comes)"));
        }
        int stoneTick0 = -1; float stoneRate, stoneSeconds, stoneSpots, woodNow, woodNext;
        void MeasureStone(List<(string, string, float)> facts)
        {
            if (stoneTick0 < 0 || sim.TickCount - stoneTick0 >= 10 * SimTime.TicksPerSecond)
            {
                stoneTick0 = sim.TickCount;
                int block = T.Items.Find("block"), stone = T.Items.Find("stone");
                stoneRate = Math.Min(ChainGives(block), BlocksFrom(ChainGives(stone), block, stone));
                int lacks = 0; var missing = sim.Check(new GrowHearthfire()).Missing;
                if (missing != null && block >= 0) missing.TryGetValue(T.Items[block], out lacks);
                stoneSeconds = lacks <= 0 ? 0 : stoneRate <= 0 ? 999 : Math.Min(999, 60f * lacks / stoneRate);
                stoneSpots = MineSpots(stone); (woodNow, woodNext, _) = WoodRates();
            }
            facts.Add(("stone:blocks:rate", "", stoneRate)); facts.Add(("stone:blocks:seconds", "", stoneSeconds)); facts.Add(("stone:mines:spots", "", stoneSpots)); facts.Add(("wood:rate:now", "", woodNow)); facts.Add(("wood:rate:next", "", woodNext));
        }
        /// <summary>What the standing makers of an item could give of it a minute, all fed.</summary>
        float ChainGives(int item)
        {
            float sum = 0;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (item < 0 || !St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s]; var k = T.Buildings[b.Kind];
                if (b.Wrecked || b.Rising || b.Paused) continue;
                if (k.Role == BuildingRole.Extractor && b.NodeSlot >= 0 && St.Nodes.IsAlive(b.NodeSlot) && St.Nodes.Items[b.NodeSlot].Item == item)
                {
                    var g = St.Nodes.Items[b.NodeSlot];
                    sum += 60f * (k.FewNodes > 0 ? 1f : sim.World.ExtractSpeedScale) * g.Purity / Math.Max(0.01f, g.SecondsPerItem > 0 ? g.SecondsPerItem : k.SecondsPerItem);
                }
                if (k.Role == BuildingRole.Refiner)
                    foreach (var r in k.Recipes) { int o = Array.IndexOf(r.Out, item); if (o >= 0) { sum += 60f * sim.World.RefinerSpeedScale / Math.Max(0.1f, r.Seconds) * r.OutCount[o]; break; } }
            }
            return sum;
        }
        /// <summary>The blocks that much stone a minute becomes, by the row that makes blocks of it (0 when none does).</summary>
        float BlocksFrom(float stoneRate, int block, int stone)
        {
            if (block < 0 || stone < 0) return 0;
            foreach (int k in Enumerable.Range(0, T.Buildings.Count).Where(i => !T.Buildings[i].Retired && T.Buildings[i].Role == BuildingRole.Refiner))
                foreach (var r in T.Buildings[k].Recipes)
                {
                    int o = Array.IndexOf(r.Out, block), i = Array.IndexOf(r.In, stone);
                    if (o >= 0 && i >= 0) return stoneRate / Math.Max(1, r.InCount[i]) * r.OutCount[o];
                }
            return 0;
        }
        /// <summary>Grounds of the item that a mine row could stand on now, on a safe cell, with the fire's level.</summary>
        int MineSpots(int item)
        {
            int n = 0; var safe = SafeGrid();
            for (int i = 0; item >= 0 && i < St.Nodes.High; i++)
            {
                if (!St.Nodes.IsAlive(i) || St.Nodes.Items[i].Item != item) continue;
                var p = St.Nodes.Items[i].Pos;
                if (!safe.Contains(((int)Math.Round(p.x), (int)Math.Round(p.y)))) continue;
                foreach (int k in Enumerable.Range(0, T.Buildings.Count))
                {
                    var row = T.Buildings[k];
                    if (row.Retired || row.Role != BuildingRole.Extractor || Barred(row.Name) || !row.Works(St.Nodes.Items[i].Kind)) continue;
                    var c = sim.Check(new PlaceBuilding(row.Name, p, 0));
                    if (c.Ok || c.Reason == Reasons.WalkToBuild || (c.Reason ?? "").StartsWith("not_enough")) { n++; break; }
                }
            }
            return n;
        }
        static int Times(float asked, float each) => Math.Max(1, (int)Math.Ceiling(asked / Math.Max(0.001f, each) - 0.0001f));

        /// <summary>
        /// What one such extractor gives of the item a minute on the ground of this map it can work, the mean over that ground (its purity and own
        /// seconds, the rules' own sum in World.Belts); 0 when no ground holds it.
        /// </summary>
        static float GroundGives(Sim sim, BuildingKind row, int item)
        {
            var st = sim.State; float sum = 0; int n = 0;
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                var g = st.Nodes.Items[i];
                if (g.Item != item || !row.Works(g.Kind)) continue;
                sum += 60f * (row.FewNodes > 0 ? 1f : sim.World.ExtractSpeedScale) * g.Purity / Math.Max(0.01f, g.SecondsPerItem > 0 ? g.SecondsPerItem : row.SecondsPerItem); n++;
            }
            return n == 0 ? 0 : sum / n;
        }
    }
}
