using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "enemyselect" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_enemyselect = Scene("enemyselect", "maps/test-flat-arena", "proof", "-", "-", p => p.EnemySelectScene());

        // 19 Nov night (Yassine: the circle at the feet of the one he clicked, so he knows which one it is in the crowd): 40 runners at
        // a palisade, one clicked through the card; pictured from the game camera.
        IEnumerator EnemySelectScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/enemyselect" : "../../../../Logs/enemyselect");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var cam = Camera.main;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            // The one nearest a spot, among the living runners.
            int Nearest(Vector2 at) { var en = Cur.Enemies; int pick = 0; float best = float.MaxValue; for (int i = 0; i < en.High; i++) if (en.Alive[i]) { float d = (new Vector2(en.X[i], en.Y[i]) - at).sqrMagnitude; if (d < best) { best = d; pick = SimIds.Enemy(i, en.Generation[i]); } } return pick; }
            Vector3 WorldOf(int id) { int s = SimIds.Slot(id); var en = Cur.Enemies; return WorldKit.ToWorld(en.X[s], en.Y[s]); }
            bool OnScreen(int id) { var v = cam.WorldToViewportPoint(WorldOf(id)); return v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f; }
            // 1. Five runners held still on open ground, the camera close, the middle one clicked.
            var spot = new Vector2(hx, hy - 20f);
            Spawn("runner", spot.x, spot.y, 5, 1f);
            yield return null; yield return null;
            runner.SetSpeed(0);
            yield return null; yield return null;
            int pick = Nearest(spot);
            if (rig != null && pick != 0) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldOf(pick), 9f); }
            for (int f = 0; f < 6; f++) yield return null;
            int feet0 = WorldGame.EnemyFeetDrawn;
            if (hud != null && pick != 0) yield return ClickEnemy(hud, pick);
            for (int f = 0; f < 10; f++) yield return null;
            bool seenA = pick != 0 && OnScreen(pick);
            Photo(System.IO.Path.Combine(dir, "1-one-of-five-clicked.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Check("five still runners: the clicked one shows the circle at its feet, on screen", pick != 0 && hud != null && hud.EnemyCardId == pick && WorldGame.EnemyFeetDrawn > feet0 && seenA,
                  pick == 0 ? "SETUP FAILED: no runner spawned" : $"card on {hud?.EnemyCardId} (picked {pick}), {WorldGame.EnemyFeetDrawn - feet0} circle frames, {(seenA ? "on screen" : "OFF SCREEN")}");
            hud?.Select(0);
            Send(new DebugKillAllEnemies(), "clear");
            runner.SetSpeed(1);
            yield return new WaitForSeconds(1f);
            // 2. A crowd of 40 walking, one clicked, the camera following it for a moment.
            Spawn("runner", spot.x, spot.y, 40, 1f);
            yield return new WaitForSeconds(2f);
            pick = Nearest(spot);
            if (rig != null && pick != 0) rig.Jump(WorldOf(pick), 12f);
            for (int f = 0; f < 4; f++) yield return null;
            feet0 = WorldGame.EnemyFeetDrawn;
            if (hud != null && pick != 0) yield return ClickEnemy(hud, pick);
            for (int f = 0; f < 30; f++) { if (rig != null && pick != 0 && SimIds.Slot(pick) < Cur.Enemies.High && Cur.Enemies.Alive[SimIds.Slot(pick)]) rig.Jump(WorldOf(pick), 12f); yield return null; }
            bool seenB = pick != 0 && SimIds.Slot(pick) < Cur.Enemies.High && Cur.Enemies.Alive[SimIds.Slot(pick)] && OnScreen(pick);
            Photo(System.IO.Path.Combine(dir, "2-one-of-forty-followed.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Check("a crowd of 40: the clicked one shows the circle at its feet, followed on screen", pick != 0 && hud != null && hud.EnemyCardId == pick && WorldGame.EnemyFeetDrawn > feet0 && seenB,
                  $"card on {hud?.EnemyCardId} (picked {pick}), {WorldGame.EnemyFeetDrawn - feet0} circle frames, {(seenB ? "on screen" : "OFF SCREEN")}");
            hud?.Select(0);
        }
    }
}
