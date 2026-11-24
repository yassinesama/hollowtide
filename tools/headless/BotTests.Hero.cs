#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>The fault tests of how the bot plays the hero (feed-the-towers-hero).</summary>
    public static partial class BotTests
    {
        /// <summary>The kind with a shield that lets less through in front than behind, read from the rows.</summary>
        static EnemyKind ShieldKind(Sim sim, out int kind)
        {
            var rows = sim.Content.Tables.Enemies; kind = -1;
            for (int i = 0; i < rows.Count; i++) if (rows[i].ShieldArcDegrees > 0 && rows[i].ShieldFrontTakes < rows[i].ShieldBackTakes) { kind = i; break; }
            return rows[kind];
        }
        static float FactOf(PlanBot bot, string name) => bot.FactsFresh().First(f => f.Name == name).Value;

        static void Hurt(Sim sim, float share) { if (sim.World.Units.TryResolve(sim.State.Hero.Id, out int u)) sim.World.Units.hp[u] = share * sim.World.Units.maxHp[u]; sim.State.Refresh(); }
        /// <summary>Walks the hero there (30 s at most).</summary>
        static void Put(Sim sim, Vec2 p) { sim.Apply(new HeroMove(p)); for (int t = 0; t < 600 && Vec2.Dist(sim.State.Hero.Pos, p) > 1; t++) sim.Tick(); }
        /// <summary>The first second of night 1 on the open line scene, no wall; one far runner so the night lasts.</summary>
        static Sim NightScene(ContentSet set)
        {
            var scene = OpenLine(50); scene.Walls.Clear(); scene.Buildings.Clear(); scene.Belts.Clear(); scene.Night1.Add(("runner", 1));
            var sim = scene.Make(set);
            for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            return sim;
        }
        /// <summary>At night, 20 m from the fire, 40 percent of his life, two flyers by him; his life 20 s on with this need scored ("" none).</summary>
        static float HurtNight(ContentSet set, string need, out float secondsToWarmth, out Sim sim)
        {
            sim = NightScene(set); secondsToWarmth = 99;
            Put(sim, new Vec2(0, -20)); Hurt(sim, 0.4f);
            for (int i = 0; i < 2; i++) sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bat"), new Vec2(-3 + 6 * i, -24));
            var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == need ? 1 : 0 });
            for (int t = 0; t < 20 * SimTime.TicksPerSecond; t++)
            {
                bot.Step(); sim.Tick();
                if (secondsToWarmth > 90 && Vec2.Dist(sim.State.Hero.Pos, sim.State.Hearthfire.Pos) <= sim.Content.HealRadius) secondsToWarmth = t / (float)SimTime.TicksPerSecond;
            }
            return sim.State.Hero.Hp;
        }

        /// <summary>Night 1, the fire closed all round by a palisade 14 m out, with one gate on the road or none.</summary>
        static Sim ClosedBase(ContentSet set, bool gate)
        {
            var scene = OpenLine(50); scene.Walls.Clear(); scene.Buildings.Clear(); scene.Belts.Clear(); scene.Trees.Clear(); scene.Night1.Add(("runner", 1));
            for (int i = -14; i < 14; i += 2)
            {
                scene.Walls.Add((new Vec2(i, -14), new Vec2(i + 2, -14), gate && i == 2 ? "gate" : "palisade")); scene.Walls.Add((new Vec2(i, 14), new Vec2(i + 2, 14), "palisade"));
                scene.Walls.Add((new Vec2(-14, i), new Vec2(-14, i + 2), "palisade")); scene.Walls.Add((new Vec2(14, i), new Vec2(14, i + 2), "palisade"));
            }
            var sim = scene.Make(set);
            for (int t = 0; t < 900 * SimTime.TicksPerSecond && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            return sim;
        }

        static Sim sim0(ContentSet set) => Scene.Start(0).Make(set);
        /// <summary>At night, one walker of this kind 3 m from the hero, the sword in hand, this need scored ("" none: he stands by it): damage dealt and life lost.</summary>
        static (float dealt, float lost) SwordFight(ContentSet set, string kind, string need, int seconds)
        {
            var sim = NightScene(set); Put(sim, new Vec2(2, -14)); if (sim.State.Hero.Weapon != Weapon.Sword) sim.Apply(new HeroToggleWeapon());
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), new Vec2(2, -17));
            var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == need || c == "hero:sword" ? 1 : 0 });
            float dealt = 0, lost = 0, life = sim.State.Hero.Hp;
            for (int t = 0; t < seconds * SimTime.TicksPerSecond; t++)
            {
                if (need == "" && t % 10 == 0 && sim.World.Enemies.TryResolve(id, out int s)) sim.Apply(new HeroMove(new Vec2(sim.World.Enemies.x[s], sim.World.Enemies.y[s] + 1.8f)));
                bot.Step();
                foreach (var ev in sim.Tick()) if (ev.Type == CoreEvents.Hit && ev.Id == id && ev.Other == sim.State.Hero.Id) dealt += ev.Amount;
                float hp = sim.State.Hero.Hp; if (hp < life) lost += life - hp; life = hp;
            }
            return (dealt, lost);
        }

        static readonly (string Name, Func<ContentSet, string?> Run)[] HeroTests =
        {
            // His "maybe an hp missing as a feature" (24 Nov): the brain reads the share of life he misses and the seconds the fire needs.
            ("hero facts-life-missing", set =>
            {
                var sim = Scene.Start(50).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                for (int t = 0; t < 20; t++) { bot.Step(); sim.Tick(); }
                if (FactOf(bot, "hero:hp-missing") != 0 || FactOf(bot, "hero:heal:seconds") != 0) return "whole, yet he reads as hurt";
                if (!sim.World.Units.TryResolve(sim.State.Hero.Id, out int u)) return "no hero";
                sim.World.Units.hp[u] = 0.4f * sim.World.Units.maxHp[u];
                sim.State.Refresh();
                float miss = FactOf(bot, "hero:hp-missing"), secs = FactOf(bot, "hero:heal:seconds");
                if (Math.Abs(miss - 0.6f) > 0.01f) return $"at 40 percent he reads {miss} missing";
                float want = 0.6f * sim.State.Hero.MaxHp / sim.Content.HeroHealPerSecond;
                if (Math.Abs(secs - want) > 0.1f) return $"{secs} s to heal, not {want}";
                // the game agrees: standing by the fire he is whole after that long
                int ticks = 0; sim.Apply(new HeroMove(sim.State.Hearthfire.Pos + new Vec2(0, -4)));
                while (sim.State.Hero.Hp < sim.State.Hero.MaxHp - 0.01f && ticks < 4000) { sim.Tick(); ticks++; }
                float took = ticks / (float)SimTime.TicksPerSecond;
                return Math.Abs(took - want) < 2 ? null : $"the fire took {took:0.0} s, the fact said {want:0.0}";
            }),
            // His "giants from the back": the share let through is the rows', front and back, and each hit he lands in the game is that share.
            // The sword from behind is left out: the giant turns to a unit in its reach (body, club and half a metre), so a blow lands on its back
            // only as he runs through its middle (measured 24 Nov: 4 of 22).
            ("hero facts-shield-front-and-behind", set =>
            {
                foreach (var (weapon, behind) in new[] { (Weapon.Bow, false), (Weapon.Bow, true), (Weapon.Sword, false) })
                {
                    var scene = OpenLine(50); scene.Walls.Clear();
                    var sim = scene.Make(set); var k = ShieldKind(sim, out int kind);
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 });
                    for (int t = 0; t < 20; t++) { bot.Step(); sim.Tick(); }
                    if (FactOf(bot, "hero:big:lets") != 1) return "a share read with no monster near";
                    if (sim.State.Hero.Weapon != weapon) sim.Apply(new HeroToggleWeapon());
                    int id = sim.World.SpawnEnemy(kind, new Vec2(2, -20)); string what = $"{weapon} {(behind ? "behind" : "in front")}";
                    for (int t = 0; t < 10; t++) sim.Tick();
                    var shot = weapon == Weapon.Bow ? sim.Content.BowShot : sim.Content.SwordShot;
                    float cls = shot.Vs != null && k.Class >= 0 ? shot.Vs[k.Class] : 1, want = behind ? k.ShieldBackTakes : k.ShieldFrontTakes;
                    bool came = !behind; int hits = 0;
                    for (int t = 0; t < 20 * SimTime.TicksPerSecond && hits < 3; t++)
                    {
                        if (!sim.World.Enemies.TryResolve(id, out int s)) return what + ": it fell";
                        var e = sim.World.Enemies; var gp = new Vec2(e.x[s], e.y[s]); var head = new Vec2(e.headX[s], e.headY[s]); var hp = sim.State.Hero.Pos;
                        // to its back by the way round, 9 m off its side, out of its club
                        var flank = gp + new Vec2(-head.y, head.x) * 9;
                        if (!came && ((hp - gp).x * head.x + (hp - gp).y * head.y <= 0 || Vec2.Dist(hp, flank) <= 1.5f)) came = true;
                        if (t % 5 == 0) sim.Apply(new HeroMove(came ? gp + head * ((behind ? -1 : 1) * (weapon == Weapon.Bow ? 8 : 1.8f)) : flank));
                        float lets = FactOf(bot, "hero:big:lets"), back = FactOf(bot, "hero:big:lets-behind");
                        if (Vec2.Dist(gp, hp) <= sim.Content.Hero.BowRange && Math.Abs(back - k.ShieldBackTakes) > 0.001f) return $"{what}: from behind {back}, the row says {k.ShieldBackTakes}";
                        foreach (var ev in sim.Tick())
                        {
                            if (ev.Type != CoreEvents.Hit || ev.Id != id || ev.Other != sim.State.Hero.Id) continue;
                            float got = ev.Amount / (shot.Damage * cls);
                            if (Math.Abs(lets - got) > 0.01f) return $"{what}: the hit was {got} of his damage, the fact said {lets}";
                            if (Math.Abs(got - want) < 0.01f) hits++;
                        }
                    }
                    if (hits < 3) return $"{what}: only {hits} hits from there";
                }
                return null;
            }),
            // His "run to the base to heal, then go again" (24 Nov): at night, 40 percent of his life, two bats and the fire 20 m away: he reaches
            // the fire's warmth alive and ends with more life than where nothing sends him home.
            ("hero heal-at-night-two-bats", set =>
            {
                float healed = HurtNight(set, "hero:heal", out float inWarmth, out _), left = HurtNight(set, "", out _, out _);
                Console.WriteLine($"     heal: 20 s on he has {healed:0} with the heal, {left:0} without; {inWarmth:0.0} s to the warmth");
                if (inWarmth > 8) return $"not in the fire's warmth after {inWarmth:0.0} s";
                return healed > left ? null : $"{healed:0} life with the heal scored, {left:0} without";
            }),
            // "By the way out of reach": a giant between him and the fire: he goes round it, never inside its blow.
            ("hero heal-goes-round", set =>
            {
                var sim = NightScene(set); var k = ShieldKind(sim, out int kind); Hurt(sim, 0.4f);
                int id = sim.World.SpawnEnemy(kind, new Vec2(0, -16)); Put(sim, new Vec2(0, -26));
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:heal" ? 1 : 0 });
                float reach = k.AttackRange + k.Radius + k.ClubReach + 0.5f, nearest = 99;
                for (int t = 0; t < 10 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.World.Enemies.TryResolve(id, out int s)) nearest = Math.Min(nearest, Vec2.Dist(sim.State.Hero.Pos, new Vec2(sim.World.Enemies.x[s], sim.World.Enemies.y[s])));
                }
                if (Vec2.Dist(sim.State.Hero.Pos, sim.State.Hearthfire.Pos) > sim.Content.HealRadius) return $"he is at ({sim.State.Hero.Pos.x:0},{sim.State.Hero.Pos.y:0}), not in the warmth";
                return nearest > reach ? null : $"he came within {nearest:0.0} m of it, its blow reaches {reach:0.0}";
            }),
            // His "he should heal during the day also if hurt": hurt at dawn with nothing to fight, heal above gather: whole before he gathers.
            ("hero heal-at-dawn-before-gathering", set =>
            {
                var sim = Scene.Start(50).Make(set);
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:heal" ? 2 : c == "hero:gather" ? 1 : 0 });
                for (int t = 0; t < 20; t++) sim.Tick();
                Put(sim, new Vec2(0, -22)); Hurt(sim, 0.4f);
                float need = 0.6f * sim.State.Hero.MaxHp / sim.Content.HeroHealPerSecond;
                for (int t = 0; t < (need + 5) * SimTime.TicksPerSecond; t++)
                {
                    bot.Step(); sim.Tick();
                    if (sim.State.Hero.Hp < sim.State.Hero.MaxHp - 1 && bot.Log.Any(l => l.StartsWith("[hero:gather]"))) return $"he gathered at {sim.State.Hero.Hp:0} of {sim.State.Hero.MaxHp:0} life";
                }
                if (sim.State.Hero.Hp < sim.State.Hero.MaxHp - 1) return $"{sim.State.Hero.Hp:0} of {sim.State.Hero.MaxHp:0} life after {need + 5:0} s";
                for (int t = 0; t < 10 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                return bot.Log.Any(l => l.StartsWith("[hero:gather]")) ? null : "whole, he never gathered";
            }),
            // Masked when it cannot act: a whole hero is never asked, by day or night.
            ("hero heal-only-when-hurt", set =>
            {
                var sim = NightScene(set); int asked = 0;
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:heal") asked++; return 0; } });
                for (int t = 0; t < 60; t++) { bot.Step(); sim.Tick(); }
                if (asked > 0) return $"whole, yet asked {asked} times";
                Hurt(sim, 0.4f);
                for (int t = 0; t < 60; t++) { bot.Step(); sim.Tick(); }
                return asked > 0 ? null : "hurt, yet never asked";
            }),
            // His "hitting giants from the back" (24 Nov, with the bow until he answers about the axe): a shielded giant walks at the fire, the hero
            // in front with the sword in hand: he goes round it out of its blow, takes the bow, and most of his hits land on its back.
            ("hero behind-hits-the-back", set =>
            {
                var sim = NightScene(set); var k = ShieldKind(sim, out int kind); Put(sim, new Vec2(2, -12));
                if (sim.State.Hero.Weapon != Weapon.Sword) sim.Apply(new HeroToggleWeapon());
                int id = sim.World.SpawnEnemy(kind, new Vec2(2, -28));
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:behind" ? 2 : c == "hero:sword" ? 1 : 0 });
                int back = 0, all = 0; float reach = k.AttackRange + k.Radius + k.ClubReach + 0.5f, nearest = 99;
                for (int t = 0; t < 12 * SimTime.TicksPerSecond; t++)
                {
                    bot.Step();
                    foreach (var ev in sim.Tick())
                        if (ev.Type == CoreEvents.Hit && ev.Id == id && ev.Other == sim.State.Hero.Id) { all++; if (ev.Amount > sim.Content.BowShot.Damage) back++; }
                    if (!sim.World.Enemies.TryResolve(id, out int s)) break;
                    nearest = Math.Min(nearest, Vec2.Dist(sim.State.Hero.Pos, new Vec2(sim.World.Enemies.x[s], sim.World.Enemies.y[s])));
                }
                string got = $"{back} of {all} hits on its back, nearest {nearest:0.0} m (its blow {reach:0.0}), {sim.State.Hero.Weapon}";
                Console.WriteLine("     behind: " + got);
                return all >= 6 && back >= 0.6f * all && nearest > reach ? null : got;
            }),
            // Masked when it cannot act: no monster weaker from behind, never asked; one near, asked.
            ("hero behind-only-a-weak-back", set =>
            {
                var sim = NightScene(set); var rows = sim.Content.Tables.Enemies; int asked = 0, plain = -1;
                for (int i = 0; i < rows.Count; i++) if (rows[i].ShieldArcDegrees <= 0 && rows[i].Great) { plain = i; break; }
                Put(sim, new Vec2(2, -8)); sim.World.SpawnEnemy(plain, new Vec2(2, -26));
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:behind") asked++; return 0; } });
                for (int t = 0; t < 60; t++) { bot.Step(); sim.Tick(); }
                if (asked > 0) return $"asked {asked} times for a {rows[plain].Name}, no weaker from behind";
                ShieldKind(sim, out int kind); sim.World.SpawnEnemy(kind, new Vec2(-4, -24));
                for (int t = 0; t < 60; t++) { bot.Step(); sim.Tick(); }
                return asked > 0 ? null : "a shielded one near, never asked";
            }),
            // Night 6 of seed 1 (24 Nov): the sword scored above the bow on all 65 seconds, yet all his damage was the bow's: the weapon in hand was
            // masked, so the other one was taken each second. The higher score stays in his hand.
            ("hero weapon-stays-with-the-higher-score", set =>
            {
                foreach (var want in new[] { Weapon.Sword, Weapon.Bow })
                {
                    var sim = NightScene(set); int swaps = 0, held = 0, n = 0; var last = sim.State.Hero.Weapon;
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "hero:sword" ? (want == Weapon.Sword ? 2 : 1) : c == "hero:bow" ? (want == Weapon.Bow ? 2 : 1) : 0 });
                    for (int t = 0; t < 10 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); n++; if (sim.State.Hero.Weapon != last) { swaps++; last = sim.State.Hero.Weapon; } if (sim.State.Hero.Weapon == want) held++; }
                    if (swaps > 1 || held < 0.85f * n) return $"{want} scored higher: {swaps} swaps in 10 s, in hand {held * 100 / n} percent of the time";
                }
                return null;
            }),
            // Design's gate rule (24 Nov): a place he cannot walk to reads 0 and is not offered. The base closed all round by a palisade: the forward
            // place is out of reach; one gate in the same wall, and it is in reach.
            ("hero reach-of-his-places", set =>
            {
                foreach (bool gate in new[] { false, true })
                {
                    int asked = 0; var sim = ClosedBase(set, gate);
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:forward") asked++; return 0; } });
                    sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(2, -26));
                    for (int t = 0; t < 40; t++) { bot.Step(); sim.Tick(); }
                    string what = gate ? "with a gate" : "closed";
                    float fwd = FactOf(bot, "hero:at:forward:reach"), stand = FactOf(bot, "hero:at:stand:reach");
                    if (stand != 1) return $"{what}: the stand inside reads {stand}";
                    if (fwd != (gate ? 1 : 0)) return $"{what}: the forward place reads {fwd}";
                    if (gate != asked > 0) return $"{what}: forward asked {asked} times";
                }
                return null;
            }),
            // The same for the places of landings 2 and 3: closed in, he is not offered a giant's back outside; closed out, not the fire's warmth.
            ("hero reach-of-heal-and-behind", set =>
            {
                foreach (bool gate in new[] { false, true })
                {
                    int behind = 0, heal = 0; var sim = ClosedBase(set, gate); ShieldKind(sim, out int kind);
                    sim.World.SpawnEnemy(kind, new Vec2(2, -30)); Put(sim, new Vec2(2, -9));
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:behind") behind++; return 0; } });
                    for (int t = 0; t < 20; t++) { bot.Step(); sim.Tick(); }
                    if (gate != behind > 0) return $"{(gate ? "with a gate" : "closed in")}: behind asked {behind} times";
                    var sim2 = ClosedBase(set, gate); Hurt(sim2, 0.4f);
                    sim2.World.Units.TryResolve(sim2.State.Hero.Id, out int u); sim2.World.Units.x[u] = 2; sim2.World.Units.y[u] = -24; sim2.Tick(); sim2.State.Refresh();
                    var bot2 = new PlanBot(sim2, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:heal") heal++; return 0; } });
                    for (int t = 0; t < 20; t++) { bot2.Step(); sim2.Tick(); }
                    if (gate != heal > 0) return $"{(gate ? "with a gate" : "closed out")}: heal asked {heal} times, he is at ({sim2.State.Hero.Pos.x:0},{sim2.State.Hero.Pos.y:0})";
                }
                return null;
            }),
            // The drill's fault (24 Nov, 1214 to 1010): a monster at the fire puts the guard place inside the fire's own footprint: he stands against
            // it, so the place is in reach and offered.
            ("hero reach-guard-at-the-fire", set =>
            {
                int asked = 0; var sim = ClosedBase(set, true); Put(sim, new Vec2(6, -9));
                sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(3.6f, 0));
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:guard") asked++; return 0; } });
                bot.Step(); float reach = FactOf(bot, "hero:at:guard:reach");
                for (int t = 0; t < 20; t++) { bot.Step(); sim.Tick(); }
                return reach == 1 && asked > 0 ? null : $"the guard place reads {reach}, asked {asked} times";
            }),
            // His "he goes melee without taking risks" (24 Nov): a slow heavy walker, the sword in hand. Standing by it he is hurt; with the strike he
            // lands blows of the sword and loses less than a third of that life.
            ("hero strike-steps-out-of-the-blow", set =>
            {
                string got = "";
                foreach (var kind in new[] { "husk", "golem" })
                {
                    var (dealt0, lost0) = SwordFight(set, kind, "", 12); var (dealt1, lost1) = SwordFight(set, kind, "hero:strike", 12);
                    Console.WriteLine($"     strike on a {kind}, 12 s: dealt {dealt1:0}, life lost {lost1:0}; standing by it: dealt {dealt0:0}, life lost {lost0:0}");
                    if (dealt1 < sim0(set).Content.Hero.SwordDamage * 4) got += $"{kind}: only {dealt1:0} dealt; ";
                    if (lost0 > 0 && lost1 > lost0 / 3) got += $"{kind}: {lost1:0} life lost, {lost0:0} standing; ";
                }
                return got == "" ? null : got;
            }),
            // Back off when the next blow would take him under the share of life he keeps: at a quarter of his life he never enters its reach.
            ("hero strike-keeps-his-life", set =>
            {
                var sim = NightScene(set); int kind = sim.Content.Tables.FindEnemy("golem"); var k = sim.Content.Tables.Enemies[kind];
                Put(sim, new Vec2(2, -14)); if (sim.State.Hero.Weapon != Weapon.Sword) sim.Apply(new HeroToggleWeapon());
                Hurt(sim, 0.25f); int id = sim.World.SpawnEnemy(kind, new Vec2(2, -24)); float nearest = 99, reach = k.AttackRange + k.Radius + k.ClubReach + 0.5f;
                int asked = 0; var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:strike") asked++; return c == "hero:strike" ? 1 : 0; } });
                for (int t = 0; t < 4 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); if (sim.World.Enemies.TryResolve(id, out int s)) nearest = Math.Min(nearest, Vec2.Dist(sim.State.Hero.Pos, new Vec2(sim.World.Enemies.x[s], sim.World.Enemies.y[s]))); }
                return nearest > reach && asked == 0 ? null : $"asked {asked} times, nearest {nearest:0.0} m, its reach {reach:0.0}";
            }),
            // Offered when there is something on foot to strike, and only then.
            ("hero strike-only-with-a-target", set =>
            {
                var sim = NightScene(set); int asked = 0; Put(sim, new Vec2(2, -10));
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c == "hero:strike") asked++; return 0; } });
                for (int t = 0; t < 40; t++) { bot.Step(); sim.Tick(); }
                if (asked > 0) return $"asked {asked} times with nothing near";
                sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), new Vec2(2, -16));
                for (int t = 0; t < 40; t++) { bot.Step(); sim.Tick(); }
                return asked > 0 ? null : "a walker near, never asked";
            }),
        };
    }
}
