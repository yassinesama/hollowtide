using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "ram" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_ram = Scene("ram", "maps/test-flat-arena", "proof", "-", "-", p => p.RamScene());

        IEnumerator RamScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/ram" : "../../../../Logs/ram");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "stone", from = new Vector2(hx - 6f, hy - 8f), to = new Vector2(hx + 6f, hy - 8f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int windups = 0, landedBefore = PosedPresenter.Strikes("ram_carrier");
            void OnSeen(int type, int id, float amount) { if (type == EventTypes.AttackWindup) windups++; }
            WorldGame.EventSeen += OnSeen;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 12f), 14f); }
            Spawn("ram_carrier", hx, hy - 22f, 1, 1f);
            yield return WaitFor(() => PosedPresenter.DrawnNow("ram_carrier") > 0, 5f);
            yield return new WaitForSeconds(2f);
            Photo(System.IO.Path.Combine(dir, "1-walking.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => windups > 0, 30f);
            yield return new WaitForSeconds(0.25f);
            Photo(System.IO.Path.Combine(dir, "2-wind-up-step-back.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => PosedPresenter.Strikes("ram_carrier") > landedBefore, 10f);
            // 20 Nov: whether a posed body was drawn is read at the blow; 6 s later a crossbowman has often shot the ram dead ("drawn 0").
            int drawnAtBlow = PosedPresenter.DrawnNow("ram_carrier");
            // 20 Nov (he looked at the four pictures marked 0.00 m: "not touching by some bit"): the pictures were taken 0.03 s into the
            // strike, before the head lands (0.08 s), and a paused game does not stop a posed body's clock. Now the scene waits for the
            // frame drawn in the contact pose, holds every posed body exactly as drawn (PosedPresenter.Held) and pauses the game, and
            // measures the DRAWN meshes: the frontmost point of the ram's striking part against the wall mesh's face in front of it.
            int contactsBefore = PosedPresenter.Contacts("ram_carrier");
            yield return WaitFor(() => PosedPresenter.Contacts("ram_carrier") > contactsBefore, 10f);
            bool atContact = PosedPresenter.Contacts("ram_carrier") > contactsBefore;
            PosedPresenter.Held = true; Pause();
            float gap = 99f; Vector3 headAt = WorldKit.ToWorld(hx, hy - 8.5f, 1f); string measured = "no contact frame";
            var head = WorldGame.Current.PosedBodies.PartOf("ram_carrier", "ram_carrier_ram");
            Transform wallsRoot = null;
            foreach (var t in WorldGame.Current.GetComponentsInChildren<Transform>(true)) if (t.name == "walls") { wallsRoot = t; break; }
            var toWall = new Vector3(0f, 0f, 1f);   // the wall runs east to west north of the ram: its face looks south
            if (atContact && head != null && wallsRoot != null && PosedPresenter.FrontOf(head, toWall, out var front))
            {
                headAt = front;
                float face = float.PositiveInfinity; int near = 0;
                foreach (var mf in wallsRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    // The wall's own pieces only: posts and lanterns stand out past its face (side build of 1f0b3251: -10.5 cm read on
                    // a lantern 12 cm out, while the head stopped 1 cm short of the face).
                    bool piece = false; for (var t = mf.transform; t != null && t != wallsRoot; t = t.parent) if (t.name == "piece") { piece = true; break; }
                    if (mf.sharedMesh == null || !piece) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = m.MultiplyPoint3x4(v);
                        if (Mathf.Abs(w.x - front.x) > 0.5f || Mathf.Abs(w.y - front.y) > 0.6f || Vector3.Dot(w - front, toWall) < -0.5f) continue;
                        near++; face = Mathf.Min(face, Vector3.Dot(w, toWall));
                    }
                }
                if (near > 0) { gap = face - Vector3.Dot(front, toWall); measured = $"head front at ({front.x:0.00}, {front.y:0.00}, {front.z:0.00}), wall face {near} points near it"; }
                else measured = "no wall mesh in front of the head";
            }
            Debug.Log($"parade {scene}: drawn gap at the contact frame {gap * 100f:0.0} cm ({measured})");
            // Every body the rules stop at a wall stops at its line plus WallRenderer.Thickness / 2: the drawn wall's face must be there
            // (20 Nov: the oak stone wall kept its own depth, 0.365 m out, so every monster pushing it stood 11 cm inside the stones).
            float faceOut = 0f; int facePts = 0;
            if (wallsRoot != null && Cur.WallCount > 0)
            {
                var wa = new Vector3(Cur.WallFromX[0], 0f, Cur.WallFromY[0]); var wb = new Vector3(Cur.WallToX[0], 0f, Cur.WallToY[0]);
                var wd = (wb - wa); wd.y = 0f; wd.Normalize(); var wr = Vector3.Cross(Vector3.up, wd);
                foreach (var mf in wallsRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    bool piece = false; for (var t = mf.transform; t != null && t != wallsRoot; t = t.parent) if (t.name == "piece") { piece = true; break; }
                    if (mf.sharedMesh == null || !piece) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = m.MultiplyPoint3x4(v);
                        float up = w.y - Ground.At(w.x, w.z);   // where bodies meet it, as WallRenderer lines it up (BodyLow to BodyHigh)
                        if (up < WallRenderer.BodyLow || up > WallRenderer.BodyHigh) continue;
                        w.y = 0f; faceOut = Mathf.Max(faceOut, Mathf.Abs(Vector3.Dot(w - wa, wr))); facePts++;
                    }
                }
            }
            Check("the stone wall is drawn as thick as the rules stop bodies at it: its face where bodies meet it at the line plus half the wall's thickness (2 cm)",
                  facePts > 0 && Mathf.Abs(faceOut - WallRenderer.Thickness * 0.5f) <= 0.02f, $"drawn face {faceOut:0.000} m from the line, the rules' {WallRenderer.Thickness * 0.5f:0.000} m, {facePts} points");
            string cm = gap < 50f ? $"{gap * 100f:0.0}cm" : "nogap";
            // One close picture side on, square to the contact (looking along the wall), then the four sides.
            if (rig != null)
            {
                rig.Locked = false; rig.Yaw = 270f; rig.Jump(headAt, 4f);
                for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, $"3-contact-side-on-close-gap-{cm}.png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            yield return PhotoAround(dir, $"4-contact-gap-{cm}", headAt, 9f);
            PosedPresenter.Held = false;
            yield return new WaitForSeconds(6f);
            WorldGame.EventSeen -= OnSeen;
            Check("the posed creature's strike lands where feel's sheet says (axes right)", PosedLook.StrikeErrors == 0, $"{PosedLook.StrikeErrors} posed kinds off by more than 0.5 m; see the PosedLook lines in the log");
            Check("the ram carrier lands its head on the wall: drawn head mesh against drawn wall face at the contact frame (2 cm)", wallWhy == "ok" && drawnAtBlow > 0 && windups > 0 && atContact && Mathf.Abs(gap) <= 0.02f,
                  $"wall {wallWhy ?? "no answer"}; drawn at the blow {drawnAtBlow}; {windups} wind ups, {PosedPresenter.Strikes("ram_carrier") - landedBefore} blows landed; drawn gap {gap * 100f:0.0} cm ({measured}); presenter's own gap {PosedPresenter.FaceGap("ram_carrier"):F2} m; pictures 3 and 4");
        }
    }
}
