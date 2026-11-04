using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 7: ring 2. Barracks and units, target rules, outposts and the wave preview, an expedition to a rift, the warden, closing a rift.
public static class J7
{
    public static void Run()
    {
        var h = H.Load("first", 3, 7, noFog: true, immortal: true);
        h.GiveAll(500); h.Do(new DebugHeroGodMode(true));
        h.Say("== Journey 7: ring 2 and 3 (barracks, units, outposts, rifts) ==");
        h.Say($"  unit cap at fire level {h.St.Hearthfire.Level}: {h.St.Hearthfire.UnitCap}");
        // 7.1 a barracks fed by hand: wood plus iron makes an archer in 20 s
        int bk = h.Place("barracks", Sim.SnapBuilding(h.HearthPos + H.V(0, -8), 3f), 0, "barracks south of the fire");
        h.Do(new HeroLoad(h.Hearth, "wood")); h.Run(6); h.Do(new HeroLoad(h.Hearth, "iron")); h.Run(6);
        h.Do(new HeroUnload(bk), "both columns into the barracks"); h.Run(10);
        h.Say($"  barracks {h.Stock(h.B(bk))} progress {h.B(bk).Progress:0.00}");
        int units0 = h.Units();
        h.Run(25);
        h.Say($"  after 25 s: units {h.Units()} ({h.Units("archer")} archers), barracks {h.Stock(h.B(bk))} progress {h.B(bk).Progress:0.00}, unit made events {h.CountEvents(EventType.UnitMade)}");
        h.Verdict("7.1 wood plus iron in a barracks makes an archer in 20 s", h.Units("archer") >= 1 ? "works" : "broken", $"archers {h.Units("archer")} after 35 s with 10 wood and 10 iron");
        h.Run(30);
        h.Say($"  after 30 s more: units {h.Units()} archers {h.Units("archer")}, barracks {h.Stock(h.B(bk))}");
        // iron plus stone: knights; coal: pyromancers
        h.Do(new HeroLoad(h.Hearth, "stone")); h.Run(6); h.Do(new HeroLoad(h.Hearth, "iron")); h.Run(6); h.Do(new HeroUnload(bk)); h.Run(35);
        h.Say($"  knights {h.Units("knight")}, barracks {h.Stock(h.B(bk))}");
        h.Verdict("7.1b iron plus stone makes a knight", h.Units("knight") >= 1 ? "works" : "broken", $"knights {h.Units("knight")}");
        h.Do(new HeroLoad(h.Hearth, "coal")); h.Run(6); h.Do(new HeroUnload(bk)); h.Run(35);
        h.Verdict("7.1c coal makes a pyromancer (ring 3)", h.Units("pyromancer") >= 1 ? "works" : "broken", $"pyromancers {h.Units("pyromancer")}, barracks {h.Stock(h.B(bk))}");
        // 7.2 the unit cap: feed until it stops
        for (int i = 0; i < 6; i++) { h.Do(new HeroLoad(h.Hearth, "wood")); h.Run(5); h.Do(new HeroLoad(h.Hearth, "iron")); h.Run(5); h.Do(new HeroUnload(bk)); h.Run(28); }
        h.Say($"  units {h.Units()} cap {h.St.Hearthfire.UnitCap}, barracks {h.Stock(h.B(bk))} progress {h.B(bk).Progress:0.00}");
        h.Verdict("7.2 the barracks stops at the unit cap", h.Units() <= h.St.Hearthfire.UnitCap ? "works" : "broken", $"units {h.Units()} cap {h.St.Hearthfire.UnitCap}");
        h.Do(new GrowHearthfire(), "grow the fire"); h.Run(30);
        h.Verdict("7.2b growing the fire raises the cap and the barracks goes on", h.St.Hearthfire.UnitCap > 5 && h.Units() > 5 ? "works" : "unclear", $"cap {h.St.Hearthfire.UnitCap}, units {h.Units()}");
        // 7.3 rally flag and target rules
        var rally = h.Do(new SetRally(bk, H.V(-15, 0)), "rally flag at (-15, 0)");
        h.Do(new HeroLoad(h.Hearth, "wood")); h.Run(5); h.Do(new HeroLoad(h.Hearth, "iron")); h.Run(5); h.Do(new HeroUnload(bk)); h.Run(40);
        var u = h.St.Units; var near = 0; for (int s = 0; s < u.High; s++) if (u.IsAlive(s) && !u.Special[s] && Vec2.Dist(H.V(u.X[s], u.Y[s]), H.V(-15, 0)) < 4) near++;
        h.Verdict("7.3 new units walk to the rally flag", rally.Ok && near > 0 ? "works" : "broken", $"{near} units within 4 m of the flag");
        int anyUnit = 0; for (int s = 0; s < u.High; s++) if (u.IsAlive(s) && !u.Special[s]) { anyUnit = u.IdOf(s); break; }
        var r1 = h.Do(new SetTargetRule(anyUnit, Hollowtide.Game.TargetRule.Strongest), "unit target rule strongest");
        int tw = h.Place("arrow_tower", Sim.SnapBuilding(H.V(12, 0), 2f), 0, "a tower");
        var r2 = h.Do(new SetTargetRule(tw, Hollowtide.Game.TargetRule.Weakest), "tower target rule weakest");
        var r3 = h.Do(new SetTargetRule(bk, Hollowtide.Game.TargetRule.Weakest), "a rule on a barracks");
        h.Verdict("7.3b target rules on a unit and a tower, refused on a barracks", r1.Ok && r2.Ok && !r3.Ok ? "works" : "broken", $"{r1} / {r2} / {r3}");
        // 7.4 outposts and the wave preview: a fresh ring 3 world where rifts are hidden
        {
            var ho = H.Load("first", 3, 7, noFog: true, immortal: true); ho.GiveAll(500);
            ho.Say($"  map riftsAlwaysVisible at ring 3: {ho.Sim.Map.RiftsAlwaysVisible}");
            ho.Phase("Dusk");
            var seen0 = ho.St.Rifts.Select(r => r.Visible).ToList();
            ho.Phase("Day");
            var west = ho.St.Rifts[0];
            int op = ho.Place("outpost", Sim.SnapBuilding(west.Pos + H.V(12, 0), 3f), 0, "outpost 12 m from the west rift");
            ho.Phase("Dusk");
            var seen1 = ho.St.Rifts.Select(r => r.Visible).ToList();
            ho.Say($"  rifts visible before outpost {string.Join(",", seen0)}, after {string.Join(",", seen1)}, west preview: {string.Join(", ", ho.St.Rifts[0].NextWave.Select(w => w.Count + " " + ho.St.EnemyKindName(w.Enemy)))}");
            h.Verdict("7.4 an outpost within 14 m of a rift shows its wave at dusk", op != 0 && seen1[0] ? "works" : "broken", $"visible {string.Join(",", seen1)} (before {string.Join(",", seen0)})");
            if (seen0.All(x => x)) h.Verdict("7.4b without an outpost the rifts are hidden", "illogical", "the first map sets riftsAlwaysVisible, so outposts never add anything on it (fine at ring 0, wrong at ring 2 and 3 by the design)");
            // an outpost lights a circle
            h.Verdict("7.4c an outpost reveals fog round it", ho.St.Fog.IsRevealed(west.Pos + H.V(12, 8)) ? "works" : "broken", "point 8 m from the outpost revealed (revealAll is on in this harness, so this proves nothing: screen step)");
        }
        // 7.5 the expedition: call units, walk to the west rift, the warden fights back, kill it, the rift closes, the next wave grows by half
        {
            var he = H.Load("first", 3, 7, noFog: true, immortal: true); he.GiveAll(500); he.Do(new DebugHeroGodMode(true));
            var west = he.St.Rifts[0];
            he.Do(new DebugSpawnUnit("archer", he.HearthPos + H.V(0, -6), 8), "8 archers at the fire");
            he.Do(new DebugSpawnUnit("knight", he.HearthPos + H.V(0, -8), 4), "4 knights");
            he.Run(1);
            var call = he.Do(new HeroCallUnits(12), "hero calls units within 12 m");
            int following = 0; var u2 = he.St.Units; for (int s = 0; s < u2.High; s++) if (u2.IsAlive(s) && u2.Following[s]) following++;
            h.Verdict("7.5 call units", call.Ok && following == 12 ? "works" : "broken", $"{following} following");
            he.Do(new HeroMove(west.Pos + H.V(6, 0)), "march to 6 m from the west rift");
            float t0 = he.Secs; int wardenHp0 = 0; bool arrived = false; int unitsLost = 0; float wardenHpMin = 1500; bool closed = false; float closedAt = -1;
            var warden = west.WardenId;
            for (int i = 0; i < 240 && !closed; i++)
            {
                he.Run(1);
                if (!arrived && Vec2.Dist(he.St.Hero.Pos, west.Pos) < 8) { arrived = true; he.Say($"  hero reached the rift at {he.Secs - t0:0} s with {he.Units()} units, {he.HeroText()}"); }
                if (he.St.Enemies.TryResolve(warden, out int ws)) wardenHpMin = Math.Min(wardenHpMin, he.St.Enemies.Hp[ws]);
                if (!he.St.Rifts[0].Open) { closed = true; closedAt = he.Secs - t0; }
            }
            unitsLost = he.Stat("unitsLost");
            he.Say($"  after {he.Secs - t0:0} s: rift open {he.St.Rifts[0].Open}, warden hp low point {wardenHpMin:0}, units alive {he.Units()}, units lost {unitsLost}, rift closed events {he.CountEvents(EventType.RiftClosed)}, {he.HeroText()}");
            h.Verdict("7.5b the warden fights back", unitsLost > 0 || he.St.Hero.Hp < he.St.Hero.MaxHp ? "works" : "unclear", $"units lost {unitsLost} (warden: 60 damage every 20 s within 4 m)");
            h.Verdict("7.5c the strike closes the rift", closed ? "works" : "broken", closed ? $"closed after {closedAt:0} s of march and fight" : $"still open after 240 s, warden hp low point {wardenHpMin:0} of 1500");
            if (closed)
            {
                he.Do(new DebugKillAllEnemies()); he.Run(1);
                int ev1 = he.Events.Count;
                he.Phase("Night"); he.Run(1);
                he.Say($"  rifts open: {string.Join(",", he.St.Rifts.Select(r => r.Open))}");
                int total = 0; for (int i = ev1; i < he.Events.Count; i++) if (he.Events[i].Type == (int)EventType.WaveStarted) total += he.Events[i].Other;
                he.Say($"  night {he.St.Clock.Day} wave after closing the west rift: {total} from the open rift (base 8 runners)");
                h.Verdict("7.5d the other rift's wave grows by half", total == 12 ? "works" : "broken", $"{total} spawned by the east rift (8 times 1.5 = 12)");
                var spawnClosed = he.Do(new DebugSpawnEnemy("runner", 0, 1), "admin spawn at the closed rift");
                h.Verdict("7.5e admin spawn at a closed rift is refused", !spawnClosed.Ok ? "works" : "broken", spawnClosed.ToString());
            }
        }
        // 7.6 units on the march shoot at half rate; units left standing hold and auto attack
        {
            var hm = H.Load("first", 3, 7, noFog: true, immortal: true); hm.Do(new DebugHeroGodMode(true));
            hm.Do(new DebugSpawnUnit("archer", H.V(-10, 0), 3)); hm.Run(1);
            hm.Spawn("runner", 6, 0);
            hm.Run(60);
            h.Verdict("7.6 standing archers shoot runners on their own", hm.Stat("enemiesKilled") > 0 ? "works" : "broken", $"killed {hm.Stat("enemiesKilled")}, archers alive {hm.Units("archer")}");
        }
        // 7.7 ruins give their reward once
        {
            var hr = H.Load("first", 3, 7, noFog: true, immortal: true); hr.Do(new DebugHeroGodMode(true));
            var ruin = hr.St.Ruins[0];
            int iron0 = hr.Pile("iron");
            hr.Do(new HeroMove(ruin.Pos), "walk to the ruin " + ruin.Name + " at " + ruin.Pos);
            hr.Run(40);
            h.Verdict("7.7 a ruin gives its reward on the first visit", hr.St.Ruins[0].Looted && hr.Pile("iron") > iron0 ? "works" : "broken", $"looted {hr.St.Ruins[0].Looted}, iron {iron0} -> {hr.Pile("iron")}, reward {string.Join(" ", ruin.Reward.Select(kv => kv.Value + " " + kv.Key))}, looted events {hr.CountEvents(EventType.RuinLooted)}, {hr.HeroText()}");
        }
    }
}
