using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "drakewood" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_drakewood = Scene("drakewood", "maps/test-flat-arena", "proof", "-", "-", p => p.DrakeWoodScene());

        // 19 Nov night (sim rules 64, cd0d1ea1): the ember drake at a wooden face: a palisade with a row of stake traps before it. Its
        // sweeping flame lights the wooden pieces in front of it at once; they burn down in 10 s, and the stakes burn and go. Counted from
        // the game's events (CaughtFire on walls, TrapBurning, WallDestroyed, TrapGone burnt), pictured lit and after.
        IEnumerator DrakeWoodScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/drakewood" : "../../../../Logs/drakewood");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null, trapWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 5f, hy - 8f), to = new Vector2(hx + 5f, hy - 8f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            ui.Send(new PlaceTrap { kind = "stake_trap", from = new Vector2(hx - 4f, hy - 11f), to = new Vector2(hx + 4f, hy - 11f) }, r => trapWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(5f);
            int lit = 0, trapsLit = 0, wallsGone = 0, breaths = 0, litFirstBreath = 0; float firstLit = -1f, lastGone = -1f;
            void OnSeen(int type, int id, float amount)
            {
                if (type == EventTypes.CaughtFire && SimIds.IsWall(id)) { lit++; if (firstLit < 0f) firstLit = Time.time; if (breaths <= 1) litFirstBreath++; }
                if (type == 60) trapsLit++;
                if (type == EventTypes.WallDestroyed) { wallsGone++; lastGone = Time.time; }
            }
            void OnBreath(int id, Vector3 at, float a, float b2, float c) { breaths++; }
            FeelHooks.FireBreath += OnBreath;
            WorldGame.EventSeen += OnSeen;
            var trapsBefore = ui.State.traps != null ? ui.State.traps.Count : 0;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 12f), 20f); }
            Spawn("ember_drake", hx, hy - 28f, 1, 1f);
            yield return WaitFor(() => lit > 0, 40f);
            yield return new WaitForSeconds(0.5f);
            Photo(System.IO.Path.Combine(dir, "1-wood-lit.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(11f);
            Photo(System.IO.Path.Combine(dir, "2-burnt-down.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            WorldGame.EventSeen -= OnSeen; FeelHooks.FireBreath -= OnBreath;
            int trapsAfter = ui.State.traps != null ? ui.State.traps.Count : 0;
            Check("the drake's flame burns a wooden face and its stakes down", wallWhy == "ok" && litFirstBreath >= 5 && wallsGone >= 5,
                  (wallWhy != "ok" ? "SETUP FAILED: the palisade was refused (" + wallWhy + "); " : "") + $"stakes {trapWhy ?? "no answer"}; a 10 piece palisade: {litFirstBreath} pieces lit by the first breath, {lit} lit in all over {breaths} breaths, {wallsGone} burnt down, the face gone {(firstLit >= 0f && lastGone >= 0f ? (lastGone - firstLit).ToString("F1") + " s" : "not")} after it first caught; {trapsLit} trap rows lit, traps {trapsBefore} then {trapsAfter}");
        }
    }
}
