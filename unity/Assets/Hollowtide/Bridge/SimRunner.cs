using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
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

        [Tooltip("Run the sim on its own thread. Ignored on the web, where there are no threads.")]
        public bool Threaded = true;
        public ulong Seed = 1;
        public string MapName = "maps/mountain-hold";

        public ISimSource Sim { get; private set; }
        public Caps Caps { get; private set; }
        public bool IsThreaded { get; private set; }
        public MapView Map => Sim?.Map;

        // Timing, for the debug line and the benchmark.
        public float LastTickMs { get; private set; }
        public float AvgTickMs { get; private set; }
        public int TicksDone => ticksDone;

        // Four snapshot buffers: the screen holds two (previous and current), one may be the newest
        // published pair member, and the sim writes into whichever is left. Four always leaves one free.
        RenderSnapshot[] buffers;
        int pubPrev = 0, pubCur = 1;      // the last two published, guarded by gate
        int readPrev = 0, readCur = 1;    // what the screen holds this frame
        double pubTime;                   // when pubCur was published, in seconds
        readonly object gate = new object();

        readonly Queue<(object cmd, Action<bool, string> done)> commands = new Queue<(object, Action<bool, string>)>();
        readonly Queue<(Action<bool, string> done, bool ok, string reason)> results = new Queue<(Action<bool, string>, bool, string)>();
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
            var dropped = new List<Action<bool, string>>();
            lock (commands) { foreach (var (_, cb) in commands) if (cb != null) dropped.Add(cb); commands.Clear(); }
            lock (checks) { foreach (var (_, cb) in checks) if (cb != null) dropped.Add(cb); checks.Clear(); }
            lock (questions) questions.Clear();
            lock (answers) answers.Clear();
            lock (results) { results.Clear(); refundsOut.Clear(); }
            refundFor.Clear();
            foreach (var d in dropped) d(false, "restarted");
            lock (gate) pendingEvents.Clear();
            Seed = seed;
            ticksDone = 0;
            accumulator = 0;
            StartRun();
            done?.Invoke();
        }

        public int MaxRing = -1;

        void StartRun()
        {
            Instance = this;
            RunNumber++;
            var source = make();
            // The ring the run opens (0 to 3), set by the map or the admin panel; -1 leaves the factory's.
            if (MaxRing >= 0 && source is RealSim real) real.MaxRing = MaxRing;
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            IsThreaded = Threaded && !web;
            Caps = Caps.Default(web);
            Sim = source;
            var content = ContentSource.LoadAll();
            Sim.Create(content, MapName, Seed, Caps);
            buffers = new RenderSnapshot[4];
            pubPrev = 0; pubCur = 1; readPrev = 0; readCur = 1;
            for (int i = 0; i < 4; i++) buffers[i] = new RenderSnapshot(Caps);
            Sim.Fill(buffers[0]);
            buffers[1].CopyFrom(buffers[0]);
            pubTime = Now;
            Debug.Log($"sim started: {(IsThreaded ? "own thread" : "main thread")}, map {MapName}, seed {Seed}, caps {Caps.Enemies} enemies, {Caps.Projectiles} projectiles, {Caps.BeltItems} belt items");
            if (IsThreaded)
            {
                running = true;
                thread = new Thread(ThreadLoop) { IsBackground = true, Name = "Hollowtide sim" };
                thread.Start();
            }
            Started?.Invoke();
        }

        double Now => clock.Elapsed.TotalSeconds;

        public void SetSpeed(int s) { speed = Mathf.Clamp(s, 0, 3); }

        public void Send(object command, Action<bool, string> done = null)
        {
            lock (commands) commands.Enqueue((command, done));
        }

        // Send, and also hear what a Remove gave back to the pile (item name to count); refund comes
        // just before done, on the main thread, only when there was one.
        // What an applied command brought back besides ok and reason: a Remove's refund, a wall's plan and cost.
        public sealed class ApplyExtra { public Dictionary<string, int> Refund; public List<Hollowtide.UI.UiWallPiece> Plan; public Dictionary<string, int> Cost; public List<Hollowtide.UI.UiTile> Tiles; public int? InReach; public List<Hollowtide.UI.UiPieceLink> Links; public bool EndsBesideBelt; public Dictionary<string, int> Missing; public int? Rotation; public bool Turned; public List<Vector2> Points; public bool Reversed; }
        readonly System.Collections.Concurrent.ConcurrentDictionary<object, Action<ApplyExtra>> refundFor = new System.Collections.Concurrent.ConcurrentDictionary<object, Action<ApplyExtra>>();
        readonly Queue<(Action<ApplyExtra> tell, ApplyExtra refund)> refundsOut = new Queue<(Action<ApplyExtra>, ApplyExtra)>();
        public void Send(object command, Action<ApplyExtra> refund, Action<bool, string> done)
        {
            if (refund != null) refundFor[command] = refund;
            Send(command, done);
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
                    lock (results) results.Enqueue((done, ok, reason));
                }
        }

        // One tick: commands first, then the sim, then publish a snapshot. Same on both threads.
        void StepOnce()
        {
            lock (commands)
            {
                while (commands.Count > 0)
                {
                    var (cmd, done) = commands.Dequeue();
                    bool ok = Sim.Apply(cmd, out var reason);
                    var real = Sim as RealSim;
                    var refund = real == null ? null : new ApplyExtra { Refund = real.LastRefund, Plan = real.LastPlan, Cost = real.LastCost, Tiles = real.LastTiles, InReach = real.LastInReach, Links = real.LastLinks, Points = real.LastPoints, Reversed = real.LastReversed, EndsBesideBelt = real.LastEndsBesideBelt, Missing = real.LastMissing, Rotation = real.LastRotation, Turned = real.LastTurned };
                    // The refund first, in the same lock as the result, so done always sees it.
                    lock (results)
                    {
                        if (refundFor.TryRemove(cmd, out var tell) && refund != null) refundsOut.Enqueue((tell, refund));
                        if (done != null) results.Enqueue((done, ok, reason));
                    }
                }
            }
            tickEvents.Clear();
            long t0 = clock.ElapsedTicks;
            Sim.Tick(tickEvents);
            float ms = (clock.ElapsedTicks - t0) * 1000f / Stopwatch.Frequency;
            LastTickMs = ms;
            AvgTickMs = ticksDone == 0 ? ms : AvgTickMs * 0.98f + ms * 0.02f;
            ticksDone++;

            // Fill a buffer nobody holds, then publish it as the newest.
            int spare;
            lock (gate) spare = FreeBuffer();
            Sim.Fill(buffers[spare]);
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

        void ThreadLoop()
        {
            const double dt = 1.0 / 20.0;
            double last = Now;
            double acc = 0;
            while (running)
            {
                double now = Now;
                acc += (now - last) * speed;
                last = now;
                int steps = 0;
                while (acc >= dt && steps < Caps.TicksPerFrame)
                {
                    try { StepOnce(); }
                    catch (Exception e) { Debug.LogException(e); running = false; break; }
                    acc -= dt;
                    steps++;
                }
                if (steps == Caps.TicksPerFrame) acc = Math.Min(acc, dt);  // fell behind: slow down, never spiral
                AnswerChecks();
                Thread.Sleep(1);
            }
        }

        void Update()
        {
            if (Sim == null) return;
            if (!IsThreaded)
            {
                accumulator += Time.unscaledDeltaTime * speed;
                int steps = 0;
                while (accumulator >= 0.05 && steps < Caps.TicksPerFrame) { StepOnce(); accumulator -= 0.05; steps++; }
                if (steps == Caps.TicksPerFrame) accumulator = Math.Min(accumulator, 0.05);
            }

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

            lock (results)
            {
                while (refundsOut.Count > 0) { var (tell, refund) = refundsOut.Dequeue(); tell(refund); }
                while (results.Count > 0) { var (done, ok, reason) = results.Dequeue(); done(ok, reason); }
            }
            lock (answers)
                while (answers.Count > 0) { var (done, answer) = answers.Dequeue(); done(answer); }
        }

        void OnDestroy()
        {
            running = false;
            thread?.Join(200);
        }
    }
}
