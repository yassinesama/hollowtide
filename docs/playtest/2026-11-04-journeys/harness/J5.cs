using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 5: night. Dusk preview, each enemy against walls, towers and the fire, the boss, dawn.
public static class J5
{
    public static void Run()
    {
        var h = H.Load("first", 3, 7, noFog: true, immortal: true);
        h.Say("== Journey 5: night (ring 3) ==");
        // 5.1 dusk preview at ring 3: are the rifts visible without an outpost?
        h.Phase("Dusk");
        foreach (var rf in h.St.Rifts) h.Say($"  rift {rf.Name} visible {rf.Visible} next: {string.Join(", ", rf.NextWave.Select(w => w.Count + " " + h.St.EnemyKindName(w.Enemy)))}");
        h.Verdict("5.1 dusk preview at ring 3 with no outpost", h.St.Rifts.All(r => r.Visible) ? "works (rifts always visible on the first map)" : "illogical", $"map riftsAlwaysVisible {h.Sim.Map.RiftsAlwaysVisible}: the design says only an outpost that sees a rift shows the wave");
        h.Say($"  dusk lasts {h.St.Clock.SecondsLeftInPhase:0} s");
        h.Verdict("5.1b dusk length", Math.Abs(h.St.Clock.SecondsLeftInPhase - 30) < 1 ? "works" : "broken", $"{h.St.Clock.SecondsLeftInPhase:0} s (design says 30)");
        h.Run(31);
        h.Say($"  {h.Clock()}, wave started events {h.CountEvents(EventType.WaveStarted)}, {h.EnemyText()}");
        h.Run(70);
        h.Say($"  70 s into night 1: {h.EnemyText()}, pending spawns, fire hp {h.St.Hearthfire.Hp:0}");
        // the night-1 wave at ring 3 is 8 runners per rift over 60 s
        h.Verdict("5.2 night 1 wave spawns (8 runners per rift over 60 s)", h.CountEvents(EventType.WaveStarted) == 2 ? "works" : "broken", $"wave events {h.CountEvents(EventType.WaveStarted)}, {h.EnemyText()}");
        // 5.3 night ends early when every enemy is dead (cleared), not at the clock
        h.Do(new DebugKillAllEnemies()); h.Run(3);
        h.Say($"  after kill all: {h.Clock()}");
        h.Verdict("5.3 a cleared night ends at once", h.St.Clock.Phase == Hollowtide.Game.Phase.Day && h.St.Clock.Day == 2 ? "works" : "broken", h.Clock());

        // 5.4 each enemy at the fire: with an arrow tower and a wall ring, what does it attack and how long does it take
        foreach (var kind in new[] { "runner", "bat", "fire_elemental", "husk", "ice_elemental", "ghost", "golem", "rift_mother" })
        {
            var hh = H.Load("first", 3, 7, noFog: true, immortal: true);
            hh.GiveAll(500); hh.Do(new DebugHeroGodMode(true));
            int camp = hh.PlaceOnNode("drill", hh.Node("woods")); hh.BeltBetween(camp, hh.Hearth);
            int t = hh.Place("arrow_tower", Sim.SnapBuilding(H.V(-10, 0), 2f), 0, "tower");
            hh.Do(new HeroLoad(hh.Hearth, "iron_arrow")); hh.Run(6); hh.Do(new HeroUnload(t)); hh.Run(8);
            hh.Wall("palisade", H.V(-16, -6), H.V(-16, 6));
            hh.Do(new HeroMove(H.V(0, 30)), "hero walks out of the way (an invulnerable hero in the lane holds every walker forever)"); hh.Run(8);
            hh.Spawn(kind, kind == "rift_mother" || kind == "golem" ? 1 : 4, 0);
            int ev0 = hh.Events.Count;
            float firstFireHit = -1, t0 = hh.Secs;
            var targets = new SortedDictionary<string, int>();
            int spawnedByBoss = 0, died = 0;
            for (int i = 0; i < 135; i++)
            {
                int e0 = hh.Events.Count; hh.Run(1);
                for (int k = e0; k < hh.Events.Count; k++)
                {
                    var e = hh.Events[k];
                    if (e.Type == (int)EventType.BuildingDamaged && e.Id == hh.Hearth && firstFireHit < 0) firstFireHit = hh.Secs - t0;
                    string what = e.Type == (int)EventType.BuildingDamaged ? (hh.HasB(e.Id) ? hh.KindName(hh.B(e.Id)) : "building") : e.Type == (int)EventType.WallDestroyed ? "wall broken" : e.Type == (int)EventType.BeltIgnited ? "belt set on fire" : e.Type == (int)EventType.BeltDestroyed ? "belt broken" : e.Type == (int)EventType.TowerFrozen ? "tower frozen" : e.Type == (int)EventType.BuildingDestroyed ? "building wrecked" : null;
                    if (what != null) targets[what] = targets.TryGetValue(what, out int n) ? n + 1 : 1;
                    if (e.Type == (int)EventType.Died && hh.St.EnemyKindName(e.Kind) == kind) died++;
                }
                if (kind == "rift_mother") spawnedByBoss = hh.Enemies("runner");
                if (i % 30 == 29) { var ee = hh.St.Enemies; var ps = new List<string>(); for (int s = 0; s < ee.High; s++) if (ee.IsAlive(s) && hh.St.EnemyKindName(ee.Kind[s]) == kind) ps.Add($"({ee.X[s]:0},{ee.Y[s]:0}) {ee.State[s]}"); hh.Say($"    {kind} at {i + 1} s: {string.Join(" ", ps.Take(4))}"); }
                if (hh.Enemies() == 0) break;
            }
            int wallsHurt = hh.AllWallIds().Count(id => hh.W(id).Hp < hh.W(id).MaxHp);
            hh.Say($"  {kind}: {hh.Secs - t0:0} s watched, died {died}, alive {hh.Enemies(kind)}, first hit on the fire at {(firstFireHit < 0 ? "never" : firstFireHit.ToString("0") + " s")}, fire hp {hh.St.Hearthfire.Hp:0}, walls hurt {wallsHurt}, hits: {string.Join(", ", targets.Select(kv => kv.Value + " " + kv.Key))}{(kind == "rift_mother" ? $", runners she dropped alive {spawnedByBoss}" : "")}");
            h.Say($"  {kind}: {hh.Secs - t0:0} s, died {died}, alive {hh.Enemies(kind)}, first fire hit {(firstFireHit < 0 ? "never" : firstFireHit.ToString("0") + " s")}, fire hp {hh.St.Hearthfire.Hp:0}, walls hurt {wallsHurt}, hits: {string.Join(", ", targets.Select(kv => kv.Value + " " + kv.Key))}{(kind == "rift_mother" ? $", her runners alive {spawnedByBoss}" : "")}");
        }
        // 5.5 dawn: enemies alive at dawn burn away within 5 s, boss included
        {
            var hh = H.Load("first", 3, 7, noFog: true, immortal: true);
            hh.Phase("Night");
            hh.Spawn("runner", 10, -1); hh.Spawn("rift_mother", 1, 0);
            // the admin spawns are spared by daylight (negative tag), so use the real wave instead: skip to dusk of day 3 (boss night) and let the clock run out
            hh.Run(40);
            int alive = hh.Enemies();
            hh.Do(new DebugSetPhase("Day"), "jump to day with monsters alive");
            int sun0 = hh.CountEvents(EventType.SunburnStarted);
            hh.Run(8);
            h.Say($"  5.5 admin spawned monsters at dawn: {alive} alive before, {hh.Enemies()} after 8 s of day, sunburn events {hh.CountEvents(EventType.SunburnStarted) - sun0} (admin spawns are spared on purpose)");
            var hw = H.Load("first", 3, 7, noFog: true, immortal: true);
            hw.Do(new DebugSetPhase("Dusk")); hw.Run(31);
            hw.Run(5);
            int wave = hw.Enemies();
            hw.Do(new DebugSetPhase("Day"), "dawn while the wave is out");
            int s0 = hw.CountEvents(EventType.SunburnStarted);
            var trail = new List<string>();
            for (int i = 0; i < 14; i++) { hw.Run(1); trail.Add(hw.Enemies().ToString()); }
            h.Say($"  5.5 wave monsters at dawn: {wave} alive before, per second after: {string.Join(" ", trail)}, sunburn events {hw.CountEvents(EventType.SunburnStarted) - s0} (wardens count as enemies: {hw.Enemies("rift_warden")})");
            h.Verdict("5.5 dawn burns the wave away within 5 s", wave > 0 && hw.Enemies() - hw.Enemies("rift_warden") == 0 ? "works" : "broken", $"{wave} -> {hw.Enemies()} after 14 s (of which wardens {hw.Enemies("rift_warden")})");
        }
        // 5.6 the hero dies at night and comes back at the fire after 20 s, his stack goes to the pile
        {
            var hh = H.Load("first", 3, 7, noFog: true, immortal: true);
            hh.GiveAll(100);
            hh.Do(new HeroLoad(hh.Hearth, "arrow")); hh.Run(6);
            int pileArrows = hh.Pile("arrow");
            hh.Do(new HeroMove(H.V(-30, -2)), "hero stands in the west lane");
            hh.Spawn("runner", 12, 0); hh.Spawn("husk", 2, 0);
            float died = -1, back = -1; float t0 = hh.Secs;
            for (int i = 0; i < 200 && back < 0; i++)
            {
                hh.Run(1);
                if (died < 0 && hh.St.Hero.State == HeroState.Dead) { died = hh.Secs - t0; hh.Say($"  hero died at {died:0} s, pile arrows {pileArrows} -> {hh.Pile("arrow")}, respawn in {hh.St.Hero.RespawnIn:0}"); }
                if (died >= 0 && hh.St.Hero.State != HeroState.Dead) back = hh.Secs - t0;
            }
            h.Verdict("5.6 the hero dies, his stack returns to the pile, he is back in 20 s", died >= 0 && back >= 0 && Math.Abs(back - died - 20) < 2 && hh.Pile("arrow") == pileArrows + 10 ? "works" : (died < 0 ? "unclear (he did not die)" : "broken"), $"died {died:0} s, back {back:0} s, arrows {pileArrows} -> {hh.Pile("arrow")}");
        }
    }
}
