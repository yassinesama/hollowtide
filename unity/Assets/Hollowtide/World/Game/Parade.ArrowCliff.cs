using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "arrowcliff" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_arrowcliff = Scene("arrowcliff", "maps/test-cliff-ramp", "-", "-", "-", p => p.ArrowCliffScene());

        // 23 Nov (Yassine: "can you see the arrow going through the map somehow? That's what I don't want"; rules 112): an archer
        // under the plateau of the cliff test map shoots an arrow tower at its edge. The arrow flies the rules' own flight
        // (MapView.ShotHeight), so no drawn arrow ever dips under the ground; paused in flight and taken from four sides, east and
        // west square to the cliff face.
        IEnumerator ArrowCliffScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Send(new DebugGive { item = item, count = 2000 }, item);
            yield return new WaitForSeconds(0.5f);
            string dir = ShotDir("arrowcliff");
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            var wg = WorldGame.Current;
            // The plateau's south edge runs along y = 0 (its ramp at x -3 to 3): the tower just over the edge at x 12.
            Vector2? towerAt = null;
            yield return host.StartCoroutine(PlaceFirst("arrow_tower", new[] { new Vector2(12f, 1.5f), new Vector2(12f, 2.5f), new Vector2(13f, 1.5f), new Vector2(11f, 2.5f) }, v => towerAt = v));
            Check("an arrow tower stands at the plateau's edge", towerAt.HasValue, towerAt.HasValue ? $"at {towerAt.Value}, ground {Ground.At(towerAt.Value.x, towerAt.Value.y):0.0} m against {Ground.At(towerAt.Value.x, -6f):0.0} m below" : "refused everywhere");
            if (!towerAt.HasValue) yield break;
            yield return new WaitForSeconds(4f);   // it rises
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("bone_archer", 12f, -12f, 1, 1f);
            var rig = wg.Rig;
            if (rig != null) { rig.Locked = false; rig.Yaw = 270f; rig.Jump(WorldKit.ToWorld(12f, -3f), 14f); }
            wg.LowestArrowClearance = float.MaxValue;
            int loosed0 = wg.EnemyArrowsLoosed;
            yield return WaitFor(() => wg.EnemyArrowsLoosed > loosed0 && wg.EnemyArrowsFlying > 0, 40f);
            bool shot = wg.EnemyArrowsLoosed > loosed0 && wg.EnemyArrowsFlying > 0;
            Check("the archer below shoots the tower on the plateau", shot, $"arrows loosed {wg.EnemyArrowsLoosed - loosed0}");
            // 19:58 pictures: taken the frame it left the bow, far from the rim. Now when it is half way, over the cliff's foot.
            if (shot) yield return WaitFor(() => wg.EnemyArrowsFlying == 0 || wg.LastEnemyArrowDone >= 0.5f, 3f);
            shot &= wg.EnemyArrowsFlying > 0;
            if (shot)
            {
                Pause(); for (int f = 0; f < 3; f++) { FrameCap.Stir(); yield return null; }
                // 19:58 pictures: a white ball about a metre wide beside the archer; what draws it, named for the next look.
                var near = WorldKit.ToWorld(12f, -12f);
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.size.magnitude > 0.5f && r.bounds.size.magnitude < 4f && Vector3.Distance(r.bounds.center, near) < 6f)
                        Debug.Log($"parade {scene} near the archer: {r.name} under {(r.transform.parent != null ? r.transform.parent.name : "-")}, {r.bounds.size}, {(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}");
                LogRound(wg.LastEnemyArrowAt);
                foreach (var (kind, at, size) in wg.Marks.BigLastFrame)
                    if (Vector3.Distance(at, wg.LastEnemyArrowAt) < 6f) Debug.Log($"parade {scene} mark near the arrow: {kind}, {size:0.00} m, {Vector3.Distance(at, wg.LastEnemyArrowAt):0.0} m from it");
                yield return PhotoAround(dir, "arrow", wg.LastEnemyArrowAt, 6f);
                // The same east view with every mark hidden: whether the pale disc beside the arrow is a mark.
                Pause(); var rigM = wg.Rig; rigM.Locked = false; rigM.Yaw = 270f; rigM.Jump(wg.LastEnemyArrowAt, 6f);
                wg.Marks.enabled = false;
                for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, "arrow-east-no-marks.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                wg.Marks.enabled = true;
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            }
            // Then a few more shots in play: the lowest any drawn arrow came over the ground.
            yield return new WaitForSeconds(6f);
            Check("no drawn arrow goes under the ground", shot && wg.LowestArrowClearance > 0f, $"lowest {wg.LowestArrowClearance:0.00} m over the ground, {wg.EnemyArrowsLoosed - loosed0} arrows");
            var balls = new List<string>(); foreach (var k in WorldGame.StandIns) if (k.StartsWith("projectile ")) balls.Add(k);
            Check("no shot is drawn as the plain white ball (the archer's boneArrow had no look row)", balls.Count == 0, balls.Count == 0 ? "none" : string.Join(", ", balls));
        }
    }
}
