using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The difficulty bench: the generic bot plays each map from day 1 through night 12 (the four seasons, three nights each) at the map's own ring, seed 1, the fire able to go out.
    /// Two passes. Honest (the fire can go out), per map: the night the core fell (or "held 12"), the core's lowest life each night as a share of its most (dusk to dawn, so the day's
    /// healing does not hide a hard night), and the enemy kind that did the most damage to the core over the run, with its share. Full (the fire cannot go out, all twelve nights play): the core damage taken each night in percent of its full life.
    /// Nights past the content's last one play in the last season, the waves growing by nightlyGrowth (SimOptions.ExtraNights). The
    /// equilibrium map has no nightly waves, only its endless spawning; its nights are its day counter. Deterministic: the last line hashes it all.
    /// </summary>
    public static class Difficulty
    {
        static readonly string[] Maps = { "first", "mountain-hold", "equilibrium", "gen-1", "gen-2", "gen-3", "gen-4", "gen-5" };
        const int Nights = 12;

        public static int Run(string contentDir)
        {
            var set = ContentSet.FromDirectory(contentDir);
            ulong hash = 1469598103934665603UL;
            Console.WriteLine($"difficulty bench: the generic bot on each map, day 1 to night {Nights}, the map's own ring, seed 1");
            Console.WriteLine();
            Console.WriteLine("honest: the fire can go out. Lowest core life per night in percent (dusk to dawn), - after the fall");
            Header("most core damage");
            foreach (var name in Maps) hash = One(contentDir, set, name, immortal: false, hash);
            Console.WriteLine();
            Console.WriteLine("full: the fire cannot go out, so all twelve nights play. Core damage taken per night, in percent of its full life (over 100: it would have fallen)");
            Header("most core damage over the twelve nights");
            foreach (var name in Maps) hash = One(contentDir, set, name, immortal: true, hash);
            Console.WriteLine($"difficulty hash {hash:x16}");
            return 0;
        }

        static void Header(string last)
        {
            var head = $"{"map",-15}{"ring",-6}{"result",-13}";
            for (int n = 1; n <= Nights; n++) head += $"{"n" + n,-8}";
            Console.WriteLine(head + last);
        }

        static ulong One(string contentDir, ContentSet set, string name, bool immortal, ulong hash)
        {
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", name + ".json"));
            var probe = Hollowtide.Game.Sim.Create(map, set, 1);
            int extra = Math.Max(0, Nights - probe.Content.Calendar.TotalNights);
            var sim = Hollowtide.Game.Sim.Create(map, set, 1, new SimOptions { ExtraNights = extra, FireCannotGoOut = immortal });
            var bot = new Bot(sim, generic: true);
            var low = new float[Nights + 1];
            var taken = new float[Nights + 1];
            for (int n = 0; n <= Nights; n++) low[n] = -1;
            var byKind = new Dictionary<int, float>();
            sim.World.OnCoreHurt = (kind, dmg) =>
            {
                byKind[kind] = (byKind.TryGetValue(kind, out float d) ? d : 0) + dmg;
                int day = sim.State.Clock.Day;
                if (day >= 1 && day <= Nights && sim.State.Hearthfire.MaxHp > 0) taken[day] += dmg / sim.State.Hearthfire.MaxHp * 100f;
            };
            int fell = 0;
            int maxTicks = 20 * 60 * 90;
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks)
            {
                bot.Step();
                sim.Tick();
                var st = sim.State;
                int day = st.Clock.Day;
                if (day > Nights) break;
                if (st.Clock.Phase != Phase.Day)
                {
                    float share = st.Hearthfire.MaxHp > 0 ? Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp * 100f : 0;
                    if (low[day] < 0 || share < low[day]) low[day] = share;
                }
                if (sim.Outcome == Outcome.Lost) fell = day;
            }
            string result = fell > 0 ? $"fell n{fell}" : sim.State.Clock.Day > Nights || sim.Outcome == Outcome.Won ? $"held {Nights}" : $"cut day {sim.State.Clock.Day}";
            if (immortal) result = "played";
            var line = $"{name,-15}{sim.State.Ring,-6}{result,-13}";
            for (int n = 1; n <= Nights; n++)
            {
                float v = immortal ? taken[n] : low[n];
                line += $"{(!immortal && low[n] < 0 ? "-" : v.ToString("0")),-8}";
            }
            float total = 0; int top = -1;
            foreach (var kv in byKind) { total += kv.Value; if (top < 0 || kv.Value > byKind[top] || (kv.Value == byKind[top] && kv.Key < top)) top = kv.Key; }
            line += top < 0 ? "none" : $"{sim.State.EnemyKindName(top)} {byKind[top] / total * 100:0}% of {total:0}";
            Console.WriteLine(line);
            hash = (hash ^ sim.Hash()) * 1099511628211UL;
            return (hash ^ (ulong)fell) * 1099511628211UL;
        }
    }
}
