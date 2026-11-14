using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// belt-golden (9 Nov, Yassine's belt test bed): replays a play log and, at every whole minute, records what each storehouse (and the core)
    /// took into the pile by item, and how many each maker or barracks made. "--bless" writes docs/playtest/golden/NAME.json; without it the
    /// replay is checked against that file and the first difference is named (the storehouse or maker, the item, the minute), tolerance 0.
    /// </summary>
    static class BeltGolden
    {
        public static int Run(string content, string logFile, string name, bool bless)
        {
            var log = CommandLog.Read(File.ReadAllLines(logFile));
            foreach (var p in log.Problems) Console.WriteLine("UNREAD " + p);
            string mapPath = Path.IsPathRooted(log.Map) || File.Exists(log.Map) ? log.Map : Path.Combine(content, "maps", Path.GetFileName(log.Map));
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, GuidedGame = log.GuidedGame, GuidedId = log.GuidedId, CrowdSpacingScale = 1f });
            log.RulesOn(sim);
            var t = sim.Content.Tables;
            var took = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
            var made = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var minutes = new JArray();
            int last = log.Commands.Count > 0 ? log.Commands[log.Commands.Count - 1].tick : 0;
            int end = (last / (20 * 60) + 1) * 20 * 60;                  // through the minute of the last command
            int next = 0;
            while (sim.TickCount < end && sim.Outcome == Outcome.Running)
            {
                while (next < log.Commands.Count && log.Commands[next].tick <= sim.TickCount) { sim.Apply(log.Commands[next].cmd); next++; }
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.PileAdded && sim.World.Buildings.TryResolve(e.Id, out int bs))
                    {
                        var b = sim.World.Buildings.Items[bs];
                        string where = $"{t.Buildings[b.Kind].Name} {b.Id} at ({b.Pos.x}, {b.Pos.y})";
                        if (!took.TryGetValue(where, out var items)) took[where] = items = new SortedDictionary<string, int>(StringComparer.Ordinal);
                        string item = t.Items[e.Kind];
                        items[item] = (items.TryGetValue(item, out int n) ? n : 0) + (int)e.Amount;
                    }
                    int maker = e.Type == CoreEvents.ItemProduced ? e.Id : e.Type == CoreEvents.UnitMade ? e.Other : 0;
                    if (maker != 0 && sim.World.Buildings.TryResolve(maker, out int ms))
                    {
                        var b = sim.World.Buildings.Items[ms];
                        string who = $"{t.Buildings[b.Kind].Name} {b.Id} at ({b.Pos.x}, {b.Pos.y})";
                        made[who] = (made.TryGetValue(who, out int n) ? n : 0) + (e.Type == CoreEvents.UnitMade ? 1 : (int)e.Amount);
                    }
                }
                if (sim.TickCount % (20 * 60) == 0)
                {
                    var stores = new JObject();
                    foreach (var kv in took) stores[kv.Key] = JObject.FromObject(kv.Value);
                    minutes.Add(new JObject { ["minute"] = sim.TickCount / (20 * 60), ["stores"] = stores, ["makers"] = JObject.FromObject(made) });
                }
            }
            var now = new JObject { ["log"] = Path.GetFileName(logFile), ["map"] = log.Map, ["minutes"] = minutes };
            string golden = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(content)), "docs", "playtest", "golden", name + ".json");
            if (bless)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(golden));
                File.WriteAllText(golden, now.ToString());
                Console.WriteLine($"blessed {golden}: {minutes.Count} minutes, {took.Count} stores, {made.Count} makers");
                return 0;
            }
            if (!File.Exists(golden)) { Console.WriteLine($"no golden file {golden}: run with BLESS=1 first"); return 1; }
            var want = JObject.Parse(File.ReadAllText(golden));
            string drift = FirstDrift((JArray)want["minutes"], minutes);
            if (drift == null) { Console.WriteLine($"belt golden {name}: {minutes.Count} minutes match"); return 0; }
            Console.WriteLine("drift: " + drift);
            return 1;
        }

        /// <summary>The first minute, store or maker, and item where the two runs part, in words; null when they match.</summary>
        static string FirstDrift(JArray want, JArray now)
        {
            for (int m = 0; m < Math.Max(want.Count, now.Count); m++)
            {
                if (m >= want.Count) return $"minute {m + 1}: the golden run ended, this one goes on";
                if (m >= now.Count) return $"minute {m + 1}: this run ended, the golden one goes on";
                var a = (JObject)want[m];
                var b = (JObject)now[m];
                foreach (string part in new[] { "stores", "makers" })
                {
                    var wa = (JObject)a[part];
                    var wb = (JObject)b[part];
                    foreach (var key in wa.Properties().Select(p => p.Name).Union(wb.Properties().Select(p => p.Name)).OrderBy(k => k, StringComparer.Ordinal))
                    {
                        if (part == "makers")
                        {
                            int x = (int?)wa[key] ?? 0, y = (int?)wb[key] ?? 0;
                            if (x != y) return $"maker {key}, minute {a["minute"]}: golden {x} made, now {y}";
                            continue;
                        }
                        var ia = wa[key] as JObject ?? new JObject();
                        var ib = wb[key] as JObject ?? new JObject();
                        foreach (var item in ia.Properties().Select(p => p.Name).Union(ib.Properties().Select(p => p.Name)).OrderBy(k => k, StringComparer.Ordinal))
                        {
                            int x = (int?)ia[item] ?? 0, y = (int?)ib[item] ?? 0;
                            if (x != y) return $"storehouse {key}, {item}, minute {a["minute"]}: golden {x}, now {y}";
                        }
                    }
                }
            }
            return null;
        }
    }
}
