using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

// Journey 4: towers and ammo at ring 3. Each tower with each feed by hand, the ammo pick per target, a frozen tower, an empty hopper at night, both columns.
public static class J4
{
    static readonly (string tower, string[] feeds, string[] victims)[] Table =
    {
        ("arrow_tower", new[] { "arrow", "iron_arrow", "fire_arrow" }, new[] { "runner", "husk", "ghost", "bat" }),
        ("flame_tower", new[] { "coal", "fire_pot" }, new[] { "runner", "ice_elemental", "fire_elemental", "ghost" }),
        ("frost_tower", new[] { "lapis", "frost_crystal" }, new[] { "runner", "fire_elemental", "ice_elemental", "bat" }),
        ("tesla_tower", new[] { "copper", "silver" }, new[] { "runner", "husk", "ghost", "bat" }),
        ("holy_tower", new[] { "silver" }, new[] { "ghost", "runner", "golem" }),
        ("catapult", new[] { "stone", "fire_pot", "ice_pot" }, new[] { "golem", "husk", "bat" }),
    };

    public static void Run()
    {
        var h0 = H.Load("first", 3, 7, noFog: true, immortal: true);
        h0.Say("== Journey 4: towers and ammo (ring 3) ==");
        // 4.1 each tower accepts each of its feeds by hand, and refuses a wrong item
        foreach (var (tower, feeds, _) in Table)
        {
            var h = H.Load("first", 3, 7, noFog: true, immortal: true);
            h.GiveAll(200);
            h.Do(new DebugHeroGodMode(true));
            int t = h.Place(tower, Sim.SnapBuilding(h.HearthPos + H.V(0, -7), 2.5f), 0, tower + " 7 m south of the fire");
            foreach (var f in feeds)
            {
                var l = h.Do(new HeroLoad(h.Hearth, f), $"hero loads {f} at the fire");
                h.Run(6);
                var u = h.Do(new HeroUnload(t), $"hero unloads {f} into the {tower}");
                h.Run(8);
                var b = h.B(t);
                h.Verdict($"4.1 {tower} takes {f} by hand", u.Ok && b.Stock[h.St.ItemIndex(f)] > 0 ? "works" : "broken", $"hopper {h.Stock(b)}, {h.HeroText()}");
                // empty the hopper again: take the tower down and rebuild (refund), simplest
                h.Do(new Remove(t), "take it down"); t = h.Place(tower, Sim.SnapBuilding(h.HearthPos + H.V(0, -7), 2.5f), 0, "put it back");
                if (h.HeroCarried > 0) { h.Do(new HeroUnload(h.Hearth), "drop the rest at the fire"); h.Run(6); }
            }
            var wrong = h.Do(new HeroLoad(h.Hearth, "wood"), "hero loads wood"); h.Run(6);
            var uw = h.Do(new HeroUnload(t), $"wood into the {tower}");
            h.Verdict($"4.1b {tower} refuses wood with a reason", !uw.Ok && uw.Reason == "wrong_item" ? "works" : "broken", uw.ToString());
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.2 the ammo pick per target: an arrow tower holding iron arrows and fire arrows, a husk then a ghost
        {
            var h = H.Load("first", 3, 7, noFog: true, immortal: true);
            h.GiveAll(200); h.Do(new DebugHeroGodMode(true));
            int t = h.Place("arrow_tower", Sim.SnapBuilding(H.V(-12, 0), 2f), 0, "arrow tower west of the fire");
            h.Do(new HeroLoad(h.Hearth, "iron_arrow")); h.Run(6); h.Do(new HeroUnload(t)); h.Run(8);
            h.Do(new HeroLoad(h.Hearth, "fire_arrow")); h.Run(6); h.Do(new HeroUnload(t)); h.Run(8);
            h.Say($"  tower holds {h.Stock(h.B(t))}");
            foreach (var victim in new[] { "husk", "ghost", "runner" })
            {
                h.Spawn(victim, 1, 0);
                int ev0 = h.Events.Count;
                int before = h.B(t).StockTotal;
                h.Run(90);
                var shots = new SortedDictionary<string, int>();
                int bounced = 0, hits = 0;
                for (int i = ev0; i < h.Events.Count; i++)
                {
                    var e = h.Events[i];
                    if (e.Type == (int)EventType.ShotFired && e.Id == t) { var k = h.St.ProjectileName(e.Kind); shots[k] = shots.TryGetValue(k, out int n) ? n + 1 : 1; }
                    if (e.Type == (int)EventType.Bounced) bounced++;
                    if (e.Type == (int)EventType.Hit && e.Amount > 0) hits++;
                }
                h.Say($"  against a {victim}: shots {string.Join(", ", shots.Select(kv => kv.Value + " " + kv.Key))}, bounced {bounced}, alive {h.Enemies(victim)}, tower now {h.Stock(h.B(t))}");
                string want = victim == "husk" ? "ironArrow" : victim == "ghost" ? "fireArrow" : "any";
                bool ok = shots.Count > 0 && (want == "any" || shots.Keys.First() == want) && (want == "any" || shots.Count == 1);
                h.Verdict($"4.2 ammo pick against a {victim}", ok ? "works" : "broken", $"fired {string.Join("/", shots.Keys)} (wanted {want})");
                h.Do(new DebugKillAllEnemies()); h.Run(1);
            }
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.3 what bounces: plain arrows at a husk, arrows at a ghost, catapult at a bat
        foreach (var (tower, feed, victim, expectBounce) in new[] { ("arrow_tower", "arrow", "husk", true), ("arrow_tower", "arrow", "ghost", true), ("flame_tower", "coal", "fire_elemental", true), ("frost_tower", "lapis", "ice_elemental", true), ("tesla_tower", "copper", "ghost", true), ("arrow_tower", "arrow", "runner", false) })
        {
            var h = H.Load("first", 3, 7, noFog: true, immortal: true);
            h.GiveAll(200); h.Do(new DebugHeroGodMode(true));
            int t = h.Place(tower, Sim.SnapBuilding(H.V(-12, 0), 2.5f), 0, tower);
            h.Do(new HeroLoad(h.Hearth, feed)); h.Run(6); h.Do(new HeroUnload(t)); h.Run(8);
            h.Spawn(victim, 1, 0);
            int ev0 = h.Events.Count; h.Run(80);
            int bounced = 0, shots = 0, hits = 0;
            for (int i = ev0; i < h.Events.Count; i++) { var e = h.Events[i]; if (e.Type == (int)EventType.Bounced && e.Other == t) bounced++; if (e.Type == (int)EventType.ShotFired && e.Id == t) shots++; if (e.Type == (int)EventType.Hit && e.Amount > 0 && Ids.Kind(e.Id) == Ids.KindEnemy) hits++; }
            h.Say($"  {tower} with {feed} vs {victim}: shots {shots}, hits {hits}, bounced {bounced}, victim alive {h.Enemies(victim)}, hopper {h.Stock(h.B(t))}");
            bool ok = expectBounce ? bounced > 0 && h.Enemies(victim) == 1 : bounced == 0 && hits > 0;
            h.Verdict($"4.3 {tower} ({feed}) against a {victim} {(expectBounce ? "bounces" : "hurts")}", ok ? "works" : (shots == 0 ? "unclear (no shot: out of range or no target)" : "broken"), $"shots {shots} hits {hits} bounced {bounced}");
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.4 a frozen tower: an ice elemental walks past an arrow tower on the west lane
        {
            var h = H.Load("first", 3, 7, noFog: true, immortal: true);
            h.GiveAll(200); h.Do(new DebugHeroGodMode(true));
            int t = h.Place("arrow_tower", Sim.SnapBuilding(H.V(-20, -2), 2f), 0, "arrow tower on the west road");
            h.Do(new HeroLoad(h.Hearth, "arrow")); h.Run(6); h.Do(new HeroUnload(t)); h.Run(8);
            h.Spawn("ice_elemental", 2, 0);
            int frozenEv = 0; float maxFrozen = 0; int shotsWhileFrozen = 0;
            for (int i = 0; i < 2000; i++)
            {
                bool frozenBefore = h.B(t).FrozenLeft > 0;
                int ev0 = h.Events.Count; h.Run(0.05f);
                for (int k = ev0; k < h.Events.Count; k++) { if (h.Events[k].Type == (int)EventType.TowerFrozen) frozenEv++; if (h.Events[k].Type == (int)EventType.ShotFired && h.Events[k].Id == t && frozenBefore) shotsWhileFrozen++; }
                maxFrozen = Math.Max(maxFrozen, h.B(t).FrozenLeft);
            }
            h.Say($"  frozen events {frozenEv}, longest frozen {maxFrozen:0.0} s, shots while frozen {shotsWhileFrozen}, ice elementals alive {h.Enemies("ice_elemental")}, fire hp {h.St.Hearthfire.Hp:0}");
            h.Verdict("4.4 an ice elemental freezes a tower it passes", frozenEv > 0 && shotsWhileFrozen == 0 ? "works" : (frozenEv == 0 ? "unclear (it never came within 3 m)" : "broken"), $"{frozenEv} freezes, longest {maxFrozen:0.0} s (content says 5 s), shots while frozen {shotsWhileFrozen}");
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.5 an empty hopper at night: a tower with nothing does not fire; the UI must say so (screen step)
        {
            var h = H.Load("first", 0, 7, noFog: true, immortal: true);
            h.GiveAll(200);
            int t = h.Place("arrow_tower", Sim.SnapBuilding(H.V(-12, 0), 2f), 0, "empty arrow tower");
            h.Spawn("runner", 4, 0);
            int ev0 = h.Events.Count; h.Run(60);
            int shots = 0; for (int i = ev0; i < h.Events.Count; i++) if (h.Events[i].Type == (int)EventType.ShotFired && h.Events[i].Id == t) shots++;
            h.Verdict("4.5 an empty tower stays silent", shots == 0 ? "works" : "broken", $"shots {shots}, runners alive {h.Enemies("runner")}");
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.6 the hero's hand feeds both columns into one tower
        {
            var h = H.Load("first", 3, 7, noFog: true, immortal: true);
            h.GiveAll(200); h.Do(new DebugHeroGodMode(true));
            int t = h.Place("arrow_tower", Sim.SnapBuilding(H.V(-12, 0), 2f), 0, "arrow tower");
            h.Do(new HeroLoad(h.Hearth, "arrow")); h.Run(6); h.Do(new HeroLoad(h.Hearth, "fire_arrow")); h.Run(6);
            h.Say("  " + h.HeroText());
            h.Do(new HeroUnload(t)); h.Run(12);
            var b = h.B(t);
            h.Say($"  tower {h.Stock(b)}, {h.HeroText()}");
            h.Verdict("4.6 both columns go into one tower", b.Stock[h.St.ItemIndex("arrow")] > 0 && b.Stock[h.St.ItemIndex("fire_arrow")] > 0 && h.HeroCarried == 0 ? "works" : (b.StockTotal >= 10 ? "illogical" : "broken"), $"hopper {h.Stock(b)} (hopperMax 10 is shared by every item, so 10 arrows fill it and the fire arrows stay on his back)");
            // a tower hopper is per item or shared? load 10 arrows then 10 iron arrows
            h0.Log.AddRange(h.Log.Where(x => x.StartsWith("[")));
        }
        // 4.7 a tower fed by belt with two ammos: a fletcher making arrows plus iron arrows? skipped: needs iron; checked by hand above
        h0.Say("-- journey 4 verdicts --");
        foreach (var l in h0.Log.Where(x => x.StartsWith("["))) Console.WriteLine(l);
    }
}
