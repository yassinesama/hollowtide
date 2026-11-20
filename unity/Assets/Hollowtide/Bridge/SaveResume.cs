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
        // 13 Nov night (his night 7 save in the quick build: the state was refused after PlaceBelt gained two fields, the whole run
        // replayed and he could not stop it): the load in numbers for ui's panel, why a full replay, and a cancel.
        public static volatile int TickReached, TickTarget;
        public static string WhyReplay;         // the state's refusal in its own words, null when the state loaded or none was kept
        public static volatile bool Cancelled;  // the last Continue was stopped by the player: back to the menu, the save untouched
        static volatile bool cancel;
        // How the finished replay differs from the save, in the player's words; null when it is the same game (tick and hash).
        public static string Mismatch;
        public static void Cancel() { if (Busy) cancel = true; }

        static string stateOnly;   // set: a save of another version, which loads by its state only (why it is another version)

        /// <summary>For the checks (resumecheck, slotcheck): Continue as the menu starts it, then waited for, at most 120 s. The milliseconds it took.</summary>
        public static long BeginAndWait(SaveSlot.Found save, IReadOnlyDictionary<string, string> content)
        {
            Begin(save, content, false);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (Busy && clock.Elapsed.TotalSeconds < 120) Thread.Sleep(20);
            return clock.ElapsedMilliseconds;
        }

        public static void Begin(SaveSlot.Found save, IReadOnlyDictionary<string, string> content, bool web)
        {
            if (Busy || save == null) return;
            Error = null; Way = null; WhyReplay = null; Mismatch = null; Cancelled = false; cancel = false; TickReached = 0; TickTarget = 0;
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
                stateOnly = save.Other;
                building = null;
                progress = 0f;
            }
            catch (Exception e) { Fail(e); return; }
            sliced = web;
            if (!web)
            {
                thread = new Thread(() => { try { Start(); } catch (Exception e) { Fail(e); return; } Pump(double.MaxValue); }) { IsBackground = true, Name = "Hollowtide resume" };
                thread.Start();
            }
        }

        // 19 Nov (design: the menu must know before any press whether the save can load): the same refusal Continue would meet, tried
        // once on a thread at menu time with the save's own state: null when it loads (or when a replay may stand in, a save of this
        // version), else the plain reason. Nothing is written or deleted.
        public static int ProbeSimsBuilt;
        public static string ProbeWhyNot(SaveSlot.Found save, IReadOnlyDictionary<string, string> content)
        {
            try
            {
                var files = new Dictionary<string, string>();
                foreach (var name in ContentSet.FileNames) if (content.TryGetValue(name, out var t)) files[name] = t;
                if (!content.TryGetValue(save.MapName, out var mapText)) return "its map is not in this version";
                var l = CommandLog.Read(save.Text.Split('\n'));
                if (l.Problems.Count > 0) return "it cannot be read";
                var opts = new SimOptions { MaxRing = l.Ring, Profile = "desktop", Tutorial = l.Tutorial, CrowdSpacingScale = RealSim.CrowdSpacing };
                var st = SaveSlot.ReadState();
                if (save.Other == null) return null;   // this version: a replay can always stand in
                if (st == null || st.Seed != l.Seed) return "made by an older version, and it has no saved state this one can read";
                var map = MapData.FromJson(mapText, save.MapName); var set = ContentSet.FromJson(files);
                // 19 Nov (sim 567e43c4): an old save is told from its header and the content alone, before any world is built (the 12:04
                // freeze came while this probe built a whole second sim only to read "the content has changed").
                var refusal = G.Sim.StateRefusal(map, set, st.Bytes, opts);
                if (refusal != null) { UnityEngine.Debug.Log("save: probe says it cannot load: " + refusal + " (no sim built)"); return "made by an older version"; }
                System.Threading.Interlocked.Increment(ref ProbeSimsBuilt);   // checks: an old save never gets here
                G.Sim.ResumeState(map, set, st.Bytes, opts);
                return null;
            }
            catch (Exception e) { UnityEngine.Debug.Log("save: probe says it cannot load: " + e.Message); return "made by an older version"; }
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
                catch (Exception e) { UnityEngine.Debug.Log("save: state refused, playing the whole run again: " + e.Message); building = null; WhyReplay = e.Message; }
            }
            // A save of another version resumes by its state or not at all: a replay on another sim is not his game.
            if (building == null && stateOnly != null)
                throw new ContentException($"your save is from another version ({stateOnly}) and its saved state did not load here{(WhyReplay != null ? ": " + WhyReplay : "")}");
            if (building == null)
            {
                building = G.Sim.Create(mapData, contentSet, log.Seed, options);
                next = 0;
                Way = "replay";
            }
            if (Way == "replay" && WhyReplay == null) WhyReplay = "no saved state for this game";
            startTick = building.TickCount;
            TickReached = startTick; TickTarget = log.EndTick;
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
                    if (cancel)
                    {
                        // Stopped by the player: nothing kept, nothing written (the slot is only ever written by a running game).
                        UnityEngine.Debug.Log($"save: load cancelled at tick {sim.TickCount} of {log.EndTick}, the save is kept as it was");
                        Cancelled = true; cancel = false; Error = null;
                        building = null; progress = -1f; thread = null;
                        return;
                    }
                    if (sim.Outcome != Outcome.Running) break;
                    if (next < cmds.Count)
                    {
                        var (tick, cmd) = cmds[next];
                        if (sim.TickCount < tick) sim.Tick();
                        else { sim.Apply(cmd); next++; }
                    }
                    else if (sim.TickCount < log.EndTick) sim.Tick();
                    else break;
                    if ((sim.TickCount & 63) == 0) { TickReached = sim.TickCount; progress = Math.Min(0.99f, (sim.TickCount - startTick) / span); night = sim.State.Clock.Day; }
                }
                TickReached = sim.TickCount;
                SaveSlot.ResumeDiffers = log.Hash != null && log.Hash != sim.Hash().ToString("x16");
                // Not his game when the replay ends elsewhere than the save: said to the player, and the slot is not written over
                // by it (RealSim: savesRun off), so his real save stays for a build that plays it exactly.
                if (sim.TickCount != log.EndTick) { Mismatch = $"This replay stopped at tick {sim.TickCount}, your save was at tick {log.EndTick}: it is not exactly your game. Your save is kept as it was."; SaveSlot.ResumeDiffers = true; }
                else if (SaveSlot.ResumeDiffers) Mismatch = "This build replays your game a little differently: what you see is not exactly your game. Your save is kept as it was.";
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
