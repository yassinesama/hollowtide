#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// FTT-441 (his order 28 Nov: tests where the bot code is not checked): the aim facts, what the brain reads before it picks what a tower kind
    /// shoots first (PlanBot.Aim.cs): how many monsters a kind's towers reach, the share of each class, the share under half its life, the most life
    /// one has left; and when the brain is asked. Each scene places its monsters by hand, at night or by day, beside the full start line.
    /// </summary>
    public static partial class BotTests
    {
        /// <summary>Near the full line's two arrow towers (-3,-9) and (-3,-13); far is out of every tower's reach.</summary>
        static readonly Vec2 AimNear = new Vec2(-1, -11), AimFar = new Vec2(45, 45);

        /// <summary>The full line at night (or by day), these monsters placed (kind, where, how many, share of life), one tick, then the bot's facts.</summary>
        static Dictionary<string, float> AimFactsOf(ContentSet set, bool night, params (string kind, Vec2 at, int count, float hp01)[] spawn)
        {
            var sim = FullLine(0).Make(set);
            if (night) sim.Apply(new DebugSetPhase("Night"));
            foreach (var s in spawn) { var r = sim.Apply(new DebugSpawnEnemyAt(s.kind, s.at, s.count, s.hp01)); if (!r.Ok) throw new Exception($"no {s.kind} placed: {r.Reason}"); }
            sim.Tick();
            return new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }).Facts().ToDictionary(x => x.Name, x => x.Value);
        }
        static string AimShow(Dictionary<string, float> f, string kind) => string.Join(", ", f.Where(x => x.Key.StartsWith($"aim:{kind}:")).Select(x => $"{x.Key.Substring(5 + kind.Length)} {x.Value:0.##}"));

        static readonly (string Name, Func<ContentSet, string?> Run)[] AimFactsTests =
        {
            // A monster counts for a tower kind only inside the reach of one of its towers: three near the line, three far away, three counted.
            ("aim in-reach-counts-only-monsters-the-towers-reach", set =>
            {
                var f = AimFactsOf(set, true, ("runner", AimNear, 3, 1f), ("runner", AimFar, 3, 1f));
                return f["aim:arrow_tower:in-reach"] == 3 ? null : "arrow tower: " + AimShow(f, "arrow_tower");
            }),
            // By day the towers do not aim (no brain choice by day), so the facts read nothing in reach, even with monsters beside the line.
            ("aim in-reach-is-zero-by-day", set =>
            {
                var day = AimFactsOf(set, false, ("runner", AimNear, 3, 1f)); var night = AimFactsOf(set, true, ("runner", AimNear, 3, 1f));
                return day["aim:arrow_tower:in-reach"] == 0 && night["aim:arrow_tower:in-reach"] == 3 ? null : $"day: {AimShow(day, "arrow_tower")}; night: {AimShow(night, "arrow_tower")}";
            }),
            // The share under half its life: two runners at a third of their life and two whole ones, half of them low.
            ("aim low-is-the-share-under-half-life", set =>
            {
                var f = AimFactsOf(set, true, ("runner", AimNear, 2, 0.3f), ("runner", AimNear, 2, 1f));
                return Math.Abs(f["aim:arrow_tower:low"] - 0.5f) < 0.01f ? null : "arrow tower: " + AimShow(f, "arrow_tower");
            }),
            // The strongest is the most life one monster in reach has left: a whole husk beside weak runners reads the husk's life from its row.
            ("aim strongest-is-the-most-life-left", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables; float husk = T.Enemies[T.FindEnemy("husk")].Hp;
                var f = AimFactsOf(set, true, ("runner", AimNear, 3, 0.3f), ("husk", AimNear, 1, 1f));
                return Math.Abs(f["aim:arrow_tower:strongest"] - husk) < 1f ? null : $"husk life {husk}; arrow tower: " + AimShow(f, "arrow_tower");
            }),
            // The class shares are of the monsters in reach: two swarm runners and one armoured husk read two thirds and one third.
            ("aim class-shares-are-of-the-monsters-in-reach", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                string Cls(string e) => T.EnemyClasses[((GameEnemyKind)T.Enemies[T.FindEnemy(e)]).Class];
                var f = AimFactsOf(set, true, ("runner", AimNear, 2, 1f), ("husk", AimNear, 1, 1f), ("husk", AimFar, 3, 1f));
                float swarm = f[$"aim:arrow_tower:class:{Cls("runner")}"], armoured = f[$"aim:arrow_tower:class:{Cls("husk")}"];
                return Math.Abs(swarm - 2f / 3) < 0.01f && Math.Abs(armoured - 1f / 3) < 0.01f ? null : "arrow tower: " + AimShow(f, "arrow_tower");
            }),
            // A tower kind whose row cannot hit fliers does not count them: fliers beside a tower of that kind read nothing for it, while a kind
            // that hits fliers counts them. The kinds are found from the rows (hitsAir).
            ("aim a-tower-that-cannot-hit-fliers-does-not-count-them", set =>
            {
                var T = Scene.Start(0).Make(set).Content.Tables;
                var flier = Enumerable.Range(0, T.Enemies.Count).Select(k => T.Enemies[k]).FirstOrDefault(e => e.Flies);
                var ground = PlanBot.AimChoices(T).Select(c => c.Name.Split(':')[1]).Distinct().FirstOrDefault(n => !T.Buildings[T.FindBuilding(n)].HitsAir && T.Buildings[T.FindBuilding(n)].HitsGround);
                if (flier == null || ground == null) return $"no flier ({flier?.Name}) or no ground only tower kind ({ground}) in the rows";
                var scene = FullLine(0); scene.Buildings.Add((ground, new Vec2(1, -10), 0));
                var sim = scene.Make(set); sim.Apply(new DebugSetPhase("Night"));
                var r = sim.Apply(new DebugSpawnEnemyAt(flier.Name, AimNear, 3, 1f)); if (!r.Ok) return $"no {flier.Name} placed: {r.Reason}";
                sim.Tick();
                var f = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, _) => 0 }).Facts().ToDictionary(x => x.Name, x => x.Value);
                return f[$"aim:{ground}:in-reach"] == 0 && f["aim:arrow_tower:in-reach"] == 3 ? null : $"{flier.Name} x3: {ground}: {AimShow(f, ground)}; arrow tower: {AimShow(f, "arrow_tower")}";
            }),
            // The brain is asked what each kind shoots at most once every 5 s of night, not every second: the asks come in rounds at least 5 s apart.
            // Husks far out of reach keep the night going (the night ends when its monsters are gone).
            ("aim the-brain-is-asked-every-5-seconds", set =>
            {
                var sim = FullLine(0).Make(set); sim.Apply(new DebugSetPhase("Night")); sim.Apply(new DebugSpawnEnemyAt("husk", AimFar, 4, 1f));
                var rounds = new SortedSet<int>();
                var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => { if (c.StartsWith("aim:")) rounds.Add(sim.TickCount); return 0; } });
                for (int t = 0; t < 31 * SimTime.TicksPerSecond; t++) { bot.Step(); sim.Tick(); }
                var gaps = rounds.Zip(rounds.Skip(1), (a, b) => (b - a) / (float)SimTime.TicksPerSecond).ToList();
                string got = $"{rounds.Count} rounds of asks in 31 s, night still {sim.State.Clock.Phase == Phase.Night}, gaps {string.Join(" ", gaps.Select(g => g.ToString("0.#")))} s";
                return sim.State.Clock.Phase == Phase.Night && rounds.Count >= 4 && gaps.All(g => g >= 5) ? null : got;
            }),
        };
    }
}
