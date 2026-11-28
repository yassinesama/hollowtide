using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "perf" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_perf = Scene("perf", "maps/test-flat-arena", "-", "-", "-", p => p.PerfScene());

        // The perf log in the real app (14 Nov, Yassine: "add the logs about memory and cpu usage everywhere"): 40 s of play, then
        // <run>.perf.jsonl must hold a header and at least 6 samples with every field, frame and memory above 0, the frame's parts under the
        // frame, one memory sample; Player.log must have its perf lines; the UI's perf numbers must be filled. The last sample is printed.
        IEnumerator PerfScene()
        {
            int perfLines = 0;
            Application.logMessageReceived += (text, stack, type) => { if (text.StartsWith("perf: ")) perfLines++; };
            runner.SetSpeed(1); Send(new SetSpeed { speed = 1 }, "speed 1");
            yield return new WaitForSeconds(40f);
            string run = RunLog.CurrentPath;
            string path = run != null && run.EndsWith(".jsonl") ? run.Substring(0, run.Length - 6) + ".perf.jsonl" : null;
            Check("perf file", path != null && System.IO.File.Exists(path), path ?? "no run log");
            if (path == null || !System.IO.File.Exists(path)) yield break;
            string[] lines;
            using (var f = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
            using (var rd = new System.IO.StreamReader(f)) lines = rd.ReadToEnd().Split('\n').Where(l => l.Trim().Length > 0).ToArray();
            var header = lines.FirstOrDefault(l => l.Contains("\"kind\":\"header\""));
            var samples = lines.Where(l => l.Contains("\"kind\":\"sample\"")).Select(l => Newtonsoft.Json.Linq.JObject.Parse(l)).ToList();
            Check("perf header", header != null && header.Contains("\"sim\":") && header.Contains("\"who\":"), header ?? "none");
            Check("perf samples", samples.Count >= 6, $"{samples.Count} samples in {lines.Length} lines");
            string[] fields = { "t", "tick", "day", "phase", "season", "speed", "frames", "frame_ms_avg", "frame_ms_p95", "frame_ms_worst", "sim_step_ms_avg", "sim_step_ms_worst", "steps",
                "fill_ms_avg", "fill_ms_worst", "behind_ticks", "dropped_ticks", "belt_items", "enemies", "projectiles", "buildings", "units", "instances_drawn", "parts", "who" };
            var missing = samples.SelectMany(o => fields.Where(k => o[k] == null).Select(k => k)).Distinct().ToList();
            Check("perf fields", samples.Count > 0 && missing.Count == 0, missing.Count == 0 ? $"all {fields.Length} in every sample" : "missing " + string.Join(", ", missing));
            if (samples.Count == 0) yield break;
            var last = samples[samples.Count - 1];
            float frame = (float)last["frame_ms_avg"], partsSum = 0f;
            foreach (var kv in (Newtonsoft.Json.Linq.JObject)last["parts"]) partsSum += (float)kv.Value[0];
            Check("perf frame", frame > 0f && (int)last["frames"] > 0 && (int)last["steps"] > 0, $"frame {frame:0.00} ms over {last["frames"]} frames, sim step {(float)last["sim_step_ms_avg"]:0.000} ms over {last["steps"]} steps");
            Check("perf parts", partsSum > 0f && partsSum <= frame * 1.1f + 0.5f, $"parts {partsSum:0.00} ms of a {frame:0.00} ms frame");
            var simParts = samples.LastOrDefault(o => o["sim_parts"] != null)?["sim_parts"] as Newtonsoft.Json.Linq.JObject;
            Check("perf sim parts", simParts != null && simParts.Count == 8, simParts == null ? "no sample has sim_parts" : string.Join(", ", simParts.Properties().Select(pr => $"{pr.Name} {(float)pr.Value[0]:0.000} ms")));
            var mem = samples.LastOrDefault(o => o["rss_mb"] != null);
            Check("perf memory", mem != null && (float)mem["rss_mb"] > 0f && (float)mem["mono_heap_mb"] > 0f, mem == null ? "no memory sample" : $"resident {mem["rss_mb"]} MB, mono heap {mem["mono_heap_mb"]} MB, used {mem["mono_used_mb"]} MB, unity {mem["unity_alloc_mb"]} MB, cpu {mem["cpu_percent"]} %, threads {mem["threads"]}, GC {mem["gc0"]}");
            Check("perf in Player.log", perfLines >= 6, $"{perfLines} perf lines");
            var p = ui.State.perf;
            Check("perf for the UI", p != null && (p.simStepMs > 0f || p.rssMb > 0f || p.instances > 0), p == null ? "no perf in the UI state" : $"sim step {p.simStepMs:0.000} ms, resident {p.rssMb:0} MB, instances {p.instances}, slowest {p.slowest}");
            Debug.Log($"parade {scene} last sample: {last.ToString(Newtonsoft.Json.Formatting.None)}");
        }
    }
}
