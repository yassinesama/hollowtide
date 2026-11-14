using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// headless -- sieve [folder]: collects the bugs from Yassine's games. Replays every run log (by default his folder), skipping those
    /// from before the current format and saying which; groups the refused commands by reason and by spot, and lists the belts whose
    /// items stopped with nothing taking them; then prints the most common findings, each with one log and tick to look at.
    /// </summary>
    static class Sieve
    {
        sealed class Finding { public string What; public int Count; public string Log; public int Tick; }

        const int Shown = 20;
        static readonly Dictionary<string, Finding> findings = new Dictionary<string, Finding>();

        static void Note(string what, string log, int tick)
        {
            if (!findings.TryGetValue(what, out var f)) findings[what] = f = new Finding { What = what, Log = log, Tick = tick };
            f.Count++;
        }

        static string TooOld(string[] lines, CommandLog.Log log)
        {
            if (log.Problems.Count > 0) return log.Problems[0];
            foreach (var l in lines) if (l.Contains("\"Material\"")) return "written before the core levels";
            return null;
        }

        public static int Run(string content, string folder)
        {
            folder = folder ?? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Library", "Logs", "hollowtide", "runs");
            var set = ContentSet.FromDirectory(content);
            int played = 0, endedEarly = 0;
            var skipped = new List<string>();
            foreach (var file in Directory.GetFiles(folder, "*.jsonl").OrderBy(f => f, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(file);
                var lines = File.ReadAllLines(file);
                var log = CommandLog.Read(lines);
                string old = TooOld(lines, log);
                if (old != null) { skipped.Add($"{name}: {old}"); continue; }
                if (log.Commands.Count == 0) continue;
                try
                {
                    string mapPath = Path.Combine(content, "maps", Path.GetFileName(log.Map));
                    var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(mapPath), set, log.Seed, new SimOptions { MaxRing = log.Ring, Tutorial = log.Tutorial, GuidedGame = log.GuidedGame, GuidedId = log.GuidedId });
                    log.RulesOn(sim);
                    foreach (var (tick, cmd) in log.Commands)
                    {
                        while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                        if (sim.Outcome != Outcome.Running) { endedEarly++; break; }   // the run ended sooner than it did for him: the content moved, the rest is noise
                        var r = sim.Apply(cmd);
                        if (r.Ok) continue;
                        Note($"refused {r.Reason} ({cmd.GetType().Name})", name, tick);
                        if (Spot(cmd) is Vec2 at) Note($"refused {r.Reason} at {sim.SnapTile(at)}", name, tick);
                    }
                    for (int i = 0; i < 20 * 20 && sim.Outcome == Outcome.Running; i++) sim.Tick();
                    var belts = sim.State.Belts;
                    for (int s = 0; s < belts.High; s++)
                    {
                        if (!belts.IsAlive(s)) continue;
                        var b = belts.Items[s];
                        if (b.NextType == BeltNext.None && b.Stopped && b.ItemCount > 0) Note($"items stopped where a belt ends at {b.Pos}, nothing takes them", name, sim.TickCount);
                    }
                    played++;
                }
                catch (Exception e) { skipped.Add($"{name}: {e.Message}"); }
            }
            Console.WriteLine($"sieve: {played} games replayed, {endedEarly} of them ended before their log did, {skipped.Count} skipped, from {folder}");
            foreach (var s in skipped) Console.WriteLine("  skipped " + s);
            Console.WriteLine($"the {Shown} most common findings:");
            foreach (var f in findings.Values.OrderByDescending(f => f.Count).ThenBy(f => f.What, StringComparer.Ordinal).Take(Shown))
                Console.WriteLine($"  {f.Count,3} x {f.What}, for example {f.Log} at tick {f.Tick}");
            return 0;
        }

        static Vec2? Spot(Command c) => c switch
        {
            PlaceBuilding b => b.Pos,
            PlaceSplitter s => s.Pos,
            PlaceBelt b when b.Points != null && b.Points.Count > 0 => b.Points[0],
            PlaceBeltPiece p => p.Pos,
            PlaceWall w => w.From,
            _ => null,
        };
    }
}
