using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace Hollowtide.Bridge
{
    // Measured, not felt (14 Nov, Yassine at day 7 of a long winter game: "the game seems a little slow now", the app at 3.1 GB; then: "add
    // the logs about memory and cpu usage everywhere so we can track for future and always add them"). Always on, every build, every run,
    // tagged who (player, or tool when the app was started with -logFile).
    //
    // <run>.perf.jsonl beside the run log, flushed line by line so it can be read during a game:
    //   a header {"kind":"header", build, sim, content, who, machine, screen...} at each run's start;
    //   every 5 s a sample {"kind":"sample", t, tick, day, phase, season, speed, frames, frame_ms_avg/p95/worst, sim_step_ms_avg/worst, steps,
    //   fill_ms_avg/worst, behind_ticks, dropped_ticks, belt_items, enemies, projectiles, buildings, units, instances_drawn, draw_calls, batches,
    //   parts {name: [avg_ms, worst_ms]} for the frame's parts}, with every 30 s the memory and process numbers added (mono_heap_mb, mono_used_mb,
    //   unity_alloc_mb, unity_reserved_mb, rss_mb, gc0, cpu_percent, threads);
    //   an event {"kind":"event", event, ms, tick} for each save (and each sim relink once the sim reports it).
    // Player.log keeps a short line per sample ("perf: ...") for a quick look.
    public sealed class PerfLog : MonoBehaviour
    {
        // ---------- the frame's parts (WorldGame's draw steps by group, the bridge's UI refresh): cheap Stopwatch ticks ----------
        public enum Part { Terrain, Buildings, Belts, Enemies, Units, Effects, UiBridge, Other, Count }
        static readonly string[] PartNames = { "terrain_fog", "buildings_walls", "belts", "enemies", "units_hero", "shots_effects", "ui_bridge", "other_world" };
        static readonly long[] partSum = new long[(int)Part.Count], partWorst = new long[(int)Part.Count], partFrame = new long[(int)Part.Count];
        public static void Add(Part p, long ticks) => partFrame[(int)p] += ticks;
        public static int InstancesDrawn;   // set by the world each frame (its batches' count)

        // ---------- the latest sample, for the in-game numbers (shift-ui draws them) ----------
        public sealed class Sample
        {
            public float FrameMs, FrameP95Ms, FrameWorstMs, SimStepMs, SimWorstMs, Fps, BehindTicks;
            public int BeltItems, Enemies, Instances;
            public float MonoHeapMb, RssMb, CpuPercent;
            public string Slowest;   // the frame part that took the most this sample, "belts 3.1 ms"
            public float GpuMs, CostMs, FrameMedianMs; public long DrawCalls;   // frame timings (0 when not measured) and the draw calls of the sample
            public string Tag;   // the window's name when it was a Window sample
        }
        public static readonly Sample Latest = new Sample();
        public static int SamplesWritten;

        // A measuring window (15 Nov, the perfswitches parade): everything gathered so far is dropped, and the next sample covers exactly
        // the coming seconds and carries the tag ("night msaa off"), so one setting is one line of the perf file.
        static string windowTag; static float windowFor; static bool windowNow;
        public static void Window(string tag, float seconds) { windowTag = tag; windowFor = seconds; windowNow = true; }

        // Events (a save, a relink): written as they come, from any thread.
        static readonly object gate = new object();
        static StreamWriter writer;
        static string writerFor;
        public static void Event(string name, float ms, int tick, string extra = null)
        {
            lock (gate)
            {
                try { writer?.WriteLine($"{{\"kind\":\"event\",\"event\":\"{name}\",\"ms\":{F(ms)},\"tick\":{tick},\"t\":{F(Time.realtimeSinceStartup)}{(extra != null ? "," + extra : "")}}}"); }
                catch (Exception) { }
            }
        }

        static readonly bool Tool = Array.IndexOf(Environment.GetCommandLineArgs(), "-logFile") >= 0;
        const float SampleEvery = 5f, MemoryEvery = 30f;
        readonly List<float> frameMs = new List<float>(512);
        float nextSample, nextMemory;
        TimeSpan lastCpu; double lastCpuAt;
        ProfilerRecorder drawCalls, batches, setPass;
        // Unity's native memory by area (14 Nov: 1058 MB of his 1752 MB resident was Unity's own, the Mono heap only 90 MB). Release player counters.
        static readonly string[] MemoryCounters = { "Gfx Used Memory", "Texture Memory", "Mesh Memory", "Material Memory", "Audio Used Memory", "System Used Memory",
            "Texture Count", "Mesh Count", "Material Count", "GameObject Count", "Object Count" };
        static readonly string[] MemoryFields = { "gfx_mb", "texture_mb", "mesh_mb", "material_mb", "audio_mb", "system_mb", "textures", "meshes", "materials", "gameobjects", "objects" };
        readonly ProfilerRecorder[] memoryRecorders = new ProfilerRecorder[MemoryCounters.Length];
        float nextTop;
        const float TopEvery = 180f;
        // What a frame really costs, under the vsync lock (14 Nov, batching step 0): Unity's own frame timings, the main thread's work
        // without its wait for the screen, the render thread and the graphics chip, summed and worst over the sample. The frame's true
        // cost is the biggest of the three; a frame of 33.3 ms whose cost is 12 ms is waiting for vsync, not slow.
        readonly FrameTiming[] timing = new FrameTiming[1];
        double tMain, tRender, tGpu, tCost, wMain, wRender, wGpu, wCost; int timed;

        static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);
        static float Ms(long ticks) => ticks * 1000f / Stopwatch.Frequency;

        void Start()
        {
            nextSample = Time.unscaledTime + SampleEvery; nextMemory = Time.unscaledTime + MemoryEvery;
            // The last 16 frames kept, so a sample reads their average, not one frame's value (14 Nov: single reads gave 0 or double now and then).
            try { drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 16); } catch (Exception) { }
            try { batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 16); } catch (Exception) { }
            try { setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 16); } catch (Exception) { }
            for (int i = 0; i < MemoryCounters.Length; i++) { try { memoryRecorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Memory, MemoryCounters[i]); } catch (Exception) { } }
            nextTop = Time.unscaledTime + 20f;   // the first breakdown once the world is built, then every 3 minutes
            try { var p = Process.GetCurrentProcess(); lastCpu = p.TotalProcessorTime; lastCpuAt = Time.realtimeSinceStartupAsDouble; } catch (Exception) { }
        }

        void OnDestroy() { drawCalls.Dispose(); batches.Dispose(); setPass.Dispose(); foreach (var r in memoryRecorders) r.Dispose(); lock (gate) { writer?.Dispose(); writer = null; } }

        // A new run, a new file beside its run log, opened with its header.
        void FileForRun()
        {
            string run = RunLog.CurrentPath;
            if (run == writerFor) return;
            lock (gate)
            {
                writer?.Dispose(); writer = null; writerFor = run;
                if (run == null) return;
                try
                {
                    string path = run.EndsWith(".jsonl") ? run.Substring(0, run.Length - 6) + ".perf.jsonl" : run + ".perf.jsonl";
                    writer = new StreamWriter(path, true) { AutoFlush = true };
                    writer.WriteLine("{\"kind\":\"header\",\"run\":\"" + Path.GetFileName(run) + "\",\"who\":\"" + (Tool ? "tool" : "player") + "\",\"built\":\"" + BuildStamp.BuiltAt +
                        "\",\"build\":\"" + BuildStamp.Kind + "\",\"sim\":\"" + BuildStamp.Sim + "\",\"content\":\"" + BuildStamp.Content + "\",\"machine\":\"" + Esc(SystemInfo.deviceModel) +
                        "\",\"cpu\":\"" + Esc(SystemInfo.processorType) + "\",\"cores\":" + SystemInfo.processorCount + ",\"memory_mb\":" + SystemInfo.systemMemorySize + ",\"gpu\":\"" + Esc(SystemInfo.graphicsDeviceName) +
                        "\",\"screen\":\"" + Screen.width + "x" + Screen.height + "\",\"mode\":\"" + Screen.fullScreenMode + "\",\"started\":\"" + DateTime.Now.ToString("s", CultureInfo.InvariantCulture) + "\"}");
                }
                catch (Exception e) { Debug.LogWarning("perf: file not opened: " + e.Message); writer = null; }
            }
        }
        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "'");

        // A sample waits for the sim thread's step parts (sim 311af55, Sim.TakeStepParts and TakeRelinks, taken between two ticks), at most 1 s.
        StringBuilder pending; float pendingSince; string pendingLog;

        void Finish(string simParts)
        {
            if (pending == null) return;
            if (simParts != null) pending.Append(simParts);
            pending.Append('}');
            lock (gate) { try { writer?.WriteLine(pending.ToString()); } catch (Exception) { } }
            Debug.Log(pendingLog);
            pending = null;
        }

        void AskSimParts()
        {
            var r = SimRunner.Instance;
            if (r == null || !(r.Sim is RealSim real)) { Finish(null); return; }
            int tick = r.Cur != null ? r.Cur.Tick : -1;
            r.Ask(() =>
            {
                var sim = real.Sim;
                if (sim == null) return null;
                var parts = sim.TakeStepParts();   // reused by the sim: copied into text here, on its own thread
                var sb = new StringBuilder(",\"sim_parts\":{");
                for (int i = 0; i < parts.Count; i++)
                {
                    var (name, sum, worst, count) = parts[i];
                    if (i > 0) sb.Append(',');
                    sb.Append('"').Append(name).Append("\":[").Append(F(count > 0 ? sum / count : 0f)).Append(',').Append(F(worst)).Append(',').Append(count).Append(']');
                }
                sb.Append('}');
                var (rc, rsum, rworst) = sim.TakeRelinks();
                if (rc > 0) Event("relink", rsum, tick, $"\"count\":{rc},\"worst_ms\":{F(rworst)}");
                return sb.ToString();
            }, a => Finish(a as string));
        }

        void LateUpdate()
        {
            if (pending != null && Time.unscaledTime - pendingSince > 1f) Finish(null);   // no answer: written without the sim's parts
            if (windowNow)
            {
                windowNow = false;
                frameMs.Clear();
                tMain = tRender = tGpu = tCost = wMain = wRender = wGpu = wCost = 0.0; timed = 0;
                for (int i = 0; i < (int)Part.Count; i++) { partSum[i] = 0; partWorst[i] = 0; }
                var sr = SimRunner.Instance;
                if (sr != null) { sr.TicksTimed = 0; sr.SumTickMs = 0f; sr.WorstTickMs = 0f; sr.FillsTimed = 0; sr.SumFillMs = 0f; sr.WorstFillMs = 0f; }
                nextSample = Time.unscaledTime + windowFor;
                Latest.Tag = null;
            }
            // The frame's parts: this frame's ticks into the sample's sums and worsts.
            for (int i = 0; i < (int)Part.Count; i++)
            {
                partSum[i] += partFrame[i];
                if (partFrame[i] > partWorst[i]) partWorst[i] = partFrame[i];
                partFrame[i] = 0;
            }
            frameMs.Add(Time.unscaledDeltaTime * 1000f);
            TakeTiming();
            float now = Time.unscaledTime;
            if (now >= nextTop) { nextTop = now + TopEvery; try { WriteTop(); } catch (Exception e) { Debug.LogWarning("perf: breakdown failed: " + e.Message); } }
            if (now < nextSample) return;
            nextSample = now + SampleEvery;
            bool memory = now >= nextMemory;
            if (memory) nextMemory = now + MemoryEvery;
            try { WriteSample(memory); } catch (Exception e) { Debug.LogWarning("perf: sample failed: " + e.Message); }
        }

        // What the native memory and the draw calls are made of (14 Nov: 3806 draw calls for 4729 instances, a gigabyte of Unity memory): the
        // biggest meshes, textures and render textures by size, materials by count, and the scene's renderers by the object they hang under
        // (each renderer is at least one draw call; instanced batches are not renderers). One {"kind":"breakdown"} line, every 3 minutes.
        void WriteTop()
        {
            FileForRun();
            const float MB = 1024f * 1024f;
            string Top<T>(Func<T, string> key, int n) where T : UnityEngine.Object
            {
                var by = new Dictionary<string, (int count, long bytes)>();
                foreach (var o in Resources.FindObjectsOfTypeAll<T>())
                {
                    string k = key(o);
                    long b = Profiler.GetRuntimeMemorySizeLong(o);
                    by.TryGetValue(k, out var e); by[k] = (e.count + 1, e.bytes + b);
                }
                var list = new List<KeyValuePair<string, (int count, long bytes)>>(by);
                list.Sort((a, b) => b.Value.bytes.CompareTo(a.Value.bytes));
                var sbt = new StringBuilder("{");
                for (int i = 0; i < Math.Min(n, list.Count); i++)
                {
                    if (i > 0) sbt.Append(',');
                    sbt.Append('"').Append(Esc(list[i].Key)).Append("\":[").Append(list[i].Value.count).Append(',').Append(F(list[i].Value.bytes / MB)).Append(']');
                }
                return sbt.Append('}').ToString();
            }
            static string Base(string name) { int c = name.IndexOf(" ("); name = c > 0 ? name.Substring(0, c) : name; return string.IsNullOrEmpty(name) ? "(unnamed)" : name; }
            var rts = new StringBuilder("[");
            foreach (var rt in Resources.FindObjectsOfTypeAll<RenderTexture>())
            {
                if (rts.Length > 1) rts.Append(',');
                rts.Append("\"").Append(Esc(rt.name)).Append(' ').Append(rt.width).Append('x').Append(rt.height).Append(" aa").Append(rt.antiAliasing).Append(' ').Append(rt.format).Append(' ').Append(F(Profiler.GetRuntimeMemorySizeLong(rt) / MB)).Append(" MB\"");
            }
            rts.Append(']');
            // Renderers in the scene by the first two names of their path (walls/wall, buildings/sawmill...), enabled ones only.
            var groups = new Dictionary<string, int>();
            int renderers = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;   // a batched renderer is not its own draw call
                renderers++;
                var t = r.transform; string a = null, b = null;
                while (t.parent != null) { b = a; a = t.name; t = t.parent; }
                string k = Base(t.name) + "/" + Base(a ?? "") + (b != null ? "/" + Base(b) : "");
                groups.TryGetValue(k, out int n); groups[k] = n + 1;
            }
            var gl = new List<KeyValuePair<string, int>>(groups);
            gl.Sort((x, y) => y.Value.CompareTo(x.Value));
            var gs = new StringBuilder("{");
            for (int i = 0; i < Math.Min(15, gl.Count); i++) { if (i > 0) gs.Append(','); gs.Append('"').Append(Esc(gl[i].Key)).Append("\":").Append(gl[i].Value); }
            gs.Append('}');
            string line = "{\"kind\":\"breakdown\",\"t\":" + F(Time.realtimeSinceStartup) + ",\"meshes\":" + Top<Mesh>(m => Base(m.name), 12) + ",\"textures\":" + Top<Texture2D>(x => Base(x.name), 12) +
                ",\"materials\":" + Top<Material>(m => m.shader != null ? m.shader.name : "(none)", 8) + ",\"render_textures\":" + rts + ",\"renderers\":" + renderers + ",\"renderers_by_place\":" + gs + "}";
            lock (gate) { try { writer?.WriteLine(line); } catch (Exception) { } }
            Debug.Log("perf: breakdown " + (line.Length > 900 ? line.Substring(0, 900) + "..." : line));
        }

        // The middle value of the frames a recorder kept (frames that recorded nothing left out): one odd frame never decides the sample.
        static long Recent(ProfilerRecorder r)
        {
            int n = r.Count;
            if (n == 0) return r.LastValue;
            var v = new List<long>(n);
            for (int i = 0; i < n; i++) { long x = r.GetSample(i).Value; if (x > 0) v.Add(x); }
            if (v.Count == 0) return 0;
            v.Sort();
            return v[v.Count / 2];
        }

        void TakeTiming()
        {
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) < 1) return;
                var f = timing[0];
                double main = Math.Max(0.0, f.cpuMainThreadFrameTime - f.cpuMainThreadPresentWaitTime), render = f.cpuRenderThreadFrameTime, gpu = f.gpuFrameTime;
                if (main <= 0.0 && render <= 0.0 && gpu <= 0.0) return;   // not measured (a player built without frame timing stats)
                double cost = Math.Max(main, Math.Max(render, gpu));
                tMain += main; tRender += render; tGpu += gpu; tCost += cost; timed++;
                if (main > wMain) wMain = main; if (render > wRender) wRender = render; if (gpu > wGpu) wGpu = gpu; if (cost > wCost) wCost = cost;
            }
            catch (Exception) { }
        }

        void WriteSample(bool memory)
        {
            FileForRun();
            int frames = frameMs.Count;
            float sum = 0f, worst = 0f;
            foreach (var f in frameMs) { sum += f; if (f > worst) worst = f; }
            frameMs.Sort();
            float p95 = frames > 0 ? frameMs[Mathf.Min(frames - 1, (int)(frames * 0.95f))] : 0f;
            float median = frames > 0 ? frameMs[frames / 2] : 0f;   // one hitch never moves it
            frameMs.Clear();
            var sb = new StringBuilder(512);
            sb.Append("{\"kind\":\"sample\",\"t\":").Append(F(Time.realtimeSinceStartup));
            string tag = windowTag; windowTag = null;
            if (tag != null) sb.Append(",\"tag\":\"").Append(Esc(tag)).Append('"');
            var r = SimRunner.Instance;
            var cur = r != null ? r.Cur : null;
            int steps = 0; float stepAvg = 0f, stepWorst = 0f, fillAvg = 0f, fillWorst = 0f, behind = 0f, dropped = 0f;
            if (r != null)
            {
                steps = r.TicksTimed; stepAvg = steps > 0 ? r.SumTickMs / steps : 0f; stepWorst = r.WorstTickMs;
                fillAvg = r.FillsTimed > 0 ? r.SumFillMs / r.FillsTimed : 0f; fillWorst = r.WorstFillMs; behind = r.BehindTicks; dropped = r.DroppedTicks;
                r.TicksTimed = 0; r.SumTickMs = 0f; r.WorstTickMs = 0f; r.FillsTimed = 0; r.SumFillMs = 0f; r.WorstFillMs = 0f; r.DroppedTicks = 0f;
            }
            if (cur != null)
                sb.Append(",\"tick\":").Append(cur.Tick).Append(",\"day\":").Append(cur.Day).Append(",\"phase\":").Append(cur.Phase).Append(",\"season\":").Append(cur.Season).Append(",\"speed\":").Append(cur.Speed)
                  .Append(",\"belt_items\":").Append(cur.BeltItemCount).Append(",\"enemies\":").Append(cur.Enemies.High).Append(",\"projectiles\":").Append(cur.ProjectileCount)
                  .Append(",\"buildings\":").Append(cur.BuildingCount).Append(",\"units\":").Append(cur.Units.High);
            sb.Append(",\"frames\":").Append(frames).Append(",\"frame_ms_avg\":").Append(F(frames > 0 ? sum / frames : 0f)).Append(",\"frame_ms_p95\":").Append(F(p95)).Append(",\"frame_ms_median\":").Append(F(median)).Append(",\"frame_ms_worst\":").Append(F(worst))
              .Append(",\"sim_step_ms_avg\":").Append(F(stepAvg)).Append(",\"sim_step_ms_worst\":").Append(F(stepWorst)).Append(",\"steps\":").Append(steps)
              .Append(",\"fill_ms_avg\":").Append(F(fillAvg)).Append(",\"fill_ms_worst\":").Append(F(fillWorst))
              .Append(",\"behind_ticks\":").Append(F(behind)).Append(",\"dropped_ticks\":").Append(F(dropped))
              .Append(",\"instances_drawn\":").Append(InstancesDrawn);
            long calls = drawCalls.Valid ? Recent(drawCalls) : 0;
            if (drawCalls.Valid) sb.Append(",\"draw_calls\":").Append(calls);
            if (batches.Valid) sb.Append(",\"batches\":").Append(Recent(batches));
            if (setPass.Valid) sb.Append(",\"setpass_calls\":").Append(Recent(setPass));
            sb.Append(",\"vsync\":").Append(QualitySettings.vSyncCount).Append(",\"target_fps\":").Append(Application.targetFrameRate);
            if (timed > 0)
                sb.Append(",\"cpu_main_ms\":[").Append(F((float)(tMain / timed))).Append(',').Append(F((float)wMain)).Append(']')
                  .Append(",\"cpu_render_ms\":[").Append(F((float)(tRender / timed))).Append(',').Append(F((float)wRender)).Append(']')
                  .Append(",\"gpu_ms\":[").Append(F((float)(tGpu / timed))).Append(',').Append(F((float)wGpu)).Append(']')
                  .Append(",\"frame_cost_ms\":[").Append(F((float)(tCost / timed))).Append(',').Append(F((float)wCost)).Append(']');
            Latest.GpuMs = timed > 0 ? (float)(tGpu / timed) : 0f; Latest.CostMs = timed > 0 ? (float)(tCost / timed) : 0f; Latest.DrawCalls = calls;
            tMain = tRender = tGpu = tCost = wMain = wRender = wGpu = wCost = 0.0; timed = 0;
            // The frame's parts, average and worst per frame over the sample.
            sb.Append(",\"parts\":{");
            string slowest = null; float slowestMs = -1f;
            for (int i = 0; i < (int)Part.Count; i++)
            {
                float avg = frames > 0 ? Ms(partSum[i]) / frames : 0f, w = Ms(partWorst[i]);
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(PartNames[i]).Append("\":[").Append(F(avg)).Append(',').Append(F(w)).Append(']');
                if (avg > slowestMs) { slowestMs = avg; slowest = $"{PartNames[i]} {avg:0.0} ms"; }
                partSum[i] = 0; partWorst[i] = 0;
            }
            sb.Append('}');
            sb.Append(",\"who\":\"").Append(Tool ? "tool" : "player").Append('"');
            float monoHeap = 0f, rss = 0f, cpu = float.NaN;
            if (memory)
            {
                const float MB = 1024f * 1024f;
                monoHeap = Profiler.GetMonoHeapSizeLong() / MB;
                int threads = -1; long rssBytes = 0;
                try
                {
                    var p = Process.GetCurrentProcess();
                    rssBytes = p.WorkingSet64; threads = p.Threads.Count;
                    var cpuNow = p.TotalProcessorTime; double at = Time.realtimeSinceStartupAsDouble;
                    if (at > lastCpuAt) cpu = (float)((cpuNow - lastCpu).TotalSeconds / (at - lastCpuAt) * 100.0);
                    lastCpu = cpuNow; lastCpuAt = at;
                }
                catch (Exception) { }
                rss = rssBytes / MB;
                sb.Append(",\"mono_heap_mb\":").Append(F(monoHeap)).Append(",\"mono_used_mb\":").Append(F(Profiler.GetMonoUsedSizeLong() / MB))
                  .Append(",\"unity_alloc_mb\":").Append(F(Profiler.GetTotalAllocatedMemoryLong() / MB)).Append(",\"unity_reserved_mb\":").Append(F(Profiler.GetTotalReservedMemoryLong() / MB))
                  .Append(",\"rss_mb\":").Append(F(rss)).Append(",\"gc0\":").Append(GC.CollectionCount(0)).Append(",\"cpu_percent\":").Append(F(cpu)).Append(",\"threads\":").Append(threads);
                for (int i = 0; i < MemoryCounters.Length; i++)
                {
                    if (!memoryRecorders[i].Valid) continue;
                    long v = memoryRecorders[i].LastValue;
                    sb.Append(",\"").Append(MemoryFields[i]).Append("\":");
                    if (MemoryFields[i].EndsWith("_mb")) sb.Append(F(v / MB)); else sb.Append(v);
                }
                Latest.MonoHeapMb = monoHeap; Latest.RssMb = rss; Latest.CpuPercent = cpu;
            }
            if (pending != null) Finish(null);
            pending = sb; pendingSince = Time.unscaledTime;

            Latest.FrameMs = frames > 0 ? sum / frames : 0f; Latest.FrameP95Ms = p95; Latest.FrameMedianMs = median; Latest.FrameWorstMs = worst; Latest.Fps = Latest.FrameMs > 0f ? 1000f / Latest.FrameMs : 0f;
            Latest.SimStepMs = stepAvg; Latest.SimWorstMs = stepWorst; Latest.BehindTicks = behind; Latest.Slowest = slowest;
            if (cur != null) { Latest.BeltItems = cur.BeltItemCount; Latest.Enemies = cur.Enemies.High; }
            Latest.Instances = InstancesDrawn; Latest.Tag = tag; SamplesWritten++;
            pendingLog = ($"perf: {(tag != null ? "[" + tag + "] " : "")}{frames} frames, {Latest.FrameMs:0.0} ms average, p95 {p95:0.0}, worst {worst:0.0}; sim step {stepAvg:0.00} ms, worst {stepWorst:0.0}, {steps} steps, behind {behind:0.0}, dropped {dropped:0}; slowest part {slowest}" +
                      (memory ? $"; memory mono heap {monoHeap:0} MB, resident {rss:0} MB, cpu {F(cpu)} %, GC {GC.CollectionCount(0)}" : ""));
            AskSimParts();
        }
    }
}
