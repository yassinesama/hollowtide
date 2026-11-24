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
    }
}
