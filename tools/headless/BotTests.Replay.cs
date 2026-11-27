#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The replay's resync (FTT-103, REPLAY_RESYNC in Replay.cs), kept true by a test (FTT-135). His Mac game rounds some float sums unlike the
    /// replay's .NET, so a replay of his log drifts; the replay goes on from the state his game saved at each dusk and dawn. The fixture
    /// (fixtures/replay-resync) is a small recorded game with two saved states, written by a game that was nudged off its log before each state
    /// (wood given that the log does not hold, the stand-in for his drift), on a frozen copy of the content it was played on, so a later content
    /// change does not refuse its states. HT_REPLAY_FIXTURE_WRITE=1 writes it again (then read its diff).
    /// The frozen copy only guards against content edits: a rules change that reads a new content field or row counts more content
    /// objects from the same files, and the states are refused as old_save (rules 132 to 144, FTT-336, test stale, not a replay fault).
    /// Write it again then, from the committed content only (git archive HEAD content into a folder laid out as content/ beside
    /// tools/headless/fixtures/, bot-tests --only resync --content there), so another session's unfinished content never lands in it.
    /// </summary>
    public static partial class BotTests
    {
        /// <summary>The states' ticks: the second is the tick of the log's last command (a state is written before its tick's commands).</summary>
        const int FirstState = 200, LastState = 500;

        static readonly (string Name, Func<ContentSet, string?> Run)[] ReplayTests =
        {
            ("replay resync-ends-on-his-last-state", _ => ReplayResync()),
        };

        static string ReplayFixtureDir() => Path.GetFullPath(Path.Combine(FindContentDir(), "..", "tools", "headless", "fixtures", "replay-resync"));

        static string? ReplayResync()
        {
            string dir = ReplayFixtureDir(), content = Path.Combine(dir, "content"), log = Path.Combine(dir, "run.jsonl");
            if (Environment.GetEnvironmentVariable("HT_REPLAY_FIXTURE_WRITE") == "1") WriteReplayFixture(dir, FindContentDir());
            if (!File.Exists(log)) return "no fixture at " + dir + " (HT_REPLAY_FIXTURE_WRITE=1 writes it)";

            // what his game holds at the end: his last state, the log's commands at its tick, then the one tick the replay plays after the log
            var parsed = CommandLog.Read(File.ReadAllLines(log));
            var end = HisNights.Load(content, Path.Combine(dir, $"run.{LastState}.state"));
            foreach (var (tick, cmd) in parsed.Commands) if (tick >= LastState) end.Apply(cmd);
            end.Tick();
            string want = end.Hash().ToString("x16");

            var resync = ReplayOut(content, log, "1");
            var plain = ReplayOut(content, log, "0");
            var self = ReplayOut(content, log, "self");
            // the last state skipped: the same replay from a copy of the fixture without it
            string skipDir = Path.Combine(Path.GetTempPath(), "ht-replay-skip-" + Environment.ProcessId);
            Directory.CreateDirectory(skipDir);
            File.Copy(log, Path.Combine(skipDir, "run.jsonl"), true);
            File.Copy(Path.Combine(dir, $"run.{FirstState}.state"), Path.Combine(skipDir, $"run.{FirstState}.state"), true);
            var skipped = ReplayOut(content, Path.Combine(skipDir, "run.jsonl"), "1");
            Directory.Delete(skipDir, true);

            string got = $"his end {want}; resynced {resync.hash} ({resync.resyncs} resyncs, first compare: {resync.firstCompare}); no resync {plain.hash}; self {self.hash}; last state skipped {skipped.hash}";
            Console.WriteLine("     " + got);
            if (resync.resyncs != 2 || !resync.firstCompare.Contains("differ")) return "the fixture's states are not both read, or show no drift: " + got;
            if (plain.hash == want) return "the fixture shows no drift (the replay alone ends where he ended): " + got;
            if (skipped.hash == want) return "a skipped state goes unseen: " + got;
            if (self.hash != plain.hash) return "a load of its own state adds a gap: " + got;
            return resync.hash == want ? null : "the resynced replay does not end where he ended: " + got;
        }

        /// <summary>Replay.Run on a log with REPLAY_RESYNC set, quietly: its end hash, how many times it went on from a state, its first compare line.</summary>
        static (string hash, int resyncs, string firstCompare) ReplayOut(string content, string log, string resync)
        {
            var keep = new Dictionary<string, string?> { ["REPLAY_RESYNC"] = resync, ["REPLAY_CONTENT"] = "live" };
            foreach (var k in keep.Keys.ToList()) { var old = Environment.GetEnvironmentVariable(k); Environment.SetEnvironmentVariable(k, keep[k]); keep[k] = old; }
            var outBefore = Console.Out; var text = new StringWriter();
            try { Console.SetOut(text); Replay.Run(content, log); }
            finally { Console.SetOut(outBefore); foreach (var (k, v) in keep) Environment.SetEnvironmentVariable(k, v); }
            var lines = text.ToString().Split('\n');
            string hash = lines.LastOrDefault(l => l.StartsWith("hash "))?.Split(' ')[1] ?? "none";
            return (hash, lines.Count(l => l.StartsWith("RESYNC ")), lines.FirstOrDefault(l => l.StartsWith("COMPARE "))?.Trim() ?? "no compare");
        }

        /// <summary>
        /// HT_REPLAY_FIXTURE_WRITE=1: the abbey with today's content (frozen into the fixture), three lumber camps ordered and logged, wood
        /// given without a log line before each state (his drift), the whole state saved at ticks FirstState and LastState, one last order at LastState.
        /// </summary>
        static void WriteReplayFixture(string dir, string liveContent)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            string content = Path.Combine(dir, "content");
            Directory.CreateDirectory(Path.Combine(content, "maps"));
            foreach (var f in Directory.GetFiles(liveContent, "*.json")) File.Copy(f, Path.Combine(content, Path.GetFileName(f)));
            File.Copy(Path.Combine(liveContent, "maps", "abbey.json"), Path.Combine(content, "maps", "abbey.json"));
            File.WriteAllText(Path.Combine(content, "FROZEN_FROM"), "the content the replay fixture was played on (BotTests.Replay.cs); written again with HT_REPLAY_FIXTURE_WRITE=1\n");

            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Sim.Create(map, ContentSet.FromDirectory(content), 1, new SimOptions { CrowdSpacingScale = 1f });
            var lines = new List<string> { CommandLog.Header(1, "abbey.json", map.MaxRing) };
            var fire = sim.State.Hearthfire.Pos;
            // a lumber camp on the nearest spot to the fire the rules take, a second further out, and one free order at the last state
            Command? Find(string kind, float from)
            {
                var why = new Dictionary<string, int>();
                foreach (var p in Enumerable.Range(-30, 61).SelectMany(x => Enumerable.Range(-30, 61).Select(y => new Vec2(fire.x + x, fire.y + y))).Where(p => Vec2.Dist(p, fire) >= from).OrderBy(p => Vec2.Dist(p, fire)))
                {
                    var c = new PlaceBuilding(kind, p, 0);
                    var ok = sim.Check(c); if (ok.Ok || ok.Reason == Reasons.WalkToBuild) return c;   // the hero walks there and builds, as in his game
                    why[ok.Reason ?? "?"] = why.GetValueOrDefault(ok.Reason ?? "?") + 1;
                }
                throw new InvalidOperationException($"no spot for {kind}: " + string.Join(", ", why.Select(kv => kv.Key + " " + kv.Value)));
            }
            void Order(Command? c)
            {
                var r = c == null ? null : sim.Apply(c);
                if (r == null || (!r.Ok && r.Reason != Reasons.WalkToBuild)) throw new InvalidOperationException($"the fixture's order was refused ({r?.Reason ?? "no spot"}): {c}");
                lines.Add(CommandLog.Line(sim.TickCount, c));
            }
            void Until(int tick) { while (sim.TickCount < tick) sim.Tick(); }
            void Drift() { if (!sim.Apply(new DebugGive("wood", 7)).Ok) throw new InvalidOperationException("no drift"); }   // never logged
            Until(20); Order(Find("lumber_camp", 6));
            Until(100); Drift();
            Until(FirstState); File.WriteAllBytes(Path.Combine(dir, $"run.{FirstState}.state"), sim.SaveState());
            Until(300); Drift(); Order(Find("lumber_camp", 9));
            Until(LastState); File.WriteAllBytes(Path.Combine(dir, $"run.{LastState}.state"), sim.SaveState());
            Order(new DebugGive("stone", 1));   // the pile is spent by now: a free order, logged
            File.WriteAllLines(Path.Combine(dir, "run.jsonl"), lines);
            Console.WriteLine($"     replay fixture written in {dir}");
        }
    }
}
