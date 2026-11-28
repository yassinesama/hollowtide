using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "bossalert" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_bossalert = Scene("bossalert", "maps/test-flat-arena", "proof", "-", "-", p => p.BossAlertScene());

        IEnumerator BossAlertScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && UiGameBridge.Current != null, 30f);
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/bossalert" : "../../../../Logs/bossalert");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            yield return new WaitForSeconds(0.5f);
            // 16:50 run: a debug "next night" count is not a boss night to the sim (no BossComing). Night 3 of the waves file brings a
            // bone hound: skip to day 3, then dusk.
            for (int i = 0; i < 6 && Cur.Day < 3; i++) { int d0 = Cur.Day; Send(new DebugSkipNight(), "skip"); yield return WaitFor(() => Cur.Day > d0, 6f); yield return new WaitForSeconds(0.5f); }
            Debug.Log($"parade {scene}: day {Cur.Day}");
            if (Cur.Day != 3) { Check("at dusk before a boss night the boss coming alert shows once, with the boss's kind", false, $"SETUP FAILED: day {Cur.Day}, not 3"); yield break; }
            int coming = 0, here = 0;
            void OnAlert(string what) { if (what == "boss_coming") coming++; else if (what == "boss_here") here++; }
            UiGameBridge.Alerted += OnAlert;
            bool On(string kind) { foreach (var a in UiGameBridge.Current.ActiveAlerts) if (a.kind == kind) return true; return false; }
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            yield return WaitFor(() => On("boss_coming"), 10f);
            bool comingOn = On("boss_coming"); string id = UiGameBridge.Current.BossComing;
            if (comingOn) { yield return new WaitForSeconds(0.5f); Photo(System.IO.Path.Combine(dir, "1-boss-coming.png")); yield return new WaitForEndOfFrame(); }
            Check("at dusk before a boss night the boss coming alert shows once, with the boss's kind", comingOn && coming == 1 && id == "bone_hound", $"on {comingOn}, said {coming}, BossComing '{id}'; 1-boss-coming.png");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return WaitFor(() => On("boss_here"), 60f);
            bool hereOn = On("boss_here");
            if (hereOn) { yield return new WaitForSeconds(0.5f); Photo(System.IO.Path.Combine(dir, "2-boss-here.png")); yield return new WaitForEndOfFrame(); }
            Check("when the boss appears the alert shows again at the boss, the coming one off", hereOn && here == 1 && !On("boss_coming"), $"here {hereOn}, said {here}, coming still on {On("boss_coming")}; 2-boss-here.png");
            UiGameBridge.Alerted -= OnAlert;
        }
    }
}
