#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov, his film game ("it ends up feeding planks to turret ... it fed it planks so they didn't shoot"): which goods run where, by item and
    /// tower row, never by a name. One reading of "takes" for the whole bot. A wrong route is a maker's goods led to a tower that cannot take
    /// them: a belt that runs into it, or a junction touching it. A belt that only passes by a tower is none (it keeps going).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>The tower's row shoots this item.</summary>
        public static bool Takes(BuildingKind tower, int item) => item >= 0 && tower.FeedByItem != null && item < tower.FeedByItem.Length && tower.FeedByItem[item] != null;

        /// <summary>The items a maker gives: a refiner's recipes, an extractor's rock or trees. Empty when not known.</summary>
        public static IEnumerable<int> GoodsOf(Sim sim, Building b)
        {
            var T = sim.Content.Tables; var k = T.Buildings[b.Kind];
            if (k.Role == BuildingRole.Refiner) return k.Recipes.SelectMany(r => r.Out).Distinct();
            if (k.Role != BuildingRole.Extractor) return Enumerable.Empty<int>();
            var n = sim.World.Nodes;
            int item = b.NodeSlot >= 0 && b.NodeSlot < n.High && n.IsAlive(b.NodeSlot) ? n.Items[b.NodeSlot].Item : k.Name == "lumber_camp" ? T.Items.Find("wood") : -1;
            return item < 0 ? Enumerable.Empty<int>() : new[] { item };
        }

        /// <summary>The towers a belt tile or a junction hands its goods to: the one the belt runs into, the ones the junction touches. Building slots.</summary>
        static IEnumerable<int> TowersAfter(World w, int cell)
        {
            var T = w.Tables; bool junction = w.BuildingOn(cell) >= 0;
            if (!junction && w.BeltOn(cell) < 0) yield break;
            int o = junction ? -1 : w.BeltPieces.items[w.BeltOn(cell)].Out;
            for (int side = 0; side < 4; side++)
            {
                if (!junction && side != o) continue;
                int n = w.Neighbour(cell, side), bo = n < 0 ? -1 : w.BuildingOn(n);
                if (bo >= 0 && !w.Buildings.items[bo].Wrecked && T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Tower) yield return bo;
            }
        }

        /// <summary>Every wrong route standing now: the maker, the item, the tower that cannot take it, the tile that hands it over.</summary>
        public static List<(int maker, int item, int tower, int cell)> WrongRoutes(Sim sim)
        {
            var w = sim.World; var T = sim.Content.Tables; var list = new List<(int, int, int, int)>();
            var js = new List<int>(); var cells = new List<int>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                var goods = b.Wrecked ? new List<int>() : GoodsOf(sim, b).ToList();
                if (goods.Count == 0) continue;
                w.OutputNetwork(b.Id, js, cells);
                foreach (int c in cells.Concat(js.Select(j => w.Buildings.TryResolve(j, out int x) ? w.Grid.CellOf(w.Buildings.items[x].Pos) : -1)).Where(c => c >= 0))
                    foreach (int t in TowersAfter(w, c))
                        foreach (int g in goods.Where(g => !Takes(T.Buildings[w.Buildings.items[t].Kind], g))) list.Add((b.Id, g, w.Buildings.items[t].Id, c));
            }
            return list;
        }

        /// <summary>
        /// Every belt the bot lays to join or feed (from: the maker it is for, 0 for none): refused before it is laid when it would pass beside
        /// another maker whose goods a tower it reaches cannot take. LeadsWrong asks only about the maker the belt is for, and a laid belt takes
        /// time to come down (26 Nov, FTT-200, seeds 109 and 128 together, dusk 3: a camp's belt ran past a mine, stone reached the arrow branch and
        /// the goods watch took seven towers down; test lines no-belt-past-a-mine-onto-a-tower-line).
        /// </summary>
        Result LayBelt(List<Vec2> pts, int from = 0) => PassesWrongMaker(pts, from) ? Result.Fail("wrong_goods") : sim.Apply(new PlaceBelt(pts));

        /// <summary>
        /// The towers this belt delivers to (after the junction or at the tower it ends on) and the goods that would come onto it on the way: from
        /// a maker beside it other than from, and from any belt that runs into one of its tiles or already lies on one (followed back to its makers).
        /// </summary>
        bool PassesWrongMaker(List<Vec2> pts, int from)
        {
            var w = sim.World; var grid = w.Grid; var cells = new List<int>(); w.BeltCells(pts, cells);
            if (cells.Count == 0 || pts.Count < 2) return false;
            var towers = new HashSet<int>(); var d = pts[^1] - pts[^2];
            foreach (int e in new[] { cells[^1], grid.CellOf(pts[^1] + new Vec2(Math.Sign(d.x), Math.Sign(d.y)) * grid.CellSize) })
            {
                int bo = e < 0 ? -1 : w.BuildingOn(e); if (bo < 0) continue;
                var role = T.Buildings[w.Buildings.items[bo].Kind].Role;
                if (role == BuildingRole.Tower) towers.Add(bo); else if (role == BuildingRole.Merge) Downstream(e, towers);
            }
            if (towers.Count == 0) return false;
            var on = new HashSet<int>(cells); var goods = new HashSet<int>();
            foreach (int c in cells)
            {
                if (w.BuildingOn(c) < 0 && w.BeltOn(c) is int here && here >= 0) GoodsUpstream(here, goods);
                for (int side = 0; side < 4; side++)
                {
                    int n = w.Neighbour(c, side); if (n < 0 || on.Contains(n)) continue;
                    int bo = w.BuildingOn(n);
                    if (bo >= 0) { if (w.Buildings.items[bo].Id != from) goods.UnionWith(GoodsOf(sim, w.Buildings.items[bo])); continue; }
                    int p = w.BeltOn(n);
                    if (p >= 0 && w.Neighbour(n, w.BeltPieces.items[p].Out) == c) GoodsUpstream(p, goods);
                }
            }
            return goods.Any(g => towers.Any(t => !Takes(T.Buildings[w.Buildings.items[t].Kind], g)));
        }

        /// <summary>The goods of the makers a belt piece is fed by, followed back piece by piece (a junction on the way ends that branch).</summary>
        void GoodsUpstream(int piece, HashSet<int> goods)
        {
            var w = sim.World; var seen = new HashSet<int>(); var queue = new Queue<int>(); queue.Enqueue(piece);
            while (queue.Count > 0 && seen.Count < 400)
            {
                int p = queue.Dequeue(); if (!w.BeltPieces.IsAlive(p) || !seen.Add(p)) continue;
                int c = w.BeltPieces.items[p].Cell, m = w.Neighbour(c, w.BeltPieces.items[p].In); if (m < 0) continue;
                int bo = w.BuildingOn(m);
                if (bo >= 0) { goods.UnionWith(GoodsOf(sim, w.Buildings.items[bo])); continue; }
                int q = w.BeltOn(m);
                if (q >= 0 && w.Neighbour(m, w.BeltPieces.items[q].Out) == c) queue.Enqueue(q);
            }
        }

        /// <summary>The maker's goods put on this tile would go on to a tower that cannot take one of them.</summary>
        bool LeadsWrong(int maker, int cell)
        {
            if (!St.Buildings.TryResolve(maker, out int m)) return false;
            var towers = new HashSet<int>(); Downstream(cell, towers);
            return GoodsOf(sim, St.Buildings.Items[m]).Any(g => towers.Any(t => !Takes(T.Buildings[St.Buildings.Items[t].Kind], g)));
        }

        /// <summary>
        /// After whatever was laid last round: a wrong route is cleared. The belt that runs into the tower is taken up; at a junction touching it
        /// the tower goes when the bot built it. One met for the first time goes at once, one that could not be reached is asked again by day.
        /// The map's own belts and towers stay.
        /// </summary>
        readonly HashSet<(int, int, int)> wrongSeen = new HashSet<(int, int, int)>();
        void GoodsWatch()
        {
            if (mapBelts == null) return;
            foreach (var (_, item, tower, cell) in WrongRoutes(sim))
            {
                if (!wrongSeen.Add((item, tower, cell)) && St.Clock.Phase == Phase.Night) continue;
                if (!St.Buildings.TryResolve(tower, out int ts)) continue;
                var at = sim.World.Grid.CellCentre(cell); var b = St.Buildings.Items[ts];
                string what = $"wrong item on its branch ({T.Items[item]}): {Words(T.Buildings[b.Kind].Name)} at ({b.Pos.x:0.#},{b.Pos.y:0.#})", did = "";
                int p = sim.World.BuildingOn(cell) >= 0 ? -1 : sim.World.BeltOn(cell);
                if (p >= 0) { int bid = sim.World.BeltPieces.items[p].Id; if (!mapBelts.Contains(bid) && sim.Apply(new RemoveBeltRun(bid)).Ok) did = "the belt into it is taken up"; }
                if (did == "" && extras.Where(x => ids.TryGetValue(x.key, out int id) && id == tower).Select(x => x.key).FirstOrDefault() is string key && sim.Apply(new Remove(tower)).Ok)
                { did = "the tower is taken down"; TakenDown++; extras.RemoveAll(x => x.key == key); ids.Remove(key); }
                if (did != "") Did("red", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {what}, by the tile ({at.x:0.#},{at.y:0.#}): {did}");
            }
        }

        /// <summary>
        /// A tower cut off from goods it can shoot by goods it cannot: one lies on the belt tile before it, or before the junction touching it.
        /// </summary>
        public static int WrongItemBefore(Sim sim, int tower)
        {
            var w = sim.World; if (!w.Buildings.TryResolve(tower, out int ts)) return -1;
            var k = sim.Content.Tables.Buildings[w.Buildings.items[ts].Kind];
            for (int i = 0; i < w.BeltItems.High; i++)
            {
                if (!w.BeltItems.IsAlive(i) || Takes(k, w.BeltItems.Item[i])) continue;
                if (EndsAt(w, w.BeltItems.Piece[i]).Contains(ts)) return w.BeltItems.Item[i];
            }
            return -1;
        }
        /// <summary>
        /// The towers where the run of a belt piece ends: followed piece by piece to what it runs into, up to and with the first junction. On a
        /// crossed tile the piece the goods ride, never the belt below or above it (test wrong-goods-cross-a-tower-belt).
        /// </summary>
        static List<int> EndsAt(World w, int piece)
        {
            var seen = new HashSet<int>();
            while (piece >= 0 && w.BeltPieces.IsAlive(piece) && seen.Add(piece))
            {
                int o = w.BeltPieces.items[piece].Out, n = w.Neighbour(w.BeltPieces.items[piece].Cell, o); if (n < 0) break;
                int bo = w.BuildingOn(n);
                if (bo >= 0)
                {
                    var role = w.Tables.Buildings[w.Buildings.items[bo].Kind].Role;
                    return role == BuildingRole.Tower ? new List<int> { bo } : role == BuildingRole.Merge ? TowersAfter(w, n).ToList() : new List<int>();
                }
                if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) break;
                piece = w.PieceTouching(n, World.Opposite(o));
            }
            return new List<int>();
        }

        /// <summary>
        /// The proof for the game record: goods on a belt that ends at a tower that cannot take them, per day and item. Entered: how many came
        /// onto such a belt. Seconds: how long they stood or rode there, all added up. First: the second of the game and the place. Read once a second.
        /// </summary>
        public sealed class WrongGoods
        {
            public readonly SortedDictionary<string, int> Entered = new SortedDictionary<string, int>(StringComparer.Ordinal), Seconds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public string First = "";
            readonly Dictionary<int, int> on = new Dictionary<int, int>();   // belt item slot, the item it held the second before
            public void Observe(Sim sim)
            {
                if (sim.TickCount % SimTime.TicksPerSecond != 0) return;
                var w = sim.World; var T = w.Tables; var ends = new Dictionary<int, List<int>>();
                var now = new HashSet<int>();
                for (int i = 0; i < w.BeltItems.High; i++)
                {
                    if (!w.BeltItems.IsAlive(i)) continue;
                    int cell = w.BeltPieces.items[w.BeltItems.Piece[i]].Cell, item = w.BeltItems.Item[i];
                    int piece = w.BeltItems.Piece[i];
                    if (!ends.TryGetValue(piece, out var e)) ends[piece] = e = EndsAt(w, piece);
                    if (e.Count == 0 || !e.Any(t => !Takes(T.Buildings[w.Buildings.items[t].Kind], item))) continue;
                    string name = T.Items[item]; now.Add(i);
                    Seconds[name] = Seconds.TryGetValue(name, out int s) ? s + 1 : 1;
                    if (!on.TryGetValue(i, out int was) || was != item) Entered[name] = Entered.TryGetValue(name, out int n) ? n + 1 : 1;
                    on[i] = item;
                    if (First == "") { var p = w.Grid.CellCentre(cell); First = $"{name} t={sim.TickCount / SimTime.TicksPerSecond}s ({p.x:0.#},{p.y:0.#})"; }
                }
                foreach (int i in on.Keys.Where(i => !now.Contains(i)).ToList()) on.Remove(i);
            }
        }

        /// <summary>
        /// The other proof for the game record (wood probe, round 90: a junction beside the fire sent half of 56 wood a minute into it while the towers
        /// of its branch stood empty): goods that leave a split toward the base or a refiner only, while a tower another way out leads to is short of
        /// them (the game's own low or empty light) and takes them. Wanted none. Counted item by item, only while a tower behind a split is
        /// short: onto a belt, the tile after the junction; straight into the fire, what its belts bring less what leaves by belts (so one in the junction counts a moment early).
        /// </summary>
        public sealed class SplitLeaks
        {
            public readonly SortedDictionary<string, float> Items = new SortedDictionary<string, float>(StringComparer.Ordinal);   // by the junction's place
            public string First = "";
            readonly Dictionary<(int cell, int side), HashSet<int>> leaks = new Dictionary<(int, int), HashSet<int>>();   // a way out that leaks, and the items the short towers take
            readonly Dictionary<int, HashSet<int>> direct = new Dictionary<int, HashSet<int>>();                           // a junction beside the fire, the same
            int readAt = -1;
            public int Watching => leaks.Count + direct.Count;

            readonly Dictionary<int, int> before = new Dictionary<int, int>();   // belt item slot, the piece it was on the tick before
            int beforeAt = -1;
            /// <summary>Every tick. Nothing to do while no tower behind a split is short.</summary>
            public void Observe(Sim sim)
            {
                var w = sim.World;
                if (readAt < 0 || sim.TickCount - readAt >= 2 * SimTime.TicksPerSecond) { Read(sim); readAt = sim.TickCount; }
                if (leaks.Count == 0 && direct.Count == 0) { before.Clear(); beforeAt = -1; return; }
                // the pieces around the splits: what comes onto one out of the junction, what leaves one into it
                var outOf = new Dictionary<int, (int cell, HashSet<int> items, bool leak)>(); var into = new Dictionary<int, (int cell, HashSet<int> items)>();
                foreach (var ((cell, side), items) in leaks) { int p = Beside(w, cell, side); if (p >= 0 && w.BeltPieces.items[p].Out != World.Opposite(side)) outOf[p] = (cell, items, true); }
                foreach (var (cell, items) in direct)
                    for (int side = 0; side < 4; side++)
                    {
                        int p = Beside(w, cell, side); if (p < 0) continue;
                        if (w.BeltPieces.items[p].Out == World.Opposite(side)) into[p] = (cell, items);
                        else if (!outOf.ContainsKey(p)) outOf[p] = (cell, items, false);
                    }
                var now = new Dictionary<int, int>();
                for (int i = 0; i < w.BeltItems.High; i++) if (w.BeltItems.IsAlive(i) && (outOf.ContainsKey(w.BeltItems.Piece[i]) || into.ContainsKey(w.BeltItems.Piece[i]))) now[i] = w.BeltItems.Piece[i];
                if (beforeAt == sim.TickCount - 1)
                {
                    foreach (var kv in now)
                        if (outOf.TryGetValue(kv.Value, out var o) && o.items.Contains(w.BeltItems.Item[kv.Key]) && !(before.TryGetValue(kv.Key, out int was) && was == kv.Value))
                            Add(sim, o.cell, w.BeltItems.Item[kv.Key], o.leak ? 1 : -1);   // beside the fire an item that leaves by a belt did not go into it
                    foreach (var kv in before)
                        if (into.TryGetValue(kv.Value, out var f) && !(now.TryGetValue(kv.Key, out int still) && still == kv.Value)) Add(sim, f.cell, f.items.First(), 1);
                }
                before.Clear(); foreach (var kv in now) before[kv.Key] = kv.Value; beforeAt = sim.TickCount;
            }
            static int Beside(World w, int cell, int side)
            {
                int n = w.Neighbour(cell, side);
                return n < 0 || w.BuildingOn(n) >= 0 || (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) ? -1 : w.PieceTouching(n, World.Opposite(side));
            }
            void Add(Sim sim, int cell, int item, float n)
            {
                var c = sim.World.Grid.CellCentre(cell); string at = $"({c.x:0.#},{c.y:0.#})";
                // a junction beside the fire: in less out is added up with its sign
                Items[at] = (Items.TryGetValue(at, out float v) ? v : 0) + n;
                if (First == "" && Items[at] > 3) First = $"{sim.World.Tables.Items[item]} t={sim.TickCount / SimTime.TicksPerSecond}s {at}";
            }
            /// <summary>The splits now: for each junction the ways that lead to a tower that is short, and the ways that lead to none.</summary>
            void Read(Sim sim)
            {
                leaks.Clear(); direct.Clear();
                var w = sim.World; var T = w.Tables; int fire = sim.State.Hearthfire.Id;
                for (int s = 0; s < w.Buildings.High; s++)
                {
                    if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked || w.Buildings.items[s].Rising || T.Buildings[w.Buildings.items[s].Kind].Role != BuildingRole.Merge) continue;
                    int cell = w.Grid.CellOf(w.Buildings.items[s].Pos); var wanted = new HashSet<int>(); var plain = new List<(int side, bool direct)>();
                    for (int side = 0; side < 4; side++)
                    {
                        int n = w.Neighbour(cell, side); if (n < 0) continue;
                        var (towers, base_) = Ahead(w, cell, side, fire);
                        foreach (int t in towers)
                        {
                            w.LightOfId(w.Buildings.items[t].Id, out var why);
                            if (why != LightReason.EmptyShots && why != LightReason.LowShots && why != LightReason.FeedSlow) continue;
                            var k = T.Buildings[w.Buildings.items[t].Kind];
                            for (int i = 0; i < T.Items.Count; i++) if (Takes(k, i)) wanted.Add(i);
                        }
                        if (towers.Count == 0 && base_) plain.Add((side, w.BuildingOn(n) >= 0 && w.Buildings.items[w.BuildingOn(n)].Id == fire));
                    }
                    if (wanted.Count == 0) continue;
                    foreach (var (side, dir) in plain) if (dir) direct[cell] = wanted; else leaks[(cell, side)] = wanted;
                }
            }
            /// <summary>What a way out of a junction leads to, by the rules' own pieces (a crossed tile: the one ridden): its towers, and the fire or a refiner.</summary>
            static (HashSet<int> towers, bool base_) Ahead(World w, int cell, int side, int fire)
            {
                var T = w.Tables; var towers = new HashSet<int>(); bool end = false; var seen = new HashSet<(int, int)> { (cell, -1) }; var queue = new Queue<(int c, int p)>();
                void Go(int n, int back)
                {
                    if (n < 0) return;
                    int bo = w.BuildingOn(n);
                    if (bo >= 0)
                    {
                        var b = w.Buildings.items[bo]; var role = T.Buildings[b.Kind].Role;
                        if (b.Wrecked || b.Rising) return;
                        if (role == BuildingRole.Tower) towers.Add(bo);
                        else if (role == BuildingRole.Refiner || b.Id == fire) end = true;
                        else if (role == BuildingRole.Merge && seen.Add((n, -1))) queue.Enqueue((n, -1));
                        return;
                    }
                    if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) return;
                    int p = w.PieceTouching(n, back);
                    if (p < 0 || w.BeltPieces.items[p].Out == back || (w.BeltPieces.items[p].In != back && !w.BeltJoins(n, back))) return;
                    if (seen.Add((n, p))) queue.Enqueue((n, p));
                }
                Go(w.Neighbour(cell, side), World.Opposite(side));
                while (queue.Count > 0 && seen.Count < 3000)
                {
                    var (c, p) = queue.Dequeue();
                    if (p < 0) { for (int d = 0; d < 4; d++) Go(w.Neighbour(c, d), World.Opposite(d)); continue; }
                    int o = w.BeltPieces.items[p].Out; Go(w.Neighbour(c, o), World.Opposite(o));
                }
                return (towers, end);
            }
        }
    }
}
