#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The fight part of the facts (feed-the-towers-fight): towers, the night's numbers, the hero, the coverage, walls and steps.
    /// </summary>
    public sealed partial class PlanBot
    {
        static void TowerNames(List<(string, string)> names)
        {
            names.Add(("towers", "towers standing"));
            names.Add(("towers:ready", "towers holding shots"));
            names.Add(("towers:fighting", "towers holding shots with a target now"));
        }
        static void NightNames(List<(string, string)> names)
        {
            names.Add(("night:empty:worst", "this night or the last: the most seconds a tower stood with no shots"));
            names.Add(("night:empty:mean", "the same, the mean over the towers"));
            names.Add(("night:ammo", "items the towers shot this night or the last"));
            names.Add(("night:dealt", "damage the towers dealt this night or the last"));
            names.Add(("night:walls:taken", "damage the walls took this night or the last"));
            names.Add(("night:walls:lost", "wall pieces lost this night or the last"));
            names.Add(("night:repair", "what the day's repairs cost before this night or the last (wood, planks and stone)"));
        }
        static void HeroNames(List<(string, string)> names)
        {
            names.Add(("hero:life", "the hero's life"));
            names.Add(("hero:sword", "1 with the sword in hand, 0 with the bow"));
            names.Add(("hero:in-sword", "monsters within the sword's reach of the hero"));
            names.Add(("hero:in-bow", "monsters within the bow's reach of the hero"));
            names.Add(("hero:nearest-to-fire", "metres from the fire to the monster nearest it (99: none)"));
            names.Add(("hero:to-nearest", "metres from the hero to that monster (99: none)"));
            names.Add(("hero:to-fire", "metres from the hero to the fire"));
            names.Add(("night:hero:dealt", "damage the hero dealt this night or the last"));
            names.Add(("hero:dps:sword", "damage a second the sword would deal where the monsters stand now"));
            names.Add(("hero:dps:bow", "damage a second the bow would deal where the monsters stand now"));
            names.Add(("hero:past-wall", "1 when a monster on foot is past the innermost wall"));
        }
        static void PlaceNames(List<(string, string)> names)
        {
            foreach (var pl in new[] { "stand", "wall", "guard", "back", "forward" })
            {
                names.Add(($"hero:at:{pl}:in-sword", $"monsters within the sword's reach if he stood at {pl}"));
                names.Add(($"hero:at:{pl}:in-bow", $"monsters within the bow's reach at {pl}"));
                names.Add(($"hero:at:{pl}:dps-sword", $"damage a second the sword would deal at {pl}"));
                names.Add(($"hero:at:{pl}:dps-bow", $"damage a second the bow would deal at {pl}"));
                names.Add(($"hero:at:{pl}:taken", $"damage a second he would take at {pl} (melee behind a standing wall does not reach him; archers do)"));
            }
            foreach (var (n, _) in HeroNeedList) names.Add(("acted:" + n, "1 when the hero did it this night"));
        }
        static void CoverNames(List<(string, string)> names)
        {
            foreach (var when in new[] { "tonight", "next" })
            {
                string w = when == "tonight" ? "the coming night" : "the night after";
                names.Add(($"cover:{when}:need", $"damage a second {w}'s hardest group needs (its life over the time it gives, at least {NightFloor:0} s)"));
                names.Add(($"cover:{when}:have", "what the standing fed towers deal to that group a second"));
                names.Add(($"cover:{when}:gap", "need less have (0: covered)"));
                names.Add(($"cover:{when}:gap-hero", "the gap left once the hero gives his better weapon"));
                names.Add(($"cover:{when}:hero:bow", "what the hero's bow deals to that group a second"));
                names.Add(($"cover:{when}:hero:sword", "what the hero's sword deals to that group a second, the crowd in its arc counted"));
                foreach (var dk in DamageKinds)
                {
                    names.Add(($"cover:{when}:{dk}:need", $"damage a second {w}'s hardest {dk} group needs (0: none comes)"));
                    names.Add(($"cover:{when}:{dk}:have", $"damage a second the standing fed towers deal that group"));
                    names.Add(($"cover:{when}:{dk}:share", "have over need (1: covered or none comes)"));
                    names.Add(($"cover:{when}:{dk}:gap", "need less have (0: covered)"));
                }
                names.Add(($"cover:{when}:payable", "1 when the planner's wood at nightfall and the planks in the pile pay what closes every gap (the script's cheapest picks)"));
            }
        }
        /// <summary>The last names of the cover family: what the widest gap's best answer lacks, per item of the tower rows' prices.</summary>
        static void LacksNames(Tables T, List<(string, string)> names)
        {
            foreach (var when in new[] { "tonight", "next" })
                foreach (int it in TowerPriceItems(T))
                    names.Add(($"cover:{when}:lacks:{T.Items[it]}", $"{T.Items[it]} the pile lacks to pay the best towers for the widest gap of {(when == "tonight" ? "the coming night" : "the night after")} (0: paid, or covered)"));
            names.Add(("cover:tonight:held", "the share of the time a wall holds the coming night's monsters (no wall: of their walk) in the reach of a tower that can shoot"));
            foreach (var when in new[] { "tonight", "next" })
            {
                string w = when == "tonight" ? "the coming night" : "the night after";
                names.Add(($"fire:{when}:need", $"damage the fire breathers of {w} can burn on wood, by their rows (count, breaths in the time a wall holds them, burn a second over its seconds)"));
                names.Add(($"fire:{when}:have", "the life of the walls and towers on the road against it (what does not burn takes the breath's stone share, so it counts for more)"));
                names.Add(($"fire:{when}:share", "have over need (1: covered or none comes)"));
                names.Add(($"fire:{when}:stone-walls", "the share of the road's wall pieces that do not burn, 1 when none of the fire comes"));
                names.Add(($"fire:{when}:stone-towers", "of the road's towers that can take a step that does not burn (their rows), the share that has, 1 when the road has none of them or none of the fire comes"));
            }
            foreach (var m in new[] { "wood", "plank", "stone", "iron" }) names.Add(($"walls:road:{m}", $"wall pieces of {m} where the monsters' way crosses (plank: wood mended with planks)"));
            names.Add(("fire:road:towers", "towers on the road whose row has a step that does not burn"));
            names.Add(("fire:road:stone-towers", "of those, the ones that have taken it"));
            names.Add(("walls:road:closed", "1 when every live rift's way runs into a standing wall"));
            names.Add(("walls:gate-missing", "wall lines across the monsters' road with no gate (the hero cannot cross them)"));
            names.Add(("upgrade:adds", "the damage a second the next step of a standing tower adds tonight, paid from what tonight's towers and the fire's next level leave (0: none)"));
            AimNames(T, names);
            WallFactNames(names);
        }

        void MeasureTowers(List<(string, string, float)> facts)
        {
            var w = sim.World; int ready = 0, fighting = 0, towers = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || b.Rising || T.Buildings[b.Kind].Role != BuildingRole.Tower) continue;
                towers++;
                bool holds = b.Shots != null && b.Shots.Sum() > 0;
                if (holds) ready++;
                if (holds && b.TargetId != 0) fighting++;
            }
            facts.Add(("towers:ready", "towers holding shots", ready));
            facts.Add(("towers:fighting", "towers holding shots with a target now", fighting));
            facts.Add(("towers", "towers standing", towers));
            // his "use dmg as a proxy instead of tower itself": the towers need reads the share of tonight's needed damage the fed towers deal
            var cnow = coverNow ?? CoverNight(0);
            facts.Add(("need:damage", "the lowest share of tonight's needed damage (by kind) the fed towers deal", cnow.ByKind.Values.Where(v => v.need > 0).Select(v => Math.Min(9.99f, v.have / v.need)).DefaultIfEmpty(1).Min()));
        }
        void MeasureNights(List<(string, string, float)> facts)
        {
            if (Nights.Count > 0)
            {
                var nl = Nights[^1]; var tv = nl.Towers.Values;
                facts.Add(("night:empty:worst", "", tv.Count == 0 ? 0 : tv.Max(t => t.EmptySeconds)));
                facts.Add(("night:empty:mean", "", tv.Count == 0 ? 0 : (float)tv.Average(t => t.EmptySeconds)));
                facts.Add(("night:ammo", "", tv.Sum(t => t.Ammo)));
                facts.Add(("night:dealt", "", tv.Sum(t => t.Dealt)));
                facts.Add(("night:walls:taken", "", nl.WallsTaken));
                facts.Add(("night:walls:lost", "", nl.WallsLost));
                facts.Add(("night:repair", "", nl.RepairCost));
            }
        }
        void MeasureHero(List<(string, string, float)> facts)
        {
            var hero = St.Hero; var fire = St.Hearthfire.Pos; var en = sim.World.Enemies; float nd = 99; Vec2? np = null;
            for (int s = 0; s < en.High; s++) { if (!en.IsAlive(s)) continue; var ep = new Vec2(en.x[s], en.y[s]); float d = Vec2.Dist(ep, fire); if (d < nd) { nd = d; np = ep; } }
            facts.Add(("hero:life", "", hero.Hp));
            facts.Add(("hero:sword", "", hero.Weapon == Weapon.Sword ? 1 : 0));
            facts.Add(("hero:in-sword", "", heroInSword));
            facts.Add(("hero:in-bow", "", heroInBow));
            facts.Add(("hero:nearest-to-fire", "", nd));
            facts.Add(("hero:to-nearest", "", np is Vec2 p ? Vec2.Dist(p, hero.Pos) : 99));
            facts.Add(("hero:to-fire", "", Vec2.Dist(hero.Pos, fire)));
            if (Nights.Count > 0) facts.Add(("night:hero:dealt", "", Nights[^1].HeroDealt));
            facts.Add(("hero:dps:sword", "", heroDpsSword));
            facts.Add(("hero:dps:bow", "", heroDpsBow));
            facts.Add(("hero:past-wall", "", PastTheWall() != null ? 1 : 0));
        }
        void MeasurePlaces(List<(string, string, float)> facts)
        {
            foreach (var pl in new[] { "stand", "wall", "guard", "back", "forward" })
            {
                var a = HeroAt(pl);
                facts.Add(($"hero:at:{pl}:in-sword", "", a.sword)); facts.Add(($"hero:at:{pl}:in-bow", "", a.bow));
                facts.Add(($"hero:at:{pl}:dps-sword", "", a.dpsSword)); facts.Add(($"hero:at:{pl}:dps-bow", "", a.dpsBow)); facts.Add(($"hero:at:{pl}:taken", "", a.taken));
            }
            foreach (var (n, _) in HeroNeedList) facts.Add(("acted:" + n, "", actedDay.TryGetValue(n, out int dd) && dd == St.Clock.Day ? 1 : 0));
        }
        void MeasureCover(List<(string, string, float)> facts)
        {
            if (coverTick < 0 || sim.TickCount - coverTick >= 2 * SimTime.TicksPerSecond) { coverNow = CoverNight(0); coverNext = CoverNight(1); coverTick = sim.TickCount; }
            facts.Add(("cover:tonight:held", "", HeldShare()));
            foreach (var (when, cv) in new[] { ("tonight", coverNow!), ("next", coverNext!) })
            {
                facts.Add(($"cover:{when}:need", "", cv.Need)); facts.Add(($"cover:{when}:have", "", cv.Have)); facts.Add(($"cover:{when}:gap", "", cv.Gap));
                facts.Add(($"cover:{when}:gap-hero", "", cv.GapWithHero)); facts.Add(($"cover:{when}:hero:bow", "", cv.HeroBow)); facts.Add(($"cover:{when}:hero:sword", "", cv.HeroSword));
                float cw = 0, cp = 0; int wi = T.Items.Find("wood"), pi2 = T.Items.Find("plank");
                foreach (var dk in DamageKinds)
                {
                    var v = cv.ByKind.TryGetValue(dk, out var vv) ? vv : (0f, 0f, 0f);
                    facts.Add(($"cover:{when}:{dk}:need", "", v.Item1)); facts.Add(($"cover:{when}:{dk}:have", "", v.Item2));
                    facts.Add(($"cover:{when}:{dk}:share", "", v.Item1 <= 0 ? 1 : Math.Min(9.99f, v.Item2 / v.Item1))); facts.Add(($"cover:{when}:{dk}:gap", "", v.Item3));
                    var (bk, bn) = BestFor(T, cv, dk, TowerKinds());
                    if (bk >= 0) { cw += bn * T.Buildings[bk].Cost.Count(wi); cp += bn * (pi2 >= 0 ? T.Buildings[bk].Cost.Count(pi2) : 0); }
                }
                var cheapest = (cw, cp);
                float woodAt = planRows != null && Best(planRows) is EconomyRow br ? br.WoodAtNightfall : St.PileByItem[St.ItemIndex("wood")];
                int pl = St.ItemIndex("plank"); float planks = pl >= 0 ? St.PileByItem[pl] : 0;
                facts.Add(($"cover:{when}:payable", "", woodAt >= cheapest.Item1 && planks >= cheapest.Item2 ? 1 : 0));
                // what the best answer to the widest gap lacks, by item (the script falls back to a lesser tower without it)
                var (gk, gn) = WidestGap(cv) is string wide ? BestFor(T, cv, wide, TowerKinds()) : (-1, 0);
                foreach (int it in TowerPriceItems(T)) facts.Add(($"cover:{when}:lacks:{T.Items[it]}", "", gk < 0 ? 0 : LacksOf(gk, gn, it)));
            }
            MeasureFire(facts);
        }
        (int[] pieces, int planks, float wallWood, float wallStone, int towers, int stoneTowers, float towerWood, float towerStone, bool closed) roadNow; long roadAt = -1;
        /// <summary>What stands on the monsters' way: wall pieces within 3 m of where they run into one, or of the road past it; towers within 12 m of it.</summary>
        void MeasureRoad()
        {
            if (roadAt >= 0 && sim.TickCount - roadAt < 2 * SimTime.TicksPerSecond) return;
            roadAt = sim.TickCount;
            var w = sim.World; var open = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live); var ways = Ways();
            var r = (pieces: new int[Materials.Names.Length], planks: 0, wallWood: 0f, wallStone: 0f, towers: 0, stoneTowers: 0, towerWood: 0f, towerStone: 0f, closed: ways.Count > 0 && ways.All(x => x.Hold.Count > 0));
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                var x = w.Walls.items[s]; var mid = (x.From + x.To) * 0.5f; var k = T.Walls[x.Kind];
                if (!open.Any(q => Vec2.DistSq(q, mid) < 9)) continue;
                r.pieces[k.Material]++; if (k.Material == Materials.Wood && k.RepairItem >= 0 && k.RepairItem == T.Items.Find("plank")) r.planks++; if (k.Burns) r.wallWood += x.Hp; else r.wallStone += x.Hp;
            }
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || b.Rising || !St.IsTower(b) || !open.Any(q => Vec2.DistSq(q, b.Pos) < 144)) continue;
                if (b.Material == Materials.Wood) r.towerWood += b.Hp; else r.towerStone += b.Hp;
                var tiers = T.Buildings[b.Kind].Tiers;
                if (b.Material == Materials.Wood && (tiers == null || !tiers.Any(t => t.Material != Materials.Wood))) continue;   // its row has no step that does not burn
                r.towers++; if (b.Material != Materials.Wood) r.stoneTowers++;
            }
            roadNow = r;
        }
        /// <summary>The fire of a night against what stands on the road, from the rows of what breathes; each breath counted once on each piece it can set alight is left out.</summary>
        (float need, float have, float stoneScale) FireOf(int ahead)
        {
            MeasureRoad(); float need = 0, scale = 1;
            int night = Math.Max(1, St.Clock.Day + ahead); var rows = WaveRows(sim, night); sim.ComingWave(night, out int boss);
            if (boss >= 0) rows.Add(new WaveEntry { Enemy = boss, Count = 1 });
            foreach (var row in rows)
            {
                var e = T.Enemies[row.Enemy]; if (e.BreathLength <= 0 || e.BreathBurnPerSecond <= 0) continue;
                float breaths = (float)Math.Ceiling(NightFloor / Math.Max(0.5f, e.BreathEverySeconds));
                need += row.Count * Math.Max(1, row.Groups) * breaths * e.BreathBurnSeconds * e.BreathBurnPerSecond; scale = Math.Min(scale, Math.Max(0.01f, e.BreathStoneScale));
            }
            return (need, roadNow.wallWood + roadNow.towerWood + (roadNow.wallStone + roadNow.towerStone) / scale, scale);
        }
        void MeasureFire(List<(string, string, float)> facts)
        {
            MeasureRoad(); int all = roadNow.pieces.Sum();
            foreach (var (when, ahead) in new[] { ("tonight", 0), ("next", 1) })
            {
                var (need, have, _) = FireOf(ahead);
                facts.Add(($"fire:{when}:need", "", need)); facts.Add(($"fire:{when}:have", "", have)); facts.Add(($"fire:{when}:share", "", need <= 0 ? 1 : Math.Min(1, have / need)));
                facts.Add(($"fire:{when}:stone-walls", "", need <= 0 ? 1 : all == 0 ? 0 : 1 - roadNow.pieces[Materials.Wood] / (float)all));
                facts.Add(($"fire:{when}:stone-towers", "", need <= 0 || roadNow.towers == 0 ? 1 : roadNow.stoneTowers / (float)roadNow.towers));
            }
            facts.Add(("walls:road:wood", "", roadNow.pieces[Materials.Wood] - roadNow.planks)); facts.Add(("walls:road:plank", "", roadNow.planks)); facts.Add(("walls:road:stone", "", roadNow.pieces[Materials.Stone])); facts.Add(("walls:road:iron", "", roadNow.pieces[Materials.Iron]));
            facts.Add(("fire:road:towers", "", roadNow.towers)); facts.Add(("fire:road:stone-towers", "", roadNow.stoneTowers));
            facts.Add(("walls:road:closed", "", roadNow.closed ? 1 : 0));
            if (coverTick == sim.TickCount || gatesMissing < 0) gatesMissing = GatelessLines().Count;
            facts.Add(("walls:gate-missing", "", gatesMissing));
            if (coverTick == sim.TickCount || stepsAdd < 0) stepsAdd = NextStepAdds();   // with the cover, every 2 s
            facts.Add(("upgrade:adds", "", stepsAdd));
            MeasureAim(facts);
        }
        void MeasureWallsAndSteps(List<(string, string, float)> facts)
        {
            var w = sim.World;
            // walls: 1 once a wall across the monsters' road stands where a tower reaches it
            var fullRoad = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            var reachers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && St.IsTower(w.Buildings.items[s])) reachers.Add((w.Buildings.items[s].Pos, w.TowerReach(w.Buildings.items[s])));
            bool held = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).Any(m => fullRoad.Any(q => Vec2.DistSq(q, m) < 2.25f) && reachers.Any(t => Vec2.Dist(t.at, m) <= t.r));
            facts.Add(("need:walls", "", held ? 1f : 0f));
            int top = 0, laddered = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (k.Role == BuildingRole.Tower && k.Tiers != null && k.Tiers.Length > 0) { laddered++; if (w.TierCount(b.Id) >= k.Tiers.Length) top++; }
            }
            facts.Add(("need:reinforce", "", ReinforcedShare()));
            facts.Add(("need:upgrade", "", laddered == 0 ? 1f : top / (float)laddered));
        }

        Coverage? coverNow, coverNext; int coverTick = -1; float stepsAdd = -1; int gatesMissing = -1;
    }
}
