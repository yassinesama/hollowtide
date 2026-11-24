#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 24 Nov (his stone arrows): a chain that ends on a tower line. A maker beside a straight run of the line, before its towers: a junction on the run
    /// hands it what the line carries, its other input comes by its own belt from an extractor, and what it makes comes back by a second junction further
    /// on. The towers keep both goods. By the rows: the maker, its two inputs and the towers that shoot what it makes are read, no name is typed.
    /// </summary>
    public sealed partial class PlanBot
    {
        LayoutTry? lineTry; readonly List<Vec2> lineJoins = new List<Vec2>(); bool lineDone; int lineTriedAt = -1, lineRefusedAt = -1; string lineWhy = "";
        public string LastLineWhy => lineWhy;
        public bool LineChainDone => lineDone;

        /// <summary>The towers goods put on this tile reach, and the first thing on the way that could not take them ("" when none): a maker, a store, a tower whose row does not shoot it.</summary>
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

        /// <summary>The chain's plan, the one that reaches the most towers, then the least belt: makers, belts, and the two junctions (lineJoins) laid last.</summary>
        LayoutTry? PlanLineChain(ChainNode root, string owner)
        {
            var w = sim.World; var grid = w.Grid; lineJoins.Clear(); string refusal = "no straight run of five tiles before a tower"; LayoutTry? best = null; float bestScore = float.MinValue; var bestJoins = new List<Vec2>();
            if (root.Recipe < 0) { lineWhy = "not made by a maker"; return null; }
            var rk = T.Buildings[root.Kind]; float rh = rk.Size / 2;
            if (Barred(rk.Name)) { lineWhy = "barred"; return null; }
            var safe = SafeGrid();
            foreach (var line in LinesOf(sim).Where(l => l.Towers.Count > 0))
            {
                var carried = new HashSet<int>(line.Makers.SelectMany(m => w.Buildings.TryResolve(m, out int x) ? GoodsOf(sim, w.Buildings.items[x]) : Enumerable.Empty<int>()));
                if (carried.Contains(root.Item)) { refusal = "the line has it"; continue; }
                var fromLine = root.Inputs.Where(i => carried.Contains(i.Item)).ToList(); var own = root.Inputs.Where(i => !carried.Contains(i.Item)).ToList();
                if (fromLine.Count != 1 || own.Count != 1 || own[0].Recipe >= 0) { refusal = "one input from the line and one from the ground so far"; continue; }
                var mk = T.Buildings[own[0].Kind]; float mh = mk.Size / 2, row = (mk.Size % 2 < 0.5f) ? 0.5f : 0f;
                if (Barred(mk.Name)) { refusal = Words(mk.Name) + " barred"; continue; }
                var heads = Enumerable.Range(0, St.Nodes.High).Where(i => St.Nodes.IsAlive(i) && St.Nodes.Items[i].Item == own[0].Item && mk.Works(St.Nodes.Items[i].Kind)).Select(i => St.Nodes.Items[i].Pos).Where(p => safe.Contains(((int)Math.Round(p.x), (int)Math.Round(p.y)))).ToList();
                if (heads.Count == 0) { refusal = $"no safe ground with {T.Items[own[0].Item]}"; continue; }
                var runs = new List<(Vec2 t0, Vec2 d, Vec2 s, int towers)>();
                foreach (int c in line.Cells)
                {
                    int p = w.BeltOn(c); if (p < 0) continue;
                    int o = w.BeltPieces.items[p].Out; var t0 = grid.CellCentre(c); int next = w.Neighbour(c, o); if (next < 0) continue;
                    var d = grid.CellCentre(next) - t0; bool straight = true;
                    for (int i = 0; i <= 4 && straight; i++)
                    {
                        int q = grid.CellOf(t0 + d * i), pp = w.BeltOn(q);
                        straight = pp >= 0 && !w.Pinned(q) && w.BeltPieces.items[pp].Out == o && w.BeltPieces.items[pp].In == World.Opposite(o) && !((i == 0 || i == 4) && w.TouchesJunction(q));
                    }
                    if (!straight) continue;
                    var (towers, stuck) = ReachOf(grid.CellOf(t0 + d * 4), root.Item);
                    if (stuck != "") { refusal = "its goods would run into " + stuck; continue; }
                    if (towers.Count == 0) continue;
                    foreach (int j in new[] { 0, 4 }) { var chk = sim.Check(new PlaceBuilding(CommandLog.Junction, t0 + d * j, 0)); if (!chk.Ok && chk.Reason != Reasons.WalkToBuild && !(chk.Reason ?? "").StartsWith("not_enough")) { straight = false; refusal = "the junction: " + chk.Reason; } }
                    if (!straight) continue;
                    foreach (var s in new[] { new Vec2(-d.y, d.x), new Vec2(d.y, -d.x) })
                    {
                        // the far side of both junctions is free, or they would give there too
                        if (!w.TileEmpty(grid.CellOf(t0 - s)) || !w.TileEmpty(grid.CellOf(t0 + d * 4 - s))) { refusal = "the far side of a junction is not free"; continue; }
                        runs.Add((t0, d, s, towers.Count));
                    }
                }
                foreach (var (t0, d, s, n) in runs.OrderByDescending(r => r.towers).ThenBy(r => heads.Min(h => Vec2.Dist(h, r.t0))).Take(24))
                {
                    // its out side the way the belt runs: 0 south, 90 west, 180 north, 270 east
                    int rot = d.y < -0.5f ? 0 : d.x < -0.5f ? 90 : d.y > 0.5f ? 180 : 270; var mid = t0 + s * (rh + 0.5f);
                    var maker = new List<LayoutPiece> { LayoutPiece.Building(rk.Name, mid, rot), LayoutPiece.Belt(mid + d * (rh + 0.5f), mid + d * 3), LayoutPiece.Belt(mid + d * 4, t0 + d * 4 + s) };
                    var mt = TryLayout(maker, new Vec2(0, 0), 0, false, owner);
                    if (!mt.Ok) { refusal = $"{mt.Refused[0].piece}: {mt.Refused[0].why}"; continue; }
                    foreach (var head in heads.OrderBy(h => Vec2.Dist(h, t0)).Take(3))
                        for (int turn = 0; turn < 8; turn++)
                        {
                            var mine = TryLayout(new List<LayoutPiece> { LayoutPiece.Building(mk.Name, new Vec2(0, 0)), LayoutPiece.Belt(new Vec2(mh + 0.5f, row), new Vec2(mh + 1.5f, row)) }, head, turn & 3, turn >= 4, owner);
                            if (!mine.Ok) { refusal = $"{mine.Refused[0].piece}: {mine.Refused[0].why}"; continue; }
                            foreach (var away in new[] { s, d * -1f })
                            {
                                var beside = mid + away * (rh + 0.5f); var from = mine.Pieces[1].To;
                                if (!w.TileEmpty(grid.CellOf(beside)) || w.TouchesJunction(grid.CellOf(beside))) { refusal = "no free side of the maker"; continue; }
                                var corners = BeltWay(from, beside + away, new HashSet<int>(mine.Cells.Concat(mt.Cells).Append(grid.CellOf(beside)).Append(grid.CellOf(t0 - s)).Concat(Beside(mine.Pieces[1]))), 60, owner);
                                if (corners == null) { refusal = "no way for its belt"; continue; }
                                corners.Add(beside);
                                var legs = LegsOf(corners); if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                                var all = mine.Pieces.Concat(mt.Pieces).Concat(legs).ToList(); var t = TryLayout(all, new Vec2(0, 0), 0, false, owner);
                                if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                                if (TurnedRound(t) is LayoutPiece round) { refusal = $"{round}: the rules would lay it the other way"; continue; }
                                float score = n * 1000 - t.BeltTiles;
                                if (score > bestScore) { best = t; bestScore = score; bestJoins = new List<Vec2> { t0 + d * 4, t0 }; }
                            }
                        }
                }
            }
            lineWhy = best == null ? refusal : "";
            if (best != null) lineJoins.AddRange(bestJoins);
            return best;
        }
        /// <summary>The stone arrows' chain by the rows: the item the towers' row rates over wood that a maker makes of one input of the line and one of the ground.</summary>
        ChainNode? ArrowChain() => PlanChain(sim, T.Items.Find("stone_arrow"), 1, k => !Barred(T.Buildings[k].Name));
        int LineRoom(ChainNode? root)
        {
            if (root == null) { lineWhy = "no row makes it or no ground of this map holds it"; return 0; }
            if (lineDone) { lineWhy = "the chain stands"; return 0; }
            if (lineTry != null) return 1;
            foreach (var n in root.All()) if (St.Hearthfire.Level < T.Buildings[n.Kind].Level) { lineWhy = $"{Words(T.Buildings[n.Kind].Name)} opens at fire level {T.Buildings[n.Kind].Level}"; return 0; }
            if (lineTriedAt >= 0 && sim.TickCount - lineTriedAt < 10 * SimTime.TicksPerSecond) return 0;
            lineTriedAt = sim.TickCount; lineTry = PlanLineChain(root, "need:arrows");
            if (lineTry == null) return 0;
            Reserve("need:arrows", lineTry); return 1;
        }
        /// <summary>One piece of it a call, the junctions last: the one its goods come back by, then the one that takes from the line.</summary>
        public LayoutStep LayLineChain(string need, ChainNode? root, out string why)
        {
            if (LineRoom(root) == 0 || lineTry == null) { why = lineWhy; return LayoutStep.Refused; }
            LayoutStep step; why = "";
            if (lineTry.Next >= lineTry.Pieces.Count)
            {
                if (lineJoins.Count == 0) { lineDone = true; return LayoutStep.Done; }
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, lineJoins[0], 0)); why = "the junction on the line: " + j.Reason;
                if (j.Ok) { Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({lineJoins[0].x:0.#},{lineJoins[0].y:0.#}) on the line"); lineJoins.RemoveAt(0); why = ""; return LayoutStep.Laid; }
                step = (j.Reason ?? "").StartsWith("not_enough") || j.Reason == Reasons.WalkToBuild ? LayoutStep.Waiting : LayoutStep.Refused;
            }
            else step = LayNext(lineTry, need, out why);
            if (step == LayoutStep.Laid) lineRefusedAt = -1;
            if (step == LayoutStep.Refused && lineTry.Next > 0)
            {
                if (lineRefusedAt < 0) lineRefusedAt = sim.TickCount;
                if (sim.TickCount - lineRefusedAt < 60 * SimTime.TicksPerSecond) return LayoutStep.Waiting;
            }
            if (step == LayoutStep.Refused) { lineRefusedAt = -1; Release("need:arrows"); lineTry = null; lineTriedAt = sim.TickCount; }
            return step == LayoutStep.Done ? LayoutStep.Laid : step;
        }
    }
}
