using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 3: walls. A ring round a tower, across a belt (gate), across a building, in the fog, on rock, on the lake; what enemies do; repair by hand.
public static class J3
{
    public static void Run()
    {
        var h = H.Load("first", 3, 7, noFog: false, immortal: true);
        h.GiveAll(500);
        h.Say("== Journey 3: walls ==");
        // 3.1 a ring round a tower: four lines that cross the tower's footprint corners
        var tp = Sim.SnapBuilding(h.HearthPos + H.V(0, 10), 2f);
        int tower = h.Place("arrow_tower", tp, 0, "tower north of the fire");
        int w0 = h.St.Walls.Count;
        var r1 = h.Wall("palisade", tp + H.V(-3, -3), tp + H.V(3, -3));
        var r2 = h.Wall("palisade", tp + H.V(3, -3), tp + H.V(3, 3));
        var r3 = h.Wall("palisade", tp + H.V(3, 3), tp + H.V(-3, 3));
        var r4 = h.Wall("palisade", tp + H.V(-3, 3), tp + H.V(-3, -3));
        h.Verdict("3.1 a ring round a tower (four lines 3 m out)", r1.Ok && r2.Ok && r3.Ok && r4.Ok ? "works" : "broken", $"walls {w0} -> {h.St.Walls.Count}");
        // a line straight through the tower: the plan must skip the footprint and lay two pieces
        var thr = h.Wall("palisade", tp + H.V(-5, 0), tp + H.V(5, 0));
        h.Verdict("3.1b a line drawn across a building skips it", thr.Ok && thr.Plan != null && thr.Plan.Any(p => p.Status == WallPieceStatus.SkippedBuilding) ? "works" : "broken", thr.ToString());
        // 3.2 across a belt: a gate
        int woods = h.Node("woods");
        int camp = h.PlaceOnNode("drill", woods);
        int belt = h.BeltBetween(camp, h.Hearth);
        var run = h.AllBeltIds();
        var longPiece = run.Select(id => h.Belt(id)).OrderByDescending(p => p.Length).First();
        var midp = (longPiece.From + longPiece.To) * 0.5f;
        bool horiz = Math.Abs(longPiece.To.y - longPiece.From.y) < 0.1f;
        Vec2 ga = horiz ? midp + H.V(0, -4) : midp + H.V(-4, 0), gb = horiz ? midp + H.V(0, 4) : midp + H.V(4, 0);
        int gates0 = h.AllWallIds().Count(id => h.St.WallKindName(h.W(id).Kind) == "gate");
        var gr = h.Wall("palisade", ga, gb);
        int gates1 = h.AllWallIds().Count(id => h.St.WallKindName(h.W(id).Kind) == "gate");
        h.Verdict("3.2 a wall across a belt puts a gate over it", gr.Ok && gates1 == gates0 + 1 ? "works" : "broken", $"gates {gates0} -> {gates1}, cost {(gr.Cost == null ? "?" : string.Join(" ", gr.Cost.Select(kv => kv.Value + " " + kv.Key)))}");
        int woodA = h.Pile("wood"); h.Run(30);
        h.Verdict("3.2b items still pass under the gate", h.Pile("wood") > woodA ? "works" : "broken", $"wood +{h.Pile("wood") - woodA} in 30 s");
        // a belt drawn over an existing wall must be refused; a belt through a gate allowed? (the contract: belts may cross gates)
        var over = h.Do(new PlaceBelt(new List<Vec2> { tp + H.V(-8, -3), tp + H.V(8, -3) }), "a belt along the ring wall's south side line");
        h.Verdict("3.2c a belt along a wall line is refused", !over.Ok ? "works" : "broken", over.ToString());
        // 3.3 in the fog
        var fog = h.Wall("palisade", H.V(40, 40), H.V(46, 40));
        h.Verdict("3.3 a wall in the fog", !fog.Ok && fog.Reason == "out_of_fog" ? "works" : "broken", fog.ToString());
        // 3.4 on rock: a point inside the west ridge; reveal all first
        h.Do(new DebugRevealAll(true), "reveal all");
        var md = h.Sim.Map;
        var ridge = md.Mountains[0].Polygon;
        float cx = ridge.Average(p => p.x), cy = ridge.Average(p => p.y);
        var rock = h.Wall("palisade", H.V(cx - 2, cy), H.V(cx + 2, cy));
        h.Verdict("3.4 a wall on rock", !rock.Ok ? "works" : "illogical", $"{rock} at ({cx:0},{cy:0}) inside {md.Mountains[0].Name ?? "ridge"}");
        var bOnRock = h.Place("arrow_tower", Sim.SnapBuilding(H.V(cx, cy), 2f), 0, "a tower on rock");
        h.Verdict("3.4b a building on rock", bOnRock == 0 ? "works" : "illogical", "");
        // 3.5 on the lake: summer refused, winter allowed and stays
        var lake = md.Water[0].Polygon;
        float lx = lake.Average(p => p.x), ly = lake.Average(p => p.y);
        var wet = h.Wall("palisade", H.V(lx - 3, ly), H.V(lx + 3, ly));
        h.Verdict("3.5 a wall on open water in summer", !wet.Ok ? "works" : "broken", wet.ToString());
        h.Do(new DebugSetSeason("Winter"), "winter");
        h.Say($"  lakes frozen {h.St.LakesFrozen}");
        var ice = h.Wall("palisade", H.V(lx - 3, ly), H.V(lx + 3, ly));
        h.Verdict("3.5b a wall on the frozen lake in winter", ice.Ok ? "works" : "broken", ice.ToString());
        var iceB = h.Place("arrow_tower", Sim.SnapBuilding(H.V(lx, ly + 5), 2f), 0, "a tower on the ice");
        h.Verdict("3.5c a building on the ice", iceB != 0 ? "works" : "broken", "");
        h.Do(new DebugSetSeason("Summer"), "back to summer");
        h.Say($"  lakes frozen {h.St.LakesFrozen}, wall on the lake still there: {(ice.Ok && h.St.Walls.TryResolve(ice.Id, out _))}, tower on the lake still there: {h.HasB(iceB)}");
        h.Verdict("3.5d what was built on the ice stays when it thaws", (ice.Ok && h.St.Walls.TryResolve(ice.Id, out _)) ? "works (design says it stays)" : "broken", "");
        h.Do(new DebugRevealAll(false), "fog back");

        // 3.6 what enemies do: a palisade across the whole west approach near the fire, then each kind
        // Build a long palisade west of the fire, from y -12 to +12 at x -14 (the lane from the west rift reaches the fire from the west).
        var big = h.Wall("palisade", H.V(-14, -12), H.V(-14, 12));
        h.Say($"  long palisade: {big}");
        foreach (var kind in new[] { "runner", "husk", "ghost", "bat", "golem", "fire_elemental" })
        {
            var hh = H.Load("first", 3, 7, noFog: true, immortal: true);
            hh.GiveAll(500);
            hh.Wall("palisade", H.V(-14, -12), H.V(-14, 12));
            hh.Wall("stone", H.V(-14, 12), H.V(-14, 22));
            int t2 = hh.Place("arrow_tower", Sim.SnapBuilding(H.V(-9, 0), 2f), 0, "tower behind the wall");
            int camp2 = hh.PlaceOnNode("drill", hh.Node("woods", true, 1));
            hh.BeltBetween(camp2, hh.Hearth);
            hh.Spawn(kind, kind == "golem" || kind == "husk" ? 2 : 6, 0);   // by day: admin spawns are spared by daylight and no wave comes
            int ev0 = hh.Events.Count;
            hh.Run(110);
            var hits = new Dictionary<string, int>();
            for (int i = ev0; i < hh.Events.Count; i++)
            {
                var e = hh.Events[i];
                string what = null;
                if (e.Type == (int)EventType.BuildingDamaged) what = hh.HasB(e.Id) ? "building " + hh.KindName(hh.B(e.Id)) : "building";
                else if (e.Type == (int)EventType.WallDestroyed) what = "wall destroyed";
                else if (e.Type == (int)EventType.BeltDestroyed) what = "belt destroyed";
                else if (e.Type == (int)EventType.BeltIgnited) what = "belt ignited";
                else if (e.Type == (int)EventType.BuildingDestroyed) what = "building destroyed";
                if (what != null) hits[what] = hits.TryGetValue(what, out int n) ? n + 1 : 1;
            }
            int wallHits = 0; float wallMin = 1;
            foreach (var id in hh.AllWallIds()) { var w = hh.W(id); if (w.Hp < w.MaxHp) wallHits++; wallMin = Math.Min(wallMin, w.Hp / w.MaxHp); }
            // where are the survivors
            var pos = new List<string>();
            var e2 = hh.St.Enemies;
            for (int s = 0; s < e2.High; s++) if (e2.IsAlive(s) && hh.St.EnemyKindName(e2.Kind[s]) == kind) pos.Add($"({e2.X[s]:0},{e2.Y[s]:0})");
            hh.Say($"  {kind}: after 110 s alive {hh.Enemies(kind)} at {string.Join(" ", pos.Take(4))}, fire hp {hh.St.Hearthfire.Hp:0}, walls damaged {wallHits} (weakest {wallMin * 100:0}%), events: {string.Join(", ", hits.Select(kv => kv.Value + " " + kv.Key))}");
            h.Say($"  {kind}: alive {hh.Enemies(kind)}, fire hp {hh.St.Hearthfire.Hp:0}, walls damaged {wallHits} weakest {wallMin * 100:0}%, {string.Join(", ", hits.Select(kv => kv.Value + " " + kv.Key))}");
        }
        // 3.6b a closed ring round the fire (radius 8): no way round, so walkers must break it. Then a ring with one gate.
        foreach (var variant in new[] { "ring", "ring with a gate", "ring of stone" })
        foreach (var kind in new[] { "runner", "husk", "ghost" })
        {
            var hh = H.Load("first", 3, 7, noFog: true, immortal: true);
            hh.GiveAll(500);
            string wk = variant == "ring of stone" ? "stone" : "palisade";
            hh.Wall(wk, H.V(-8, -8), H.V(8, -8)); hh.Wall(wk, H.V(8, -8), H.V(8, 8)); hh.Wall(wk, H.V(8, 8), H.V(-8, 8)); hh.Wall(wk, H.V(-8, 8), H.V(-8, -8));
            if (variant == "ring with a gate") { var gw = hh.AllWallIds().First(id => Math.Abs(hh.W(id).From.x + 8) < 0.1f && Math.Abs(hh.W(id).To.x + 8) < 0.1f); hh.Do(new Remove(gw), "take the west piece down"); hh.Wall("palisade", H.V(-8, 8), H.V(-8, 1.5f)); hh.Wall("gate", H.V(-8, 1.5f), H.V(-8, -1.5f)); hh.Wall("palisade", H.V(-8, -1.5f), H.V(-8, -8)); }
            hh.Do(new DebugHeroGodMode(true));
            hh.Spawn(kind, kind == "husk" ? 3 : 6, 0);
            int ev0 = hh.Events.Count;
            hh.Run(100);
            int wallsLost = hh.Stat("wallsLost"), fireHits = 0; var kindsHit = new SortedDictionary<string, int>();
            for (int i = ev0; i < hh.Events.Count; i++) { var e = hh.Events[i]; if (e.Type == (int)EventType.BuildingDamaged && e.Id == hh.Hearth) fireHits++; }
            var damaged = hh.AllWallIds().Where(id => hh.W(id).Hp < hh.W(id).MaxHp).Select(id => $"{hh.St.WallKindName(hh.W(id).Kind)} {hh.W(id).From}->{hh.W(id).To} {hh.W(id).Hp:0}/{hh.W(id).MaxHp:0}").ToList();
            h.Say($"  {variant}, {kind}: after 100 s alive {hh.Enemies(kind)}, fire hits {fireHits}, walls lost {wallsLost}, damaged: {string.Join("; ", damaged.Take(3))}");
        }
        // 3.7 repair by hand: damage a wall with runners then carry wood into it
        var hr = H.Load("first", 0, 7, noFog: true, immortal: true);
        hr.GiveAll(300);
        hr.Do(new DebugHeroGodMode(true));
        hr.Wall("palisade", H.V(-6, -6), H.V(6, -6)); hr.Wall("palisade", H.V(6, -6), H.V(6, 6)); hr.Wall("palisade", H.V(6, 6), H.V(-6, 6)); var wr = hr.Wall("palisade", H.V(-6, 6), H.V(-6, -6));
        hr.Spawn("runner", 4, 0);
        for (int i = 0; i < 60 && !hr.AllWallIds().Any(id => hr.W(id).Hp < hr.W(id).MaxHp * 0.7f); i++) hr.Run(2);
        var wid = hr.AllWallIds().OrderBy(id => hr.W(id).Hp / hr.W(id).MaxHp).First();
        var wd = hr.W(wid);
        hr.Say($"  weakest wall piece {wid}: hp {wd.Hp:0}/{wd.MaxHp:0}, walls lost {hr.Stat("wallsLost")}, runners alive {hr.Enemies("runner")}");
        hr.Do(new DebugKillAllEnemies(), "kill all");
        hr.Run(1);
        var l1 = hr.Do(new HeroLoad(hr.Hearth, "wood"), "hero loads wood at the fire");
        hr.Run(8);
        hr.Say("  " + hr.HeroText());
        var u1 = hr.Do(new HeroUnload(wid), "hero unloads wood into the damaged wall");
        hr.Run(12);
        var wd2 = hr.W(wid);
        hr.Say($"  wall {wid}: hp {wd.Hp:0} -> {wd2.Hp:0}, {hr.HeroText()}, repaired events {hr.CountEvents(EventType.WallRepaired)}");
        h.Verdict("3.7 repair a wall by hand with wood", wd.Hp < wd.MaxHp && wd2.Hp > wd.Hp ? "works" : (wd.Hp >= wd.MaxHp ? "unclear (the runners did not damage it)" : "broken"), $"hp {wd.Hp:0} -> {wd2.Hp:0}, 1 wood mends 10");
        var u2 = hr.Do(new HeroUnload(wid), "unload again on a whole wall");
        h.Verdict("3.7b unloading on a whole wall is refused with a reason", !u2.Ok ? "works" : "broken", u2.ToString());
        // stone into a palisade
        hr.Do(new HeroLoad(hr.Hearth, "stone"), "load stone"); hr.Run(6);
        hr.Spawn("runner", 4, 1);
        for (int i = 0; i < 60 && !hr.AllWallIds().Any(id => hr.W(id).Hp < hr.W(id).MaxHp * 0.7f); i++) hr.Run(2);
        hr.Do(new DebugKillAllEnemies()); hr.Run(1);
        var wid2 = hr.AllWallIds().OrderBy(id => hr.W(id).Hp / hr.W(id).MaxHp).First();
        var u3 = hr.Do(new HeroUnload(wid2), "stone into a damaged wooden wall");
        h.Verdict("3.7c the wrong material is refused", !u3.Ok && u3.Reason == "wrong_item" ? "works" : (hr.W(wid2).Hp >= hr.W(wid2).MaxHp ? "unclear (wall whole)" : "broken"), u3.ToString() + $" (wall hp {hr.W(wid2).Hp:0}/{hr.W(wid2).MaxHp:0})");
    }
}
