using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "dragon" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_dragon = Scene("dragon", "maps/test-flat-arena", "proof", "-", "-", p => p.DragonScene());

        // dragon (19 Nov, feel d99ab24a, the winged bone dragon, 8 m): by day it walks on (BossArrived by day: its own roar asked,
        // sim efec262c), breathes on a wooden storehouse, pictured from the side and from his camera; then again at night.
        IEnumerator DragonScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/dragon" : "../../../../Logs/dragon");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "none"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            Vector2? store = null;
            yield return PlaceFirst("storehouse", Around(new Vector2(hx, hy - 10f), 4f, 3), v => store = v);
            yield return new WaitForSeconds(3f);
            SoundPlayer.RowsAsked.Clear();
            int breaths = 0; Vector3 firstAt = default;
            void OnBreath(int id, Vector3 at, float a, float b2, float c) { breaths++; if (breaths == 1) firstAt = at; }
            FeelHooks.FireBreath += OnBreath;
            int dk = IndexOfName(runner.Sim.EnemyNames, "bone_dragon");
            Vector2 Dragon() { var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == dk) return new Vector2(en.X[i], en.Y[i]); return new Vector2(float.NaN, 0f); }
            for (int pass = 0; pass < 2; pass++)
            {
                string when = pass == 0 ? "day" : "night";
                if (pass == 1) { Send(new DebugKillAllEnemies(), "clear"); yield return new WaitForSeconds(1f); Send(new DebugSetPhase { phase = "Night" }, "night"); yield return new WaitForSeconds(1f); }
                int b0 = breaths, flames0 = BossLook.BreathFrames;
                Spawn("bone_dragon", hx + 4f, hy - 26f, 1, 1f);   // 11:20 run: 34 m south was off the arena, "blocked"
                yield return new WaitForSeconds(3f);
                var d = Dragon();
                if (!float.IsNaN(d.x)) { rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(d.x, d.y, 3f), 30f); }
                for (int f = 0; f < 15; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, $"{pass * 3 + 1}-{when}-walking-side.png"));
                yield return new WaitForEndOfFrame();
                // 11:28 run: its first breath came during the walking picture and the breath pictures were taken after it ended: wait
                // for a breath that starts from here (it breathes every few seconds while the storehouse stands).
                int bNow = breaths;
                yield return WaitFor(() => breaths > bNow, 40f);
                if (breaths == bNow) Debug.Log($"parade {scene}: {when}: no breath after the walking picture within 40 s");
                d = Dragon();
                if (!float.IsNaN(d.x)) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(d.x, d.y), 40f); }
                for (int f = 0; f < 6; f++) yield return null;   // the camera there, well inside the 1.5 s breath
                Debug.Log($"parade {scene}: {when} play camera picture at {Time.time:0.00}, breath until {BossLook.LastBreathUntil:0.00}, last drawn {BossLook.LastBreathDrawnAt:0.00}");
                Photo(System.IO.Path.Combine(dir, $"{pass * 3 + 2}-{when}-breath-play-camera.png"));
                yield return new WaitForEndOfFrame();
                if (!float.IsNaN(d.x)) { rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(d.x, d.y, 3f), 22f); }
                for (int f = 0; f < 4; f++) yield return null;
                Debug.Log($"parade {scene}: {when} side picture at {Time.time:0.00}, breath until {BossLook.LastBreathUntil:0.00}, last drawn {BossLook.LastBreathDrawnAt:0.00}");
                Photo(System.IO.Path.Combine(dir, $"{pass * 3 + 3}-{when}-breath-side.png"));
                yield return new WaitForEndOfFrame();
                Debug.Log($"parade {scene}: {when} breath drawn on {BossLook.BreathFrames} frames, {BossLook.BreathNoMarks} without marks, mouth {BossLook.LastMouth}");
                Check($"the winged bone dragon's flame is drawn by {when}", BossLook.BreathFrames > flames0 + 5, $"{BossLook.BreathFrames - flames0} frames with flames, mouth at {BossLook.LastMouth}");
                Check($"the winged bone dragon breathes fire by {when}", breaths > b0, $"{breaths - b0} breaths; storehouse {(store.HasValue ? "placed" : "not placed")}; first breath from ({firstAt.x:0.0}, {firstAt.y:0.0}, {firstAt.z:0.0}); pictures {pass * 3 + 1} to {pass * 3 + 3}");
            }
            FeelHooks.FireBreath -= OnBreath;
            Check("every skinned boss model has its clips loaded", BossLook.ClipReport(out bool clipsOk) is string clipText && clipsOk, BossLook.ClipReport(out _));
            int roar = 0; foreach (var kv in SoundPlayer.RowsAsked) if (kv.Key.StartsWith("BossArrived")) roar += kv.Value;
            Check("a boss walking on by day asks for its own roar", roar > 0, $"BossArrived rows asked {roar} (one by day; by night the wave's roar covers it if it came with its wave)");
        }
    }
}
