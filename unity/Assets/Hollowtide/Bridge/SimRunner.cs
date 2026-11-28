using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Hollowtide.UI;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hollowtide.Bridge
{
    // Runs the sim at 20 ticks a second and gives the screen what it needs.
    //
    // Two ways to run, picked at start (the "profile"):
    // - Threaded (desktop): the sim ticks on its own thread. After each tick it fills a spare snapshot
    //   and publishes it. The screen reads the last two published snapshots and blends between them.
    // - Main thread (web, where there are no threads): Update() ticks the sim, at most a few ticks per
    //   frame, then publishes the same way. Same code, same snapshots.
    //
    // Commands from the UI go into a queue and are applied at the start of the next tick, in the order
    // they came, so a list of commands with tick numbers is a replay. Results come back to the main
    // thread through the callback given to Send.
    public sealed class SimRunner : MonoBehaviour, ISender
    {
        public static SimRunner Instance { get; private set; }

        // The frames per second the settings ask for; World's FrameCap applies it.
        public static int FrameCapFps = 60;

        [Tooltip("Run the sim on its own thread. Ignored on the web, where there are no threads.")]
        public bool Threaded = true;
        public ulong Seed = 1;
        public string MapName = GameMaps.Play;

        public ISimSource Sim { get; private set; }
        public Caps Caps { get; private set; }
        public bool IsThreaded { get; private set; }
        public MapView Map => Sim?.Map;

        // Timing, for the debug line and the benchmark.
        public float LastTickMs { get; private set; }
        public float AvgTickMs { get; private set; }
        // The snapshot fill after each tick, on the same thread (13 Nov: what a frame costs around the tick at 3 times speed).
        public float AvgFillMs { get; private set; }
        public int TicksDone => ticksDone;

        // Four snapshot buffers: the screen holds two (previous and current), one may be the newest
        // published pair member, and the sim writes into whichever is left. Four always leaves one free.
        RenderSnapshot[] buffers;
        int pubPrev = 0, pubCur = 1;      // the last two published, guarded by gate
        int readPrev = 0, readCur = 1;    // what the screen holds this frame
        double pubTime;                   // when pubCur was published, in seconds
        readonly object gate = new object();

        readonly Queue<(object cmd, Action<UiResult> done)> commands = new Queue<(object, Action<UiResult>)>();
        readonly Queue<(Action<UiResult> done, UiResult answer)> results = new Queue<(Action<UiResult>, UiResult)>();
        readonly List<WorldEvent> tickEvents = new List<WorldEvent>(1024);
        readonly List<WorldEvent> pendingEvents = new List<WorldEvent>(4096);
        readonly List<WorldEvent> frameEvents = new List<WorldEvent>(4096);

        Thread thread;
        volatile bool running;
        int ticksDone;
        float speed = 1f;
        double accumulator;
        readonly Stopwatch clock = Stopwatch.StartNew();

        // The previous and current snapshot for this frame, and how far between them we are (0 to 1).
        public RenderSnapshot Prev => buffers[readPrev];
        public RenderSnapshot Cur => buffers[readCur];
        public float Alpha { get; private set; }
        // Events since the last frame, for sound and effects.
        public List<WorldEvent> Events => frameEvents;

        public event Action Started;

        // 17 Nov, the catch-all (design log "no silent freeze"; his abbey game froze on a command that threw): a command or a tick
        // that throws is reported here and the game goes on. Three tick throws in a row stop the sim (GoesOn false) until
        // RestoreLastDusk or a restart. Last and Faulted are on the main thread; the bridge copies Last into UiState.fault each frame.
        public sealed class Fault { public string What; public bool GoesOn, Reported; public int Tick; public float At; }
        public static Fault Last { get; private set; }
        public static event Action<Fault> Faulted;
        public static int FaultCount { get; private set; }
        // Test switches for the smoke (barshots): the next command, or the next tick, fails on purpose. The report then has no stack
        // and goes to no inbox, so the smoke's log check stays clean.
        public static volatile bool FailNextCommand, FailNextTick;
        public static volatile int FailTicks;   // this many ticks in a row fail (3 stops the game)
        readonly Queue<Fault> faults = new Queue<Fault>();
        int tickFailsInRow;
        readonly List<(object cmd, Action<UiResult> done)> applying = new List<(object, Action<UiResult>)>();
        volatile bool stopped;
        public bool Stopped => stopped;
        public static void ClearFault() => Last = null;

        void Report(string what, Exception e, bool goesOn, bool test)
        {
            string detail = e == null ? "" : test ? e.Message : e.ToString();
            bool reported = false;
            if (!test)
            {
                ErrorInbox.Finding("fault", what + (detail.Length > 0 ? ": " + detail : ""));
                reported = true;
                Debug.LogWarning($"sim fault: {what} at tick {ticksDone}; the game {(goesOn ? "goes on" : "has stopped")}: {detail}");
            }
            else Debug.Log($"sim fault (test, on purpose): {what} at tick {ticksDone}; the game {(goesOn ? "goes on" : "has stopped")}");
            lock (faults) faults.Enqueue(new Fault { What = what, GoesOn = goesOn, Reported = reported, Tick = ticksDone });
        }

        // After a stop: tick again (RestoreLastDusk has put the sim back at a dusk).
        public void Resume()
        {
            tickFailsInRow = 0;
            if (!stopped) return;
            stopped = false;
            if (IsThreaded && (thread == null || !thread.IsAlive))
            {
                stepAt = Now; stallLogged = false;
                running = true;
                thread = new Thread(ThreadLoop) { IsBackground = true, Name = "Hollowtide sim" };
                thread.Start();
            }
        }
        // Goes up by one for every new run (Restart), so the World knows to rebuild its models.
        public int RunNumber { get; private set; }
        Func<ISimSource> make;

        // Starts a run. The default source is the stub sim until the real one is wired.
        public void Begin(ISimSource source = null) => Begin(source == null ? (Func<ISimSource>)null : () => source);

        // Starts a run from a maker, so Restart can make a fresh sim of the same kind.
        public void Begin(Func<ISimSource> maker)
        {
            make = maker ?? (() => new Stub.StubSim());
            StartRun();
        }

        // A new run on the same map with a new seed: stop the sim thread, make a new sim and fresh
        // snapshots, start again, then call done (on the main thread, since Restart is called there).
        public void Restart(ulong seed, Action done)
        {
            running = false;
            thread?.Join(500);
            thread = null;
            // Nothing from the old run may leak into the new one: commands still waiting are answered
            // "restarted" (so no ghost waits forever), and every old answer, check and refund is dropped.
            var dropped = new List<Action<UiResult>>();
            lock (commands) { foreach (var (_, cb) in commands) if (cb != null) dropped.Add(cb); commands.Clear(); }
            lock (checks) { foreach (var (_, cb) in checks) if (cb != null) dropped.Add(r => cb(r.ok, r.reason)); checks.Clear(); }
            lock (questions) questions.Clear();
            lock (answers) answers.Clear();
            lock (results) results.Clear();
            foreach (var d in dropped) d(UiResult.No("restarted"));
            lock (gate) pendingEvents.Clear();
            Seed = seed;
            ticksDone = 0;
            stopped = false; tickFailsInRow = 0; Last = null;
            accumulator = 0;
            StartRun();
            done?.Invoke();
        }

        public int MaxRing = -1;
        public static bool Starting;   // the sim's start is running (main thread): ui keeps its loading picture

        void StartRun()
        {
            Instance = this;
            RunNumber++;
            var source = make();
            // The ring the run opens (0 to 3), set by the map or the admin panel; -1 leaves the factory's.
            if (MaxRing >= 0 && source is RealSim real) real.MaxRing = MaxRing;
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            IsThreaded = Threaded && !web;
            // 19 Nov (his slow starts): each stage of starting the sim timed, one line in the log.
            var sw = System.Diagnostics.Stopwatch.StartNew(); Starting = true;
            var content = ContentSource.LoadAll();
            long tContent = sw.ElapsedMilliseconds;
            Caps = Caps.FromLimits(content, web);
            Sim = source;
            Sim.Create(content, MapName, Seed, Caps);
            long tCreate = sw.ElapsedMilliseconds;
            buffers = new RenderSnapshot[4];
            pubPrev = 0; pubCur = 1; readPrev = 0; readCur = 1;
            for (int i = 0; i < 4; i++) buffers[i] = new RenderSnapshot(Caps);
            Sim.Fill(buffers[0]);
            Sim.Fill(buffers[1]);
            Starting = false;
            Debug.Log($"sim start: {MapName}, content load {tContent} ms, world made {tCreate - tContent} ms, snapshots {sw.ElapsedMilliseconds - tCreate} ms, {sw.ElapsedMilliseconds} ms in all");
            pubTime = Now;
            Debug.Log($"sim started: {(IsThreaded ? "own thread" : "main thread")}, map {MapName}, seed {Seed}, caps {Caps.Enemies} enemies, {Caps.Projectiles} projectiles, {Caps.BeltItems} belt items");
            if (IsThreaded)
            {
                stepAt = Now; stallLogged = false;
                running = true;
                thread = new Thread(ThreadLoop) { IsBackground = true, Name = "Hollowtide sim" };
                thread.Start();
            }
            Started?.Invoke();
        }

        // A film made into a video (24 Nov, the filmvideo proof scene): the scene moves this clock itself, a 30th of a second per video
        // picture, so the film keeps its speed on the video's clock and not the wall's, and no tick is dropped while a picture is
        // slow to make. Below zero: the real clock. Microseconds in a long, read and written whole from both threads.
        long pacedMicros = -1;
        public double BeginPacedClock() { double t = clock.Elapsed.TotalSeconds; Interlocked.Exchange(ref pacedMicros, (long)(t * 1e6)); return t; }
        public void PacedClockTo(double seconds) => Interlocked.Exchange(ref pacedMicros, (long)(seconds * 1e6));
        public void EndPacedClock() => Interlocked.Exchange(ref pacedMicros, -1);
        bool Paced => Interlocked.Read(ref pacedMicros) >= 0;
        // A replay's pace (24 Nov): no ticks-a-frame cap while it plays (the bridge sets it), a stepping budget a frame instead, and the
        // speed it really reaches, ticks a second over the last second (RealTicksPerSecond / 20 is the real "x").
        public bool UncappedPace;
        public float PaceBudgetMs = 25f;
        public float RealTicksPerSecond { get; private set; }
        int paceTicksFrom = -1, paceLines; double paceFrom;
        void MeasurePace()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (paceTicksFrom < 0 || ticksDone < paceTicksFrom) { paceTicksFrom = ticksDone; paceFrom = now; return; }
            if (now - paceFrom < 1.0) return;
            RealTicksPerSecond = (float)((ticksDone - paceTicksFrom) / (now - paceFrom));
            paceTicksFrom = ticksDone; paceFrom = now;
            // While a replay plays: one line every 5 s, the speed asked and the speed reached (the phone check reads it).
            if (UncappedPace && speed > 0 && ++paceLines % 5 == 0)
                Debug.Log($"replay pace: {speed:0}x asked, {RealTicksPerSecond / 20f:0.0}x real ({RealTicksPerSecond:0} ticks a second), {(IsThreaded ? "own thread" : "budget " + PaceBudgetMs + " ms a frame")}, {1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0} frames a second");
        }

        double Now { get { long p = Interlocked.Read(ref pacedMicros); return p >= 0 ? p / 1e6 : clock.Elapsed.TotalSeconds; } }

        // The fastest pace: 3 in a game, 10 while the replay viewer plays (13 Nov).
        public int MaxSpeed = 3;
        public void SetSpeed(int s) { speed = Mathf.Clamp(s, 0, MaxSpeed); }
        // The pace the runner keeps now (0 paused). It changes the moment SetSpeed is called; the sim's own
        // speed in the snapshot only changes on the next tick, which never comes while paused.
        public int Speed => (int)speed;

        public void Send(object command, Action<bool, string> done = null)
        {
            SendFull(command, done == null ? (Action<UiResult>)null : r => done(r.ok, r.reason));
        }

        // Send, and hear the sim's whole answer on the main thread: a Remove's refund, a wall's plan.
        public void SendFull(object command, Action<UiResult> done)
        {
            lock (commands) commands.Enqueue((command, done));
        }

        // A question, not a command: could this be done now? On the sim thread it is answered between
        // ticks (every millisecond or so, also while paused) and done runs on the main thread next
        // frame. On the main thread it is answered at once.
        readonly Queue<(object cmd, Action<bool, string> done)> checks = new Queue<(object, Action<bool, string>)>();
        public void Check(object command, Action<bool, string> done)
        {
            if (!IsThreaded) { bool ok = Sim.Check(command, out var reason); done(ok, reason); return; }
            lock (checks) checks.Enqueue((command, done));
        }

        // Any other read-only question for the sim (sockets, a belt route), answered the same way:
        // between ticks on the sim thread, the answer handed back on the main thread.
        readonly Queue<(Func<object> ask, Action<object> done)> questions = new Queue<(Func<object>, Action<object>)>();
        readonly Queue<(Action<object> done, object answer)> answers = new Queue<(Action<object>, object)>();
        public void Ask(Func<object> question, Action<object> done)
        {
            if (!IsThreaded) { done(question()); return; }
            lock (questions) questions.Enqueue((question, done));
        }

        // A check's exact step: with the speed at 0, runs this many ticks in one go, whatever the clock
        // says, so every launch lands on the same tick. Commands sent before it go in on its first tick.
        public void Advance(int ticks, Action done)
        {
            Ask(() => { for (int i = 0; i < ticks; i++) StepOnce(); return null; }, _ => done());
        }

        void AnswerChecks()
        {
            lock (questions)
                while (questions.Count > 0)
                {
                    var (ask, done) = questions.Dequeue();
                    object answer;
                    try { answer = ask(); } catch (Exception e) { answer = e; }
                    lock (answers) answers.Enqueue((done, answer));
                }
            lock (checks)
                while (checks.Count > 0)
                {
                    var (cmd, done) = checks.Dequeue();
                    bool ok; string reason;
                    try { ok = Sim.Check(cmd, out reason); } catch (Exception e) { ok = false; reason = e.Message; }
                    var told = done;
                    lock (results) results.Enqueue((told == null ? (Action<UiResult>)null : r => told(r.ok, r.reason), new UiResult { ok = ok, reason = reason }));
                }
        }

        // One tick: commands first, then the sim, then publish a snapshot. Same on both threads.
        // PerfLog (14 Nov, his "the game seems a little slow now" at day 7): the worst and the summed step times since it last read them.
        public volatile float WorstTickMs;
        public float SumTickMs; public int TicksTimed;
        // The snapshot fill the same way, and how late the sim runs: the ticks owed when the loop last looked (BehindTicks) and the ticks given
        // up since PerfLog last read (DroppedTicks: the loop fell behind by more than a frame's worth and let the time go).
        public volatile float WorstFillMs, BehindTicks;
        public float SumFillMs; public int FillsTimed; public float DroppedTicks;

        void StepOnce()
        {
            // 17 Nov (Exit did nothing in his frozen game): the commands are taken out under the lock and applied outside it, so a
            // command that hangs never blocks the main thread's Send (the pause menu's SetSpeed, Exit's save).
            applying.Clear();
            lock (commands) while (commands.Count > 0) applying.Add(commands.Dequeue());
            foreach (var (cmd, done) in applying)
                {
                    UiResult answer;
                    try
                    {
                        if (FailNextCommand) { FailNextCommand = false; throw new InvalidOperationException("a command made to fail on purpose"); }
                        if (Sim is RealSim real) answer = real.ApplyFull(cmd);
                        else { bool ok = Sim.Apply(cmd, out var reason); answer = new UiResult { ok = ok, reason = reason }; }
                        // The sim caught it itself (sim 3fe485a): refused internal_error, Sim.LastCommandError holds the message and stack.
                        if (!answer.ok && answer.reason == "internal_error")
                            Report("the game could not do that (" + cmd.GetType().Name + ")", new Exception((Sim as RealSim)?.Sim?.LastCommandError ?? "no message"), true, false);
                    }
                    catch (Exception e)
                    {
                        bool test = e.Message == "a command made to fail on purpose";
                        answer = UiResult.No("internal_error");
                        Report("the game could not do that (" + cmd.GetType().Name + ")", e, true, test);
                    }
                    if (done != null) lock (results) results.Enqueue((done, answer));
                }
            tickEvents.Clear();
            long t0 = clock.ElapsedTicks;
            try
            {
                if (FailNextTick || FailTicks > 0) { FailNextTick = false; if (FailTicks > 0) FailTicks--; throw new InvalidOperationException("a tick made to fail on purpose"); }
                Sim.Tick(tickEvents);
                tickFailsInRow = 0;
            }
            catch (Exception e)
            {
                bool test = e.Message == "a tick made to fail on purpose";
                tickFailsInRow++;
                bool goesOn = tickFailsInRow < 3;
                Report(goesOn ? "a moment of the game failed and was skipped" : "the game failed three times in a row and stopped", e, goesOn, test);
                if (!goesOn) { stopped = true; running = false; }
                return;
            }
            float ms = (clock.ElapsedTicks - t0) * 1000f / Stopwatch.Frequency;
            LastTickMs = ms;
            if (ms > WorstTickMs) WorstTickMs = ms;   // PerfLog reads and resets it every 10 s
            SumTickMs += ms; TicksTimed++;
            AvgTickMs = ticksDone == 0 ? ms : AvgTickMs * 0.98f + ms * 0.02f;
            ticksDone++;

            // Fill a buffer nobody holds, then publish it as the newest.
            int spare;
            lock (gate) spare = FreeBuffer();
            long f0 = clock.ElapsedTicks;
            Sim.Fill(buffers[spare]);
            float fms = (clock.ElapsedTicks - f0) * 1000f / Stopwatch.Frequency;
            AvgFillMs = ticksDone <= 1 ? fms : AvgFillMs * 0.98f + fms * 0.02f;
            if (fms > WorstFillMs) WorstFillMs = fms;
            SumFillMs += fms; FillsTimed++;
            lock (gate)
            {
                pubPrev = pubCur;
                pubCur = spare;
                pubTime = Now;
                if (pendingEvents.Count + tickEvents.Count <= pendingEvents.Capacity) pendingEvents.AddRange(tickEvents);
            }
        }

        int FreeBuffer()
        {
            for (int i = 0; i < 4; i++)
                if (i != pubPrev && i != pubCur && i != readPrev && i != readCur) return i;
            return pubPrev; // cannot happen with four buffers
        }

        // 13 Nov night (his "laggy at night 6" game, while dotnet tests took 300 to 370 % of the CPU): the sim thread asks for a
        // higher priority, so other busy processes cannot starve it. IsBackground
        // only means it does not keep the app alive; it says nothing about priority. Logged once.
        static void AskForegroundPriority()
        {
            // The macOS class (pthread_set_qos_class_self_np) is refused with EPERM (error 1) on a thread whose scheduling priority was
            // ever set through pthread_setschedparam, and Mono sets it on every managed thread it starts; so on both orders the 23:09
            // and 23:35 builds got error 1 and the thread stayed at the default priority (not lowered, not raised). The scheduling
            // priority is what is left to us: Highest, read back and logged with the pthread priority it gave.
            try
            {
                Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Highest;
                Debug.Log($"sim thread: priority {Thread.CurrentThread.Priority}{NativePriority()}");
            }
            catch (Exception e) { Debug.LogWarning("sim thread: priority not raised: " + e.Message); }
        }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct SchedParam { public int priority; public int opaque; }
        [System.Runtime.InteropServices.DllImport("/usr/lib/libSystem.dylib")] static extern IntPtr pthread_self();
        [System.Runtime.InteropServices.DllImport("/usr/lib/libSystem.dylib")] static extern int pthread_getschedparam(IntPtr thread, out int policy, out SchedParam param);
        // ", pthread priority P (default 31)": above 31 is above the default.
        static string NativePriority() => pthread_getschedparam(pthread_self(), out _, out var p) == 0 ? $", pthread priority {p.priority} (default 31)" : "";
#else
        static string NativePriority() => "";
#endif

        void ThreadLoop()
        {
            AskForegroundPriority();
            const double dt = 1.0 / 20.0;
            double last = Now;
            double acc = 0;
            while (running)
            {
                double now = Now;
                acc += (now - last) * speed;
                last = now;
                loopAt = now; loopAcc = acc;
                int steps = 0;
                while (acc >= dt && steps < Caps.TicksPerFrame)
                {
                    try { StepOnce(); }
                    catch (Exception e) { Report("the game's step failed", e, true, false); }
                    if (stopped) break;
                    acc -= dt;
                    steps++;
                    stepAt = Now;
                }
                BehindTicks = (float)Math.Max(0.0, acc / dt - 1.0);   // a leftover under one tick is on time
                if (!Paced && steps == Caps.TicksPerFrame && acc > dt) { DroppedTicks += (float)((acc - dt) / dt); acc = dt; }  // fell behind: slow down, never spiral
                LoopsDone++;   // FTT-436: a proof scene on the fast clock waits for two of these after it moves the clock, so it never reads a stale picture
                loopPhase = 1;
                AnswerChecks();
                loopPhase = 2;
                Thread.Sleep(Speed <= 0 ? 15 : 1);   // 19 Nov: paused (behind the menu, Space) it wakes 66 times a second, not 1000
                SleepsPaused += Speed <= 0 ? 1 : 0;
                loopPhase = 0;
            }
        }

        public volatile int LoopsDone;   // the sim thread's passes so far, each after its steps and BehindTicks
        public static volatile int SleepsPaused;   // checks: the sim thread's long sleeps while paused

        // The stall watchdog (8 Nov, a 43 s stall in Yassine's game with the clock showing 1x): the sim
        // thread notes when it last looped and last stepped; the main thread logs one line when no step
        // has come for 2 s while the runner's speed is above 0, and one when steps come back. The line
        // tells a loop that runs without stepping (speed, acc) from a thread that does not come round
        // (loop age, where it was, which locks are taken).
        volatile float stepAtF, loopAtF;
        double stepAt { get => stepAtF; set => stepAtF = (float)value; }
        double loopAt { get => loopAtF; set => loopAtF = (float)value; }
        volatile float loopAccF;
        double loopAcc { set => loopAccF = (float)value; }
        volatile int loopPhase;   // 0 stepping or timing, 1 answering checks, 2 sleeping
        bool stallLogged;
        double stallFrom;

        void Watchdog()
        {
            if (!IsThreaded || !running) return;
            double now = Now, since = now - stepAtF;
            if (stepAtF <= 0f) { stepAt = now; return; }
            if (stallLogged)
            {
                if (since < 0.5) { stallLogged = false; Debug.Log($"sim watchdog: stepping again after {now - stallFrom:F1} s, ticksDone {ticksDone}"); }
                return;
            }
            // Paused on purpose (the runner's speed or the sim's own, SetSpeed 0) or the app not in front: no step is expected, so
            // no stall; the clock starts again from now (14 Nov: seven of these in his errors inbox, each between SetSpeed 0 and 1).
            if (speed <= 0f || (buffers != null && Cur != null && Cur.Speed <= 0) || (!Application.isFocused && !Application.isBatchMode)) { stepAt = now; return; }
            if (since < 2.0) return;
            stallLogged = true; stallFrom = stepAtF;
            // Never wait here: a lock the sim thread keeps is reported TAKEN, not waited for.
            string Q(object o, Func<int> count) { if (!Monitor.TryEnter(o)) return "TAKEN"; try { return count().ToString(); } finally { Monitor.Exit(o); } }
            string gateNow = Monitor.TryEnter(gate) ? "free" : "TAKEN";
            if (gateNow == "free") Monitor.Exit(gate);
            Debug.Log($"sim watchdog: no step for {since:F1} s at runner speed {speed} (sim speed {(buffers != null ? Cur.Speed : -1)}), acc {loopAccF:F3}, loop last ran {now - loopAtF:F2} s ago in phase {loopPhase} (0 step 1 checks 2 sleep), ticksDone {ticksDone}, queues commands {Q(commands, () => commands.Count)} results {Q(results, () => results.Count)} checks {Q(checks, () => checks.Count)} questions {Q(questions, () => questions.Count)} answers {Q(answers, () => answers.Count)}, gate {gateNow}, thread {(thread != null ? thread.ThreadState.ToString() : "none")}");
        }

        void Update()
        {
            if (Sim == null) return;
            Watchdog();
            if (!IsThreaded)
            {
                accumulator += Time.unscaledDeltaTime * speed;
                int steps = 0;
                if (UncappedPace)
                {
                    // A replay (24 Nov, his phone: "When I put x3 or more I can't see it going faster"): the web's 2 ticks a frame held
                    // every speed under 3x. Here as many ticks as the speed asks, within PaceBudgetMs of stepping a frame; time the frame
                    // could not use is let go (no debt, so a slow frame never starts a spiral), and every tick still runs in order.
                    long t0 = clock.ElapsedTicks, budget = (long)(PaceBudgetMs * Stopwatch.Frequency / 1000f);
                    while (!stopped && accumulator >= 0.05 && clock.ElapsedTicks - t0 < budget) { StepOnce(); accumulator -= 0.05; steps++; }
                    if (accumulator > 0.05) { DroppedTicks += (float)((accumulator - 0.05) / 0.05); accumulator = 0.05; }
                }
                else
                {
                    while (!stopped && accumulator >= 0.05 && steps < Caps.TicksPerFrame) { StepOnce(); accumulator -= 0.05; steps++; }
                    if (steps == Caps.TicksPerFrame && accumulator > 0.05) { DroppedTicks += (float)((accumulator - 0.05) / 0.05); accumulator = 0.05; }
                }
                BehindTicks = (float)Math.Max(0.0, accumulator / 0.05 - 1.0);
            }
            MeasurePace();

            // Take the newest pair for this frame, and the events since last frame.
            lock (gate)
            {
                readPrev = pubPrev;
                readCur = pubCur;
                Alpha = Mathf.Clamp01((float)((Now - pubTime) / 0.05) * Mathf.Max(speed, 0.0001f));
                frameEvents.Clear();
                frameEvents.AddRange(pendingEvents);
                pendingEvents.Clear();
            }
            if (speed == 0) Alpha = 1f;

            lock (faults)
                while (faults.Count > 0)
                {
                    var f = faults.Dequeue();
                    f.At = Time.realtimeSinceStartup;
                    Last = f; FaultCount++;
                    try { Faulted?.Invoke(f); } catch (Exception e) { Debug.LogWarning("sim fault: a listener failed: " + e.Message); }
                }

            lock (results)
            {
                while (results.Count > 0) { var (done, answer) = results.Dequeue(); done?.Invoke(answer); }
            }
            lock (answers)
                while (answers.Count > 0) { var (done, answer) = answers.Dequeue(); done(answer); }
        }

        // Closing the app: stop the sim thread, then one last whole save (text and state) from the main thread.
        void OnApplicationQuit()
        {
            running = false;
            thread?.Join(1000);
            if (thread != null && thread.IsAlive) { Debug.LogWarning("save: sim thread still busy at quit, the 10 s save stands"); return; }
            thread = null;
            // After a fault that stopped the game the state may be half done: no save then (the last dusk is kept), and a save that
            // throws never keeps the app open.
            if (stopped || (Last != null && !Last.GoesOn)) { Debug.Log("save: the game had stopped on a fault; quitting without the last save"); return; }
            try { if (Sim is RealSim real) real.SaveOnQuit(); }
            catch (Exception e) { Debug.LogWarning("save: the quit save failed, quitting anyway: " + e.Message); }
        }

        void OnDestroy()
        {
            running = false;
            thread?.Join(200);
        }
    }
}
