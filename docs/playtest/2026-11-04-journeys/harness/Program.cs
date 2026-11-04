using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

public static class Program
{
    public static int Main(string[] args)
    {
        var which = args.Length > 0 ? new HashSet<string>(args) : new HashSet<string> { "1", "2" };
        if (which.Contains("1")) J1.Run();
        if (which.Contains("2")) J2.Run();
        if (which.Contains("3")) J3.Run();
        if (which.Contains("4")) J4.Run();
        if (which.Contains("5")) J5.Run();
        if (which.Contains("6")) J6.Run();
        if (which.Contains("7")) J7.Run();
        if (which.Contains("9")) J9.Run();
        if (which.Contains("10")) J10.Run();
        return 0;
    }
}

// Journey 1: the first minute at ring 0 on the first map, as a player would do it, in order.
public static class J1
{
    public static void Run()
    {
        var h = H.Load("first", 0);
        h.Say("== Journey 1: first minute at ring 0 ==");
        h.Say($"start: {h.Clock()}, pile {h.PileText()}, {h.HeroText()}, hearth {h.HearthPos} level {h.St.Hearthfire.Level} hp {h.St.Hearthfire.Hp}");

        // 1. gather by hand from the nearest woods
        int woods = h.Node("woods");
        var n = h.NodeOf(woods);
        h.Say($"nearest woods {n.Pos} remaining {n.Remaining} dist {Vec2.Dist(n.Pos, h.HearthPos):0.0}");
        var r = h.Do(new HeroGather(woods), "right click the tree");
        float t0 = h.Secs;
        h.Run(25);
        h.Say($"  after 25 s: {h.HeroText()}, node remaining {h.NodeOf(woods).Remaining}, gathered events {h.CountEvents(EventType.HeroGathered)}, stack full events {h.CountEvents(EventType.HeroStackFull)}");
        h.Verdict("1.1 gather by hand", h.HeroCarried == 10 ? "works" : "broken", $"carrying {h.HeroCarried} after 25 s (1 item per second after the walk, stops at 10)");

        // 2. carry to the fire
        int pileBefore = h.Pile("wood");
        h.Do(new HeroUnload(h.Hearth), "right click the fire");
        h.Run(8);
        h.Say($"  after 8 s: {h.HeroText()}, pile {h.PileText()}");
        h.Verdict("1.2 carry to the fire, pile goes up", h.Pile("wood") == pileBefore + 10 && h.HeroCarried == 0 ? "works" : "broken", $"pile wood {pileBefore} -> {h.Pile("wood")}");

        // 3. gather again, keep going: does he stop by himself at 10 and does the second column take stone?
        int quarry = h.Node("quarry");
        h.Do(new HeroGather(quarry), "right click the rocks");
        h.Run(20);
        h.Say($"  {h.HeroText()}");
        h.Do(new HeroGather(woods), "right click the tree while carrying stone");
        h.Run(20);
        h.Say($"  {h.HeroText()}");
        h.Verdict("1.3 two columns, stone then wood", h.St.Hero.StackCounts[0] == 10 && h.St.Hero.StackCounts[1] == 10 ? "works" : "broken", h.HeroText());
        h.Do(new HeroGather(woods), "right click a tree with both columns full");
        h.Do(new HeroUnload(h.Hearth), "unload both at the fire");
        h.Run(10);
        h.Say($"  {h.HeroText()}, pile {h.PileText()}");
        h.Verdict("1.4 the fire takes both columns", h.HeroCarried == 0 ? "works" : "broken", $"pile {h.PileText()}");

        // 4. lumber camp on the woods, belt to the fire
        int camp = h.PlaceOnNode("drill", woods, "place a lumber camp on the tree");
        h.Say($"  pile {h.PileText()}");
        int belt = h.BeltBetween(camp, h.Hearth, "auto belt camp -> fire");
        h.Say($"  pile {h.PileText()}, belts {h.BeltCount()}");
        int woodBefore = h.Pile("wood");
        h.Run(40);
        h.Say($"  after 40 s: pile {h.PileText()}, items on belts {h.BeltItems()}, camp {h.Stock(h.B(camp))}, arrived events {h.CountEvents(EventType.ItemArrived)}");
        h.Verdict("1.5 camp and belt feed the pile", h.Pile("wood") > woodBefore ? "works" : "broken", $"wood {woodBefore} -> {h.Pile("wood")} in 40 s");

        // 5. a fletcher and a belt to a tower: wood from a second camp into the fletcher, arrows to the tower
        int woods2 = h.Node("woods", true, 1);
        h.Give("wood", 60);
        int camp2 = h.PlaceOnNode("drill", woods2, "place a second lumber camp");
        var c2 = h.B(camp2);
        var fl = h.Place("fletcher", Sim.SnapBuilding(c2.Pos + H.V(0, -6), 2f), 0, "place an arrow maker 6 m south of it");
        if (fl == 0) fl = h.Place("fletcher", Sim.SnapBuilding(c2.Pos + H.V(6, 0), 2f), 0, "place an arrow maker 6 m east of it");
        int b2 = h.BeltBetween(camp2, fl, "auto belt camp 2 -> arrow maker");
        var fb = h.B(fl);
        int tower = 0;
        foreach (var off in new[] { H.V(7, 0), H.V(-7, 0), H.V(0, 7), H.V(0, -7), H.V(7, 7), H.V(-7, 7) })
        {
            var spot = Sim.SnapBuilding(fb.Pos + off, 2f);
            if (Vec2.Dist(spot, h.HearthPos) > 17) continue;
            tower = h.Place("arrow_tower", spot, 0, $"place an arrow tower at {spot}");
            if (tower != 0) break;
        }
        if (tower == 0) { h.Verdict("1.6 arrows reach the tower by belt", "broken", "no spot for a tower near the arrow maker inside the light"); return; }
        int b3 = h.BeltBetween(fl, tower, "auto belt arrow maker -> tower");
        h.Run(60);
        var tw = h.B(tower);
        h.Say($"  after 60 s: arrow maker {h.Stock(h.B(fl))} progress {h.B(fl).Progress:0.00}, tower {h.Stock(tw)} ammo {tw.Ammo}, items on belts {h.BeltItems()}, produced {h.CountEvents(EventType.ItemProduced)}");
        h.Verdict("1.6 arrows reach the tower by belt", tw.StockTotal > 0 ? "works" : "broken", $"tower hopper {h.Stock(tw)}");

        // 6. a palisade across the west lane, near the tower
        h.Give("wood", 40);
        var wr = h.Wall("palisade", tw.Pos + H.V(-4, -5), tw.Pos + H.V(-4, 5));
        h.Verdict("1.7 a palisade", wr.Ok ? "works" : "broken", wr.ToString() + " walls now " + h.St.Walls.Count);

        // 7. the first night: jump to dusk, read the preview, then night, watch
        h.Phase("Dusk");
        foreach (var rf in h.St.Rifts) h.Say($"  rift {rf.Name} at {rf.Pos} visible {rf.Visible} next wave: {string.Join(", ", rf.NextWave.Select(w => w.Count + " " + h.St.EnemyKindName(w.Enemy)))}");
        h.Verdict("1.8 dusk preview", h.St.Rifts.All(x => x.Visible && x.NextWave.Count > 0) ? "works" : "broken", "both rifts show tonight's wave at ring 0 (riftsAlwaysVisible)");
        h.Run(30);
        h.Say($"  {h.Clock()}");
        int killed0 = h.Stat("enemiesKilled");
        float fire0 = h.St.Hearthfire.Hp;
        int shots0 = h.Stat("shotsFired");
        h.Run(130);
        h.Say($"  {h.Clock()}, {h.EnemyText()}, killed {h.Stat("enemiesKilled") - killed0}, shots {h.Stat("shotsFired") - shots0}, fire hp {fire0:0} -> {h.St.Hearthfire.Hp:0}, tower {h.Stock(h.B(tower))}, hero {h.HeroText()}, buildings lost {h.Stat("buildingsLost")}, walls lost {h.Stat("wallsLost")}");
        h.Verdict("1.9 first night", h.St.Clock.Phase == Hollowtide.Game.Phase.Day && h.St.Hearthfire.Lit ? "works" : "broken", $"{h.Clock()} fire hp {h.St.Hearthfire.Hp:0}");
        // Where did the runners go: did any reach the fire?
        h.Say($"  hits on the fire: {h.Events.Count(e => e.Type == (int)EventType.BuildingDamaged && e.Id == h.Hearth)} damage events");
    }
}

