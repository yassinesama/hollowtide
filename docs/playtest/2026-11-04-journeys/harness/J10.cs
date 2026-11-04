using System;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
public static class J10
{
    public static void Run()
    {
        // Does the sword auto attack? The hero with the sword stands in the west lane, one runner walks by.
        var h = H.Load("first", 0, 7, noFog: true, immortal: true);
        h.Do(new DebugHeroGodMode(true));
        h.Do(new HeroToggleWeapon(), "sword out"); h.Run(1);
        h.Say($"  weapon {h.St.Hero.Weapon}");
        h.Do(new HeroMove(H.V(-2.6f, 0)), "stand on the fire's west side where the runners arrive"); h.Run(8);
        h.Spawn("runner", 3, 0);
        int ev0 = h.Events.Count; h.Run(60);
        int heroHits = 0, bowShots = 0; for (int i = ev0; i < h.Events.Count; i++) { var e = h.Events[i]; if (e.Type == (int)EventType.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Kind == 0) heroHits++; if (e.Type == (int)EventType.ShotFired) bowShots++; }
        h.Say($"  runners alive {h.Enemies("runner")}, physical hits on enemies {heroHits}, shots fired {bowShots}, {h.HeroText()}, killed {h.Stat("enemiesKilled")}");
        h.Verdict("9.3b the sword swings by itself at a passing enemy", heroHits > 0 ? "works" : "broken", $"{heroHits} sword hits, {h.Stat("enemiesKilled")} killed in 60 s");
        // and against the stationary warden
        var hw = H.Load("first", 3, 7, noFog: true, immortal: true); hw.Do(new DebugHeroGodMode(true)); hw.Do(new HeroToggleWeapon()); hw.Run(1); hw.Say($"  weapon {hw.St.Hero.Weapon}, ring 3 warden id {hw.St.Rifts[0].WardenId}");
        var rift = hw.St.Rifts[0];
        hw.Do(new HeroMove(rift.Pos + H.V(1.2f, 0))); hw.Run(30);
        int e1 = hw.Events.Count; float hp0 = 0; if (hw.St.Enemies.TryResolve(rift.WardenId, out int ws)) hp0 = hw.St.Enemies.Hp[ws];
        hw.Run(30);
        float hp1 = 0; if (hw.St.Enemies.TryResolve(rift.WardenId, out ws)) hp1 = hw.St.Enemies.Hp[ws];
        int hits = 0; for (int i = e1; i < hw.Events.Count; i++) { var e = hw.Events[i]; if (e.Type == (int)EventType.Hit && e.Id == rift.WardenId) hits++; }
        hw.Say($"  warden hp {hp0:0} -> {hp1:0} in 30 s, hits {hits}, {hw.HeroText()}, dist {Vec2.Dist(hw.St.Hero.Pos, rift.Pos):0.0}");
        h.Verdict("9.3c the sword hits the rift warden", hits > 0 ? "works" : "broken", $"warden hp {hp0:0} -> {hp1:0}, hero state {hw.St.Hero.State} at {Vec2.Dist(hw.St.Hero.Pos, rift.Pos):0.0} m");
        // the bow against the warden for comparison
        var hb = H.Load("first", 3, 7, noFog: true, immortal: true); hb.Do(new DebugHeroGodMode(true));
        hb.Do(new HeroMove(rift.Pos + H.V(6f, 0))); hb.Run(30); int e2 = hb.Events.Count; hb.Run(30);
        int bhits = 0; for (int i = e2; i < hb.Events.Count; i++) { var e = hb.Events[i]; if (e.Type == (int)EventType.Hit && e.Id == rift.WardenId) bhits++; }
        h.Verdict("9.3d the bow hits the rift warden", bhits > 0 ? "works" : "broken", $"{bhits} hits in 30 s, hero {hb.St.Hero.State}");
        var h0 = H.Load("first", 0, 7); h.Verdict("9.3e rifts at ring 0 have no warden", h0.St.Rifts.All(r => r.WardenId == 0) ? "illogical" : "works", $"warden ids {string.Join(",", h0.St.Rifts.Select(r => r.WardenId))}: at ring 0 a rift can never be closed, the only win is dawn after night 6");
    }
}
