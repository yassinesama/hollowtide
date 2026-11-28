using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "pilespread" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_pilespread = Scene("pilespread", "maps/test-flat-arena", "proof", "-", "-", p => p.PileSpreadScene());

        // 19 Nov night (sim rules 72, design batch 30): 80 runners at a 40 m stone wall spread along it in one row (sim: one row 27 m
        // long, never 3 deep) and nobody climbs; pictured from above. The short wall that still stacks and climbs is the pile scene.
        IEnumerator PileSpreadScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/pilespread" : "../../../../Logs/pilespread");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY), wy = hy - 8f;
            string wallWhy = null;
            // A closed square round the fire (sim rules 63: runners take a way round an open wall rather than pile at it). Its south
            // face, 40 m, is the long face the 80 come at.
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 20f, wy), to = new Vector2(hx + 20f, wy) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(2f);
            string sideWhy = "ok";
            foreach (var (f, t) in new[] { (new Vector2(hx + 20f, wy), new Vector2(hx + 20f, wy + 30f)), (new Vector2(hx + 20f, wy + 30f), new Vector2(hx - 20f, wy + 30f)), (new Vector2(hx - 20f, wy + 30f), new Vector2(hx - 20f, wy)) })
            {
                string w = null;
                ui.Send(new PlaceWall { kind = "stone", from = f, to = t }, r => w = r.ok ? "ok" : r.reason);
                yield return WaitFor(() => w != null, 3f);
                if (w != "ok") sideWhy = w ?? "no answer";
                yield return new WaitForSeconds(1f);
            }
            if (sideWhy != "ok") wallWhy = "square side refused: " + sideWhy;
            yield return new WaitForSeconds(3f);
            int climbs0 = WorldGame.ClimbsStarted;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, wy - 2f), 40f); }
            for (int k = 0; k < 4; k++) Spawn("runner", hx - 6f + 4f * k, hy - 26f, 20, 1f);
            yield return new WaitForSeconds(25f);
            Photo(System.IO.Path.Combine(dir, "1-eighty-at-the-long-wall.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // The row: runners within 6 m south of the wall face; how long it runs and how deep it goes.
            var en = Cur.Enemies; int at = 0; float minX = 1e9f, maxX = -1e9f, deep = 0f;
            for (int i = 0; i < en.High; i++)
            {
                if (!en.Alive[i]) continue;
                float d = wy - en.Y[i];
                if (d < -0.5f || d > 6f) continue;
                at++; minX = Mathf.Min(minX, en.X[i]); maxX = Mathf.Max(maxX, en.X[i]); deep = Mathf.Max(deep, d);
            }
            Check("80 runners at a long wall spread along it in one row, nobody climbs", wallWhy == "ok" && at >= 40 && maxX - minX >= 20f && deep < 2.5f && WorldGame.ClimbsStarted == climbs0,
                  (wallWhy != "ok" ? "SETUP FAILED: wall " + wallWhy + "; " : "") + $"{at} at the wall, row {maxX - minX:0.0} m long, {deep:0.0} m deep, {WorldGame.ClimbsStarted - climbs0} climbs");
        }
    }
}
