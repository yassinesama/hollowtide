using System;
using System.Collections.Generic;
using System.Threading;
using Hollowtide.Game;
using G = Hollowtide.Game;

namespace Hollowtide.Bridge
{
    // Continue from the start menu (design, 11 Nov "Start menu, save and resume, a fast start"). First the game state the
    // run last wrote at dawn, on Back to menu or on quit (sim f7ec370 ResumeState, well under a second), then only the
    // commands of the log made after it. When this build refuses the state (an older build, other content) or there is
    // none, the whole run plays again from tick 0 (33,657 ticks took about three minutes on 11 Nov). Either way it runs on
    // its own thread on the Mac (in slices each frame on the web, which has no threads) while the menu shows Progress;
    // RealSim.Create takes the finished sim.
    public static class SaveResume
    {
        static readonly object gate = new object();
        static G.Sim building, ready;
        static string readyMap, buildingMap;
        static CommandLog.Log log;
        static MapData mapData;
        static ContentSet contentSet;
        static SimOptions options;
        static SaveSlot.State state;
        static int next, startTick;
        static Thread thread;
        static bool sliced;
        static volatile float progress = -1f;
        static volatile int night;

        // 0 to 1 while a save is being resumed, -1 when idle.
        public static float Progress => progress;
        // The night the resume has reached so far.
        public static int Night => night;
        public static bool Busy => progress >= 0f;
        public static bool Ready { get { lock (gate) return ready != null; } }
        // The resumed run's seed (the save's), for the next saves.
        public static ulong Seed { get; private set; }
        // Why the last Continue failed (the save is then dropped and a new game starts), null when it did not.
        public static string Error;
        // How the last Continue got there: "state" (instant) or "replay" (the whole log).
        public static string Way;

        public static void Begin(SaveSlot.Found save, IReadOnlyDictionary<string, string> content, bool web)
        {
            if (Busy || save == null) return;
            Error = null; Way = null;
            try
            {
                var files = new Dictionary<string, string>();
                foreach (var name in ContentSet.FileNames) if (content.TryGetValue(name, out var t)) files[name] = t;
                if (!content.TryGetValue(save.MapName, out var mapText)) throw new ContentException("map not found in content: " + save.MapName);
                log = CommandLog.Read(save.Text.Split('\n'));
                if (log.Problems.Count > 0) throw new ContentException("the save cannot be read: " + log.Problems[0]);
                options = new SimOptions { MaxRing = log.Ring, Profile = web ? "web" : "desktop", Tutorial = log.Tutorial, CrowdSpacingScale = RealSim.CrowdSpacing };
                mapData = MapData.FromJson(mapText, save.MapName);
                contentSet = ContentSet.FromJson(files);
                state = web ? null : SaveSlot.ReadState();
                Seed = log.Seed;
                buildingMap = save.MapName;
                building = null;
                progress = 0f;
            }
            catch (Exception e) { Fail(e); return; }
            sliced = web;
            if (!web)
            {
                thread = new Thread(() => { Start(); Pump(double.MaxValue); }) { IsBackground = true, Name = "Hollowtide resume" };
                thread.Start();
            }
        }

        // The state when this build takes it and it belongs to this log, else a fresh game from tick 0.
        static void Start()
        {
            if (building != null) return;
            if (state != null && state.Seed == log.Seed && state.Commands >= 0 && state.Commands <= log.Commands.Count && state.Tick <= log.EndTick)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    building = G.Sim.ResumeState(mapData, contentSet, state.Bytes, options);
                    next = state.Commands;
                    Way = "state";
                    UnityEngine.Debug.Log($"save: state loaded at tick {building.TickCount} in {clock.ElapsedMilliseconds} ms, {log.Commands.Count - next} commands and {log.EndTick - building.TickCount} ticks to play after it");
                }
                catch (Exception e) { UnityEngine.Debug.Log("save: state refused, playing the whole run again: " + e.Message); building = null; }
            }
            if (building == null)
            {
                building = G.Sim.Create(mapData, contentSet, log.Seed, options);
                next = 0;
                Way = "replay";
            }
            startTick = building.TickCount;
            state = null;
        }

        // The web's way: called every frame, replays for about budget seconds.
        public static void Slice(double budget = 0.012)
        {
            if (!sliced || !Busy) return;
            try { Start(); } catch (Exception e) { Fail(e); return; }
            Pump(budget);
        }

        static void Pump(double budget)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var sim = building;
                var cmds = log.Commands;
                float span = Math.Max(1, log.EndTick - startTick);
                while (true)
                {
                    if (clock.Elapsed.TotalSeconds > budget) return;
                    if (sim.Outcome != Outcome.Running) break;
                    if (next < cmds.Count)
                    {
                        var (tick, cmd) = cmds[next];
                        if (sim.TickCount < tick) sim.Tick();
                        else { sim.Apply(cmd); next++; }
                    }
                    else if (sim.TickCount < log.EndTick) sim.Tick();
                    else break;
                    if ((sim.TickCount & 63) == 0) { progress = Math.Min(0.99f, (sim.TickCount - startTick) / span); night = sim.State.Clock.Day; }
                }
                SaveSlot.ResumeDiffers = log.Hash != null && log.Hash != sim.Hash().ToString("x16");
                if (sim.Outcome != Outcome.Running) throw new ContentException("the saved run had already ended");
                lock (gate) { ready = sim; readyMap = buildingMap; }
                building = null;
                progress = -1f;
                thread = null;
            }
            catch (Exception e) { Fail(e); }
        }

        static void Fail(Exception e)
        {
            Error = e.Message;
            UnityEngine.Debug.Log("save: not resumed, starting new: " + e.Message);
            building = null;
            state = null;
            progress = -1f;
            thread = null;
        }

        // The finished sim, once, for the run on that map; null when none is waiting.
        public static G.Sim Take(string map)
        {
            lock (gate)
            {
                if (ready == null || readyMap != map) return null;
                var s = ready;
                ready = null;
                return s;
            }
        }
    }
}
