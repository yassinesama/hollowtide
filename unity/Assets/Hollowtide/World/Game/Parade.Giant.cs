using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "giant" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_giant = Scene("giant", "maps/test-flat-arena", "proof", "-", "-", p => p.GiantScene());

        // 19 Nov night (feel 903dc2a3, Yassine's bone giant): the shield husk with runners under its dome at a stone wall, by day and at
        // night: its walk, the shield raised on DomeUp, the club smash on the wall; raises and smashes counted from the game's events.
        IEnumerator GiantScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/giant" : "../../../../Logs/giant");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 2 }, "level 2");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 8f, hy - 8f), to = new Vector2(hx + 8f, hy - 8f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int raises0 = PosedPresenter.Raises("shield_husk"), smashes0 = PosedPresenter.Strikes("shield_husk");
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 14f), 18f); }
            Spawn("shield_husk", hx, hy - 24f, 1, 1f);
            Spawn("runner", hx + 1.5f, hy - 25f, 8, 1f);
            yield return WaitFor(() => PosedPresenter.DrawnNow("shield_husk") > 0, 5f);
            int huskKind = -1; { var names = runner.Sim.EnemyNames; for (int i = 0; i < names.Count; i++) if (names[i] == "shield_husk") huskKind = i; }
            // design: compare pose by pose with feel's sheet; the camera on the giant, from its side, near enough to see its hands.
            IEnumerator Frame(float near = 11f, float high = 1.8f)
            {
                var en = Cur.Enemies;
                for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == huskKind) { if (rig != null) { rig.Yaw = 70f; rig.Jump(WorldKit.ToWorld(en.X[i], en.Y[i], high), near); } break; }
                for (int f = 0; f < 3; f++) yield return null;
            }
            yield return new WaitForSeconds(2f);
            yield return Frame();
            Photo(System.IO.Path.Combine(dir, "1-giant-walking-by-day.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => PosedPresenter.Raises("shield_husk") > raises0, 20f);
            yield return new WaitForSeconds(1.2f);
            yield return Frame();
            Photo(System.IO.Path.Combine(dir, "2-shield-raised-dome-up.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // design: the grip he asked for, seen in the app. Held high (feel's points): the shield fist 4.3 m up, the club fist 1.7 m up
            // with the club planted, 2.6 m apart, so one picture per fist, the camera aimed at that fist's own wrist joint, 4 m away.
            // (03:46 run: one shot aimed at the chest cut both off.)
            foreach (var (part, file) in new[] { ("shield", "2b-shield-fist-close.png"), ("club", "2c-club-fist-close.png") })
            {
                var at = WorldGame.Current.PosedBodies.PartOf("shield_husk", "shield_husk_" + part)?.position;
                if (at == null || rig == null) { Debug.Log("parade giant: no " + part + " part to frame"); continue; }
                float keepMin = rig.MinDistance; rig.MinDistance = 3f;   // the rig stops at 8 m otherwise
                rig.Yaw = 70f; rig.Jump(at.Value, 4f);
                for (int f = 0; f < 3; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, file));
                yield return new WaitForEndOfFrame(); yield return null;
                rig.MinDistance = keepMin;
                Debug.Log($"parade giant: {part} fist framed at {at.Value}, camera {rig.Distance:0.0} m away");
            }
            yield return WaitFor(() => PosedPresenter.Strikes("shield_husk") > smashes0, 30f);
            yield return new WaitForSeconds(0.04f);
            yield return Frame();
            Photo(System.IO.Path.Combine(dir, "3-club-lands-on-the-wall.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(3f);
            yield return Frame();
            Photo(System.IO.Path.Combine(dir, "4-at-night.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Check("the posed creature's strike lands where feel's sheet says (axes right)", PosedLook.StrikeErrors == 0, $"{PosedLook.StrikeErrors} posed kinds off by more than 0.5 m; see the PosedLook lines in the log");
            Check("the bone giant walks, raises its shield under the dome and smashes the wall", wallWhy == "ok" && PosedPresenter.DrawnNow("shield_husk") > 0 && PosedPresenter.Raises("shield_husk") > raises0 && PosedPresenter.Strikes("shield_husk") > smashes0,
                  (wallWhy != "ok" ? "SETUP FAILED: the stone wall was refused (" + wallWhy + "); " : "") + $"drawn {PosedPresenter.DrawnNow("shield_husk")}, {PosedPresenter.Raises("shield_husk") - raises0} raises, {PosedPresenter.Strikes("shield_husk") - smashes0} smashes");
        }
    }
}
