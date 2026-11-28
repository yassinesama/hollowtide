using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "litternight" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_litternight = Scene("litternight", "maps/test-flat-arena", "proof", "-", "150", p => p.LitterNightScene());

        // litternight (19 Nov, design: the battlefield's cost): a thousand runners at loaded arrow towers, 25 s each with the litter on
        // (arrows and bodies kept) and off (the old 1.2 s arrows and 3 s bodies); frame times from Time.unscaledDeltaTime, then a dawn,
        // pictured: the field at the night's end and the same field at dawn.
        IEnumerator LitterNightScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/litternight" : "../../../../Logs/litternight");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            foreach (var it in new[] { "wood", "plank", "block", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            int towers = 0;
            foreach (var at in new[] { new Vector2(hx - 6f, hy - 6f), new Vector2(hx + 6f, hy - 6f), new Vector2(hx, hy - 9f), new Vector2(hx - 10f, hy - 2f), new Vector2(hx + 10f, hy - 2f) })
            { Vector2? p = null; yield return PlaceFirst("arrow_tower", Around(at, 2f, 2), v => p = v); if (p != null) towers++; }
            yield return new WaitForSeconds(5f);
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 14f), 40f); }
            var results = new List<string>();
            foreach (bool on in new[] { true, false })
            {
                WorldGame.SetLitter(on);
                Send(new DebugKillAllEnemies(), "clear");
                Send(new DebugFillHoppers(), "towers loaded");
                yield return new WaitForSeconds(1f);
                for (int g = 0; g < 10; g++) Spawn("runner", hx - 18f + g * 4f, hy - 30f, 100, 1f);
                float sum = 0f, worst = 0f; int n = 0; var frames = new List<float>();
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 25f)
                {
                    if (n % 120 == 0) Send(new DebugFillHoppers(), "refill");
                    yield return null;
                    float ms = Time.unscaledDeltaTime * 1000f; sum += ms; worst = Mathf.Max(worst, ms); n++; frames.Add(ms);
                }
                frames.Sort(); float p95 = frames.Count > 0 ? frames[(int)(frames.Count * 0.95f)] : 0f;
                // The field full: every runner left falls at once (bodies to the cap), then 8 s of the field drawn, CPU timed.
                Send(new DebugKillAllEnemies(), "all fall");
                yield return new WaitForSeconds(1.5f);
                var lproc = System.Diagnostics.Process.GetCurrentProcess(); lproc.Refresh();
                double lc0 = lproc.TotalProcessorTime.TotalMilliseconds; float lw0 = Time.realtimeSinceStartup;
                yield return new WaitForSeconds(8f);
                lproc.Refresh();
                float fieldCpu = (float)((lproc.TotalProcessorTime.TotalMilliseconds - lc0) / ((Time.realtimeSinceStartup - lw0) * 1000.0));
                int bodies = WorldGame.Current.Crowd != null ? WorldGame.Current.Crowd.CorpseCount : 0;
                results.Add($"litter {(on ? "on" : "off")}: fighting {n} frames, average {sum / Mathf.Max(1, n):0.0} ms (capped 30 fps), p95 {p95:0.0}, worst {worst:0.0}; after all fell: {bodies} bodies and {WorldGame.StuckShown} arrows drawn, process CPU {fieldCpu * 100f:0}% of a core");
                Debug.Log($"parade {scene}: {results[results.Count - 1]}");
                if (on)
                {
                    Photo(System.IO.Path.Combine(dir, "1-the-field-at-the-nights-end.png"));
                    yield return new WaitForEndOfFrame();
                    Send(new DebugKillAllEnemies(), "night over");
                    yield return new WaitForSeconds(1f);
                    Send(new DebugSetPhase { phase = "Day" }, "dawn");
                    yield return new WaitForSeconds(2.5f);
                    Photo(System.IO.Path.Combine(dir, "2-the-same-field-at-dawn.png"));
                    yield return new WaitForEndOfFrame();
                    int left = WorldGame.Current.Crowd != null ? WorldGame.Current.Crowd.CorpseCount : 0;
                    Check("the battlefield is cleared at dawn", left == 0 && WorldGame.StuckShown == 0, $"{left} bodies and {WorldGame.StuckShown} arrows left after dawn; 1 and 2 pictured");
                    Send(new DebugSetPhase { phase = "Night" }, "night again");
                    yield return new WaitForSeconds(1f);
                }
            }
            WorldGame.SetLitter(true);
            Check("the battlefield's cost on a thousand runner night", towers > 0, $"{towers} towers; " + string.Join("; ", results));
        }
    }
}
