using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night (Yassine: gates are not placed; "like Age of Mythology" he picks a wall piece and turns that part into a gate): MakeGate turns
    // the picked piece and its neighbours along the same straight wall, a gate's width in all, into that wall's own gate, keeping each piece's
    // health share, for the gate's price; GateToWall turns a gate back into its wall, free. Check gives the pieces (Plan), the price and the
    // reason, so the screen can show the gate before he confirms.
    public sealed partial class Sim
    {
        /// <summary>The wall piece standing exactly on this edge (either way round), or -1.</summary>
        int PieceOn(Vec2 a, Vec2 b)
        {
            var ws = World.Walls;
            for (int i = 0; i < ws.High; i++)
            {
                if (!ws.IsAlive(i)) continue;
                ref readonly Wall w = ref ws.items[i];
                if ((Vec2.Dist(w.From, a) < 0.01f && Vec2.Dist(w.To, b) < 0.01f) || (Vec2.Dist(w.From, b) < 0.01f && Vec2.Dist(w.To, a) < 0.01f)) return i;
            }
            return -1;
        }

        /// <summary>The run of pieces of kind (count of them) from the picked one: further along first, then back the other way. Fewer when the wall ends.</summary>
        List<int> RunOf(int slot, int count, Func<int, bool> fits)
        {
            var ws = World.Walls;
            var run = new List<int> { slot };
            ref readonly Wall p = ref ws.items[slot];
            var lo = p.From.x + p.From.y <= p.To.x + p.To.y ? p.From : p.To;
            var hi = lo.x == p.From.x && lo.y == p.From.y ? p.To : p.From;
            var step = hi - lo;
            var end = hi;
            while (run.Count < count)
            {
                int next = PieceOn(end, end + step);
                if (next < 0 || !fits(next)) break;
                run.Add(next); end += step;
            }
            var start = lo;
            while (run.Count < count)
            {
                int prev = PieceOn(start - step, start);
                if (prev < 0 || !fits(prev)) break;
                run.Insert(0, prev); start -= step;
            }
            return run;
        }

        static List<WallPiece> PlanOf(StructStore<Wall> ws, List<int> run, int kind)
        {
            var plan = new List<WallPiece>();
            foreach (int i in run) plan.Add(new WallPiece { From = ws.items[i].From, To = ws.items[i].To, Kind = kind, Status = WallPieceStatus.Upgrade, ReplacesWall = ws.items[i].Id, Gate = true });
            return plan;
        }

        Result DoMakeGate(MakeGate c, bool apply)
        {
            var t = Content.Tables;
            var ws = World.Walls;
            if (!ws.TryResolve(c.WallId, out int slot)) return Result.Fail(Reasons.NoTarget);
            ref readonly Wall p = ref ws.items[slot];
            var wk = t.Walls[p.Kind];
            if (wk.BeltsCross) return Result.Fail("already_a_gate");
            int gk = wk.GateKind;
            // The first wall's gate has no name of its own (content's plain "gate"): the gate kind no wall names as its own.
            for (int i = 0; i < t.Walls.Count && gk < 0; i++)
            {
                if (!t.Walls[i].BeltsCross || t.Walls[i].Retired) continue;
                bool named = false;
                for (int j = 0; j < t.Walls.Count; j++) if (t.Walls[j].GateKind == i) named = true;
                if (!named) gk = i;
            }
            if (gk < 0) return Result.Fail("no_gate_for_this_wall");
            if (!LevelReached(t.Walls[gk].Level)) return Result.Fail(Reasons.LockedAt(t.Walls[gk].Level));
            int count = Math.Max(1, (int)Math.Round(t.Walls[gk].FixedLength));
            int kind = p.Kind;
            var run = RunOf(slot, count, i => ws.items[i].Kind == kind && ws.items[i].Hp > 0);
            var plan = PlanOf(ws, run, gk);
            if (run.Count < count) return new Result(false, "too_short") { Plan = plan };   // fewer than a gate's width of straight pieces of this kind
            foreach (int i in run) if (World.OnSite(ws.items[i].Id)) return new Result(false, Reasons.Busy) { Plan = plan };
            var mid = (ws.items[run[0]].From + ws.items[run[run.Count - 1]].To) * 0.5f;
            if (!InBuildCircle(mid)) return new Result(false, FarWhy(mid)) { Plan = plan };
            var price = t.Walls[gk].FixedCost.IsFree ? t.Walls[gk].CostPerTile : t.Walls[gk].FixedCost;   // the gate's own price, the whole gate
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack) { Plan = plan, Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Plan = plan, Cost = PriceOf(price), Pays = PaysFor(price) };
            var ids = new List<int>();
            foreach (int i in run) ids.Add(ws.items[i].Id);
            World.Pay(price, 1f, c.WallId, mid);
            int first = 0;
            foreach (int id in ids) { int made = World.SwapWall(id, gk); if (first == 0) first = made; }
            events.Add((int)EventType.GateMade, first, gk, ids.Count, 0, mid);
            return new Result(true, null, null, first) { Plan = plan, Cost = PriceOf(price) };
        }

        Result DoGateToWall(GateToWall c, bool apply)
        {
            var t = Content.Tables;
            var ws = World.Walls;
            if (!ws.TryResolve(c.GateId, out int slot)) return Result.Fail(Reasons.NoTarget);
            ref readonly Wall g = ref ws.items[slot];
            if (!t.Walls[g.Kind].BeltsCross) return Result.Fail("not_a_gate");
            int gk = g.Kind, wk = -1;
            for (int i = 0; i < t.Walls.Count && wk < 0; i++) if (!t.Walls[i].BeltsCross && t.Walls[i].GateKind == gk) wk = i;
            // The plain gate, named by no wall: the wall of its level with no gate of its own.
            for (int i = 0; i < t.Walls.Count && wk < 0; i++) if (!t.Walls[i].BeltsCross && !t.Walls[i].Retired && t.Walls[i].GateKind < 0 && t.Walls[i].Level == t.Walls[gk].Level) wk = i;
            if (wk < 0) return Result.Fail("no_wall_for_this_gate");
            int count = Math.Max(1, (int)Math.Round(t.Walls[gk].FixedLength));
            var run = RunOf(slot, count, i => ws.items[i].Kind == gk);
            var plan = PlanOf(ws, run, wk);
            foreach (int i in run) if (World.OnSite(ws.items[i].Id)) return new Result(false, Reasons.Busy) { Plan = plan };
            if (!apply) return new Result(true, null) { Plan = plan };
            var ids = new List<int>();
            foreach (int i in run) ids.Add(ws.items[i].Id);
            var mid = (ws.items[run[0]].From + ws.items[run[run.Count - 1]].To) * 0.5f;
            int first = 0;
            foreach (int id in ids) { int made = World.SwapWall(id, wk); if (first == 0) first = made; }
            events.Add((int)EventType.GateUnmade, first, wk, ids.Count, 0, mid);
            return new Result(true, null, null, first) { Plan = plan };
        }
    }
}