// Journey 2: belts in every shape, on a revealed first map with a full pile.
public static class J2
{
    public static void Run()
    {
        var h = H.Load("first", 0, 7, noFog: true);
        h.GiveAll(500);
        h.Say("== Journey 2: belts in every shape ==");
        var o = h.HearthPos + H.V(0, 20); // an empty field north of the fire
        // 2.1 hand drawn straight belt in the open, from nothing to nothing
        int a = h.BeltLine(o.x - 10, o.y, o.x - 2, o.y);
        h.Verdict("2.1 hand drawn belt in the open", a != 0 ? "works" : "broken", "a belt from nothing to nothing is allowed");
        // 2.2 a corner in one stroke
        int c = h.BeltLine(o.x + 2, o.y, o.x + 8, o.y, o.x + 8, o.y + 6);
        h.Verdict("2.2 a corner in one stroke", c != 0 ? "works" : "broken", $"pieces now {h.BeltCount()}");
        // a diagonal is refused
        var d = h.Do(new PlaceBelt(new List<Vec2> { H.V(o.x, o.y - 5), H.V(o.x + 4, o.y - 9) }), "a diagonal belt");
        h.Verdict("2.2b a diagonal is refused with a reason", !d.Ok && d.Reason == "bad_shape" ? "works" : "broken", d.ToString());

        // 2.3 auto connect: a camp on woods to the fire, and to a fletcher, and a fletcher to a tower
        int woods = h.Node("woods");
        int camp = h.PlaceOnNode("drill", woods);
        int belt1 = h.BeltBetween(camp, h.Hearth, "auto belt camp -> fire");
        h.Verdict("2.3 auto connect camp to fire", belt1 != 0 ? "works" : "broken", "");
        // 2.4 a second belt from the same camp: the drill has one output socket (south), so this must say no_output
        int belt1b = h.BeltBetween(camp, h.Hearth, "a second auto belt from the same camp");
        h.Verdict("2.4 a drill has one output", belt1b == 0 ? "works" : "illogical", "the router says no_output when the only socket is taken (expected, the UI must say it)");

        // 2.5 belts into every input side of a refiner: a fletcher takes north and south only
        var fl = h.Place("fletcher", Sim.SnapBuilding(o + H.V(0, 12), 2f), 0, "fletcher in the open");
        var socks = h.Sim.Sockets(fl);
        h.Say("  fletcher sockets: " + string.Join(", ", socks.Select(s => $"{Sides.Names[s.Side]} {(s.In ? "in" : "out")} {(s.Free ? "free" : "taken")} {s.Pos}")));
        var fb = h.B(fl);
        foreach (var side in new[] { "north", "south", "east", "west" })
        {
            Vec2 from = side == "north" ? fb.Pos + H.V(0, 6) : side == "south" ? fb.Pos + H.V(0, -6) : side == "east" ? fb.Pos + H.V(6, 0) : fb.Pos + H.V(-6, 0);
            Vec2 to = side == "north" ? fb.Pos + H.V(0, 1) : side == "south" ? fb.Pos + H.V(0, -1) : side == "east" ? fb.Pos + H.V(1, 0) : fb.Pos + H.V(-1, 0);
            var r = h.Do(new PlaceBelt(new List<Vec2> { from, to }), $"belt into the fletcher's {side} side");
            bool expectOk = side == "north" || side == "south";
            h.Verdict($"2.5 belt into {side} side of a refiner", r.Ok == expectOk ? "works" : "broken", r.ToString() + (expectOk ? " (input side)" : " (output side, must refuse)"));
        }
        // rotate: a fletcher turned 90 takes east and west
        var fl2 = h.Place("fletcher", Sim.SnapBuilding(o + H.V(14, 12), 2f), 90, "fletcher rotated 90");
        var s2 = h.Sim.Sockets(fl2);
        h.Verdict("2.5b rotation turns the sides", s2.Any(s => s.In && (Sides.Names[s.Side] == "east" || Sides.Names[s.Side] == "west")) ? "works" : "broken", string.Join(", ", s2.Select(s => $"{Sides.Names[s.Side]} {(s.In ? "in" : "out")}")));

        // 2.6 a merge into the side of a belt: two drills on two woods, one belt to the fire, the other ends into its side
        int woods2 = h.Node("woods", true, 1);
        int camp2 = h.PlaceOnNode("drill", woods2);
        h.Run(30);
        // the trunk: pieces of the camp's belt, which carry items by now
        var trunkPieces = h.AllBeltIds().Where(id => { var p = h.Belt(id); return p.Length >= 4 && p.ItemCount > 0; }).ToList();
        h.Say($"  trunk pieces >= 4 m: {trunkPieces.Count}");
        int mergeTo = 0; Vec2 mid = default;
        foreach (var id in trunkPieces) { var p = h.Belt(id); mid = (p.From + p.To) * 0.5f; mid = Sim.SnapPoint(mid); if (Vec2.Dist(mid, h.HearthPos) > 4) { mergeTo = id; break; } }
        var pm = h.Belt(mergeTo);
        bool horizontal = Math.Abs(pm.To.y - pm.From.y) < 0.1f;
        Vec2 side0 = horizontal ? mid + H.V(0, 5) : mid + H.V(5, 0);
        var mr = h.Do(new PlaceBelt(new List<Vec2> { side0, mid }), $"a belt ending into the side of piece {mergeTo} at {mid}");
        h.Verdict("2.6 a merge into a side", mr.Ok ? "works" : "broken", mr.ToString());
        if (mr.Ok)
        {
            h.Run(1);
            var mp = h.Belt(mr.Id);
            h.Say($"  merge piece next type {mp.NextType} slot {mp.NextSlot} merge dist {mp.MergeDist}");
            h.Verdict("2.6b the merge is linked", mp.NextType == BeltNext.Merge ? "works" : "broken", mp.NextType.ToString());
            // feed the merge from a mine on the quarry: stone must reach the fire through the wood trunk
            // a second camp on the north east woods; its belt ends into the side of the trunk's vertical piece
            h.Do(new Remove(mr.Id), "take the test merge belt down");
            int mine0 = h.PlaceOnNode("drill", h.Node("woods", true, 3));
            var ms = h.Sim.Sockets(mine0).First(x => !x.In);
            Result fr0 = Result.Fail("no vertical trunk piece");
            foreach (var id in trunkPieces)
            {
                var tp = h.Belt(id);
                if (Math.Abs(tp.To.x - tp.From.x) > 0.1f) continue;
                float yLo = Math.Min(tp.From.y, tp.To.y) + 1, yHi = Math.Max(tp.From.y, tp.To.y) - 1;
                for (float y = yHi; y >= yLo && !fr0.Ok; y -= 1)
                {
                    if (y >= ms.Pos.y - 1) continue;
                    var end = H.V(tp.From.x, y);
                    var pts = new List<Vec2> { ms.Pos, H.V(ms.Pos.x, y), end };
                    fr0 = h.Sim.Check(new PlaceBelt(pts));
                    if (fr0.Ok) fr0 = h.Do(new PlaceBelt(pts), "belt camp 3 -> side of the trunk " + string.Join(" ", pts));
                }
                if (fr0.Ok) break;
            }
            if (!fr0.Ok) h.Say("  no merge path found: " + fr0);
            mr = fr0.Ok ? fr0 : mr;
            h.Run(60);
            int woodM = h.Pile("wood"); int arrived0 = h.CountEvents(EventType.ItemArrived);
            h.Run(60);
            int oneCamp = 0; { var probe = H.Load("first", 0, 7, noFog: true); probe.GiveAll(500); int c1 = probe.PlaceOnNode("drill", probe.Node("woods")); probe.BeltBetween(c1, probe.Hearth); probe.Run(60); int w = probe.Pile("wood"); probe.Run(60); oneCamp = probe.Pile("wood") - w; }
            h.Say($"  60 s with the merge: wood +{h.Pile("wood") - woodM} at the fire (one camp alone gives +{oneCamp}), camp 3 {h.Stock(h.B(mine0))}, merge belt holds {h.BeltItemsOn(mr.Id)}");
            h.Verdict("2.6c items cross the merge into the trunk and reach the fire", fr0.Ok && h.Pile("wood") - woodM > oneCamp + 5 ? "works" : "broken", $"wood +{h.Pile("wood") - woodM} a minute with two camps on one trunk against +{oneCamp} with one");
            h.Do(new Remove(mine0), "take down camp 3 again");
        }

        // 2.7 a fork dropped on a belt, a fork with three outputs
        int runPiece = trunkPieces.FirstOrDefault(id => id != mergeTo && h.St.Belts.TryResolve(id, out _));
        if (runPiece == 0) runPiece = mergeTo;
        var rp = h.Belt(runPiece);
        var forkAt = Sim.SnapPoint((rp.From + rp.To) * 0.5f);
        int beltsBefore = h.BeltCount();
        var fr = h.Do(new PlaceSplitter(forkAt, 0), $"drop a fork on piece {runPiece} at {forkAt}");
        h.Verdict("2.7 a fork dropped on a belt cuts it in two", fr.Ok && h.BeltCount() == beltsBefore + 1 ? "works" : "broken", $"{fr} pieces {beltsBefore} -> {h.BeltCount()}");
        // three outputs: belts leaving the fork on the three free sides
        bool horiz = Math.Abs(rp.To.y - rp.From.y) < 0.1f;
        var outs = new List<Result>();
        // a belt drawn from one metre beside the fork (what a grid snap gives) and one drawn from the fork's own point
        var near = h.Do(new PlaceBelt(new List<Vec2> { forkAt + (horiz ? H.V(0, 1) : H.V(1, 0)), forkAt + (horiz ? H.V(0, 5) : H.V(5, 0)) }), "belt starting 1 m beside the fork");
        h.Run(1);
        h.Say($"  fork outs after the 1 m belt: {h.St.Splitters.Items[0].OutCount}");
        h.Verdict("2.7b a belt starting 1 m beside the fork is NOT an output", h.St.Splitters.Items[0].OutCount == 1 ? "illogical" : "works", $"the sim links a belt to a fork only within 0.55 m; a grid snapped start 1 m away is a loose belt (outs {h.St.Splitters.Items[0].OutCount})");
        if (near.Ok) h.Do(new Remove(near.Id), "take that loose belt down");
        if (horiz) { outs.Add(h.Do(new PlaceBelt(new List<Vec2> { forkAt, forkAt + H.V(0, 5) }), "belt out of the fork north, from its own point")); outs.Add(h.Do(new PlaceBelt(new List<Vec2> { forkAt, forkAt + H.V(0, -5) }), "belt out of the fork south")); }
        else { outs.Add(h.Do(new PlaceBelt(new List<Vec2> { forkAt, forkAt + H.V(5, 0) }), "belt out of the fork east, from its own point")); outs.Add(h.Do(new PlaceBelt(new List<Vec2> { forkAt, forkAt + H.V(-5, 0) }), "belt out of the fork west")); }
        h.Run(1);
        h.Verdict("2.7c a fork with three outputs (the cut belt plus two sides from its point)", outs.All(x => x.Ok) && h.St.Splitters.Items[0].OutCount == 3 ? "works" : "broken", string.Join(" / ", outs) + $" outs {h.St.Splitters.Items[0].OutCount}");
        int beforeItems = h.CountEvents(EventType.ItemArrived);
        int woodMid = h.Pile("wood");
        h.Run(60);
        var sp = h.St.Splitters.Items[0];
        int openEnds = 0, openItems = 0; foreach (var id in h.AllBeltIds()) { var p = h.Belt(id); if (p.NextType == BeltNext.None && p.ItemCount > 0) { openEnds++; openItems += p.ItemCount; } }
        h.Say($"  after 60 s: fork outs {sp.OutCount}, items on belts {h.BeltItems()}, pile wood {woodMid} -> {h.Pile("wood")}, open ended pieces with items {openEnds} holding {openItems}, stopped pieces {h.AllBeltIds().Count(id => h.Belt(id).Stopped)}");
        h.Verdict("2.8 a belt ending in the open fills and stops", openEnds > 0 ? "works" : "broken", $"{openEnds} open ended pieces holding {openItems} items; wood still reaches the fire: +{h.Pile("wood") - woodMid}");
        h.Run(60);
        h.Say($"  after 60 s more: open pieces hold {h.AllBeltIds().Where(id => h.Belt(id).NextType == BeltNext.None).Sum(id => h.Belt(id).ItemCount)} items, wood {h.Pile("wood")}");
        h.Verdict("2.8b when the side belts are full everything goes on to the fire", h.Pile("wood") > woodMid + 20 ? "works" : "broken", $"wood {woodMid} -> {h.Pile("wood")} over 2 min");

        // 2.9 two items on one belt: a quarry drill merging into the wood trunk
        int quarry = h.Node("quarry");
        int mine = h.PlaceOnNode("drill", quarry);
        int qb = h.BeltBetween(mine, h.Hearth, "auto belt mine -> fire");
        h.Run(40);
        int stoneBefore = h.Pile("stone"); int woodBefore = h.Pile("wood");
        h.Run(30);
        h.Verdict("2.9 wood and stone both flow (two drills to the fire)", h.Pile("stone") > stoneBefore && h.Pile("wood") > woodBefore ? "works" : "broken", $"wood +{h.Pile("wood") - woodBefore} stone +{h.Pile("stone") - stoneBefore} in 30 s");

        // 2.10 take down a piece, a run, a fork; refunds
        int wood0 = h.Pile("wood");
        var piece = h.AllBeltIds().Last();
        var rm = h.Do(new Remove(piece), "take down one piece");
        h.Verdict("2.10 take down one piece refunds", rm.Ok && rm.Refund != null && rm.Refund.ContainsKey("wood") ? "works" : "broken", rm.ToString());
        var runId = qb;
        int piecesBefore = h.BeltCount();
        var rr = h.Do(new RemoveBeltRun(runId), "take down the mine's whole run");
        h.Verdict("2.10b take down a run", rr.Ok && h.BeltCount() < piecesBefore ? "works" : "broken", $"pieces {piecesBefore} -> {h.BeltCount()}, {rr}");
        var sid = h.St.Splitters.Items[0].Id;
        var rf = h.Do(new Remove(sid), "take down the fork");
        h.Verdict("2.10c take down a fork", rf.Ok ? "works" : "broken", rf.ToString() + ", do the two halves of the cut belt join again: pieces " + h.BeltCount());
        // 2.11 repair a cut: a runner breaks a belt piece, a gap appears, lay a piece over it
        h.Say("  (repair a cut is checked in journey 3 with real enemies)");
    }
}
