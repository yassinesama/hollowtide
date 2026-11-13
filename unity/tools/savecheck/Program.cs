// Save check (13 Nov): every exit of the app logged "save: state not written: Object reference not set to an instance of an
// object." (Player-prev.log 17:01, exit from the start menu with no game started). The run behind the start menu is the
// mountain-hold map, seed 1, made the way RealSim.Create makes it (MaxRing 0, desktop) and held at speed 0. This makes that run
// headless and calls SaveState on it in the same states the app can quit in: never ticked, paused for a while, playing a while.
// Each case prints ok with the size and a reload check (ResumeState gives the same tick and hash), or the full exception with
// its stack, so the throwing line is named.
// Usage: dotnet run --project unity/tools/savecheck [map key, default maps/mountain-hold] [seed, default 1]
using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

static class Program
{
    static int Main(string[] args)
    {
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
        if (!Directory.Exists(Path.Combine(repo, "content"))) repo = Directory.GetCurrentDirectory();
        string mapKey = args.Length > 0 ? args[0] : "maps/mountain-hold";
        ulong seed = args.Length > 1 ? ulong.Parse(args[1]) : 1;
        string content = Path.Combine(repo, "content");
        var files = new Dictionary<string, string>();
        foreach (var name in ContentSet.FileNames)
        {
            var f = Path.Combine(content, name + ".json");
            if (File.Exists(f)) files[name] = File.ReadAllText(f);
        }
        var mapText = File.ReadAllText(Path.Combine(content, mapKey + ".json"));
        SimOptions Options() => new SimOptions { MaxRing = 0, Profile = "desktop", Tutorial = false, GuidedId = null, CrowdSpacingScale = 1f };

        int bad = 0;
        void Case(string name, Action<Sim> before)
        {
            var sim = Sim.Create(MapData.FromJson(mapText, mapKey), ContentSet.FromJson(files), seed, Options());
            try
            {
                before(sim);
                var bytes = sim.SaveState();
                var back = Sim.ResumeState(MapData.FromJson(mapText, mapKey), ContentSet.FromJson(files), bytes, Options());
                bool same = back.TickCount == sim.TickCount && back.Hash() == sim.Hash();
                if (!same) bad++;
                Console.WriteLine($"savecheck {name}: {(same ? "ok" : "FAIL")} tick {sim.TickCount}, {bytes.Length / 1024} KB, reload {(same ? "same" : "differs")}");
            }
            catch (Exception e)
            {
                bad++;
                Console.WriteLine($"savecheck {name}: FAIL {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            }
        }

        Case("never ticked", sim => { });
        Case("menu stand-in (speed 0, 200 ticks)", sim => { sim.Apply(new SetSpeed(0)); for (int i = 0; i < 200; i++) sim.Tick(); });
        Case("one tick", sim => sim.Tick());
        Case("playing 1200 ticks", sim => { for (int i = 0; i < 1200; i++) sim.Tick(); });
        Console.WriteLine($"savecheck: {(bad == 0 ? "all ok" : bad + " failed")}");
        return bad == 0 ? 0 : 1;
    }
}
