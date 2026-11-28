using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "catapult" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_catapult = Scene("catapult", "maps/test-flat-arena", "proof", "-", "-", p => p.CatapultScene());

        // 19 Nov (sim rules 55, feel 4e8716b8): a bone catapult pushed at an arrow tower behind a stone wall: it stops out of the
        // tower's reach (logged against the tower's range) and throws; pictured pushed, at the throw and at the rock's landing.
        IEnumerator CatapultScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/catapult" : "../../../../Logs/catapult");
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
            Vector2? tower = null;
            yield return PlaceFirst("arrow_tower", Around(new Vector2(hx, hy - 6f)), v => tower = v);
            yield return new WaitForSeconds(4f);
            Send(new DebugFillHoppers(), "tower loaded");
            int throws = PosedPresenter.Strikes("skeleton_catapult"), landed = 0, arrowsBefore = WorldGame.Current.EnemyArrowsLoosed;
            void OnSeen(int type, int id, float amount) { if (type == EventTypes.ProjectileLanded) landed++; }
            WorldGame.EventSeen += OnSeen;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 22f), 22f); }
            // 01:07 run: "blocked" at 40 m; the first spot the sim takes, outward.
            bool spawned = false;
            foreach (var dy in new[] { 32f, 28f, 36f, 24f })
            {
                string why = null;
                runner.Ask(() => runner.Sim is RealSim real ? real.DebugSpawnAt("skeleton_catapult", hx, hy - dy, 1, 1f) : "no sim", r => why = r as string ?? "?");
                yield return WaitFor(() => why != null, 3f);
                Debug.Log($"parade {scene}: catapult spawn at {dy} m: {why}");
                if (why == "ok") { spawned = true; break; }
            }
            yield return WaitFor(() => PosedPresenter.DrawnNow("skeleton_catapult") > 0, 5f);
            yield return new WaitForSeconds(2f);
            Photo(System.IO.Path.Combine(dir, "1-pushed.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => PosedPresenter.Strikes("skeleton_catapult") > throws, 40f);
            yield return new WaitForSeconds(0.12f);
            Photo(System.IO.Path.Combine(dir, "2-the-throw.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            int landedAt = landed;
            yield return WaitFor(() => landed > landedAt, 6f);
            Photo(System.IO.Path.Combine(dir, "3-the-rock-lands.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            WorldGame.EventSeen -= OnSeen;
            float stoodAt = -1f;
            var en = Cur.Enemies;
            for (int s = 0; s < en.High; s++) if (en.Alive[s] && tower != null) stoodAt = Mathf.Max(stoodAt, Vector2.Distance(new Vector2(en.X[s], en.Y[s]), tower.Value));
            Check("the bone catapult throws a skull rock, never an arrow", WorldGame.Current.EnemyArrowsLoosed == arrowsBefore,
                  $"{WorldGame.Current.EnemyArrowsLoosed - arrowsBefore} arrows drawn from it, {WorldGame.ArrowsSkippedForThrowers} enemy shots of a thrower drawn as its own rock instead");
            Check("the bone catapult stops out of arrow range and throws its skull rock", tower != null && PosedPresenter.Strikes("skeleton_catapult") > throws && landed > landedAt,
                  (!spawned ? "SETUP FAILED: the catapult could not be spawned at any spot; " : tower == null ? "SETUP FAILED: no tower placed; " : "")
                  + $"tower {(tower != null ? "placed" : "refused")}; {PosedPresenter.Strikes("skeleton_catapult") - throws} throws, rock landed {landed - landedAt}; it stood {stoodAt:F1} m from the tower (arrow tower range 18 m)");
        }
    }
}
