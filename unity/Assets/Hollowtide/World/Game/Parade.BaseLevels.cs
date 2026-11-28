using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "baselevels" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_baselevels = Scene("baselevels", "maps/abbey", "proof", "-", "-", p => p.BaseLevelsScene());

        // 18 Nov (feel f26c0bf4): the main base at levels 1, 2 and 3 in the abbey with a belt joined on its south side (the camera's side), its door rolled up.
        IEnumerator BaseLevelsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/baselevels" : "../../../../Logs/baselevels");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugGive { item = "wood", count = 500 }, "wood");
            float hx = Cur.HearthX, hy = Cur.HearthY;
            string beltWhy = null;
            ui.Send(new PlaceBelt { points = new List<Vector2> { new Vector2(hx + 0.5f, hy - 9.5f), new Vector2(hx + 0.5f, hy - 3.5f) } }, r => beltWhy = r.ok ? "ok" : r.reason);   // the south side, the side the game's camera looks at (19:16 run: the north door was hidden)
            for (int f = 0; f < 120 && beltWhy == null; f++) yield return null;
            yield return new WaitForSeconds(2f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 1f), 34f); }   // the game's own play distance, every level whole in frame
            var wg = WorldGame.Current; var doors = new List<int>();
            for (int lv = 1; lv <= 3; lv++)
            {
                Send(new DebugSetCoreLevel { level = lv }, "level " + lv);
                yield return new WaitForSeconds(1.5f);
                doors.Add(wg.BaseDoorsOpen);
                Photo(System.IO.Path.Combine(dir, $"{lv}-main-base-level-{lv}-door-open.png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            // Rules 36 (sim 842ef9e6): a belt into a solid wall tile of the base (south tile 1, 1.5 m east of the middle) is refused
            // no_door, with ui's words; pictured with the belt tool in hand so the gold door arrows show.
            string wallWhy = null;
            ui.Send(new PlaceBelt { points = new List<Vector2> { new Vector2(hx + 1.5f, hy - 9.5f), new Vector2(hx + 1.5f, hy - 3.5f) } }, r => wallWhy = r.ok ? "accepted" : r.reason);
            for (int f = 0; f < 120 && wallWhy == null; f++) yield return null;
            var hudB = Object.FindFirstObjectByType<HollowtideUI>();
            if (hudB != null) hudB.PickTool("belt");
            // ui 8372ed75: the pointer over the belt near the base, so the chevrons on the line under it and the near side's door arrows show.
            if (hudB != null && Camera.main != null) { var sp = Camera.main.WorldToScreenPoint(WorldKit.ToWorld(hx + 0.5f, hy - 6.5f)); hudB.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; }
            for (int f = 0; f < 30; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "4-belt-tool-door-arrows.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            if (hudB != null) hudB.ScriptedInput = null;
            // The real sim's link (rules 36, content dee6d481): the belt's last tile at the south door feeds the base (not a dead end);
            // the one at the wall tile does not.
            int DeadAt(float x, float y) { var c = Cur; for (int i = 0; i < c.BeltCount; i++) if (Mathf.Abs(c.BeltPosX[i] - x) < 0.3f && Mathf.Abs(c.BeltPosY[i] - y) < 0.3f) return c.BeltDeadEnd[i] ? 1 : 0; return -1; }
            int doorDead = DeadAt(hx + 0.5f, hy - 3.5f), wallDead = DeadAt(hx + 1.5f, hy - 3.5f);
            Check("the belt at a door links to the base, the one at a wall does not", doorDead == 0 && (wallDead == 1 || (wallDead == -1 && wallWhy == "no_door")), $"door tile's belt end: {(doorDead == 0 ? "links" : doorDead == 1 ? "dead end" : "no belt")}; wall tile's: {(wallDead == 0 ? "links" : wallDead == 1 ? "dead end" : "no belt")}");
            Debug.Log($"parade {scene}: a belt into a wall tile: {wallWhy ?? "no answer"} (the sim places it and refuses only the link); {ui.State.doors.Count} doors marked");
            Check("the main base at each level, a door open where the belt joins", beltWhy == "ok" && doors.TrueForAll(d => d >= 1),
                  $"belt {beltWhy}; doors open at levels 1 to 3: {string.Join(", ", doors)} (-1: the bought base, feel's model not in the art table)");
        }
    }
}
