using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "airalert" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_airalert = Scene("airalert", "maps/test-flat-arena", "proof", "-", "-", p => p.AirAlertScene());

        IEnumerator AirAlertScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && UiGameBridge.Current != null, 30f);
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/airalert" : "../../../../Logs/airalert");
            System.IO.Directory.CreateDirectory(dir);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "none"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            int said = 0; float firstSaid = -1f;
            void OnAlert(string what) { if (what == "air") { said++; if (firstSaid < 0f) firstSaid = Time.time; } }
            UiGameBridge.Alerted += OnAlert;
            bool AirOn() { foreach (var a in UiGameBridge.Current.ActiveAlerts) if (a.kind == "air") return true; return false; }
            Check("no air alert before any flyer", !AirOn() && said == 0, $"said {said}");
            // A building of ours besides the hearthfire (16:50 run: bats flying the road at the fire pick none, Chase 0).
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Vector2? camp = null;
            yield return PlaceFirst("storehouse", Around(new Vector2(hx + 8f, hy + 10f), 4f, 3), v => camp = v);   // a bat picks a building that is not a tower, never the fire
            if (camp == null) { Check("the air alert comes on while bats fly at a building, its voice once for two groups", false, "SETUP FAILED: no storehouse placed for the bats"); yield break; }
            Debug.Log($"parade {scene}: storehouse for the bats at {(camp.HasValue ? camp.Value.ToString() : "nowhere")}");
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 12f), 40f);
            Spawn("bat", hx - 6f, hy + 30f, 3, 1f);
            yield return WaitFor(AirOn, 15f);
            bool on = AirOn();
            { var en = Cur.Enemies; int bk = IndexOfName(runner.Sim.EnemyNames, "bat"); var sb = new System.Text.StringBuilder(); for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == bk) sb.Append($" ({en.X[i]:0},{en.Y[i]:0}) chase {en.Chase[i]} kind {Hollowtide.Core.Ids.Kind(en.Chase[i])}"); Debug.Log($"parade {scene}: bats{sb}; flying list {(runner.Sim.EnemyFlying != null ? "set" : "null")}"); }
            Vector2 at = default; foreach (var a in UiGameBridge.Current.ActiveAlerts) if (a.kind == "air") at = a.at;
            if (on) { Photo(System.IO.Path.Combine(dir, "1-air-alert-on.png")); yield return new WaitForEndOfFrame(); }
            yield return new WaitForSeconds(2f);
            Spawn("bat", hx + 6f, hy + 30f, 3, 1f);
            yield return new WaitForSeconds(3f);
            Check("the air alert comes on while bats fly at a building, its voice once for two groups", on && said == 1,
                $"on {on} at ({at.x:0.0}, {at.y:0.0}), hearth ({hx}, {hy}); voice said {said} times; see 1-air-alert-on.png for ui's chip");
            Send(new DebugKillAllEnemies(), "kill all");
            yield return WaitFor(() => !AirOn(), 10f);
            Check("the air alert goes off when the flyers are gone", !AirOn(), AirOn() ? "still on 10 s after the kill" : "off");
            UiGameBridge.Alerted -= OnAlert;
        }
    }
}
