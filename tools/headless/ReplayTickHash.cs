#nullable enable
using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 24 Nov (the web proof: the browser's replay of a record parted from the Mac's): headless -- replay &lt;record folder or its log.txt&gt;
    /// --tickhash &lt;from&gt;-&lt;to&gt; [--nights N] [--hero-extra] plays a record the way Tournament.Play wrote it (the same SimOptions: ExtraNights,
    /// crowd spacing 1, ring, tutorial and rules from the header; each command applied before the tick it was given at) and prints, for every
    /// tick from from to to, "tick N &lt;16 hex hash&gt; &lt;phase&gt;", and under the first, the last and every 100th "  parts &lt;Sim.HashReport()&gt;".
    /// The last line says where the game ended and its hash, to hold against the record's index.json.
    /// --nights: the tournament's --nights when it played past the calendar (ExtraNights; none: the calendar's own).
    /// --hero-extra: the bot's file said "hero": "extra" (SimOptions.HeroDoesNotAttack).
    /// </summary>
    static class ReplayTickHash
    {
        public static int Run(string content, string[] args)
        {
            string where = args[1];
            string logPath = Directory.Exists(where) ? Path.Combine(where, "log.txt") : where;
            string span = Arg(args, "--tickhash") ?? throw new ArgumentException("--tickhash <from>-<to>");
            var ends = span.Split('-');
            int from = int.Parse(ends[0]), to = ends.Length > 1 ? int.Parse(ends[1]) : from;
            var log = CommandLog.Read(File.ReadAllLines(logPath));
            foreach (var p in log.Problems) Console.WriteLine("UNREAD " + p);
            string mapPath = Path.IsPathRooted(log.Map) || File.Exists(log.Map) ? log.Map : Path.Combine(content, "maps", Path.GetFileName(log.Map));
            var map = MapData.FromFile(mapPath);
            var set = ContentSet.FromDirectory(content);
            // As Tournament.Play: the extra nights past the calendar, crowd spacing 1 (as the app plays), the header's ring and start
            int nights = Arg(args, "--nights") is string n ? int.Parse(n) : 0;
            int extra = nights > 0 ? Math.Max(0, nights - Hollowtide.Game.Sim.Create(map, set, log.Seed).Content.Calendar.TotalNights) : 0;
            var options = new SimOptions { ExtraNights = extra, CrowdSpacingScale = 1f, MaxRing = log.Ring, Tutorial = log.Tutorial, GuidedGame = log.GuidedGame, GuidedId = log.GuidedId };
            if (Array.IndexOf(args, "--hero-extra") >= 0) options.HeroDoesNotAttack = true;
            if (Array.IndexOf(args, "--web") >= 0) options.Profile = "web";   // limits.json's "web" block, as the browser build plays (RealSim)
            var sim = Hollowtide.Game.Sim.Create(map, set, log.Seed, options);
            sim.World.LegacyBeltJoins = log.LegacyBelts;
            log.RulesOn(sim);
            Console.WriteLine($"# {log.Map} seed {log.Seed} ring {log.Ring} rules {log.Rules} (this build plays {World.RulesNow}), {log.Commands.Count} commands, extra nights {extra}, ticks {from}-{to}");
            int next = 0, refused = 0;
            const int maxTicks = 20 * 60 * 90;   // Tournament.Play's cap
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks && sim.TickCount < to)
            {
                while (next < log.Commands.Count && log.Commands[next].tick <= sim.TickCount)
                {
                    if (!sim.Apply(log.Commands[next].cmd).Ok) refused++;
                    next++;
                }
                sim.Tick();
                int t = sim.TickCount;
                if (t < from) continue;
                Console.WriteLine($"tick {t} {sim.Hash():x16} {sim.State.Clock.Phase}");
                if (t == from || t == to || t % 100 == 0 || sim.Outcome != Outcome.Running) Console.WriteLine("  parts " + sim.HashReport());
            }
            Console.WriteLine($"# ended at tick {sim.TickCount}, {sim.Outcome}, hash {sim.Hash():x16}, {next} of {log.Commands.Count} commands given, {refused} refused");
            return 0;
        }

        static string? Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
