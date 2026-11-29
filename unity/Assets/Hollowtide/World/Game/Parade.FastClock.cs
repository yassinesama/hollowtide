using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-436 (his order 28 Nov: the picture checks much faster): a proof scene on the FAST CLOCK plays the game half a rules tick of game time per
    // drawn frame instead of in real seconds, so it runs as fast as frames draw. It uses the paced clock the filmvideo scene already uses
    // (SimRunner.BeginPacedClock): the sim thread follows that clock, and the scene waits each frame until the sim has caught up, so a frame
    // sees the ticks that belong to its time. Unity's own game time (WaitForSeconds, Time.time) moves the same step a frame through
    // Time.captureDeltaTime, so a wait for a game moment and the sim agree. The game itself is untouched: only a scene named below turns it on.
    //
    // WHICH scenes: only those listed here, a step at a time (each added after its waits were read). A scene stays on the REAL clock when it
    // measures real time (perf*, filmvideo, the pace and speed scenes) or when a limit guards a hang (WaitFor limits, Time.realtimeSinceStartup
    // reads): those are real seconds on purpose and need no change.
    public sealed partial class Parade
    {
        static readonly HashSet<string> FastClockScenes = new HashSet<string> { "fletcherline", "lumbermachine", "garrisonday" };
        // One frame is HALF a rules tick of game time (a tick is 1/20 s; at speed 2 or 3 a frame is that share of a tick). So a frame holds at
        // most one tick: the drawing reads one snapshot a frame and a frame with two ticks lost the first one's events (the 28 Nov proof:
        // lumbermachine saw a piece jump). And a drawn piece moves at most half a tick between two frames (0.125 m at belt speed, 5 m/s),
        // under the quarter tile the checks allow: a whole tick a frame moved it exactly 0.25 m, right on that limit (batch 2). Frame
        // ends lie on tick ends every second frame, so the drawn pieces do not jump between ticks either.
        const float FastTick = 0.05f;
        const float CatchUpLimitSeconds = 0.05f;   // real seconds a frame waits for the sim thread before it goes on
        // parade.sh starts every proof window with -fps 30 (18 Nov, so a test game takes little of the graphics chip), and at 30 frames a second a
        // game that moves a tick (a 20th) per frame runs 2/3 of real time (the 28 Nov proof: fletcherline 301 s, no gain). The fast clock lifts that to
        // this ceiling, still a cap and not unlimited, and puts the old one back when the scene ends. FrameCap holds a scripted run at 60, so
        // in practice a scene runs at 60 frames a tick each: three times real time.
        const int FastFps = 120;
        int fpsBefore, syncBefore;

        bool fastClockOn;

        // The scene's body, with the fast clock running beside it when its name is in the list above.
        IEnumerator WithFastClock(IEnumerator body)
        {
            if (!FastClockScenes.Contains(scene)) return body;
            return RunFast(body);
        }

        IEnumerator RunFast(IEnumerator body)
        {
            Debug.Log($"parade {scene}: fast clock on, half a rules tick of game time a frame");
            fastClockOn = true;
            fpsBefore = Application.targetFrameRate; syncBefore = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = FastFps;
            Time.captureDeltaTime = FastTick * 0.5f;
            double at = runner.BeginPacedClock();
            var pump = host.StartCoroutine(PumpFastClock(at));
            yield return host.StartCoroutine(body);
            fastClockOn = false;
            yield return pump;
        }

        IEnumerator PumpFastClock(double at)
        {
            while (fastClockOn)
            {
                float step = FastTick * 0.5f / Mathf.Max(1, runner.Speed);
                Time.captureDeltaTime = step;   // game time and the sim's clock move together, its share of half a tick a frame
                at += step;
                runner.PacedClockTo(at);
                // BehindTicks alone can still hold the picture from before the clock moved (a stale zero), so first wait for two whole passes of
                // the sim thread: the one running now may have read the old clock, the next one reads the new.
                int passes = runner.LoopsDone;
                float since = Time.realtimeSinceStartup;
                while ((runner.LoopsDone < passes + 2 || runner.BehindTicks > 0.01f) && Time.realtimeSinceStartup - since < CatchUpLimitSeconds) System.Threading.Thread.Sleep(1);
                yield return null;
            }
            runner.EndPacedClock();
            Time.captureDeltaTime = 0f;
            QualitySettings.vSyncCount = syncBefore; Application.targetFrameRate = fpsBefore;
        }
    }
}
