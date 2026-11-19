using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 18 Nov (content tuning the waves against Yassine's own base): plays nights from one of his saved states, with nobody at the controls.
    ///   night-from-state STATE [--nights N] [--content DIR] [--saved-content DIR]
    /// STATE is a .state file beside a run in ~/Library/Logs/hollowtide/runs (the game saves one at each dawn and dusk); the map comes from
    /// the state. The content directory (default the repo's content) must have the same rows as the state's build (numbers may change: wave
    /// counts, hp, damage); a row added or removed is refused. Prints one line per night: held or lost, its seconds, the fire's health,
    /// enemies killed, walls, towers and buildings lost. 19 Nov: --saved-content DIR is the content the state was saved on (git archive of the
    /// header's content commit); then today's content may also have gained rows at the end of its tables (new enemy kinds): a row moved refuses.
    /// </summary>
    public static class NightFromState
    {
        public static int Run(string content, string[] args)
        {
            string statePath = args.Length > 1 ? args[1] : throw new ArgumentException("night-from-state STATE [--nights N] [--content DIR] [--saved-content DIR]");
            int nights = 1;
            string saved = null;
            for (int i = 0; i + 1 < args.Length; i++) { if (args[i] == "--nights") nights = int.Parse(args[i + 1]); if (args[i] == "--saved-content") saved = args[i + 1]; }
            var bytes = File.ReadAllBytes(statePath);
            var head = Snapshot.ReadHeader(bytes);
            var map = MapData.FromFile(Path.Combine(content, "maps", head.Map.EndsWith(".json") ? head.Map : head.Map + ".json"));
            Hollowtide.Game.Sim sim;
            try { sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), bytes, new SimOptions { CrowdSpacingScale = 1f, SavedContent = saved != null ? ContentSet.FromDirectory(saved) : null, SavedMap = saved != null ? MapData.FromFile(Path.Combine(saved, "maps", head.Map.EndsWith(".json") ? head.Map : head.Map + ".json")) : null }); }
            catch (SnapshotRefused e) { Console.WriteLine("state refused: " + e.Message); return 2; }
            var st = sim.State;
            var w = sim.World;
            Console.WriteLine($"{Path.GetFileName(statePath)}: tick {sim.TickCount}, day {st.Clock.Day}, {st.Clock.Phase}, nights survived {st.NightsSurvived}, map {head.Map}");
            int target = st.NightsSurvived + nights;
            int nightStart = -1, killed = w.Stats.EnemiesKilled, walls = w.Stats.WallsLost, towers = w.Stats.TowersLost, buildings = w.Stats.BuildingsLost;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (st.Outcome == Outcome.Running && st.NightsSurvived < target)
            {
                int was = sim.TickCount, survived = st.NightsSurvived;
                bool wasNight = st.Clock.Phase == Phase.Night;
                sim.Tick();
                if (!wasNight && st.Clock.Phase == Phase.Night) nightStart = sim.TickCount;
                bool stalled = sim.TickCount == was;   // night trials: a lost night waits for the player
                if (st.NightsSurvived > survived || stalled || st.Outcome != Outcome.Running)
                {
                    float secs = nightStart >= 0 ? (sim.TickCount - nightStart) / (float)SimTime.TicksPerSecond : 0f;
                    string how = st.NightsSurvived > survived ? "held" : "LOST";
                    Console.WriteLine($"night {st.Clock.Day - (how == "held" ? 1 : 0)}: {how} after {secs:0} s, fire {w.Goal.Hp:0}/{w.Goal.MaxHp:0}, killed {w.Stats.EnemiesKilled - killed}, walls lost {w.Stats.WallsLost - walls}, towers lost {w.Stats.TowersLost - towers}, buildings lost {w.Stats.BuildingsLost - buildings}");
                    killed = w.Stats.EnemiesKilled; walls = w.Stats.WallsLost; towers = w.Stats.TowersLost; buildings = w.Stats.BuildingsLost; nightStart = -1;
                    if (stalled || how == "LOST") break;
                }
                if (clock.Elapsed.TotalMinutes > 15) { Console.WriteLine("stopped after 15 minutes of running"); break; }
            }
            return 0;
        }
    }
}
