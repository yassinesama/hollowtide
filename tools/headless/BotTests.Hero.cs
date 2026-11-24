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
        };
    }
}
