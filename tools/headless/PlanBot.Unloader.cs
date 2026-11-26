#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The pile's wood back to the towers (his "the unloader floods the belt when the attack comes"; stage 4 at nightfall 8: about 900 wood in the pile,
    /// towers empty 600 s a game). A tower line short of a full store at dusk or by night, with wood to spare in the pile, gets an unloader against the
    /// fire and a belt of its own to the line, joined past the last split that leads back to the fire. It rests by day, while its towers are all full and
    /// while the pile is low. Not asked by the brain: it runs with the goods watch.
    /// His "unloader for the winter" (26 Nov, card bot-storage-rest A3): a storehouse at a line's end (the outlet's, A2) is that line's winter reserve.
    /// Once it holds something, a belt out of it is laid by day to a straight tile of a line, the same way as the fire's; it rests (it keeps filling)
    /// until the coldest season's dark finds its towers short, and the fire's unloader is not laid for the towers it serves.
    /// </summary>
    public sealed partial class PlanBot
    {
        const float UnloadFrom = 200, UnloadUntil = 100;   // design, 24 Nov: at least 200 in the pile to start, rests under 100
        sealed class Unload { public LayoutTry Try = null!; public Vec2 Join; public bool Joined, Running; public int Item; public HashSet<int> Towers = new HashSet<int>(); public Vec2? Store; }
        readonly List<Unload> unloads = new List<Unload>(); int unloadTriedAt = -1, unloadLaidAt = -1, reserveTriedAt = -1; string unloadWhy = "";
        /// <summary>The storehouses the outlet laid at a line's end (A2): each becomes its line's winter reserve once it holds something.</summary>
        readonly List<Vec2> reserves = new List<Vec2>();
        public string LastUnloadWhy => unloadWhy;

        void UnloadWatch()
        {
            int kind = -1; for (int k = 0; k < T.Buildings.Count && kind < 0; k++) if (T.Buildings[k].Role == BuildingRole.Unloader && !T.Buildings[k].Retired) kind = k;
            int wood = T.Items.Find("wood"); if (wood < 0 || !SenseRules.RoadsKnown(sim)) return;
            bool dark = St.Clock.Phase != Phase.Day; float pile = St.PileByItem[St.ItemIndex("wood")];
            foreach (var u in unloads.ToList())
            {
                if (!u.Joined) { LayUnload(u); continue; }
                if (u.Store is Vec2 at) { ReserveStep(u, at, dark); continue; }
                int s = -1; for (int i = 0; i < St.Buildings.High && s < 0; i++) if (St.Buildings.IsAlive(i) && St.Buildings.Items[i].Kind == kind && Vec2.Dist(St.Buildings.Items[i].Pos, u.Try.Pieces[0].At) < 0.6f) s = i;
                if (s < 0 || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising) continue;
                var b = St.Buildings.Items[s];
                int end = sim.World.Grid.CellOf(u.Try.Pieces[u.Try.Pieces.Count - 1].At); int best = -1; float most = 0;
                // the best ammunition the pile holds for the towers it reaches that are short of it, by the rows' damage an item; wood only past what the day keeps
                for (int item = 0; item < T.Items.Count; item++)
                {
                    float have = St.PileByItem[item], floor = item == wood ? (u.Running && u.Item == wood ? UnloadUntil : UnloadFrom) : 1;
                    if (!dark || have < floor) continue;
                    var reach = Reach(end, item, true); if (reach.Count == 0) continue;
                    var want = reach.Where(t => St.Buildings.IsAlive(t) && !FullOf(t, item)).ToList(); if (want.Count == 0) continue;
                    float each = want.Max(t => T.Buildings[St.Buildings.Items[t].Kind].FeedByItem[item] is ShotKind f ? f.Damage * Math.Max(1, f.ShotsPerItem) : 0);
                    if (each > most) { most = each; best = item; u.Towers = reach; }
                }
                bool run = best >= 0;
                if (run && (best != u.Item || b.UnloaderItem != best)) { u.Item = best; sim.Apply(new SetUnloaderItem(b.Id, best)); }
                if (run != u.Running) { u.Running = run; Log.Add($"[unloader] day {St.Clock.Day} t={St.Clock.Tick / 20}s at ({b.Pos.x:0.#},{b.Pos.y:0.#}) {(run ? $"gives {T.Items[best]}" : "rests")}: {St.PileByItem[u.Item]:0} in the pile, {u.Towers.Count} towers reached"); }
                if (b.Paused == run) sim.Apply(new SetPaused(b.Id, !run));
            }
            PlanReserves();
            if (kind < 0 || Barred(T.Buildings[kind].Name)) return;
            if (!dark || (pile < UnloadFrom && !AmmoInPile(wood)) || unloads.Any(u => !u.Joined) || (unloadTriedAt >= 0 && sim.TickCount - unloadTriedAt < 10 * SimTime.TicksPerSecond)) return;
            unloadTriedAt = sim.TickCount;
            var served = new HashSet<int>(unloads.SelectMany(u => u.Towers));
            var plan = PlanUnload(kind, wood, served);
            if (plan == null) { if (unloadWhy != "") Blocked("unloader", unloadWhy); return; }
            unloads.Add(plan); Reserve("unloader", plan.Try); LayUnload(plan);
        }
        /// <summary>The pile holds ammunition other than wood that a standing tower shoots.</summary>
        bool AmmoInPile(int wood)
        {
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked || T.Buildings[St.Buildings.Items[s].Kind].Role != BuildingRole.Tower) continue;
                for (int i = 0; i < T.Items.Count; i++) if (i != wood && St.PileByItem[i] >= 1 && Takes(T.Buildings[St.Buildings.Items[s].Kind], i)) return true;
            }
            return false;
        }
        /// <summary>The tower's store of this item has no room for one more.</summary>
        bool FullOf(int slot, int item)
        {
            var b = St.Buildings.Items[slot]; var k = T.Buildings[b.Kind]; if (k.FeedByItem == null || item >= k.FeedByItem.Length || k.FeedByItem[item] is not ShotKind f) return true;
            return b.Shots[item] + f.ShotsPerItem > sim.World.StoreOf(b, k, item);   // 26 Nov (FTT-168): the rules' store, step included
        }
        /// <summary>The towers that take the item which goods put on this belt's tile reach; a belt that leads to the fire or into a maker that does not take it: none.</summary>
        HashSet<int> Reach(int cell, int item, bool any = false)
        {
            var w = sim.World; var towers = new HashSet<int>(); bool bad = false; var seen = new HashSet<(int, int)>(); var queue = new Queue<(int c, int p)>();
            void Go(int n, int back, bool junction)
            {
                if (n < 0) return;
                int bo = w.BuildingOn(n);
                if (bo >= 0)
                {
                    var b = w.Buildings.items[bo]; var k = T.Buildings[b.Kind];
                    if (k.Role == BuildingRole.Tower) { if (Takes(k, item)) towers.Add(bo); else bad = true; }
                    else if (k.Role == BuildingRole.Merge) { if (seen.Add((n, -1))) queue.Enqueue((n, -1)); }
                    else if (b.Id == St.Hearthfire.Id) bad = true;
                    else if (k.Role == BuildingRole.Refiner && (!junction || k.Recipes.Any(r => r.In.Contains(item)))) bad = true;   // a mill on the way would eat it
                    return;
                }
                if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) return;
                int p = w.PieceTouching(n, back);
                if (p < 0 || w.BeltPieces.items[p].Out == back || (w.BeltPieces.items[p].In != back && !w.BeltJoins(n, back))) return;
                if (seen.Add((n, p))) queue.Enqueue((n, p));
            }
            int first = w.BeltOn(cell); if (first < 0) return towers;
            seen.Add((cell, first)); queue.Enqueue((cell, first));
            while (queue.Count > 0 && seen.Count < 4000)
            {
                var (c, p) = queue.Dequeue();
                if (p < 0) { for (int d = 0; d < 4; d++) Go(w.Neighbour(c, d), World.Opposite(d), true); continue; }
                for (int d = 0; d < 4; d++) { int n = w.Neighbour(c, d), bo = n < 0 ? -1 : w.BuildingOn(n); if (bo >= 0 && Takes(T.Buildings[w.Buildings.items[bo].Kind], item)) towers.Add(bo); }   // a tower takes from a belt passing it
                int o = w.BeltPieces.items[p].Out; Go(w.Neighbour(c, o), World.Opposite(o), false);
            }
            if (bad && !any) towers.Clear();
            towers.RemoveWhere(t => w.Buildings.items[t].Wrecked);
            return towers;
        }
        /// <summary>The coldest season (the lowest regrowth of the calendar) is on.</summary>
        bool Coldest()
        {
            var cal = sim.Content.Calendar; int i = St.Clock.SeasonIndex;
            return cal.Seasons.Count > 1 && i < cal.Seasons.Count && cal.Seasons[i].RegrowMultiplier <= cal.Seasons.Min(s => s.RegrowMultiplier);
        }
        /// <summary>The standing storehouse whose middle is here, -1 when none.</summary>
        int StoreSlotAt(Vec2 at)
        {
            for (int i = 0; i < St.Buildings.High; i++)
                if (St.Buildings.IsAlive(i) && T.Buildings[St.Buildings.Items[i].Kind].Role == BuildingRole.Storehouse && Vec2.Dist(St.Buildings.Items[i].Pos, at) < 0.6f) return i;
            return -1;
        }
        /// <summary>A reserve gives in the coldest season's dark while a tower it reaches is short of what it holds, and rests (keeps filling) otherwise.</summary>
        void ReserveStep(Unload u, Vec2 at, bool dark)
        {
            int s = StoreSlotAt(at); if (s < 0 || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising) return;
            var b = St.Buildings.Items[s]; int item = World.StoreKindOf(b);
            if (item >= 0) { var reach = Reach(sim.World.Grid.CellOf(u.Try.Pieces[u.Try.Pieces.Count - 1].At), item, true); if (reach.Count > 0) u.Towers = reach; }
            bool run = item >= 0 && dark && Coldest() && u.Towers.Any(t => St.Buildings.IsAlive(t) && !FullOf(t, item));
            if (run != u.Running) { u.Running = run; Log.Add($"[unloader] day {St.Clock.Day} t={St.Clock.Tick / 20}s the storehouse at ({at.x:0.#},{at.y:0.#}) {(run ? $"gives its {T.Items[item]}" : "rests")}: {b.StockTotal} held, {u.Towers.Count} towers reached"); }
            if (b.Paused == run) sim.Apply(new SetPaused(b.Id, !run));
        }
        /// <summary>By day, one at a time: a reserve that holds something and has no belt out yet gets one into a line, at rest from the start.</summary>
        void PlanReserves()
        {
            if (St.Clock.Phase != Phase.Day || unloads.Any(u => !u.Joined) || (reserveTriedAt >= 0 && sim.TickCount - reserveTriedAt < 10 * SimTime.TicksPerSecond)) return;
            foreach (var at in reserves)
            {
                if (unloads.Any(u => u.Store is Vec2 v && Vec2.Dist(v, at) < 0.6f)) continue;
                int s = StoreSlotAt(at); if (s < 0 || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising) continue;
                var b = St.Buildings.Items[s]; int item = World.StoreKindOf(b); if (item < 0) continue;
                reserveTriedAt = sim.TickCount;
                var row = T.Buildings[b.Kind]; float sh = row.Size / 2; var starts = new List<LayoutTry>(); string refusal = "no free side of the storehouse";
                foreach (var d in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) })
                    for (float o = -sh + 0.5f; o <= sh - 0.5f; o++)
                    {
                        var a = b.Pos + d * (sh + 0.5f) + new Vec2(-d.y, d.x) * o;
                        for (int k = 1; k <= 3; k++)   // a longer first leg leaves the router room for legs of two tiles or more
                        {
                            var t = TryLayout(new List<LayoutPiece> { LayoutPiece.Belt(a, a + d * k) }, new Vec2(0, 0), 0, false, "unloader");
                            if (t.Ok) starts.Add(t); else refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}";
                        }
                    }
                var plan = BestFeed(starts, Joins(item, new HashSet<int>(unloads.SelectMany(u => u.Towers)), false), item, refusal);
                if (plan == null) { Blocked("unloader", "the reserve at " + $"({at.x:0.#},{at.y:0.#}): " + unloadWhy); return; }
                plan.Store = at; if (!b.Paused) sim.Apply(new SetPaused(b.Id, true));   // at rest before its belt out stands, or it would give at once
                Log.Add($"[unloader] day {St.Clock.Day} t={St.Clock.Tick / 20}s the storehouse at ({at.x:0.#},{at.y:0.#}) is a winter reserve of {T.Items[item]}: a belt to the line at ({plan.Join.x:0.#},{plan.Join.y:0.#}), {plan.Towers.Count} towers reached");
                unloads.Add(plan); Reserve("unloader", plan.Try); LayUnload(plan); return;
            }
        }
        Unload? PlanUnload(int kind, int item, HashSet<int> served)
        {
            var row = T.Buildings[kind]; float h = row.Size / 2, lane = row.Size % 2 < 0.5f ? 0.5f : 0f; unloadWhy = "";
            if (!LinesOf(sim).Any(line => line.Towers.Any(t => !Full(t)))) return null;
            var joins = Joins(item, served, true);
            if (joins.Count == 0) { unloadWhy = "no straight tile of a short line from which wood reaches only towers"; return null; }
            var fire = St.Hearthfire; float fh = St.Buildings.TryResolve(fire.Id, out int fs) ? T.Buildings[St.Buildings.Items[fs].Kind].Size / 2 : 3; var heads = new List<Vec2>();
            for (float o = -fh + h - 1; o <= fh - h + 1; o++) foreach (var q in new[] { new Vec2(o, fh + h), new Vec2(o, -fh - h), new Vec2(fh + h, o), new Vec2(-fh - h, o) }) heads.Add(fire.Pos + q);
            string refusal = "no free place against the fire";
            var starts = new List<LayoutTry>();
            foreach (var head in heads)
                for (int turn = 0; turn < 8; turn++)
                {
                    var t = TryLayout(new List<LayoutPiece> { LayoutPiece.Building(row.Name, new Vec2(0, 0)), LayoutPiece.Belt(new Vec2(h + 0.5f, lane), new Vec2(h + 1.5f, lane)) }, head, turn & 3, turn >= 4, "unloader");
                    if (t.Ok) starts.Add(t); else refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}";
                }
            return BestFeed(starts, joins, item, refusal);
        }
        /// <summary>
        /// Where a feed may join: a straight tile, no junction near, from which goods reach only towers. shortOnly: the towers counted are the short
        /// ones (the fire's unloader, laid when they are short); else every tower reached (a reserve, laid by day while they are full).
        /// </summary>
        List<(Vec2 beside, Vec2 away, Vec2 tile, HashSet<int> towers, int shorts)> Joins(int item, HashSet<int> served, bool shortOnly)
        {
            var w = sim.World; var grid = w.Grid;
            var joins = new List<(Vec2 beside, Vec2 away, Vec2 tile, HashSet<int> towers, int shorts)>();
            foreach (var line in LinesOf(sim))
            {
                if (shortOnly && !line.Towers.Any(t => !Full(t))) continue;
                foreach (int c in line.Cells)
                {
                    int b = w.BeltOn(c); if (b < 0 || w.Pinned(c) || w.BeltPieces.items[b].In != World.Opposite(w.BeltPieces.items[b].Out) || w.TouchesJunction(c)) continue;
                    HashSet<int>? towers = null; int shorts = 0;
                    for (int side = 0; side < 4; side++)
                    {
                        if (side == w.BeltPieces.items[b].Out || side == w.BeltPieces.items[b].In) continue;
                        int z = w.Neighbour(c, side), far = w.Neighbour(c, World.Opposite(side)); if (z < 0 || far < 0 || !w.TileEmpty(z) || !w.TileEmpty(far) || w.TouchesJunction(z)) continue;
                        int a2 = w.Neighbour(z, side); if (a2 < 0 || !w.TileEmpty(a2)) continue;
                        if (towers == null) { towers = Reach(c, item); towers.RemoveWhere(served.Contains); shorts = shortOnly ? towers.Count(t => !Full(St.Buildings.Items[t].Id)) : towers.Count; }
                        if (shorts == 0) break;
                        var j = sim.Check(new PlaceBuilding(CommandLog.Junction, grid.CellCentre(c), 0));
                        if (j.Ok || j.Reason == Reasons.WalkToBuild || (j.Reason ?? "").StartsWith("not_enough")) joins.Add((grid.CellCentre(z), grid.CellCentre(a2) - grid.CellCentre(z), grid.CellCentre(c), towers, shorts));
                    }
                }
            }
            return joins;
        }
        /// <summary>The best feed from one of these starts (its last piece the belt's first leg) to one of these joins: most towers, then fewest belt tiles.</summary>
        Unload? BestFeed(List<LayoutTry> starts, List<(Vec2 beside, Vec2 away, Vec2 tile, HashSet<int> towers, int shorts)> joins, int item, string refusal)
        {
            var grid = sim.World.Grid; Unload? best = null; float top = float.MinValue; unloadWhy = "";
            if (joins.Count == 0) { unloadWhy = "no straight tile of a line from which it reaches only towers"; return null; }
            static LayoutPiece Leg(LayoutTry s) => s.Pieces[s.Pieces.Count - 1];
            foreach (var j in joins.OrderByDescending(j => j.shorts).ThenBy(j => starts.Count == 0 ? 0 : starts.Min(s => Vec2.Dist(Leg(s).To, j.beside))).Take(30))
                foreach (var st in starts.OrderBy(s => Vec2.Dist(Leg(s).To, j.beside)).Take(40))
                {
                    if (best != null && 100 * j.shorts - Vec2.Dist(Leg(st).To, j.beside) <= top) break;   // none further can be better
                    var leg = Leg(st);
                    var corners = BeltWay(leg.To, j.beside + j.away, new HashSet<int>(st.Cells.Concat(Beside(leg)).Append(grid.CellOf(j.beside))), 45, "unloader");
                    if (corners == null) { refusal = $"no way for the belt to the line at ({j.tile.x:0.#},{j.tile.y:0.#})"; continue; }
                    corners.Add(j.beside); var legs = LegsOf(corners); var head = st.Pieces;
                    // a start that is only a belt (a reserve's) runs on into the route's first straight stretch, which alone may be a tile short
                    if (legs == null && st.Pieces.Count == 1 && corners.Count > 1 && Straight(leg.At, corners[0], corners[1]) && LegsOf(corners.Skip(1).Prepend(leg.At).ToList()) is List<LayoutPiece> grown) { legs = grown; head = new List<LayoutPiece>(); }
                    if (legs == null) { refusal = "a leg shorter than two tiles"; continue; }
                    var t = TryLayout(head.Concat(legs).ToList(), new Vec2(0, 0), 0, false, "unloader");
                    if (!t.Ok) { refusal = $"{t.Refused[0].piece}: {t.Refused[0].why}"; continue; }
                    if (TurnedRound(t) is LayoutPiece round) { refusal = $"{round}: the rules would lay it the other way"; continue; }
                    float score = 100 * j.shorts - t.BeltTiles; if (score <= top) continue;
                    top = score; best = new Unload { Try = t, Join = j.tile, Item = item, Towers = j.towers };
                }
            if (best == null) unloadWhy = refusal;
            return best;
        }
        /// <summary>Three points on one straight line, in this order.</summary>
        static bool Straight(Vec2 a, Vec2 b, Vec2 c) { var u = b - a; var v = c - b; return Math.Abs(u.x * v.y - u.y * v.x) < 0.01f && u.x * v.x + u.y * v.y > 0; }
        /// <summary>Its pieces, then the junction on the line; a piece refused drops what is not begun.</summary>
        void LayUnload(Unload u)
        {
            for (int guard = 0; guard < 12; guard++)
            {
                if (u.Try.Next >= u.Try.Pieces.Count)
                {
                    var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, u.Join, 0));
                    if (j.Ok) { u.Joined = true; Release("unloader"); Did("unloader", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a junction at ({u.Join.x:0.#},{u.Join.y:0.#}) brings the pile's wood onto the line"); }
                    else Blocked("unloader", "the junction on the line: " + j.Reason);
                    return;
                }
                var step = LayNext(u.Try, "unloader", out var why);
                if (step == LayoutStep.Laid) { unloadLaidAt = sim.TickCount; continue; }
                if (step == LayoutStep.Waiting) { Blocked("unloader", why); return; }
                if (step == LayoutStep.Refused)
                {
                    Blocked("unloader", why);
                    if (u.Try.Next == 0 || sim.TickCount - unloadLaidAt > 60 * SimTime.TicksPerSecond) { Release("unloader"); unloads.Remove(u); }
                    return;
                }
            }
        }
    }
}
