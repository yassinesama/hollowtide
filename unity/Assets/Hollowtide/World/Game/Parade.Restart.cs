using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "restart" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_restart = Scene("restart", "maps/test-flat-arena", "-", "-", "-", p => p.RestartScene());

        IEnumerator RestartScene()
        {
            var first = WorldGame.Current;
            first.Flash(WorldKit.ToWorld(0f, 0f), Color.white, 0.3f);
            yield return new WaitForSeconds(1f);
            int runBefore = runner.RunNumber;
            bool done = false;
            ui.Restart(() => done = true);
            yield return WaitFor(() => done && runner.RunNumber != runBefore && WorldGame.Current != null && runner.Cur != null, 20f);
            Check("second run", runner.RunNumber != runBefore, $"run {runBefore} then {runner.RunNumber}");
            yield return new WaitForSeconds(1f);   // the world rebuilt on its next frame
            WorldGame.Current.Flash(WorldKit.ToWorld(2f, 0f), Color.white, 0.3f);
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(4f);
        }
    }
}
