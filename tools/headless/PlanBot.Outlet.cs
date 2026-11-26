#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The end of a tower line (his overflow rule: when the towers are full the rest goes to the base). A line whose last junction has nowhere on to give stands
    /// still once its towers are full: its camps stop and nothing else passes. The outlet: the last junction becomes an overflow facing its tower, so the tower is
    /// fed first, and a belt from its free side takes what is left to the fire or onto a belt that leads only there. Laid by LayNext, as the chains are.
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class Outlet { public LayoutTry Try = null!; public Vec2 End; public int EndRotation; public Vec2? Join; public bool Faced, Store; }
        Outlet? outletNow; int outletTriedAt = -1; readonly HashSet<int> outletEnds = new HashSet<int>(); string outletWhy = "";
        public string LastOutletWhy => outletWhy;

        /// <summary>The outlet of a line, null and the reason (LastOutletWhy) when there is none: its end is the junction furthest along that touches a tower and gives to nothing else.</summary>
        public Outlet? PlanOutlet(SupplyLine line, string owner)
        {
            var w = sim.World; var grid = w.Grid; outletWhy = "no junction at the end of the line that gives to nothing but a tower";
            Outlet? best = null; float bestLen = float.MaxValue;
            foreach (int jid in line.Junctions)
            {
                if (!w.Buildings.TryResolve(jid, out int js) || w.Buildings.items[js].Wrecked || w.Buildings.items[js].Rising) continue;
                int cell = grid.CellOf(w.Buildings.items[js].Pos), tower = -1, ins = 0; bool on = false; var free = new List<int>(); var stub = new List<(Vec2 at, Vec2 d)>();
                for (int side = 0; side < 4; side++)
                {
                    int n = w.Neighbour(cell, side); if (n < 0) continue;
                    int bo = w.BuildingOn(n);
                    if (bo >= 0) { if (T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Tower && !w.Buildings.items[bo].Wrecked) { on |= tower >= 0; tower = side; } else on = true; continue; }
                    if (w.BeltOn(n) >= 0 || w.BridgeOn(n) >= 0) { int p = w.PieceTouching(n, World.Opposite(side)); if (p >= 0 && w.BeltPieces.items[p].Out == World.Opposite(side)) ins++; else if (p >= 0) { if (OpenEnd(n, p) is (Vec2, Vec2) e) stub.Add(e); else on = true; } continue; }
                    if (w.TileEmpty(n)) free.Add(side);
                }
                if (tower < 0 || ins == 0 || on) continue;      // it gives on, or to two towers: not an end this plan can serve
                if (stub.Count > 1) continue;
                var starts = stub.Count == 1 ? stub.Select(e => (e.at, e.d, side: -1)).ToList() : free.Select(f => (at: grid.CellCentre(cell), d: grid.CellCentre(w.Neighbour(cell, f)) - grid.CellCentre(cell), side: f)).ToList();
                // his "send to storage if overflow" (card bot-storage A2): a storehouse of the line's one good just past its end, when the stage has one
                if (StoreOutlet(line, cell, tower, free, starts) is Outlet kept && (best == null || !best.Store || kept.Try.BeltTiles < best.Try.BeltTiles)) { best = kept; bestLen = 0; continue; }
                if (best != null && best.Store) continue;
                var ends = FireEdge().Concat(BaseJoins()).ToList();
                foreach (var (at, d, side) in starts)
                {
                    foreach (var (beside, away, junction) in ends.OrderBy(e => Vec2.Dist(e.beside, at)).Take(40))
                    {
                        float straight = Math.Abs(beside.x - at.x) + Math.Abs(beside.y - at.y); if (straight >= bestLen) continue;
                        var avoid = new HashSet<int> { grid.CellOf(beside) }; if (side >= 0) foreach (int other in free) if (other != side) avoid.Add(w.Neighbour(cell, other));
                        // the way starts one tile on and that tile is laid with it, so the first leg is two tiles or more
                        if (!grid.InMap(at + d) || !w.TileEmpty(grid.CellOf(at + d))) { outletWhy = "the tile past the line's end is not free"; continue; }
                        var corners = BeltWay(at + d, beside + away, avoid, 60, owner, d, 2);
                        if (corners == null || Vec2.Dist(corners[0], at + d * 2) > 0.1f) { outletWhy = "no way for its belt to the base"; continue; }
                        corners[0] = at + d;
                        corners.Add(beside); var legs = LegsOf(corners); if (legs == null) { outletWhy = "a leg shorter than two tiles"; continue; }
                        float len = legs.Sum(l => Vec2.Dist(l.At, l.To) + 1); if (len >= bestLen) continue;
                        var t = TryLayout(legs, new Vec2(0, 0), 0, false, owner); if (!t.Ok) { outletWhy = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        // its front to the tower: rotation 0 faces south, 90 west, 180 north, 270 east
                        best = new Outlet { Try = t, End = grid.CellCentre(cell), EndRotation = tower == 1 ? 270 : tower == 3 ? 90 : tower == 0 ? 180 : 0, Join = junction }; bestLen = len;
                    }
                }
            }
            if (best == null) best = BridgedOutlet(line, owner);
            if (best != null) outletWhy = "";
            return best;
        }
        /// <summary>
        /// The plain way found none: the same end by the rules' own route, which rides over belts on bridges. The route is only where: it is cut into straight legs of
        /// two tiles or more, each asked of the rules, and laid by LayNext as our pieces. The base belt is joined by a junction as before.
        /// </summary>
        Outlet? BridgedOutlet(SupplyLine line, string owner)
        {
            var w = sim.World; var grid = w.Grid; Outlet? best = null; float bestLen = float.MaxValue; var ends = FireEdge().Concat(BaseJoins()).ToList();
            foreach (int jid in line.Junctions)
            {
                if (!w.Buildings.TryResolve(jid, out int js) || w.Buildings.items[js].Wrecked || w.Buildings.items[js].Rising) continue;
                int cell = grid.CellOf(w.Buildings.items[js].Pos), tower = -1, towers = 0, outs = 0; bool other = false; var stub = new List<(Vec2 at, Vec2 d)>();
                for (int side = 0; side < 4; side++)
                {
                    int n = w.Neighbour(cell, side); if (n < 0) continue; int bo = w.BuildingOn(n);
                    if (bo >= 0) { if (T.Buildings[w.Buildings.items[bo].Kind].Role == BuildingRole.Tower && !w.Buildings.items[bo].Wrecked) { towers++; tower = side; } else other = true; continue; }
                    if (w.BeltOn(n) >= 0 || w.BridgeOn(n) >= 0) { int p = w.PieceTouching(n, World.Opposite(side)); if (p >= 0 && w.BeltPieces.items[p].Out != World.Opposite(side)) { if (OpenEnd(n, p) is (Vec2, Vec2) e) stub.Add(e); else outs++; } }
                }
                if (outs > 0 || stub.Count != 1 || towers != 1 || other) continue;
                var (at, d) = stub[0]; if (!grid.InMap(at + d) || !w.TileEmpty(grid.CellOf(at + d))) { outletWhy = "the tile past the line's end is not free"; continue; }
                foreach (var (beside, away, junction) in ends.OrderBy(e => Vec2.Dist(e.beside, at)).Take(60))
                for (int k = 1; k <= 3; k++)
                {
                    // straight on from the line's end for k tiles, then the route, then straight into the base
                    if (!grid.InMap(at + d * k) || !w.TileEmpty(grid.CellOf(at + d * k))) break;
                    var pts = w.RouteBeltPoints(at + d * k, beside + away, out string reason);
                    if (pts == null || pts.Count < 2) { outletWhy = "no route with bridges: " + reason; continue; }
                    var corners = new List<Vec2>(); foreach (var q in pts.Prepend(at + d).Append(beside))
                    {
                        if (corners.Count > 0 && Vec2.Dist(corners[corners.Count - 1], q) < 0.1f) continue;
                        if (corners.Count > 1) { var u = corners[corners.Count - 1] - corners[corners.Count - 2]; var v = q - corners[corners.Count - 1]; if (Math.Abs(u.x * v.y - u.y * v.x) < 0.01f && u.x * v.x + u.y * v.y > 0) corners.RemoveAt(corners.Count - 1); }
                        corners.Add(q);
                    }
                    var first = corners[1] - corners[0]; float l0 = Vec2.Dist(corners[0], corners[1]); if (Vec2.Dist(new Vec2(first.x / l0, first.y / l0), d) > 0.1f) { outletWhy = "the route with bridges turns on its first tile"; continue; }
                    var legs = LegsOf(corners); if (legs == null) { outletWhy = "a leg shorter than two tiles"; continue; }
                    float len = legs.Sum(x => Vec2.Dist(x.At, x.To) + 1); if (len >= bestLen) continue;
                    var t = new LayoutTry(); string bad = "";
                    foreach (var leg in legs)
                    {
                        var c = sim.Check(OrderOf(leg)); bool fine = c.Ok || c.Reason == Reasons.WalkToBuild || (c.Reason ?? "").StartsWith("not_enough");
                        if (!fine || c.Reversed) { bad = $"{leg}: {(c.Reversed ? "the rules would lay it the other way" : c.Reason)}"; break; }
                        t.Pieces.Add(leg); t.Cells.UnionWith(CellsOf(leg)); t.BeltTiles += CellsOf(leg).Count;
                        if (CellsOf(leg).Any(q => reservedBy.TryGetValue(q, out var o) && o != owner)) { bad = "reserved ground"; break; }
                    }
                    if (bad != "") { outletWhy = bad; continue; }
                    best = new Outlet { Try = t, End = grid.CellCentre(cell), EndRotation = tower == 1 ? 270 : tower == 3 ? 90 : tower == 0 ? 180 : 0, Join = junction }; bestLen = len;
                }
            }
            return best;
        }
        /// <summary>
        /// The line's end into a storehouse of its own (A2): two to four tiles of belt straight on from the end, then the storehouse, its middle on the belt's
        /// row (half a tile aside for an even one). Only for a line that carries one good (a storehouse holds the first kind that comes, and the next would stop
        /// the belt) and only where the stage allows a storehouse and the fire's level opens it. Null when none goes.
        /// </summary>
        Outlet? StoreOutlet(SupplyLine line, int cell, int tower, List<int> free, List<(Vec2 at, Vec2 d, int side)> starts)
        {
            var w = sim.World; var grid = w.Grid; int sk = RowOf(BuildingRole.Storehouse);
            if (sk < 0 || Barred(T.Buildings[sk].Name) || St.Hearthfire.Level < T.Buildings[sk].Level) return null;
            var goods = new HashSet<int>(line.Makers.SelectMany(m => w.Buildings.TryResolve(m, out int x) ? GoodsOf(sim, w.Buildings.items[x]) : Enumerable.Empty<int>()));
            if (arrows != null && arrows.Joined && line.Cells.Contains(grid.CellOf(arrows.Join))) goods.Add(arrows.Item);
            if (goods.Count != 1) { outletWhy = $"the line carries {goods.Count} goods, a storehouse holds one"; return null; }
            var row = T.Buildings[sk]; float sh = row.Size / 2; Outlet? best = null;
            foreach (var (at, d, side) in starts)
            {
                var across = new Vec2(-d.y, d.x);
                for (int k = 2; k <= 4 && best == null; k++)
                    foreach (float off in row.Size % 2 < 0.5f ? new[] { 0.5f, -0.5f } : new[] { 0f })
                    {
                        var pieces = new List<LayoutPiece> { LayoutPiece.Building(row.Name, at + d * (k + 0.5f + sh) + across * off), LayoutPiece.Belt(at + d, at + d * k) };
                        // the other free sides of the end stay free, or the overflow would give there too
                        if (side >= 0 && free.Any(f => f != side && pieces.SelectMany(CellsOf).Contains(w.Neighbour(cell, f)))) continue;
                        var t = TryLayout(pieces, new Vec2(0, 0), 0, false, "outlet");
                        if (!t.Ok) { outletWhy = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                        best = new Outlet { Try = t, End = grid.CellCentre(cell), EndRotation = tower == 1 ? 270 : tower == 3 ? 90 : tower == 0 ? 180 : 0, Store = true }; break;
                    }
            }
            return best;
        }
        /// <summary>The open end of the belt that begins on this tile: its last tile and its way, null when it hands on to anything.</summary>
        (Vec2 at, Vec2 d)? OpenEnd(int cell, int piece)
        {
            var w = sim.World; var seen = new HashSet<int>();
            while (seen.Add(cell) && seen.Count < 60)
            {
                int o = w.BeltPieces.items[piece].Out, n = w.Neighbour(cell, o); if (n < 0) return null;
                if (w.BuildingOn(n) >= 0) return null;
                if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) return w.TileEmpty(n) ? (w.Grid.CellCentre(cell), w.Grid.CellCentre(n) - w.Grid.CellCentre(cell)) : null;
                piece = w.PieceTouching(n, World.Opposite(o)); if (piece < 0 || w.BeltPieces.items[piece].Out == World.Opposite(o)) return null; cell = n;
            }
            return null;
        }
        /// <summary>By day, one at a time: a line of full towers whose maker stands full gets its outlet. The overflow first, its belt, the junction on the base belt last.</summary>
        void OutletWatch()
        {
            if (St.Clock.Phase != Phase.Day || T.FindBuilding("belt_overflow") < 0 || Barred("belt_overflow") || !SenseRules.RoadsKnown(sim)) return;
            if (outletNow == null)
            {
                if (outletTriedAt >= 0 && sim.TickCount - outletTriedAt < 10 * SimTime.TicksPerSecond) return;
                outletTriedAt = sim.TickCount;
                foreach (var line in LinesOf(sim))
                {
                    if (line.Towers.Count == 0 || !line.Towers.All(Full) || !line.Makers.Any(m => St.Buildings.TryResolve(m, out int s) && St.Buildings.Items[s].Stall == StallReason.OutputFull)) continue;
                    if (PlanOutlet(line, "outlet") is not Outlet o) { Blocked("outlet", outletWhy); continue; }
                    if (!outletEnds.Add(sim.World.Grid.CellOf(o.End))) continue;
                    outletNow = o; Reserve("outlet", o.Try); break;
                }
                if (outletNow == null) return;
            }
            var u = outletNow;
            // the overflow first: a belt laid before it would take its share while the tower is hungry
            if (!u.Faced)
            {
                var f = sim.Apply(new PlaceBuilding("belt_overflow", u.End, u.EndRotation));
                if (!f.Ok) { Blocked("outlet", "the overflow at the line's end: " + f.Reason); if (!(f.Reason ?? "").StartsWith("not_enough") && f.Reason != Reasons.WalkToBuild) { Release("outlet"); outletNow = null; } return; }
                u.Faced = true; keptLines = null;
            }
            for (int guard = 0; guard < 12; guard++)
            {
                if (u.Try.Next >= u.Try.Pieces.Count)
                {
                    if (u.Join is Vec2 j)
                    {
                        var r = sim.Apply(new PlaceBuilding(CommandLog.Junction, j, 0)); if (!r.Ok) { Blocked("outlet", "the junction on the base belt: " + r.Reason); return; }
                    }
                    Did("outlet", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the line's end at ({u.End.x:0.#},{u.End.y:0.#}) gives what its tower leaves to {(u.Store ? "a storehouse of its own" : "the base")}");
                    if (u.Store) reserves.Add(u.Try.Pieces.First(p => p.What == PieceWhat.Building).At);   // its line's winter reserve (A3, PlanBot.Unloader.cs)
                    Release("outlet"); outletNow = null; keptLines = null; return;
                }
                var step = LayNext(u.Try, "outlet", out var why);
                if (step == LayoutStep.Laid) continue;
                Blocked("outlet", why);
                if (step == LayoutStep.Refused && u.Try.Next == 0) { Release("outlet"); outletNow = null; }
                return;
            }
        }
    }
}
