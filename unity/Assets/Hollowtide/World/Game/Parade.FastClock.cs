using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-436 (his order 28 Nov: the picture checks much faster): a proof scene on the FAST CLOCK plays the game a fixed 30th of a second per
    // drawn frame instead of in real seconds, so it runs as fast as frames draw. It uses the paced clock the filmvideo scene already uses
    // (SimRunner.BeginPacedClock): the sim thread follows that clock, and the scene waits each frame until the sim has caught up, so a frame
    // sees the ticks that belong to its time. Unity's own game time (WaitForSeconds, Time.time) moves the same 30th a frame through
    // Time.captureDeltaTime, so a wait for a game moment and the sim agree. The game itself is untouched: only a scene named below turns it on.
    //
    // WHICH scenes: only those listed here, a step at a time (each added after its waits were read). A scene stays on the REAL clock when it
    // measures real time (perf*, filmvideo, the pace and speed scenes) or when a limit guards a hang (WaitFor limits, Time.realtimeSinceStartup
    // reads): those are real seconds on purpose and need no change.
    public sealed partial class Parade
    {
        static readonly HashSet<string> FastClockScenes = new HashSet<string> { "fletcherline", "lumbermachine", "garrisonday" };
        const float FastStep = 1f / 30f;
        const float CatchUpLimitSeconds = 0.05f;   // real seconds a frame waits for the sim thread before it goes on

        bool fastClockOn;

        // The scene's body, with the fast clock running beside it when its name is in the list above.
        IEnumerator WithFastClock(IEnumerator body)
        {
            if (!FastClockScenes.Contains(scene)) return body;
            return RunFast(body);
        }

        IEnumerator RunFast(IEnumerator body)
        {
            Debug.Log($"parade {scene}: fast clock on, {FastStep * 1000f:0.#} ms of game time a frame");
            fastClockOn = true;
            Time.captureDeltaTime = FastStep;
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
                at += FastStep;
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
        }
    }
}
