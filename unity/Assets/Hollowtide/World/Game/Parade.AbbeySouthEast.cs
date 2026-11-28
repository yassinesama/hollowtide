using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "abbeyse" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_abbeyse = Scene("abbeyse", "maps/abbey", "proof", "-", "-", p => p.AbbeySouthEastScene());

        // 19 Nov night (content 121f50df, design): the abbey's moved south rift and its east corridor, drawn: a picture from above of the
        // south east corner; then a bone catapult from the rift must walk to within reach of an arrow tower at the corridor's top and
        // shoot it, never standing on the dead soil when it throws.
        IEnumerator AbbeySouthEastScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/abbeyse" : "../../../../Logs/abbeyse");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 120f }, "reach");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "stone_arrow" }) Send(new DebugGive { item = it, count = 900 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(1f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(44f, -38f), 40f); }
            for (int f = 0; f < 20; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "1-south-east-corner-from-above.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            Vector2? tower = null;
            yield return PlaceFirst("arrow_tower", Around(new Vector2(44f, -22f)), v => tower = v);
            yield return new WaitForSeconds(4f);
            Send(new DebugFillHoppers(), "tower loaded");
            int throws0 = PosedPresenter.Strikes("skeleton_catapult"); bool onDead = false; float stood = -1f;
            Spawn("skeleton_catapult", 47f, -42f, 1, 1f);
            if (rig != null) rig.Jump(WorldKit.ToWorld(45f, -32f), 26f);
            var grid = runner.Sim is RealSim rs && rs.Sim != null ? rs.Sim.World.Grid : null;
            for (float t0 = Time.time; PosedPresenter.Strikes("skeleton_catapult") == throws0 && Time.time - t0 < 60f; ) yield return null;
            {
                int catKind = -1; var names = runner.Sim.EnemyNames; for (int i = 0; i < names.Count; i++) if (names[i] == "skeleton_catapult") catKind = i;
                var en = Cur.Enemies;
                for (int i = 0; i < en.High; i++) if (en.Alive[i] && en.Kind[i] == catKind)
                {
                    if (tower != null) stood = Vector2.Distance(new Vector2(en.X[i], en.Y[i]), tower.Value);
                    if (grid != null) onDead = grid.deadSoil[grid.CellOf(en.X[i], en.Y[i])];
                }
            }
            yield return new WaitForSeconds(0.2f);
            Photo(System.IO.Path.Combine(dir, "2-catapult-throws-at-the-tower.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            // Sim rules 66 (820f7f32): a catapult may shoot from the dead soil; the check is that it reaches its range and throws.
            Check("a catapult from the moved rift comes within reach and shoots the tower", tower != null && PosedPresenter.Strikes("skeleton_catapult") > throws0,
                  (tower == null ? "SETUP FAILED: no tower placed; " : "") + $"{PosedPresenter.Strikes("skeleton_catapult") - throws0} throws in 60 s, standing {stood:F1} m from the tower, {(onDead ? "ON the dead soil" : "off the dead soil")}");
        }
    }
}
