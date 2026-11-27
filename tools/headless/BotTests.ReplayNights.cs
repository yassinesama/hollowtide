#nullable enable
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
    /// 27 Nov, FTT-343: make replay NIGHTS=&lt;file&gt; (Replay.Nights.cs). Two short games on the abbey are recorded as his game records them (a
    /// command log), then replayed with and without the night file: the same game both ways (same hash, same last tick), and one line per
    /// night with the fields fight's calculator reads. One game is held by the plan bot for two nights; in the other the waves are eight times
    /// as big and nobody defends, so the fire falls on night 1 and the game must end there as it did.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] ReplayNightsTests =
        {
            ("replay nights-file-held-nights", set =>
            {
                string dir = NightsDir("held");
                string log = RecordAbbey(set, dir, sim =>
                {
                    var bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Scorer = (_, c) => c == "need:income" ? 2 : c == "need:damage" ? 1 : c == "hero:stand" ? 1 : 0 });
                    return bot.Step;
                }, sim => sim.State.Clock.Day >= 3 && sim.State.Clock.Phase == Phase.Day);
                return NightsCheck(dir, log, nights: 2, lost: false);
            }),
            ("replay nights-file-fire-falls", set =>
            {
                string dir = NightsDir("lost");
                string log = RecordAbbey(set, dir, sim => { sim.Apply(new DebugWaveMultiplier(8)); return () => { }; }, sim => sim.Outcome != Outcome.Running);
                return NightsCheck(dir, log, nights: 1, lost: true);
            }),
        };

        static string NightsDir(string name)
        {
            string dir = Path.Combine(Path.GetTempPath(), $"ht-replay-nights-{name}-{Environment.ProcessId}");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>A game on the abbey with seed 1, every command logged as the game logs them, until done (at most 30 minutes of game).</summary>
        static string RecordAbbey(ContentSet set, string dir, Func<Sim, Action> player, Func<Sim, bool> done)
        {
            var map = MapData.FromFile(Path.Combine(FindContentDir(), "maps", "abbey.json"));
            var sim = Sim.Create(map, set, 1, new SimOptions { CrowdSpacingScale = 1f });
            var lines = new List<string> { CommandLog.Header(1, "abbey.json", sim.State.Ring, rules: sim.World.Rules) };
            sim.Recorder = (tick, cmd) => lines.Add(CommandLog.Line(tick, cmd));
            var step = player(sim);
            for (int t = 0; t < 30 * 60 * SimTime.TicksPerSecond && !done(sim) && sim.Outcome == Outcome.Running; t++) { step(); sim.Tick(); }
            // the replay plays to its log's last command: a last order at the end, as his logs go on past their nights (refused or not, both replays play it)
            lines.Add(CommandLog.Line(sim.TickCount + 1, new DebugGive("wood", 1)));
            string log = Path.Combine(dir, "run.jsonl");
            File.WriteAllLines(log, lines);
            return log;
        }

        /// <summary>The log replayed without and with the night file: the same end, and the lines it wrote.</summary>
        static string? NightsCheck(string dir, string log, int nights, bool lost)
        {
            string file = Path.Combine(dir, "nights.jsonl");
            var plain = ReplayEnd(log, null);
            var counted = ReplayEnd(log, file);
            try
            {
                string got = $"without the count {plain.end}, with it {counted.end}";
                // a fire that falls with the count on ends the game by the count's path: the same game to that tick, but the fire is not
                // marked out and the clock's bookkeeping differs; every other part must be the same (said on the card, FTT-343)
                var apart = plain.parts.Keys.Where(k => plain.parts[k] != counted.parts.GetValueOrDefault(k)).ToList();
                var allowed = lost ? new[] { "fire", "clock" } : new string[0];
                if (apart.Except(allowed).Any() || (!lost && plain.end != counted.end) || plain.tick != counted.tick) return $"the count changed the game (parts apart: {string.Join(", ", apart)}): " + got;
                if (!File.Exists(file)) return "no night file written: " + got;
                var rows = File.ReadAllLines(file).Where(l => l.Trim().Length > 0).Select(JObject.Parse).ToList();
                if (rows.Count != nights) return $"{rows.Count} night lines, {nights} nights ended: {got}";
                foreach (var (r, i) in rows.Select((r, i) => (r, i)))
                {
                    var missing = new[] { "Night", "Lost", "FireHpStart", "FireHpLeft", "ReachedFire", "KillsBy", "WallsLost", "AmmoSpent", "Spawned", "Killed", "DamageBySoldiers", "map", "tick" }.Where(k => r[k] == null).ToList();
                    if (missing.Count > 0) return $"night line {i + 1} lacks {string.Join(", ", missing)}";
                    if (r["Survivors"] != null || r["NearFireAtFall"] != null) return $"night line {i + 1} keeps the big lists";
                    if ((int)r["Night"]! != i + 1 || (string)r["map"]! != "abbey" || (int)r["tick"]! <= 0) return $"night line {i + 1}: night {r["Night"]}, map {r["map"]}, tick {r["tick"]}";
                    // FTT-351 (core's fire-hit-count): a monster that hurt the fire is counted as one that reached it
                    if (r["FireDamageBy"]!.Values().Sum(v => (float)v) > 0 && !r["ReachedFire"]!.HasValues) return $"night {i + 1}: the fire took {r["FireDamageBy"]} but ReachedFire is empty";
                    if ((bool)r["Lost"]! != (lost && i == rows.Count - 1)) return $"night {i + 1} lost {r["Lost"]}, the game {(lost ? "fell on its last night" : "held")}";
                }
                Console.WriteLine($"     {got}; {rows.Count} lines, night 1 fire {rows[0]["FireHpLeft"]} of {rows[0]["FireHpStart"]}, killed {rows[0]["Killed"]?.Values().Sum(x => x.Values().Sum(v => (int)v))}");
                return null;
            }
            finally { if (Environment.GetEnvironmentVariable("HT_NIGHTS_KEEP") != "1") Directory.Delete(dir, true); }   // HT_NIGHTS_KEEP=1: the recorded log stays, to replay by hand
        }

        /// <summary>The replay's last hash line and how it ended ("hash ... after N ticks"), its last tick and the hash of each part, with REPLAY_NIGHTS set to file or unset.</summary>
        static (string end, int tick, Dictionary<string, string> parts) ReplayEnd(string log, string? file)
        {
            var keep = new Dictionary<string, string?> { ["REPLAY_NIGHTS"] = file, ["REPLAY_CONTENT"] = "live", ["REPLAY_RESYNC"] = "0" };
            foreach (var k in keep.Keys.ToList()) { var old = Environment.GetEnvironmentVariable(k); Environment.SetEnvironmentVariable(k, keep[k]); keep[k] = old; }
            var outBefore = Console.Out; var text = new StringWriter();
            try { Console.SetOut(text); Replay.Run(FindContentDir(), log); }
            finally { Console.SetOut(outBefore); foreach (var (k, v) in keep) Environment.SetEnvironmentVariable(k, v); }
            var lines = text.ToString().Split('\n');
            string ended = lines.FirstOrDefault(l => l.StartsWith("the run ended"))?.Trim() ?? "ran to the log's end";
            string hash = lines.LastOrDefault(l => l.StartsWith("hash "))?.Trim() ?? "no hash";
            int tick = int.TryParse(hash.Split(' ').Reverse().Skip(1).FirstOrDefault(), out int t) ? t : -1;
            var parts = System.Text.RegularExpressions.Regex.Matches(lines.LastOrDefault(l => l.StartsWith("parts ")) ?? "", @"([a-z+ ]+?)=([0-9a-f]+)").ToDictionary(m => m.Groups[1].Value.Trim(), m => m.Groups[2].Value);   // "belt items=..."
            return (hash + "; " + ended, tick, parts);
        }
    }
}
