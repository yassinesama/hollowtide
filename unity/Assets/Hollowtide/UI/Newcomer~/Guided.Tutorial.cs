using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.UI.Newcomer
{
    // FTT-521 (30 Nov): the pieces the newcomer needed to play the abbey "tutorial" game end to end, one function per kind of step,
    // beside the older ones in Guided.cs (that file is over its size limit, so new pieces live here).
    public sealed partial class GuidedRun
    {
        string lastId;   // the step id beside its number in the report (FTT-521: one line per step, id and seconds)

        // coreLevel ("Click the fire, then Grow. It pays from your pile."): grow when the pile covers it. When the rules say what the
        // pile lacks, a player speeds the pile up: more makers of each missing item (up to three), fed and belted to the fire, and the
        // hero carries wood home by hand meanwhile.
        bool Grow(HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!Allowed(allow, "core:grow")) return false;
            var r = sim.Check(new GrowHearthfire());
            if (r.Ok) { if (Once("grow")) Do(new GrowHearthfire(), "click the fire, then Grow", refusals); return true; }
            var missing = r.Missing != null ? r.Missing.Keys.ToList() : r.Reason == "not_enough_wood" ? new List<string> { "wood" } : new List<string>();
            if (metSaid.Add("grow " + sim.State.Tutorial.Step + " " + T / (Tps * 30)))
                Say("Grow refused: " + r.Reason + Lacks(r.Missing) + ": the pile fills first" + MakersSay(missing));
            return FillPile(missing, allow, refusals);
        }

        // A building the step asks for that the pile cannot pay yet (the rules answer not_enough_<item> with what it lacks; the step's gold
        // spots also wait for the pile): fill the pile first. False when the pile pays for it.
        bool Short(string kind, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (kind == null || filling || !Allowed(allow, "place:" + kind)) return false;
            if (shortKind == kind && T - shortAt < 2 * Tps) return shortMissing != null && FillQuick(allow, refusals);   // looked a moment ago
            shortKind = kind; shortAt = T; shortMissing = null;
            var near = Around(kind);
            for (int dx = -6; dx <= 6; dx++)
                for (int dy = -6; dy <= 6; dy++)
                {
                    var c = sim.Check(new PlaceBuilding(kind, new Vec2(near.x + dx, near.y + dy), 0));
                    if (c.Ok) return false;
                    if (c.Missing == null || c.Missing.Count == 0) continue;
                    if (metSaid.Add("short " + kind + " " + sim.State.Tutorial.Step + " " + T / (Tps * 30)))
                        Say("the pile cannot pay a " + kind + Lacks(c.Missing) + ": the pile fills first" + MakersSay(c.Missing.Keys.ToList()));
                    shortMissing = c.Missing.Keys.ToList();
                    return FillQuick(allow, refusals);
                }
            return false;
        }
        bool FillQuick(HashSet<string> allow, Dictionary<string, int> refusals)
        {
            filling = true;
            try { FillPile(shortMissing, allow, refusals); } finally { filling = false; }
            return true;
        }
        bool filling;   // filling the pile places makers itself: those never wait on the pile again (no loop)
        string shortKind; int shortAt = -1000; List<string> shortMissing;

        static string Lacks(IReadOnlyDictionary<string, int> missing) => missing != null ? " (lacks " + string.Join(", ", missing.Select(kv => kv.Value + " " + kv.Key)) + ")" : "";

        // The pile lacks these items: a player speeds it up. More makers of each (up to three camps, one of anything else), fed and belted
        // to the fire; by hand meanwhile, wood into a maker of a missing item that stands starved of it, else wood to the fire.
        bool FillPile(List<string> missing, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            foreach (var item in missing)
            {
                string mk = MakerOf(item);
                if (mk != null && Produce(mk, item, allow, refusals, mk == MakerOf("wood") ? 3 : 1)) return true;   // more camps, never a second sawmill nobody feeds
            }
            foreach (var item in missing)
                foreach (int m in Of(MakerOf(item) ?? ""))
                    if (Starved(m, "wood")) { Haul("wood", int.MaxValue, allow, refusals, m); return true; }
            Haul("wood", int.MaxValue, allow, refusals);
            return true;   // waiting for the pile
        }

        // A step that shows gold spots for the maker of the item it waits on ("Build a second {mine} and draw a belt from it into the arrow
        // maker"): a new one goes on the first spot, once a step; Feed then belts from the newest maker, which is that one.
        bool SpotMaker(TutorialView tv, string item, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (item == null || tv.Spots.Count == 0 || string.IsNullOrEmpty(tv.SpotsKind) || tv.SpotsKind != MakerOf(item)) return false;
            if (doneThisStep.Contains("spot maker")) return false;
            if (Short(tv.SpotsKind, allow, refusals)) return true;
            if (!PlaceOnSpot(tv.SpotsKind, tv, allow, refusals)) return false;
            doneThisStep.Add("spot maker");
            return true;
        }

        // The first of the step's gold spots with a free place near it whose ground a belt from the fire's side reaches (FreeSpot asks
        // ExitRoutes). None: said once as a tutorial problem (the rules' SpotsFor does not ask for a way in), and he picks his own spot.
        bool ReachableSpot(string kind, TutorialView tv, out Vec2 hint)
        {
            hint = tv.Spots[0];
            foreach (var sp in tv.Spots) if (FreeSpot(kind, sp, out _, out _, out _, nearest: true)) { hint = sp; return true; }
            if (metSaid.Add("unreachable spots " + tv.Step)) Say("TUTORIAL: none of the " + tv.Spots.Count + " gold spots for the " + kind + " (first " + tv.Spots[0].x + "," + tv.Spots[0].y + ") has a free place a belt from the fire's side can reach: he picks his own spot");
            return false;
        }

        // Saved items back out of the pile (content's winter step: "An {unloader} beside your storehouse takes wood from that pile and puts it on
        // a belt"): a building of the unloader role the step names, put touching what the pointer names (else the fire), set to the item, then
        // belted to the target. False when
        // the step names none, or the line stands already.
        bool PileOut(TutorialView tv, string item, int to, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            var t = sim.Content.Tables;
            string kind = null;
            for (int k = 0; k < t.Buildings.Count; k++)
                if (t.Buildings[k].Role == BuildingRole.Unloader && (tv.Text ?? "").Contains("{" + t.Buildings[k].Name + "}") && Allowed(allow, "place:" + t.Buildings[k].Name)) kind = t.Buildings[k].Name;
            if (kind == null || item == null) return false;
            var have = Of(kind);
            if (have.Count == 0) return PlaceTouching(kind, tv, to, allow, refusals);
            int u = have[0], idx = -1;
            for (int i = 0; i < t.Items.Count; i++) if (t.Items[i] == item) idx = i;
            if (idx >= 0 && Once("pick " + u + " " + item)) { Do(new SetUnloaderItem(u, idx), "its card: take " + item + " from the pile", refusals); return true; }
            return Belt(u, to, "the " + kind + "'s " + item + " to the " + KindName(to), allow, refusals);
        }

        // A one entry target whose entry already has a belt (the arrow maker's wood line), and a new maker with its exit free (step 46's
        // second mine): the line runs from the maker's exit to the belt at the entry, and a junction then merges the two there (MergeAtEntry).
        bool EntryJoin(int from, int to, string item, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!EntryTile(to, out var tile) || doneThisStep.Contains("joined " + to + " " + item)) return false;
            var r = sim.RouteOut(from, tile);
            if (!r.Ok || r.Points == null || r.Points.Count < 2) return false;
            if (!Once("entry join " + from + " " + to)) return true;
            Do(new PlaceBelt(new List<Vec2>(r.Points)), "a belt from the " + KindName(from) + " to the belt at the " + KindName(to) + "'s entry", refusals);
            doneThisStep.Add("joined " + to + " " + item);
            return true;
        }

        // The rules' route finder never crosses a cliff (Grid.CliffBetween stops it); a belt drawn across an edge gets an elevator (content
        // step "elevator": "Drag a belt across a cliff edge"). So when no route exists, he draws it in two halves joined over an edge: the
        // maker's exit to the foot of the edge, then from its top to the target, edges nearest both ends first. True when one was laid.
        bool Climb(int from, int to, string why, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (!Allowed(allow, "belt") || doneThisStep.Contains("climb " + from + " " + to)) return false;
            var g = sim.World.Grid; float cs = g.CellSize;
            var a = PosOf(from); var b = PosOf(to);
            var edges = new List<(float d, Vec2 low, Vec2 high)>();
            float x0 = Math.Min(a.x, b.x) - 6f, x1 = Math.Max(a.x, b.x) + 6f, y0 = Math.Min(a.y, b.y) - 6f, y1 = Math.Max(a.y, b.y) + 6f;
            for (float x = x0; x <= x1; x += cs)
                for (float y = y0; y <= y1; y += cs)
                {
                    var p = new Vec2(x, y);
                    foreach (var step in new[] { new Vec2(cs, 0), new Vec2(0, cs), new Vec2(-cs, 0), new Vec2(0, -cs) })
                    {
                        var q = new Vec2(x + step.x, y + step.y);
                        if (!g.InMap(p) || !g.InMap(q) || !g.CliffBetween(g.CellOf(p), g.CellOf(q))) continue;
                        float d = Math.Abs(p.x - a.x) + Math.Abs(p.y - a.y) + Math.Abs(q.x - b.x) + Math.Abs(q.y - b.y);
                        edges.Add((d, g.CellCentre(g.CellOf(p)), g.CellCentre(g.CellOf(q))));
                    }
                }
            if (edges.Count == 0) return false;
            int firstOk = 0, secondOk = 0; var checkNo = new Dictionary<string, int>();
            foreach (var e in edges.OrderBy(e => e.d).Take(40))
            {
                var first = sim.RouteOut(from, e.low);
                if (!first.Ok || first.Points == null || first.Points.Count < 1) continue;
                firstOk++;
                var second = sim.RouteIn(e.high, to);
                if (!second.Ok || second.Points == null || second.Points.Count < 2) continue;
                secondOk++;
                var line = new List<Vec2>(first.Points);
                foreach (var q in second.Points) if (line.Count == 0 || Math.Abs(line[line.Count - 1].x - q.x) + Math.Abs(line[line.Count - 1].y - q.y) > 0.01f) line.Add(q);
                var lc = sim.Check(new PlaceBelt(line));
                if (!lc.Ok) { checkNo[lc.Reason] = checkNo.TryGetValue(lc.Reason, out int cn) ? cn + 1 : 1; continue; }
                doneThisStep.Add("climb " + from + " " + to);
                Do(new PlaceBelt(line), why + ", over the cliff edge at " + e.low.x + "," + e.low.y + " (an elevator)", refusals);
                return true;
            }
            if (metSaid.Add("no climb " + from + " " + to)) Say("no belt finds a way from the " + KindName(from) + " to the " + KindName(to) + ", not even over one of " + edges.Count + " cliff edges near (" + firstOk + " reached from it, " + secondOk + " reach it on, from the fire's own side: " + (sim.RouteBelt(sim.State.Hearthfire.Id, to).Reason ?? "a way") + ", refused: " + string.Join(", ", checkNo.Select(kv => kv.Key + " " + kv.Value)) + ")");
            return false;
        }

        // A maker whose exit has no way to the target (seed 9's mason: walled in by the mine's belts): a player drags it to a free spot
        // toward the target, turned with its exit toward the fire (FreeSpot), one try every few seconds, three tries at most. Turning it in
        // place was tried first: its exit then landed on its own feed belt and the blocks ran off the wrong way.
        readonly Dictionary<int, int> unwallTries = new Dictionary<int, int>();
        bool Unwall(int from, int to, Dictionary<string, int> refusals)
        {
            if (!sim.State.Buildings.TryResolve(from, out int fs)) return false;
            var b = sim.State.Buildings.Get(fs);
            int n = unwallTries.TryGetValue(from, out int t) ? t : 0;
            if (n >= 3) return false;
            if (!Once("unwall " + from + " " + T / (Tps * 4))) return true;
            unwallTries[from] = n + 1;
            string kind = sim.State.BuildingKindName(b.Kind);
            var aim = PosOf(to);
            var mid = new Vec2((b.Pos.x + aim.x) * 0.5f, (b.Pos.y + aim.y) * 0.5f);
            // A move is not a new building: its spot is asked of the move itself (a new one may be refused for the pile alone).
            Vec2? best = null; int bestRot = 0; float bd = float.MaxValue; var moveNo = new Dictionary<string, int>();
            for (int dx = -6; dx <= 6; dx++)
                for (int dy = -6; dy <= 6; dy++)
                    foreach (int r in new[] { 0, 90, 180, 270 })
                    {
                        var p = new Vec2(mid.x + dx, mid.y + dy);
                        if (Math.Abs(p.x - b.Pos.x) + Math.Abs(p.y - b.Pos.y) < 2f || PortsCovered(kind, r, p)) continue;
                        var mc = sim.Check(new MoveBuilding(from, p, r));
                        if (!mc.Ok) { moveNo[mc.Reason] = moveNo.TryGetValue(mc.Reason, out int mn) ? mn + 1 : 1; continue; }
                        float d = (p.x - mid.x) * (p.x - mid.x) + (p.y - mid.y) * (p.y - mid.y) - 4f * ExitFacing(kind, r, p);
                        if (d < bd) { bd = d; best = p; bestRot = r; }
                    }
            if (best != null)
                Do(new MoveBuilding(from, best.Value, bestRot), "its way out is walled in: drag the " + kind + " toward the " + KindName(to), refusals);
            else Say("its way out is walled in, and no free spot toward the " + KindName(to) + " takes the " + kind + " (" + string.Join(", ", moveNo.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + " " + kv.Value)) + ")");
            return true;
        }

        // FTT-521 (seed 9's mason, whose exit the mine's belts walled in; the step lets nothing be moved): a building is only put
        // where a belt from its exit tile, and one from its entry tile, can reach the fire. Read from the row (its out side, its depth) and the rules' own route, no offset typed.
        bool ExitRoutes(string kind, int rotation, Vec2 at)
        {
            // Anything with sides (a mine, the arrow maker): the ground it stands on must join the fire's by belt, or its line never arrives
            // (seed 8: the second mine's gold spot stood on ground no belt from the fire's side reaches, and the route finder never climbs).
            if (placeAnywhere) return true;   // a second store late in the game: it only has to stand (PlaceTouching)
            if (!Ported(kind))
            {
                // From the four tiles just outside its sides (its own middle may be a rock it digs, where no belt starts).
                float out1 = KindOf(kind).Size * 0.5f + 0.5f;
                foreach (var d in new[] { new Vec2(out1, 0), new Vec2(-out1, 0), new Vec2(0, out1), new Vec2(0, -out1) })
                {
                    var beside = new Vec2(at.x + d.x, at.y + d.y);
                    if (sim.RouteBeltPoints(beside, DoorOf(sim.State.Hearthfire.Id, beside)).Ok) return true;
                }
                return false;
            }
            var k = KindOf(kind);
            int bits = Sides.Rotate(k.OutSides, rotation), side = 0;
            while (side < 3 && (bits & (1 << side)) == 0) side++;
            var way = side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
            float reach = (k.Depth > 0f ? k.Depth : k.Size) * 0.5f + 0.5f;
            // Both ends: the exit and the entry across from it each need open ground with a way to the fire (the entry's feed comes from there).
            foreach (float sign in new[] { 1f, -1f })
            {
                var end = new Vec2(at.x + way.x * reach * sign, at.y + way.y * reach * sign);
                if (!sim.RouteBeltPoints(end, DoorOf(sim.State.Hearthfire.Id, end)).Ok) return false;
            }
            return true;
        }

        // What a stuck step's buildings hold (the step's kind, and the maker of its item): each one's stock and output by item, so the log
        // shows a storehouse that took the wrong item first or a maker that starves.
        string StuckWhy(TutorialView tv)
        {
            var rule = StepRule(tv); if (rule == null) return "";
            string kind = (string)rule["kind"], item = (string)rule["item"];
            var sb = new System.Text.StringBuilder();
            foreach (var k in new[] { kind, item != null ? MakerOf(item) : null }.Where(k => k != null).Distinct())
                foreach (int id in Of(k))
                    if (sim.State.Buildings.TryResolve(id, out int slot))
                    {
                        ref readonly var b = ref sim.State.Buildings.Get(slot);
                        sb.Append(" ").Append(k).Append(" ").Append(id).Append(": holds ").Append(Items(b.Stock)).Append(", out ").Append(Items(b.Out)).Append(b.Paused ? ", paused" : "").Append(";");
                    }
            var makers = item != null ? Of(MakerOf(item) ?? "") : new List<int>(); var targets = kind != null ? Of(kind) : new List<int>();
            if (makers.Count > 0 && targets.Count > 0)
            {
                int m = makers[makers.Count - 1], tg = targets[targets.Count - 1];
                var r = sim.RouteBelt(m, tg); sb.Append(" a belt from the maker to it: ").Append(r.Ok ? "possible" : r.Reason).Append(";");
                foreach (var pt in sim.Inputs(tg)) sb.Append(" its entry at ").Append(pt.Tile.x).Append(",").Append(pt.Tile.y).Append(pt.Taken ? " taken" : " free").Append(", from the maker: ").Append(sim.RouteOut(m, pt.Tile).Reason ?? "possible").Append(", out to the fire: ").Append(sim.RouteBeltPoints(pt.Tile, DoorOf(sim.State.Hearthfire.Id, pt.Tile)).Reason ?? "possible").Append(", from the maker's ground: ").Append(sim.RouteBeltPoints(PosOf(m) + new Vec2(0, 3), pt.Tile).Reason ?? "possible").Append(";");
                foreach (var pt in sim.Outputs(m)) sb.Append(" the maker's exit at ").Append(pt.Tile.x).Append(",").Append(pt.Tile.y).Append(pt.Taken ? " taken" : " free").Append(";");
            }
            return sb.Length > 0 ? " [" + sb.ToString().Trim() + "]" : "";
        }
        string Items(int[] counts)
        {
            if (counts == null) return "nothing";
            var parts = new List<string>();
            for (int i = 0; i < counts.Length; i++) if (counts[i] > 0) parts.Add(counts[i] + " " + sim.State.ItemName(i));
            return parts.Count > 0 ? string.Join(" ", parts) : "nothing";
        }

        // A building that works touching a store (the winter unloader, "beside your storehouse"): put touching a standing storehouse, else the
        // fire, on the side of aimTo. None free: said once as a tutorial problem, and false so the step's other ways go on.
        bool PlaceTouching(string kind, TutorialView tv, int aimTo, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            var t = sim.Content.Tables;
            if (metSaid.Contains("no touching " + tv.Step)) return false;
            if (Short(kind, allow, refusals)) return true;
            if (!Once("touching " + kind + " " + T / (Tps * 2))) return true;   // a key per try: a store laid under the last key marks that key done
            // What it may touch: the stores standing (role storehouse), newest first, as "beside your storehouse" says; the fire last.
            var stores = new List<int>();
            for (int k = 0; k < t.Buildings.Count; k++) if (t.Buildings[k].Role == BuildingRole.Storehouse) { var ids = Of(t.Buildings[k].Name); ids.Reverse(); stores.AddRange(ids); }
            stores.Add(sim.State.Hearthfire.Id);
            var aim = aimTo != 0 ? PosOf(aimTo) : sim.State.Hearthfire.Pos;
            Vec2? best = null; int bestRot = 0, byId = stores[0]; var ring = new Dictionary<string, int>();
            foreach (int store in stores)
            {
                var near = PosOf(store);
                float reach = (t.Buildings[t.FindBuilding(KindName(store) == "fire" ? "hearthfire" : KindName(store))].Size + t.Buildings[t.FindBuilding(kind)].Size) * 0.5f + 1f;
                float bd = float.MaxValue;
                for (float dy = -reach; dy <= reach; dy += 0.5f)
                    for (float dx = -reach; dx <= reach; dx += 0.5f)
                        foreach (int r in new[] { 0, 90, 180, 270 })
                        {
                            var p = new Vec2(near.x + dx, near.y + dy);
                            var c = sim.Check(new PlaceBuilding(kind, p, r));
                            if (!c.Ok) { ring[c.Reason] = ring.TryGetValue(c.Reason, out int rn) ? rn + 1 : 1; continue; }
                            float d = (p.x - aim.x) * (p.x - aim.x) + (p.y - aim.y) * (p.y - aim.y);
                            if (d < bd) { bd = d; best = p; bestRot = r; }
                        }
                if (best != null) { byId = store; break; }
            }
            if (best == null && !doneThisStep.Contains("second store"))
            {
                // Every store is walled in by belts: a player puts down another store with room round it, then the unloader against that one.
                for (int k = 0; k < t.Buildings.Count; k++)
                    if (t.Buildings[k].Role == BuildingRole.Storehouse && Allowed(allow, "place:" + t.Buildings[k].Name))
                    {
                        string store = t.Buildings[k].Name;
                        // Where he looks first, then rings round the fire a little further out each time.
                        var fire0 = sim.State.Hearthfire.Pos; var anchors = new List<Vec2> { Around(store) };
                        foreach (float rr in new[] { 10f, 16f })
                            for (int a = 0; a < 8; a++) anchors.Add(new Vec2(fire0.x + rr * (float)Math.Cos(a * Math.PI / 4), fire0.y + rr * (float)Math.Sin(a * Math.PI / 4)));
                        Vec2 sat = default; int srot = 0; string swhy = null; bool got = false;
                        placeAnywhere = true;
                        try { foreach (var an in anchors) if (FreeSpot(store, an, out sat, out srot, out swhy, nearest: true) && RoomBeside(store, sat)) { got = true; break; } }
                        finally { placeAnywhere = false; }
                        if (!got) { if (metSaid.Add("no second store " + tv.Step)) Say("no roomy spot for a second " + store + NoSpotWhy(store, Around(store), tv)); continue; }
                        doneThisStep.Add("second store");
                        Say("no tile beside the " + KindName(byId) + " takes a " + kind + ": a second " + store + " with room round it");
                        Do(new PlaceBuilding(store, sat, srot), swhy, refusals);
                        return true;
                    }
            }
            if (best == null)
            {
                metSaid.Add("no touching " + tv.Step);
                Say("TUTORIAL: no spot touching the " + KindName(byId) + " takes a " + kind + " (" + string.Join(", ", ring.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + " " + kv.Value)) + ")");
                return false;
            }
            Do(new PlaceBuilding(kind, best.Value, bestRot), "a " + kind + " touching the " + KindName(byId), refusals);
            return true;
        }

        bool placeAnywhere;

        // Room for a two tile building on at least one side of a building of this kind put at this spot: two rows of empty tiles along a side.
        bool RoomBeside(string kind, Vec2 at)
        {
            var w = sim.World; float h = KindOf(kind).Size * 0.5f;
            foreach (var d in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) })
            {
                bool free = true;
                for (float depth = 0.5f; depth <= 1.5f && free; depth += 1f)
                    for (float along = -h + 0.5f; along <= h - 0.5f && free; along += 1f)
                    {
                        var q = new Vec2(at.x + d.x * (h + depth) + d.y * along, at.y + d.y * (h + depth) + d.x * along);
                        free = w.Grid.InMap(q) && w.TileEmpty(w.Grid.CellOf(q));
                    }
                if (free) return true;
            }
            return false;
        }

        // A kind that works only touching a store (the unloader role, read from the rules' row).
        bool Touches(string kind) { int k = sim.Content.Tables.FindBuilding(kind); return k >= 0 && sim.Content.Tables.Buildings[k].Role == BuildingRole.Unloader; }

        // Why no spot fits around a hint: the rules' answers over the same square FreeSpot tries, most common first, and the gold spots
        // the step shows. Said in the log so a step whose spots are all refused reads as a tutorial problem, not a silent stall.
        string NoSpotWhy(string kind, Vec2 hint, TutorialView tv)
        {
            var why = new Dictionary<string, int>();
            for (int dx = -6; dx <= 6; dx++)
                for (int dy = -6; dy <= 6; dy++)
                {
                    var c = sim.Check(new PlaceBuilding(kind, new Vec2(hint.x + dx, hint.y + dy), 0));
                    string k = c.Ok ? "ok but a belt on its door" : c.Reason;
                    why[k] = why.TryGetValue(k, out int n) ? n + 1 : 1;
                }
            var view = tv ?? sim.State.Tutorial;
            return " [around " + hint.x + "," + hint.y + ": " + string.Join(", ", why.OrderByDescending(kv => kv.Value).Take(3).Select(kv => kv.Key + " " + kv.Value))
                + "; gold spots " + view.Spots.Count + (string.IsNullOrEmpty(view.SpotsKind) ? "" : " for " + view.SpotsKind) + "]";
        }

        // A maker that holds less of an input than one of its recipes asks for.
        bool Starved(int maker, string input)
        {
            if (!sim.State.Buildings.TryResolve(maker, out int slot)) return false;
            ref readonly var b = ref sim.State.Buildings.Get(slot);
            string kind = sim.State.BuildingKindName(b.Kind);
            int idx = -1; for (int i = 0; i < sim.Content.Tables.Items.Count; i++) if (sim.Content.Tables.Items[i] == input) idx = i;
            int have = idx >= 0 && b.Stock != null && idx < b.Stock.Length ? b.Stock[idx] : b.StockTotal;
            foreach (var r in Recipes(kind)) if (r.ins.TryGetValue(input, out int need)) return have < need;
            return false;
        }

        string KindName(int id) => sim.State.Buildings.TryResolve(id, out int slot) ? sim.State.BuildingKindName(sim.State.Buildings.Get(slot).Kind) : "fire";

        // Each missing item's makers as they stand: what they hold in and out, and whether paused (so a stalled chain shows in the log).
        string MakersSay(List<string> items)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var item in items)
                foreach (int id in Of(MakerOf(item) ?? ""))
                    if (sim.State.Buildings.TryResolve(id, out int slot))
                    {
                        ref readonly var b = ref sim.State.Buildings.Get(slot);
                        sb.Append("; ").Append(item).Append(" maker ").Append(id).Append(" in ").Append(b.StockTotal).Append(" out ").Append(b.OutTotal).Append(b.Paused ? " paused" : "");
                    }
            return sb.ToString();
        }

        // A step waits on an item whose maker starves (the arrow maker holds 1 wood of the 3 a batch needs): the hero carries the missing
        // input into it by hand, from trees or rocks that give it, as a player tops up a slow line.
        bool HandFeed(string item, HashSet<string> allow, Dictionary<string, int> refusals)
        {
            if (item == null || !Allowed(allow, "hero:gather") || !Allowed(allow, "hero:unload")) return false;
            string mk = MakerOf(item);
            if (mk == null || mk == MakerOf("wood")) return false;
            foreach (int m in Of(mk))
                foreach (var r in Recipes(mk))
                {
                    if (!r.outs.ContainsKey(item)) continue;
                    foreach (var input in r.ins.Keys)
                        if (Starved(m, input) && Gatherable(input)) { Haul(input, int.MaxValue, allow, refusals, m); return true; }
                }
            return false;
        }

        // Is there a known node that gives this item (trees for wood, rocks for stone)?
        bool Gatherable(string item)
        {
            var st = sim.State;
            for (int i = 0; i < st.Nodes.High; i++)
                if (st.Nodes.IsAlive(i) && st.Nodes.Get(i).Remaining > 0 && st.NodeKnown(st.Nodes.Get(i)) && st.ItemName(st.Nodes.Get(i).Item) == item) return true;
            return false;
        }

        // FTT-521 (seed 9's arrow chain laid eleven junctions in one step, none of which a belt could leave): three given up in a step, and he
        // stops laying more there; the step's other ways (by hand) go on.
        int junctionsGivenUp, junctionsStep = -1;
        bool GaveUpJunction()
        {
            if (junctionsStep != sim.State.Tutorial.Step) { junctionsStep = sim.State.Tutorial.Step; junctionsGivenUp = 0; }
            if (++junctionsGivenUp == 3) Say("three junctions here led nowhere: no more on this step");
            return junctionsGivenUp >= 3;
        }

        // Wood carried home by hand (content T0 "carry it home", and while the pile fills for a Grow): gather until his back holds count
        // (or is full), then unload at the fire.
        bool Haul(string item, int count, HashSet<string> allow, Dictionary<string, int> refusals, int to = 0)
        {
            var h = sim.State.Hero;
            int carried = Math.Max(h.StackCount, h.StackCounts[0] + h.StackCounts[1]);
            bool carrying = carried > 0;
            // Home once his back holds the step's count (or is full), or he stopped gathering with something on it.
            bool enough = carried >= Math.Max(1, Math.Min(count, h.StackMax > 0 ? h.StackMax : count));
            if ((enough || (carrying && h.State != HeroState.Gathering && h.State != HeroState.Walking)) && Allowed(allow, "hero:unload"))
            {
                if (Once("unload " + T / (Tps * 5))) Do(new HeroUnload(to != 0 ? to : sim.State.Hearthfire.Id), to != 0 ? "right click the " + KindName(to) + " to unload" : "right click the fire to unload", refusals);
                return true;   // on his way home: no gathering meanwhile
            }
            if (!carrying && Allowed(allow, "hero:gather") && Once("gather " + T / (Tps * 5))) { Gather(refusals, item); return true; }
            return carrying;
        }
    }
}
