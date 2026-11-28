using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "bloodmoon" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_bloodmoon = Scene("bloodmoon", "maps/abbey", "proof", "-", "-", p => p.BloodMoonScene());

        // 19 Nov night (design, batch 29): a catapult spawned OUT of reach behind a closed stone wall (the batch 28 setup, 23 m from the
        // tower, its spot 22 m): it should walk up to a spot in reach and throw over the wall. Reported apart: is sim's fix needed?
        // 19 Nov (Yassine via design: "Aerial attack spotted" for bats and kites, ui 5104715d, world ceb9f493): bats sent at the base in
        // two groups 2 s apart. The air alert must come on while they fly at a building, its voice said once for both groups (6 s apart
        // at most), and go off when they are dead.
        // ghostslope -map maps/abbey (19 Nov, Yassine: "The ghost on a slope isn't showing properly, it shows inside the floor"): the
        // steepest spot near the first plateau's ramp, then a tower, a trap, a belt and a wall ghost there and on flat ground, pictured
        // from the play camera. Fails when a footprint's height (Ghost.FootHeight, what ui stands the ghost on) is under any ground
        // point of its footprint, and when a tower placed on the ramp stands lower than the ground under it.
        // bossalert (19 Nov, Yassine via design: "<Boss name> is coming. Get ready", sim 8de1285d rules 75): a bone hound set on the
        // coming night, then dusk. "boss_coming" must come on once with the boss's kind id (ui's picture), then "boss_here" once the
        // hound is on the map, "boss_coming" off by then. Pictured each time.
        // bloodmoon -map maps/abbey (19 Nov, sim rules 77, ui 0fa94b62): the abbey's blood moon is night 12. Skip to day 12's dusk:
        // "blood_moon" must come on (ui's "Blood moon tonight") and go off when the day comes.
        IEnumerator BloodMoonScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && UiGameBridge.Current != null, 30f);
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/bloodmoon" : "../../../../Logs/bloodmoon");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            bool On() { foreach (var a in UiGameBridge.Current.ActiveAlerts) if (a.kind == "blood_moon") return true; return false; }
            for (int i = 0; i < 16 && Cur.Day < BloodNight; i++) { int d0 = Cur.Day; Send(new DebugSkipNight(), "skip"); yield return WaitFor(() => Cur.Day > d0, 6f); yield return new WaitForSeconds(0.3f); }
            Debug.Log($"parade {scene}: day {Cur.Day}, moon {Cur.Moon}");
            if (Cur.Day != BloodNight) { Check("a blood moon alert at dusk", false, $"SETUP FAILED: day {Cur.Day}, not {BloodNight}"); yield break; }
            bool before = On();
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return WaitFor(On, 10f);
            bool on = On();
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 40f); }
            yield return new WaitForSeconds(2f);
            Photo(System.IO.Path.Combine(dir, "1-blood-moon-alert.png"));
            yield return new WaitForEndOfFrame();
            Check("at the dusk of a blood moon night the blood moon alert comes on", !before && on, $"before {before}, after dusk {on}, moon {Cur.Moon}; 1-blood-moon-alert.png");
            Send(new DebugSkipNight(), "to day");
            yield return WaitFor(() => !On(), 8f);
            Check("the blood moon alert goes off when the day comes", !On(), $"day {Cur.Day}, still on {On()}");
        }
    }
}
