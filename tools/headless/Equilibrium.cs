using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// `-- run --map maps/equilibrium.json --minutes 10`: plays a prebuilt, endless map for so many minutes and prints one line a minute,
    /// so content can tune it until the towers barely keep up: kills and spawns that minute, the fire's hit points, the emptiest hopper
    /// per tower kind seen during the minute, and the weakest wall. Played twice; the hashes must match.
    /// </summary>
    public static class Equilibrium
    {
        public static int PlayTwice(string content, string mapFile, ulong seed, int minutes)
        {
            string path = Path.IsPathRooted(mapFile) ? mapFile : Path.Combine(content, mapFile.StartsWith("maps/") ? mapFile : Path.Combine("maps", mapFile));
            Console.WriteLine($"Hollowtide equilibrium run, map {path}, {minutes} minutes, seed {seed}");
            var a = Play(content, path, seed, minutes, print: true);
            var b = Play(content, path, seed, minutes, print: false);
            Console.WriteLine($"run 1 hash {a:x16}, run 2 hash {b:x16}: {(a == b ? "DETERMINISTIC: the two runs match" : "NOT DETERMINISTIC")}");
            return a == b ? 0 : 1;
        }

        static ulong Play(string content, string mapPath, ulong seed, int minutes, bool print)
        {
            var map = MapData.FromFile(mapPath);
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(content), seed);
            var bot = new Bot(sim, buildPlan: false);
            var st = sim.State;
            var minHopper = new SortedDictionary<string, float>();
            int lastKilled = 0, lastSpawned = 0, mended = 0;
            float minWall = 1f;
            for (int minute = 1; minute <= minutes && sim.Outcome == Outcome.Running; minute++)
            {
                minHopper.Clear();
                minWall = 1f;
                for (int t = 0; t < 60 * SimTime.TicksPerSecond && sim.Outcome == Outcome.Running; t++)
                {
                    bot.Step();
                    var events = sim.Tick();
                    for (int i = 0; i < events.Length; i++) if (events[i].Type == (int)EventType.WallRepaired) mended++;
                    if (sim.TickCount % SimTime.TicksPerSecond != 0) continue;
                    // Once a second: each tower's fullest ammo hopper, as a share of hopperMax; the emptiest per kind over the minute.
                    var b = st.Buildings;
                    for (int s = 0; s < b.High; s++)
                    {
                        if (!b.IsAlive(s) || !st.IsTower(b.Items[s])) continue;
                        var kind = st.BuildingKindOf(b.Items[s]);
                        float best = 0;
                        if (!b.Items[s].Wrecked)
                            for (int i = 0; i < b.Items[s].Stock.Length; i++)
                                if (kind.FeedByItem[i] != null) best = Math.Max(best, (float)b.Items[s].Stock[i] / kind.HopperMax);
                        string name = kind.Name.Replace("_tower", "");
                        minHopper[name] = minHopper.TryGetValue(name, out float m) ? Math.Min(m, best) : best;
                    }
                    var w = st.Walls;
                    for (int s = 0; s < w.High; s++) if (w.IsAlive(s)) minWall = Math.Min(minWall, w.Items[s].Hp / w.Items[s].MaxHp);
                }
                if (!print) continue;
                int killed = st.Stats["enemiesKilled"], spawned = st.Stats["endlessSpawned"];
                var sb = new System.Text.StringBuilder();
                foreach (var kv in minHopper) sb.Append($"{kv.Key} {kv.Value * 100:0}% ");
                Console.WriteLine($"minute {minute,2}: spawned {spawned - lastSpawned,3}, killed {killed - lastKilled,3}, alive {st.Enemies.Count,3}, fire hp {st.Hearthfire.Hp:0}, weakest wall {minWall * 100:0}%, emptiest hopper per tower kind: {sb.ToString().TrimEnd()}");
                lastKilled = killed; lastSpawned = spawned;
            }
            if (print) Console.WriteLine($"end: {sim.Outcome}, killed {st.Stats["enemiesKilled"]}, spawned {st.Stats["endlessSpawned"]}, towers lost {st.Stats["towersLost"]}, walls lost {st.Stats["wallsLost"]}, wall items mended {mended}");
            return sim.Hash();
        }
    }
}
