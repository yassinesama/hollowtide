using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "baselooks" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_baselooks = Scene("baselooks", "maps/test-flat-arena", "proof", "front", "300", p => p.BaseLooksScene());

        // baselooks -map maps/test-flat-arena (16 Nov, Yassine's main base, design wants one picture per level from play height before any
        // polish): the Hearthfire shown at each of its 5 looks (WorldGame.CoreStage), from the game's own camera at play distance, two
        // sides; then the ember drake beside a wooden wall, pictured while it breathes (BossLook's "boss breath" line), so its 0.6 size reads.
        IEnumerator BaseLooksScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/baselooks" : "../../../../Logs/baselooks");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            var hidden = new List<Canvas>();
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled) { cv.enabled = false; hidden.Add(cv); }
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            IEnumerator Shot(string name, Vector3 at, float distance, float yaw)
            {
                rig.Yaw = yaw; rig.Jump(at, distance);
                for (int f = 0; f < 25; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {name}");
            }
            for (int lv = 1; lv <= 5; lv++)
            {
                WorldGame.CoreStage = lv;
                yield return Shot($"level-{lv}-play-height", hearth, 30f, 0f);
                yield return Shot($"level-{lv}-close", hearth, 14f, 35f);
            }
            WorldGame.CoreStage = 0;
            foreach (var cv in hidden) if (cv != null) cv.enabled = true;
            // The drake beside a wooden wall, breathing.
            bool breathed = false; float breathAt = -1f;
            void Hear(string text, string stack, LogType type) { if (!breathed && text.StartsWith("boss breath:")) { breathed = true; breathAt = Time.time; } }
            Application.logMessageReceived += Hear;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 6f, hy + 12f), to = new Vector2(hx + 6f, hy + 12f) }, "wall");
            yield return new WaitForSeconds(1f);
            Spawn("ember_drake", hx, hy + 22f, 1, 1f);
            yield return WaitFor(() => breathed, 40f);
            Application.logMessageReceived -= Hear;
            Check("the drake breathed", breathed, breathed ? "a breath seen" : "no breath within 40 s");
            if (breathed)
            {
                yield return new WaitForSeconds(0.35f);   // the stream out to its length
                int k = IndexOfName(runner.Sim.EnemyNames, "ember_drake"), at = -1;
                { var c = Cur; for (int i = 0; k >= 0 && i < c.Enemies.High; i++) if (c.Enemies.Alive[i] && c.Enemies.Kind[i] == k) { at = i; break; } }
                var where = at >= 0 ? WorldKit.ToWorld(Cur.Enemies.X[at], Cur.Enemies.Y[at]) : WorldKit.ToWorld(hx, hy + 14f);
                Pause();
                yield return Shot("drake-breath-by-wall", where, 18f, 60f);
            }
            Check("five base looks pictured", System.IO.File.Exists(System.IO.Path.Combine(dir, "level-5-close.png")), dir);
        }
    }
}
