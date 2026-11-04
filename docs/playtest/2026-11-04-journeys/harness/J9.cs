using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 9 (sim side): losing and winning. Journey 8 (equilibrium and admin) is here too.
public static class J9
{
    public static void Run()
    {
        // 8. the equilibrium world and the admin commands
        {
            var h = H.Load("equilibrium", 3, 7);
            h.Say("== Journey 8: equilibrium world and admin commands ==");
            h.Say($"  ring {h.St.Ring}, buildings {h.St.Buildings.Count}, belts {h.BeltCount()}, walls {h.St.Walls.Count}, rifts {h.St.Rifts.Count}, rates: {string.Join(", ", Enumerable.Range(0, h.St.SpawnRates.Length).Where(i => h.St.SpawnRates[i] > 0).Select(i => h.St.SpawnRates[i].ToString("0.#") + " " + h.St.EnemyKindName(i)))}");
            int k0 = h.Stat("enemiesKilled");
            h.Run(120);
            h.Say($"  2 min: killed {h.Stat("enemiesKilled") - k0}, alive {h.Enemies()}, fire hp {h.St.Hearthfire.Hp:0}, towers lost {h.Stat("towersLost")}, walls lost {h.Stat("wallsLost")}, {h.Clock()}");
            h.Verdict("8.1 the equilibrium world runs by itself", h.Stat("enemiesKilled") - k0 > 20 && h.St.Hearthfire.Hp > 250 ? "works" : "broken", $"killed {h.Stat("enemiesKilled") - k0} in 2 min, fire hp {h.St.Hearthfire.Hp:0}");
            // every admin command
            var r = h.Do(new DebugSetSpawnRate("runner", 0), "runner slider to 0");
            foreach (var kind in new[] { "bat", "fire_elemental", "husk", "ice_elemental", "ghost", "golem" }) h.Sim.Apply(new DebugSetSpawnRate(kind, 0));
            h.Do(new DebugKillAllEnemies()); h.Run(1);
            int before = h.Enemies(); h.Run(30);
            h.Verdict("8.2 sliders at 0 stop the flow", h.Enemies() <= before + 1 ? "works" : "broken", $"enemies {before} -> {h.Enemies()} after 30 s (wardens stay)");
            int sp0 = h.Stat("endlessSpawned");
            h.Do(new DebugSetSpawnRate("runner", 60)); h.Run(30);
            h.Verdict("8.2b a slider at 60 a minute gives 30 in 30 s", h.Stat("endlessSpawned") - sp0 >= 28 ? "works" : "broken", $"spawned {h.Stat("endlessSpawned") - sp0} in 30 s (the towers killed some: {h.Enemies("runner")} alive)");
            var bad = h.Do(new DebugSetSpawnRate("runner", 500), "slider past 120");
            h.Verdict("8.2c a rate above 120 is refused", !bad.Ok ? "works" : "broken", bad.ToString());
            h.Do(new DebugSetSpawnRate("runner", 0)); h.Do(new DebugKillAllEnemies()); h.Run(1);
            var g = h.Do(new DebugGive("wood", 100)); int w = h.Pile("wood");
            h.Verdict("8.3 give 100 wood", g.Ok ? "works" : "broken", $"pile wood {w}");
            var neg = h.Do(new DebugGive("wood", -100000), "give minus a lot");
            h.Verdict("8.3b a negative give cannot go below zero", h.Pile("wood") == 0 ? "works" : "broken", $"wood {h.Pile("wood")}");
            h.Do(new DebugFillHoppers()); h.Run(1);
            int full = 0, towers = 0; foreach (var id in h.AllBuildingIds()) { var b = h.B(id); if (h.St.IsTower(b)) { towers++; if (b.StockTotal >= 10) full++; } }
            h.Verdict("8.4 fill every hopper", full == towers ? "works" : "broken", $"{full} of {towers} towers full");
            h.Do(new DebugRevealAll(true)); bool a1 = h.St.Fog.IsRevealed(H.V(70, 40)); h.Do(new DebugRevealAll(false)); bool a2 = h.St.Fog.IsRevealed(H.V(70, 40));
            h.Verdict("8.5 reveal all on and off", a1 && !a2 ? "works" : "broken", $"far corner revealed on {a1}, after off {a2}");
            h.Do(new DebugSetPhase("Night")); bool n = h.St.Clock.Phase == Hollowtide.Game.Phase.Night; h.Do(new DebugSetPhase("Day")); bool d = h.St.Clock.Phase == Hollowtide.Game.Phase.Day;
            h.Verdict("8.6 day and night buttons on the endless map", n && d ? "works" : "broken", "");
            int day0 = h.St.Clock.Day; h.Do(new DebugSkipNight()); h.Run(1);
            h.Verdict("8.6b skip the night advances the day", h.St.Clock.Day == day0 + 1 ? "works" : "broken", $"day {day0} -> {h.St.Clock.Day}, {h.Clock()}");
            h.Do(new DebugHeroGodMode(true)); h.Do(new DebugSetSpawnRate("golem", 30)); h.Do(new HeroMove(h.St.Rifts[0].Pos)); h.Run(60);
            h.Verdict("8.7 hero god mode", h.St.Hero.State != HeroState.Dead && h.St.Hero.Hp >= h.St.Hero.MaxHp * 0.99f ? "works" : "broken", h.HeroText());
            h.Do(new DebugSetSpawnRate("golem", 0)); h.Do(new DebugKillAllEnemies());
        }
        // 9. losing and winning
        {
            var h = H.Load("first", 0, 7);
            h.Say("== Journey 9: losing and winning ==");
            h.Spawn("runner", 40, -1);
            float t0 = h.Secs; bool lost = false;
            for (int i = 0; i < 300 && !lost; i++) { h.Run(1); lost = h.St.Outcome == Outcome.Lost; }
            h.Say($"  fire hp {h.St.Hearthfire.Hp:0}, lit {h.St.Hearthfire.Lit}, outcome {h.St.Outcome} after {h.Secs - t0:0} s, lost events {h.CountEvents(EventType.RunLost)}, out events {h.CountEvents(EventType.HearthfireOut)}");
            h.Verdict("9.1 the fire goes out and the run is lost", lost && h.CountEvents(EventType.RunLost) == 1 && h.CountEvents(EventType.HearthfireOut) == 1 ? "works" : "broken", $"outcome {h.St.Outcome} after {h.Secs - t0:0} s with 80 runners");
            var after = h.Do(new PlaceBuilding("drill", H.V(-8, 11), 0), "place after the loss");
            var move = h.Do(new HeroMove(H.V(5, 5)), "move the hero after the loss");
            h.Run(5);
            h.Verdict("9.1b commands after the loss", !after.Ok || !move.Ok ? "works" : "illogical", $"place {after}, move {move}: the sim answers ok and nothing moves, Tick stops; the UI must block or say run_over");
            h.Say($"  stats: {string.Join(", ", h.St.Stats.Select(kv => kv.Key + " " + kv.Value))}");
        }
        {
            var h = H.Load("first", 0, 7, noFog: true, immortal: true);
            for (int i = 0; i < 6; i++) { h.Do(new DebugSkipNight()); h.Run(1); h.Say($"  {h.Clock()} outcome {h.St.Outcome}"); if (h.St.Outcome != Outcome.Running) break; }
            h.Verdict("9.2 dawn after night 6 wins", h.St.Outcome == Outcome.Won && h.CountEvents(EventType.RunWon) == 1 ? "works" : "broken", $"outcome {h.St.Outcome}, nights survived {h.Stat("nightsSurvived")}");
        }
        {
            var h = H.Load("first", 0, 7, noFog: true, immortal: true);
            h.Do(new DebugHeroGodMode(true));
            // closing both rifts at ring 0: the hero alone with the sword against two wardens
            h.Do(new HeroToggleWeapon(), "sword out");
            foreach (var idx in new[] { 0, 1 })
            {
                var rift = h.St.Rifts[idx];
                h.Do(new HeroMove(rift.Pos + H.V(idx == 0 ? 1.2f : -1.2f, 0)), $"walk to rift {rift.Name}");
                for (int i = 0; i < 400 && h.St.Rifts[idx].Open; i++) h.Run(1);
                h.Say($"  rift {rift.Name} open {h.St.Rifts[idx].Open} after the hero's visit, {h.Clock()}, {h.HeroText()}");
            }
            h.Run(2);
            h.Verdict("9.3 closing both rifts wins the run", h.St.Outcome == Outcome.Won ? "works" : (h.St.Rifts.All(r => !r.Open) ? "broken (both closed, no win)" : "unclear (the hero alone could not close both in time)"), $"outcome {h.St.Outcome}, rifts open {string.Join(",", h.St.Rifts.Select(r => r.Open))}, {h.Clock()}");
        }
        {
            // Restart on another map: the harness just loads each generated map and plays 60 s with the bot
            foreach (var map in new[] { "gen-1", "gen-2", "gen-3", "gen-4", "gen-5" })
            {
                try
                {
                    var h = H.Load(map, 0, 7);
                    var bot = new Bot(h.Sim);
                    for (int i = 0; i < 60 * SimTime.TicksPerSecond; i++) { bot.Step(); h.Sim.Tick(); }
                    Console.WriteLine($"[works] 9.4 map {map} loads and the bot plays a minute: buildings {h.St.Buildings.Count}, belts {h.BeltCount()}, {h.Clock()}");
                }
                catch (Exception e) { Console.WriteLine($"[broken] 9.4 map {map}: {e.Message.Split('\n')[0]}"); }
            }
        }
    }
}
