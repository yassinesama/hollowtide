using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "fullmoon" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_fullmoon = Scene("fullmoon", "maps/abbey", "proof", "-", "-", p => p.FullMoonScene());

        // 19 Nov (sim rules 56): a full moon night: dusk set before the abbey's first full moon night, the moon rising and the night
        // light pictured, the FullMoonRose event counted (its howl plays from it, muted here).
        IEnumerator FullMoonScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/fullmoon" : "../../../../Logs/fullmoon");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            int rose = 0;
            void OnSeen(int type, int id, float amount) { if (type == 146) rose++; }
            WorldGame.EventSeen += OnSeen;
            // The abbey's full moons are nights 4 and 8: skip to day 4's dusk.
            // 01:07 run: three skips reached day 3 only; skip until day 4, each one waited for.
            for (int i = 0; i < 8 && Cur.Day < 4; i++) { int d0 = Cur.Day; Send(new DebugSkipNight(), "skip"); yield return WaitFor(() => Cur.Day > d0, 6f); yield return new WaitForSeconds(0.5f); }
            Debug.Log($"parade {scene}: day {Cur.Day}, moon {Cur.Moon}");
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return WaitFor(() => rose > 0 || Cur.Moon == 2, 10f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 40f); }
            yield return new WaitForSeconds(4f);
            Photo(System.IO.Path.Combine(dir, "1-full-moon-at-dusk.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("runner", Cur.HearthX + 4f, Cur.HearthY - 12f, 6, 1f);
            yield return new WaitForSeconds(4f);
            Photo(System.IO.Path.Combine(dir, "2-full-moon-night.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            WorldGame.EventSeen -= OnSeen;
            Check("a full moon rises at dusk and lights the night", Cur.Moon == 2 && WorldGame.Current.MoonShown > 0.5f,
                  (Cur.Day < 4 ? "SETUP FAILED: the scene never reached the full moon night (day 4); " : "")
                  + $"day {Cur.Day}, moon {Cur.Moon}, FullMoonRose seen {rose} times, moon drawn {WorldGame.Current.MoonShown:F2}");
        }
    }
}
