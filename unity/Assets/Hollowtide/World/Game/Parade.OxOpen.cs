using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "oxopen" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_oxopen = Scene("oxopen", "maps/test-flat-arena", "proof", "-", "-", p => p.OxOpenScene());

        // 19 Nov (design, sim rules 50): case A, a palisade across open flat ground and an ox straight in front of it with a clear run:
        // the first thing it does is charge, and the charge lands on the wall. Charges and charge hits counted from the game's events,
        // pictured at the contact.
        IEnumerator OxOpenScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/oxopen" : "../../../../Logs/oxopen");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 600 }, "wood");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 6f, hy - 10f), to = new Vector2(hx + 6f, hy - 10f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int charges = 0, chargeHits = 0, wallHits = 0; bool shot = false;
            void OnCharge(int id, Vector3 from, Vector3 to, float secs) { charges++; }
            void OnChargeHit(int id, Vector3 at, bool wall)
            {
                chargeHits++; if (wall) wallHits++;
                if (!shot) { shot = true; Photo(System.IO.Path.Combine(dir, "1-charge-lands-on-the-wall.png")); }
            }
            FeelHooks.ChargeStarted += OnCharge; FeelHooks.ChargeHit += OnChargeHit;
            WorldGame.StrikesByKind.Remove("rift_ox");
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 16f), 22f); }
            Spawn("rift_ox", hx, hy - 26f, 1, 1f);
            yield return WaitFor(() => chargeHits > 0, 30f);
            yield return new WaitForSeconds(1f);
            Photo(System.IO.Path.Combine(dir, "2-after-the-charge.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            FeelHooks.ChargeStarted -= OnCharge; FeelHooks.ChargeHit -= OnChargeHit;
            int blows = WorldGame.StrikesByKind.TryGetValue("rift_ox", out var n) ? n[0] : 0;
            Check("case A: on open ground the ox charges first and the charge lands on the wall", wallWhy == "ok" && charges > 0 && wallHits > 0,
                  $"wall {wallWhy ?? "no answer"}; {charges} charges started, {chargeHits} charge hits ({wallHits} on a wall), {blows} blows counted before the end");
        }
    }
}
