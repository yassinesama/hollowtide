using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "abbeydecor" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_abbeydecor = Scene("abbeydecor", "maps/abbey", "proof", "front", "200", p => p.AbbeyDecorScene());

        // abbeydecor -map maps/abbey -repomaps <copy>/content/maps (16 Nov, the abbey's decoration before it goes to content): the copy's
        // abbey.json carries unity/tools/abbey_decor.py's props; day light, no HUD, pictures from play height round the clearing (the
        // cathedral north, the trees on the cliffs) and one wide.
        IEnumerator AbbeyDecorScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/abbeydecor" : "../../../../Logs/abbeydecor");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            yield return new WaitForSeconds(1.5f);
            Pause();
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) cv.enabled = false;
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            IEnumerator Shot(string name, Vector3 at, float distance, float yaw)
            {
                rig.Yaw = yaw; rig.Jump(at, distance);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {name}");
            }
            yield return Shot("1-north-cathedral", WorldKit.ToWorld(0f, 18f), 34f, 0f);
            yield return Shot("2-from-the-fire-north", hearth, 40f, 0f);
            yield return Shot("3-from-the-fire-east", hearth, 40f, 90f);
            yield return Shot("4-from-the-fire-south", hearth, 40f, 180f);
            yield return Shot("5-from-the-fire-west", hearth, 40f, 270f);
            yield return Shot("6-wide", hearth, 95f, 0f);
            // The bone turrets at each rift, from play height at night (design: "pictures from play height at night").
            Send(new DebugSetPhase { phase = "Night" }, "night");
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            yield return new WaitForSeconds(1f);
            Pause();
            yield return new WaitForSeconds(4f);   // the light eases to night on the screen's clock
            if (runner.Map != null)
                for (int r = 0; r < runner.Map.Rifts.Count; r++)
                {
                    var (rid, rx, ry) = runner.Map.Rifts[r];
                    var toward = new Vector2(Cur.HearthX - rx, Cur.HearthY - ry).normalized;
                    var at = WorldKit.ToWorld(rx + toward.x * 6f, ry + toward.y * 6f);
                    yield return Shot($"7-bone-turrets-{rid}-night", at, 40f, Mathf.Atan2(-toward.x, -toward.y) * Mathf.Rad2Deg);
                    yield return Shot($"8-bone-turrets-{rid}-night-close", at, 16f, Mathf.Atan2(-toward.x, -toward.y) * Mathf.Rad2Deg);
                }
            Check("decoration pictured", System.IO.File.Exists(System.IO.Path.Combine(dir, "6-wide.png")), dir);
        }
    }
}
