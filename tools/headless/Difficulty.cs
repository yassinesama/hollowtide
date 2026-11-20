using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    ///
    /// 11 Nov, the early game: --maps valley,mountain-hold --nights 4 --seeds 1,2,3 picks the maps, the last night and the seeds (default the eight maps, 12, seed 1);
    /// --honest-only skips the full pass. Each honest run adds a line on what the bot had when the core fell or the run ended (towers by kind and ammo, walls,
    /// units, core level) and the kind that hurt the core most on its worst night, to say why it fell.
    /// </summary>
    public static class Difficulty
    {
        static readonly string[] AllMaps = { "first", "mountain-hold" }   /* 19 Nov: the equilibrium and generated maps were set aside (retired/maps) */;

        public static int Run(string contentDir) => Run(contentDir, new string[0]);

        public static int Run(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            var maps = Arg("--maps", null)?.Split(',') ?? AllMaps;
            int nights = int.Parse(Arg("--nights", "12"));
            var seeds = (Arg("--seeds", "1")).Split(',').Select(ulong.Parse).ToArray();
            bool honestOnly = Array.IndexOf(args, "--honest-only") >= 0;
            newcomer = Array.IndexOf(args, "--newcomer") >= 0;
            showLog = Array.IndexOf(args, "--log") >= 0;

            var set = ContentSet.FromDirectory(contentDir);
            ulong hash = 1469598103934665603UL;
            Console.WriteLine($"difficulty bench: the generic bot on each map, day 1 to night {nights}, the map's own ring, seeds {string.Join(",", seeds)}");
            Console.WriteLine();
            Console.WriteLine("honest: the fire can go out. Lowest core life per night in percent (dusk to dawn), - after the fall");
            Header("most core damage", nights);
            foreach (var name in maps) foreach (var seed in seeds) hash = One(contentDir, set, name, seed, nights, immortal: false, hash);
            if (!honestOnly)
            {
                Console.WriteLine();
                Console.WriteLine($"full: the fire cannot go out, so all {nights} nights play. Core damage taken per night, in percent of its full life (over 100: it would have fallen)");
                Header($"most core damage over the {nights} nights", nights);
                foreach (var name in maps) foreach (var seed in seeds) hash = One(contentDir, set, name, seed, nights, immortal: true, hash);
            }
            Console.WriteLine($"difficulty hash {hash:x16}");
            return 0;
        }

        static void Header(string last, int nights)
        {
            var head = $"{"map",-15}{"seed",-6}{"ring",-6}{"result",-13}";
            for (int n = 1; n <= nights; n++) head += $"{"n" + n,-8}";
            Console.WriteLine(head + last);
        }

        static bool newcomer, showLog;

        static ulong One(string contentDir, ContentSet set, string name, ulong seed, int nights, bool immortal, ulong hash)
        {
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", name + ".json"));
            var probe = Hollowtide.Game.Sim.Create(map, set, seed);
            int extra = Math.Max(0, nights - probe.Content.Calendar.TotalNights);
            var sim = Hollowtide.Game.Sim.Create(map, set, seed, new SimOptions { ExtraNights = extra, FireCannotGoOut = immortal });
            var bot = new Bot(sim, generic: true, newcomer: newcomer);
            var low = new float[nights + 1];
            var taken = new float[nights + 1];
            var hpTaken = new float[nights + 1];
            for (int n = 0; n <= nights; n++) low[n] = -1;
            var byKind = new Dictionary<int, float>();
            var byNightKind = new Dictionary<(int night, int kind), float>();
            var lastHit = new Dictionary<int, int>();
            var kills = new SortedDictionary<(int night, string who), int>();
            sim.World.OnCoreHurt = (kind, dmg) =>
            {
                byKind[kind] = (byKind.TryGetValue(kind, out float d) ? d : 0) + dmg;
                int day = sim.State.Clock.Day;
                byNightKind[(day, kind)] = (byNightKind.TryGetValue((day, kind), out float dn) ? dn : 0) + dmg;
                if (day >= 1 && day <= nights && sim.State.Hearthfire.MaxHp > 0) taken[day] += dmg / sim.State.Hearthfire.MaxHp * 100f;
                if (day >= 1 && day <= nights) hpTaken[day] += dmg;
            };
            int fell = 0;
            int maxTicks = 20 * 60 * 90;
            string atEnd = null;
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks)
            {
                bot.Step();
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.Hit && Ids.Kind(e.Id) == Ids.KindEnemy && e.Other != 0) lastHit[e.Id] = e.Other;
                    if (e.Type == CoreEvents.Died && e.Other == 1 && sim.State.Clock.Day <= nights && sim.State.Clock.Phase != Phase.Day)
                    {
                        string who = lastHit.TryGetValue(e.Id, out int by) ? Killer(sim, by) : "other";
                        lastHit.Remove(e.Id);
                        var key = (sim.State.Clock.Day, who);
                        kills[key] = kills.TryGetValue(key, out int kc) ? kc + 1 : 1;
                    }
                }
                var st = sim.State;
                int day = st.Clock.Day;
                if (day > nights) break;
                if (st.Clock.Phase != Phase.Day)
                {
                    float share = st.Hearthfire.MaxHp > 0 ? Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp * 100f : 0;
                    if (low[day] < 0 || share < low[day]) low[day] = share;
                }
                if (sim.Outcome == Outcome.Lost) { fell = day; atEnd = Holdings(sim); }
            }
            atEnd = atEnd ?? Holdings(sim);
            if (showLog && !immortal) foreach (var l in bot.Log) Console.WriteLine("      bot: " + l);
            string result = fell > 0 ? $"fell n{fell}" : sim.State.Clock.Day > nights || sim.Outcome == Outcome.Won ? $"held {nights}" : $"cut day {sim.State.Clock.Day}";
            if (immortal) result = "played";
            var line = $"{name,-15}{seed,-6}{sim.State.Ring,-6}{result,-13}";
            int worst = 1;
            for (int n = 1; n <= nights; n++)
            {
                float v = immortal ? taken[n] : low[n];
                line += $"{(!immortal && low[n] < 0 ? "-" : v.ToString("0")),-8}";
                if (!immortal && low[n] >= 0 && (low[worst] < 0 || low[n] < low[worst])) worst = n;
            }
            float total = 0; int top = -1;
            foreach (var kv in byKind) { total += kv.Value; if (top < 0 || kv.Value > byKind[top] || (kv.Value == byKind[top] && kv.Key < top)) top = kv.Key; }
            line += top < 0 ? "none" : $"{sim.State.EnemyKindName(top)} {byKind[top] / total * 100:0}% of {total:0}";
            Console.WriteLine(line);
            if (!immortal)
            {
                var onWorst = byNightKind.Where(kv => kv.Key.night == worst).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key.kind).Take(3)
                    .Select(kv => $"{sim.State.EnemyKindName(kv.Key.kind)} {kv.Value:0}");
                Console.WriteLine($"    {(fell > 0 ? "at the fall" : "at the end")}: {atEnd}; worst night n{worst}: {string.Join(", ", onWorst.DefaultIfEmpty("no core damage"))}");
                for (int n = 1; n <= nights; n++)
                {
                    if (low[n] < 0) break;
                    var who = kills.Where(kv => kv.Key.night == n).Select(kv => $"{kv.Key.who} {kv.Value}");
                    Console.WriteLine($"    n{n}: core lost {hpTaken[n]:0} hp, kills {string.Join(", ", who.DefaultIfEmpty("none"))}");
                }
            }
            hash = (hash ^ sim.Hash()) * 1099511628211UL;
            return (hash ^ (ulong)fell) * 1099511628211UL;
        }

        /// <summary>Who an attacker id is, for the kill count: "bow" for the hero, a building's kind (arrow_tower, catapult), "units", else "other".</summary>
        static string Killer(Hollowtide.Game.Sim sim, int id)
        {
            if (id == sim.State.Hero.Id) return "bow";
            if (Ids.Kind(id) == Ids.KindUnit) return "units";
            if (Ids.Kind(id) == Ids.KindBuilding && sim.World.Buildings.TryResolve(id, out int s)) return sim.Content.Tables.Buildings[sim.World.Buildings.Items[s].Kind].Name;
            return "other";
        }

        /// <summary>What the bot has standing: towers by kind with the ammo they hold, walls, units by kind, the core level.</summary>
        static string Holdings(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            var t = sim.Content.Tables;
            var towers = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                var k = t.Buildings[b.Kind];
                if (k.Role != BuildingRole.Tower || b.Wrecked) continue;
                var ammo = new List<string>();
                for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0 || b.Shots[i] > 0) ammo.Add(t.Items[i]);
                string key = k.Name + (ammo.Count > 0 ? "(" + string.Join("+", ammo) + ")" : "(empty)");
                towers[key] = towers.TryGetValue(key, out int c) ? c + 1 : 1;
            }
            var units = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (int s = 0; s < w.Units.High; s++)
            {
                if (!w.Units.IsAlive(s) || w.Units.Special[s]) continue;
                string n = t.Units[w.Units.Kind[s]].Name;
                units[n] = units.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            string Join(SortedDictionary<string, int> d) => d.Count == 0 ? "none" : string.Join(" ", d.Select(kv => $"{kv.Value} {kv.Key}"));
            return $"towers {Join(towers)}; walls {w.Walls.Count}; units {Join(units)}; core level {sim.hearthfireLevel}";
        }
    }
}
