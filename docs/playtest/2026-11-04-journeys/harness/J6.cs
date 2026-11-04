using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 6: winter. The frozen lake lane, belts slowing, woods not regrowing, the calendar.
public static class J6
{
    static bool InPoly(Vec2 p, Vec2[] poly) => Grid.PointInPolygon(p, poly);

    public static void Run()
    {
        var h = H.Load("first", 0, 7, noFog: true, immortal: true);
        h.Say("== Journey 6: winter (ring 0, first map) ==");
        // 6.1 the calendar: skip three nights, the fourth day is winter
        for (int i = 0; i < 3; i++) { h.Do(new DebugSkipNight(), "skip night"); h.Run(1); h.Say($"  {h.Clock()} frozen {h.St.LakesFrozen}"); }
        h.Verdict("6.1 winter starts on day 4", h.St.Clock.Day == 4 && h.St.Clock.Season.ToLower() == "winter" && h.St.LakesFrozen ? "works" : "broken", $"{h.Clock()}, lakes frozen {h.St.LakesFrozen}");
        h.Say($"  winter day length {h.St.Clock.SecondsLeftInPhase:0} s (design: 1 min 30)");
        h.Verdict("6.1b winter day is 90 s", Math.Abs(h.St.Clock.SecondsLeftInPhase - 90) < 2 ? "works" : "broken", $"{h.St.Clock.SecondsLeftInPhase:0} s");
        h.Phase("Night"); h.Say($"  winter night length {h.St.Clock.SecondsLeftInPhase:0} s (design: 2 min 30)");
        h.Verdict("6.1c winter night is 150 s", Math.Abs(h.St.Clock.SecondsLeftInPhase - 150) < 2 ? "works" : "broken", $"{h.St.Clock.SecondsLeftInPhase:0} s");
        h.Say($"  night 4 wave at ring 0: {string.Join(", ", h.St.Rifts.SelectMany(r => r.NextWave).GroupBy(w => w.Enemy).Select(g => g.Sum(w => w.Count) + " " + h.St.EnemyKindName(g.Key)))}");

        // 6.2 belts slow by 20 percent: the time the first item needs from the camp to the fire
        float FirstArrival(bool winter)
        {
            var hh = H.Load("first", 0, 7, noFog: true, immortal: true);
            hh.GiveAll(300);
            if (winter) hh.Do(new DebugSetSeason("Winter"));
            int camp = hh.PlaceOnNode("drill", hh.Node("woods")); int b = hh.BeltBetween(camp, hh.Hearth);
            float len = hh.AllBeltIds().Sum(id => hh.Belt(id).Length);
            float t0 = hh.Secs;
            for (int i = 0; i < 2000; i++) { hh.Run(0.05f); if (hh.Events.Any(e => e.Type == (int)EventType.ItemArrived && e.Id == hh.Hearth)) break; }
            h.Say($"  {(winter ? "winter" : "summer")}: belt {len:0} m, first item at the fire after {hh.Secs - t0:0.0} s");
            return hh.Secs - t0;
        }
        float ts = FirstArrival(false), tw = FirstArrival(true);
        h.Verdict("6.2 belts carry 20 percent slower in winter", tw > ts * 1.1f ? "works" : "broken", $"first item at the fire: summer {ts:0.0} s, winter {tw:0.0} s (the drill's own time is part of both)");
        // 6.3 woods regrow in summer, not in winter
        {
            var hh = H.Load("first", 0, 7, noFog: true, immortal: true); hh.GiveAll(300);
            int woods = hh.Node("woods"); int camp = hh.PlaceOnNode("drill", woods); hh.BeltBetween(camp, hh.Hearth);
            hh.Run(60); hh.Do(new Remove(camp)); hh.Run(1);
            float a = hh.NodeOf(woods).Remaining; hh.Run(60); float b = hh.NodeOf(woods).Remaining;
            hh.Do(new DebugSetSeason("Winter")); hh.Run(60); float c = hh.NodeOf(woods).Remaining;
            h.Verdict("6.3 woods regrow in summer and stop in winter", b > a && Math.Abs(c - b) < 0.01f ? "works" : "broken", $"remaining {a:0.0} -> {b:0.0} after a summer minute (content: 2 a minute) -> {c:0.0} after a winter minute");
        }
        // 6.4 the frozen lake lane: runners from the east rift in summer go round the lake, in winter across it
        foreach (var winter in new[] { false, true })
        {
            var hh = H.Load("first", 0, 7, noFog: true, immortal: true);
            if (winter) hh.Do(new DebugSetSeason("Winter"));
            var lake = hh.Sim.Map.Water[0].Polygon;
            hh.Spawn("runner", 6, 1);
            int onLake = 0, samples = 0; float arrive = -1; float t0 = hh.Secs;
            for (int i = 0; i < 90; i++)
            {
                hh.Run(1);
                var e = hh.St.Enemies;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) { samples++; if (InPoly(H.V(e.X[s], e.Y[s]), lake)) onLake++; }
                if (arrive < 0 && hh.Events.Any(ev => ev.Type == (int)EventType.BuildingDamaged && ev.Id == hh.Hearth)) arrive = hh.Secs - t0;
            }
            h.Say($"  {(winter ? "winter" : "summer")}: runner samples on the lake {onLake} of {samples}, first hit on the fire at {(arrive < 0 ? "never" : arrive.ToString("0") + " s")}");
            h.Verdict(winter ? "6.4b in winter the runners cross the frozen lake" : "6.4 in summer the runners walk round the lake", winter ? (onLake > 0 ? "works" : "broken") : (onLake == 0 ? "works" : "broken"), $"{onLake} position samples on the lake, fire reached at {(arrive < 0 ? "never" : arrive.ToString("0") + " s")}");
        }
        // 6.5 our own people on the lake: the hero cannot walk on water in summer, can in winter
        foreach (var winter in new[] { false, true })
        {
            var hh = H.Load("first", 0, 7, noFog: true, immortal: true);
            if (winter) hh.Do(new DebugSetSeason("Winter"));
            var lake = hh.Sim.Map.Water[0].Polygon;
            float cx = lake.Average(p => p.x), cy = lake.Average(p => p.y);
            hh.Do(new HeroMove(H.V(cx, cy)), "hero walks to the lake's middle");
            hh.Run(25);
            bool on = InPoly(hh.St.Hero.Pos, lake);
            h.Verdict(winter ? "6.5b the hero walks on the ice" : "6.5 the hero stops at the shore in summer", on == winter ? "works" : "broken", $"hero at {hh.St.Hero.Pos}, on the lake {on}");
        }
        // 6.6 units and the hero 20 percent slower in winter
        {
            var hs = H.Load("first", 0, 7, noFog: true, immortal: true); hs.Do(new HeroMove(H.V(30, 0))); hs.Run(3); float ds = Vec2.Dist(hs.St.Hero.Pos, H.V(0, -3));
            var hw = H.Load("first", 0, 7, noFog: true, immortal: true); hw.Do(new DebugSetSeason("Winter")); hw.Do(new HeroMove(H.V(30, 0))); hw.Run(3); float dw = Vec2.Dist(hw.St.Hero.Pos, H.V(0, -3));
            h.Verdict("6.6 the hero walks 20 percent slower in winter", dw < ds * 0.9f ? "works" : "broken", $"3 s of walking: summer {ds:0.0} m, winter {dw:0.0} m");
        }
        // 6.7 the admin Winter button mid day: the lake freezes at once; and Summer thaws it with things on it (seen in 3.5d)
        {
            var hh = H.Load("first", 0, 7, noFog: true, immortal: true);
            hh.Do(new DebugSetSeason("Winter")); bool f1 = hh.St.LakesFrozen; hh.Do(new DebugSetSeason("Summer")); bool f2 = hh.St.LakesFrozen;
            h.Verdict("6.7 the season buttons freeze and thaw the lake at once", f1 && !f2 ? "works" : "broken", $"winter {f1} summer {f2}");
            // enemies standing on the lake when it thaws?
            hh.Do(new DebugSetSeason("Winter")); hh.Spawn("runner", 6, 1);
            var lake = hh.Sim.Map.Water[0].Polygon;
            for (int i = 0; i < 60; i++) { hh.Run(1); var e = hh.St.Enemies; bool any = false; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && InPoly(H.V(e.X[s], e.Y[s]), lake)) any = true; if (any) break; }
            int before = hh.Enemies("runner");
            hh.Do(new DebugSetSeason("Summer")); hh.Run(20);
            var e2 = hh.St.Enemies; var spots = new List<string>(); for (int s = 0; s < e2.High; s++) if (e2.IsAlive(s) && InPoly(H.V(e2.X[s], e2.Y[s]), lake)) spots.Add($"({e2.X[s]:0},{e2.Y[s]:0})");
            h.Verdict("6.7b runners on the ice when it thaws", spots.Count == 0 ? "works (none left standing in water)" : "illogical", $"{before} runners, {spots.Count} still inside the lake 20 s after the thaw: {string.Join(" ", spots.Take(3))}");
        }
    }
}
