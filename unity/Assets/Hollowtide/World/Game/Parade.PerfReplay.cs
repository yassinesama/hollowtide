using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "perfstress" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_perfreplay = Scene("perfreplay", "maps/valley", "small", "-", "1500", p => p.PerfReplayScene());
        internal static readonly bool Scene_perfstress = Scene("perfstress", "maps/test-flat-arena", "proof", "-", "-", p => p.PerfReplayScene(stress: true));

        // perfstress (14 Nov, Yassine: "the same as the last night but double the wave, so probably 4k"): the same replay, then dusk of his last
        // night with every swarm of that night doubled (DebugWaveMultiplier 2), measured 5 minutes through the attack. Run with -enemycap 4500.
        IEnumerator PerfReplayScene(bool stress = false)
        {
            var path = HisLogPath(WinterSlow);
            if (path == null) { Check("winter game", false, "fixture not found (set HOLLOWTIDE_REPO)"); yield break; }
            var log = Hollowtide.Game.CommandLog.Read(System.IO.File.ReadAllLines(path));
            int end = Mathf.Max(log.EndTick, log.Commands.Count > 0 ? log.Commands[log.Commands.Count - 1].tick : 0);
            float t0 = Time.realtimeSinceStartup;
            bool ok = false;
            // The build circle off for the replay (14 Nov: 25 of his commands were refused too_far_at_night where the replayed hero stood
            // elsewhere, so the base came out weaker than his and the enemies reached the cap); his circle back before measuring.
            yield return host.StartCoroutine(HisGameUpTo(end + 1, r => ok = r, int.MaxValue, WinterSlow, peace: false, wait: 900f, anywhere: true));
            string back = null;
            yield return host.StartCoroutine(AskSim(sim => { var hero = sim.Content.Hero; return sim.Apply(new Hollowtide.Game.DebugBuildRadius(hero.BuildRadius / Hollowtide.Game.GameContent.TileSize)).Ok ? "circle back" : "circle not set"; }, a => back = a));
            Debug.Log($"parade {scene}: his game replayed to tick {end} in {Time.realtimeSinceStartup - t0:0} s");
            if (!ok) yield break;
            string where = null;
            yield return host.StartCoroutine(AskSim(sim => $"tick {sim.TickCount}, day {sim.State.Clock.Day} phase {sim.State.Clock.Phase}, belt tiles {sim.State.BeltTiles.Count}", a => where = a));
            Debug.Log($"parade {scene}: measuring from {where}");
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 46f); }
            // -waitkey: the replayed game stands paused until a key is pressed, so the measurement starts when someone is watching.
            if (System.Array.IndexOf(TestRun.Args, "-waitkey") >= 0)
            {
                runner.SetSpeed(0);
                caption ??= host.gameObject.AddComponent<WatchCaption>();
                caption.Show($"His winter game is ready ({where}). Press any key to start 5 minutes of measuring.");
                Debug.Log($"parade {scene}: waiting for a key");
                while (!Input.anyKeyDown) yield return null;
                caption.Show("Measuring: 5 minutes at speed 1.");
            }
            if (stress)
            {
                // Dusk now, so this night's waves come at once, each swarm twice its count.
                UiResult? wave = null, dusk = null;
                ui.Send(new DebugWaveMultiplier { multiplier = 2f }, r => wave = r);
                ui.Send(new DebugSetPhase { phase = "Dusk" }, r => dusk = r);
                runner.SetSpeed(1);
                yield return WaitFor(() => wave != null && dusk != null, 10f);
                Check("stress: the wave doubled, dusk now", wave != null && wave.Value.ok && dusk != null && dusk.Value.ok, $"wave x2 {(wave?.ok ?? false)}, dusk {(dusk?.ok ?? false)}");
                Debug.Log($"parade {scene}: enemy cap {Cur.Enemies.Alive.Length} slots, night preview {string.Join(", ", System.Linq.Enumerable.Range(0, Cur.NightCount).Select(i => $"{Cur.NightTotal[i]} of kind {Cur.NightKind[i]}"))}");
            }
            runner.SetSpeed(1);

            for (int minute = 1; minute <= 5; minute++)
            {
                yield return new WaitForSeconds(60f);
                var c = Cur;
                int alive = 0; for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) alive++;
                Debug.Log($"parade {scene}: minute {minute}, tick {c.Tick}, day {c.Day} phase {c.Phase} season {c.Season}, enemies alive {alive}, belt items {c.BeltItemCount}, frame {PerfLog.Latest.FrameMs:0.0} ms (worst {PerfLog.Latest.FrameWorstMs:0}), sim step {PerfLog.Latest.SimStepMs:0.00} ms (worst {PerfLog.Latest.SimWorstMs:0}), behind {PerfLog.Latest.BehindTicks:0.0} ticks, resident {PerfLog.Latest.RssMb:0} MB");
            }
            string run = RunLog.CurrentPath;
            string perf = run != null && run.EndsWith(".jsonl") ? run.Substring(0, run.Length - 6) + ".perf.jsonl" : null;
            int samples = 0;
            if (perf != null && System.IO.File.Exists(perf))
                using (var f = new System.IO.FileStream(perf, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
                using (var rd = new System.IO.StreamReader(f)) foreach (var l in rd.ReadToEnd().Split('\n')) if (l.Contains("\"kind\":\"sample\"")) samples++;
            Check("winter game measured", samples >= 55, $"{samples} samples in {perf ?? "no perf file"}");
        }
    }
}
