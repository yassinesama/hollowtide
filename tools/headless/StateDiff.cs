using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 13 Nov (world: the app and headless part before tick 600): headless -- state-diff <state file> <map> <seed> [content dir]: loads a state the
    /// app wrote (ResumeState) and builds a fresh game here with the app's options at the same tick, then prints the lines of HashReport that differ.
    /// </summary>
    static class StateDiff
    {
        public static int Run(string content, string stateFile, string mapName, ulong seed)
        {
            var map = MapData.FromFile(Path.Combine(content, "maps", mapName + ".json"));
            var set = ContentSet.FromDirectory(content);
            var probe = Hollowtide.Game.Sim.Create(map, set, seed);
            var options = new SimOptions { MaxRing = 3, Profile = "desktop", CrowdSpacingScale = 1f, ExtraNights = Math.Max(0, 12 - probe.Content.Calendar.TotalNights) };
            var app = Hollowtide.Game.Sim.ResumeState(map, set, File.ReadAllBytes(stateFile), options);
            var here = Hollowtide.Game.Sim.Create(map, set, seed, new SimOptions { MaxRing = 3, Profile = "desktop", CrowdSpacingScale = 1f, ExtraNights = options.ExtraNights });
            while (here.TickCount < app.TickCount) here.Tick();
            Console.WriteLine($"app state at tick {app.TickCount} hash {app.Hash():x16}; headless at tick {here.TickCount} hash {here.Hash():x16}");
            var a = app.HashReport().Split('\n');
            var b = here.HashReport().Split('\n');
            int shown = 0;
            for (int i = 0; i < Math.Max(a.Length, b.Length) && shown < 40; i++)
            {
                string la = i < a.Length ? a[i] : "(none)", lb = i < b.Length ? b[i] : "(none)";
                if (la == lb) continue;
                Console.WriteLine($"  app:      {la}");
                Console.WriteLine($"  headless: {lb}");
                shown++;
            }
            if (shown == 0) Console.WriteLine("  every line of the hash report matches");
            return 0;
        }
    }
}
