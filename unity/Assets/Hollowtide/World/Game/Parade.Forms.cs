using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "forms" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_forms = Scene("forms", "maps/abbey", "proof", "front", "200", p => p.FormsScene());

        // forms -map maps/abbey (16 Nov, monster forms; design: "the form must read from PLAY HEIGHT on the abbey at real night"):
        // the same group of 12 runners in the clearing at full night, pictured from his play height as a night, a full moon and a blood
        // moon body (CrowdRenderer.FormOverride: the sim gives one form a night), then the three side by side, then one close from
        // the front. The world's light is logged with each, so a picture taken before night has fallen says so.
        IEnumerator FormsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/forms" : "../../../../Logs/forms");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) cv.enabled = false;
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            yield return WaitFor(() => Cur.Phase == 2, 10f);
            yield return new WaitForSeconds(6f);   // the light eases over about 3 s
            float hx = Cur.HearthX, hy = Cur.HearthY;
            var at = WorldKit.ToWorld(hx, hy - 8f);
            string Light() => $"night mood {NightMood.Amount:0.00}, phase {Cur.Phase}, ambient {RenderSettings.ambientLight}";
            IEnumerator Group(float[] xs, System.Func<int, float, int?> forms, string file, float dist, float yaw)
            {
                Send(new DebugKillAllEnemies(), "clear");
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return new WaitForSeconds(0.8f);
                CrowdRenderer.FormOverride = forms;
                foreach (var x in xs) Spawn("runner", x, hy - 8f, 12 / xs.Length, 1f);
                yield return new WaitForSeconds(0.3f);
                Pause();
                rig.Yaw = yaw; rig.Jump(at, dist);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, file + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {file} ({Light()})");
            }
            // The night lasts only while enemies are out (the abbey's nights end when cleared: 18:19, the pictures after a clear came
            // out in day light). So the three groups come out together and stay; each picture aims at one of them.
            float play = rig.Distance > 20f ? rig.Distance : 40f;   // his own play height: the camera's distance as the game left it
            float[] gx = { hx - 7f, hx, hx + 7f };
            CrowdRenderer.FormOverride = (sl, x) => x < hx - 3.5f ? 1 : x < hx + 3.5f ? 2 : 3;
            // Stopped at once where they come in (18:35: during the wait for the light they ran to the fire and bunched there);
            // the light eases on the screen's own clock, so it reaches full night while the game stands still.
            foreach (var x in gx) Spawn("runner", x, hy - 9f, 6, 1f);
            yield return new WaitForSeconds(0.25f);
            Pause();
            Send(new DebugSetPhase { phase = "Night" }, "night again");
            yield return new WaitForSeconds(5f);
            IEnumerator Snap(string file, Vector3 aim, float dist, float yaw)
            {
                rig.Yaw = yaw; rig.Jump(aim, dist);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, file + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {file} ({Light()})");
            }
            yield return Snap("4-side-by-side-night-full-blood", WorldKit.ToWorld(hx, hy - 9f), play, 0f);
            yield return Snap("1-night-play-height", WorldKit.ToWorld(gx[0], hy - 9f), play * 0.6f, 0f);
            yield return Snap("2-full-moon-play-height", WorldKit.ToWorld(gx[1], hy - 9f), play * 0.6f, 0f);
            yield return Snap("3-blood-moon-play-height", WorldKit.ToWorld(gx[2], hy - 9f), play * 0.6f, 0f);
            // One close from the front: the runners face north to the fire, so the camera stands north of them looking south.
            yield return Snap("5-blood-moon-close-front", WorldKit.ToWorld(gx[2], hy - 9f), 10f, 180f);
            CrowdRenderer.FormOverride = null;
            Check("forms pictured at night", NightMood.Amount > 0.5f, Light());
        }
    }
}
