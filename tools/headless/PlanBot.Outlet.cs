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
        public sealed class Outlet { public LayoutTry Try = null!; public Vec2 End; public int EndRotation; public Vec2? Join; public bool Faced; }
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
            if (best != null) outletWhy = "";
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
                    Did("outlet", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the line's end at ({u.End.x:0.#},{u.End.y:0.#}) gives what its tower leaves to the base");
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
