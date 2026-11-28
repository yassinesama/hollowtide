using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "holeopen" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_holeopen = Scene("holeopen", "maps/abbey", "proof", "front", "300", p => p.HoleOpenScene());

        // 19 Nov night (design, sim 3c28fd00: runners leave the pile when a hole opens; content 121f50df moved the south rift, so his
        // night 2 save no longer loads): a fresh abbey game, a palisade across the new east corridor (x 38 to 53) at y -30, 30 runners
        // from the corridor's south; once they pile at it, its middle piece is taken out and they must use the hole (counted crossing).
        IEnumerator HoleOpenScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/holeopen" : "../../../../Logs/holeopen");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugBuildRadius { tiles = 120f }, "reach");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            const float wy = -30f;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(36f, wy), to = new Vector2(56f, wy) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(46f, wy - 2f), 18f); }
            Spawn("runner", 46f, -42f, 30, 1f);
            int CountSouth() { int n = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Y[i] < wy - 0.2f && en.Y[i] > wy - 6f && en.X[i] > 34f && en.X[i] < 58f) n++; return n; }
            int CountNorth() { int n = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Y[i] > wy + 0.5f) n++; return n; }
            yield return WaitFor(() => CountSouth() >= 6, 60f);
            int south0 = CountSouth(), north0 = CountNorth();
            Photo(System.IO.Path.Combine(dir, "1-the-pile-before.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            UiWall piece = null; float best = 2f;
            foreach (var w in ui.State.walls) { float d = Vector2.Distance((w.from + w.to) * 0.5f, new Vector2(46.5f, wy)); if (d < best) { best = d; piece = w; } }
            string why = piece == null ? "no wall piece at the middle" : null;
            if (piece != null) ui.Send(new Remove { id = piece.id }, r => why = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => why != null, 5f);
            yield return new WaitForSeconds(8f);
            int south1 = CountSouth(), north1 = CountNorth();
            Photo(System.IO.Path.Combine(dir, "2-through-the-hole.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Check("runners leave the pile and use the hole when a wall piece goes", wallWhy == "ok" && why == "ok" && south0 > 0 && north1 > north0,
                  (wallWhy != "ok" ? "SETUP FAILED: the palisade was refused (" + wallWhy + "); " : why != "ok" ? "SETUP FAILED: the piece could not be taken out (" + why + "); " : south0 == 0 ? "SETUP FAILED: no pile at the wall; " : "")
                  + $"before: {south0} piled south, {north0} north; 8 s after the piece went: {south1} south, {north1} north");
        }
    }
}
