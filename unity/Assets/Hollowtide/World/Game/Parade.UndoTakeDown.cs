using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "undotakedown" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_undotakedown = Scene("undotakedown", "maps/test-flat-arena", "proof", "-", "-", p => p.UndoTakeDownScene());

        // ---------- undo after a take down (26 Nov, card FTT-258, 37c7f168) ----------
        // With the real tools and the scripted mouse: lay a belt, put a storehouse down, take the storehouse down, wait until it is
        // gone, Undo. The storehouse must be back where it stood, and the belt must be exactly as it was (the old bug undid the belt).
        IEnumerator UndoTakeDownScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var rig = WorldGame.Current.Rig;
            if (hud == null || rig == null) { Check("camera and HUD", false, $"rig {rig != null}, hud {hud != null}"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            var cam = Camera.main;
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx + 8f, hy - 12f, 0.3f), 14f);
            for (int f = 0; f < 20; f++) { FrameCap.Stir(); yield return null; }
            IEnumerator Click(Vector2 world)
            {
                var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(world.x, world.y, 0.3f)); var at = new Vector2(sp.x, sp.y);
                hud.ScriptedInput = new UiInput { mouse = at }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = at, leftDown = true, leftHeld = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = at, leftUp = true }; yield return null;
                hud.ScriptedInput = new UiInput { cancel = true }; yield return null;
                hud.ScriptedInput = null;
                for (int f = 0; f < 10; f++) { FrameCap.Stir(); yield return null; }
            }
            // 1. the belt, by hand
            var a = RealSim.SnapTile(new Vector2(hx + 4f, hy - 10f));
            var b = RealSim.SnapTile(new Vector2(hx + 12f, hy - 10f));
            yield return Drag(hud, cam, new List<Vector2> { a, b });
            yield return new WaitForSeconds(1.5f);
            int beltsBefore = hud.Game.State.belts.Count;
            Check("the belt is laid by hand", beltsBefore > 0, $"{beltsBefore} belt tiles");
            // 2. the storehouse, by hand
            var spot = RealSim.SnapTile(new Vector2(hx + 9f, hy - 16f));
            hud.PickTool("storehouse");
            for (int f = 0; f < 5; f++) yield return null;
            yield return Click(spot);
            int StoreId() { foreach (var bl in hud.Game.State.buildings) if (bl.kind == "storehouse" && !bl.rising && Vector2.Distance(bl.pos, spot) < 2f) return bl.id; return 0; }
            yield return WaitFor(() => StoreId() != 0, 30f);
            int storeId = StoreId();
            Check("the storehouse stands", storeId != 0, $"id {storeId}");
            if (storeId == 0) yield break;
            string dir = ShotDir("undotakedown");
            yield return PhotoAround(dir, "1-before-take-down", WorldKit.ToWorld(spot.x, spot.y, 1f), 9f);
            // 3. take it down, by hand, and wait until it is gone
            var drop = hud.Catalog.rows.Find(r => r.mode == PlaceMode.Dismantle);
            Check("the take down tool exists", drop != null, drop != null ? drop.kind : "none");
            if (drop == null) yield break;
            hud.PickTool(drop.kind);
            for (int f = 0; f < 5; f++) yield return null;
            yield return Click(spot);
            yield return WaitFor(() => { FrameCap.Stir(); return StoreId() == 0; }, 40f);
            Check("the storehouse is taken down", StoreId() == 0, "it still stands");
            yield return PhotoAround(dir, "2-after-take-down", WorldKit.ToWorld(spot.x, spot.y, 1f), 9f);
            // 4. Undo: the storehouse comes back, the belt is untouched
            hud.UndoLast();
            yield return WaitFor(() => { FrameCap.Stir(); return StoreId() != 0; }, 20f);
            Check("Undo puts the storehouse back where it stood", StoreId() != 0, "no storehouse at the spot after Undo");
            yield return new WaitForSeconds(1.5f);
            int beltsAfter = hud.Game.State.belts.Count;
            Check("the belt is untouched by that Undo", beltsAfter == beltsBefore, $"{beltsBefore} belt tiles before, {beltsAfter} after");
            yield return PhotoAround(dir, "3-after-undo", WorldKit.ToWorld(spot.x, spot.y, 1f), 9f);
        }
    }
}
