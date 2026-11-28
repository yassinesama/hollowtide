using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "emberdrake" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_emberdrake = Scene("emberdrake", "maps/abbey", "proof", "-", "-", p => p.EmberDrakeScene());

        IEnumerator EmberDrakeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/emberdrake" : "../../../../Logs/emberdrake");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "stone", "block", "plank" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");   // the stone wall is locked_2 at level 1 (23:08 run)
            yield return new WaitForSeconds(0.5f);
            float hx = Cur.HearthX, hy = Cur.HearthY;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 6f, hy + 10f), to = new Vector2(hx + 6f, hy + 10f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(6f);
            int breaths = 0; float firstReach = -1f, firstFull = -1f;
            void OnBreath(int id, Vector3 at, float a, float b, float c) { breaths++; if (firstReach < 0f) { firstReach = b; firstFull = c; } }
            FeelHooks.FireBreath += OnBreath;
            Spawn("ember_drake", hx, hy + 24f, 1, 1f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 14f), 26f); }
            yield return WaitFor(() => breaths > 0, 45f);
            yield return new WaitForSeconds(0.4f);
            Photo(System.IO.Path.Combine(dir, "1-ember-drake-breath-at-stone-wall.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            FeelHooks.FireBreath -= OnBreath;
            bool drawn = WorldGame.StrikesByKind.ContainsKey("ember_drake") || breaths > 0;
            Check("the ember drake breathes at a stone wall", wallWhy == "ok" && breaths > 0, $"stone wall {wallWhy ?? "no answer"}; {breaths} breaths; the first one's numbers {firstReach:F1} and {firstFull:F1}");
        }
    }
}
