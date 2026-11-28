using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "riftwake" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_riftwake = Scene("riftwake", "maps/abbey", "proof", "-", "-", p => p.RiftWakeScene());

        // 18 Nov (sim 1bffd715): a rift asleep until its opensNight (the abbey's rift_a, night 10 since 20 Nov) wakes at that dawn.
        // Pictured asleep, then the nights skipped to its waking (RiftWoke), pictured as it opens with the warning plate up.
        IEnumerator RiftWakeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/riftwake" : "../../../../Logs/riftwake");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            int sleeping = -1; for (int i = 0; i < Cur.RiftCount; i++) if (Cur.RiftDormant[i]) { sleeping = i; break; }
            if (sleeping < 0) { Check("a rift sleeps and then wakes", false, "no rift asleep at the start on this map"); yield break; }
            var at = runner.Map.Rifts[sleeping];
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(at.x, at.y), 24f); }
            yield return new WaitForSeconds(2f);
            Photo(System.IO.Path.Combine(dir, "1-rift-asleep.png")); yield return new WaitForEndOfFrame(); yield return null;
            var wg = WorldGame.Current; int woke0 = wg.RiftsWoken;
            // 20 Nov (stale since the abbey's sleeping rift wakes on night 10; it was night 2, and an hour of fast forward no longer
            // reaches it): night after night is skipped with the admin order (the night ends at once and dawn comes), up to 14, with
            // five seconds played after each (the camera stays on the rift); it stops the moment the rift wakes.
            for (int step = 0; step < 14 && wg.RiftsWoken == woke0 && Cur.RiftDormant[sleeping]; step++)
            {
                Send(new DebugSkipNight(), "on to the next dawn");
                bool d = false; runner.SetSpeed(0); runner.Advance(100, () => d = true);
                while (!d) yield return null;
                for (int f = 0; f < 3; f++) yield return null;
            }
            runner.SetSpeed(1);
            yield return new WaitForSeconds(1.2f);
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(at.x, at.y), 24f); }
            yield return new WaitForSeconds(0.8f);
            Photo(System.IO.Path.Combine(dir, "2-rift-woken.png")); yield return new WaitForEndOfFrame(); yield return null;
            Check("a rift sleeps and then wakes", !Cur.RiftDormant[sleeping] && Cur.RiftOpen[sleeping], $"rift {sleeping}: woke events {wg.RiftsWoken - woke0}, asleep now {Cur.RiftDormant[sleeping]}, warning plate {(ui.State.advice != null && ui.State.advice.warning ? ui.State.advice.line : "none")}");
        }
    }
}
