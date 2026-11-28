using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "gap" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_gap = Scene("gap", "maps/test-flat-arena", "proof", "-", "-", p => p.GapScene());

        // 19 Nov night (sim rules 63: runners take a way round up to 30 tiles rather than break a wall): a palisade across flat ground
        // with a 3 m hole in it, 30 runners: they go through the hole, not at the wall. Counted: runners past the wall's line, blows on it.
        IEnumerator GapScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/gap" : "../../../../Logs/gap");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY), wy = hy - 8f;
            string a = null, b = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 20f, wy), to = new Vector2(hx + 4f, wy) }, r => a = r.ok ? "ok" : r.reason);
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx + 7f, wy), to = new Vector2(hx + 20f, wy) }, r => b = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int blows = 0;
            void OnSeen(int type, int id, float amount) { }
            WorldGame.StrikesByKind.Remove("runner");
            Spawn("runner", hx - 8f, hy - 24f, 30, 1f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, wy - 4f), 24f); }
            yield return new WaitForSeconds(9f);
            Photo(System.IO.Path.Combine(dir, "1-through-the-hole.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            int past = 0, before = 0; var en = Cur.Enemies;
            for (int i = 0; i < en.High; i++) if (en.Alive[i]) { if (en.Y[i] > wy + 0.5f) past++; else before++; }
            blows = WorldGame.StrikesByKind.TryGetValue("runner", out var n) ? n[0] : 0;
            Check("runners go through the hole in the wall rather than break it", a == "ok" && b == "ok" && past > 0,
                  (a != "ok" || b != "ok" ? "SETUP FAILED: a wall was refused; " : "") + $"{past} past the wall's line, {before} still before it, {blows} blows struck (walls and anything else)");
        }
    }
}
