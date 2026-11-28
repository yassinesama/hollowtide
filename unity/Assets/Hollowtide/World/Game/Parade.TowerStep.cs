using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "towerstep" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_towerstep = Scene("towerstep", "maps/test-flat-arena", "-", "-", "-", p => p.TowerStepScene());

        // towerstep (19 Nov, design: the guided opening's tower step; ui c23238dc RoadCells, sim 2f27839e towerCovers and 6dcccc89 TutWhy):
        // guided-wood jumped to its "volley" step. RoadCells must be filled and lie on the monsters' roads; a volley tower placed as far
        // from the road as the build area allows: on a towerCovers step the reason "too_far_from_road" shows and the step stays open; then
        // one placed beside the road must complete it. A step that passes on placing alone (content's pass "buildingPlaced") is said so.
        IEnumerator TowerStepScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/towerstep" : "../../../../Logs/towerstep");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            bool started = false;
            ui.StartGame("guided:guided-wood", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive && UiGameBridge.Current != null, 10f);
            if (Cur == null || !Cur.TutActive) { Check("the guided tower step", false, "SETUP FAILED: no guided game started"); yield break; }
            // 20 Nov (stale on timing): the road is traced on the game's first ticks, not at its start; read in the first frames it had no
            // point yet, so RoadCells was empty and the "far" spot below fell back to one beside the fire, in reach of the road. The
            // rules do answer too_far_from_road (replayed headless: a volley tower 24.7 m from the road keeps the step open with it).
            yield return WaitFor(() => Cur.Roads != null && Cur.Roads.Any(road => road.Count > 0), 5f);
            var cells = UiGameBridge.Current.RoadCells;
            int onRoad = 0, sampled = 0;
            if (cells != null && Cur.Roads != null)
                for (int i = 0; i < cells.Count; i += 10)
                {
                    sampled++; float best = 99f;
                    foreach (var road in Cur.Roads) foreach (var p in road) best = Mathf.Min(best, Vector2.Distance(cells[i], new Vector2(p.x, p.y)));
                    if (best <= RenderSnapshot.TileSize * 1.5f) onRoad++;
                }
            Check("RoadCells is filled and lies on the monsters' roads", cells != null && cells.Count > 0 && sampled > 0 && onRoad == sampled, $"{cells?.Count ?? 0} cells; {onRoad} of {sampled} sampled within 1.5 tiles of a road point");
            string jumped = null;
            runner.Send(new Hollowtide.Game.DebugTutorialStep("volley"), (ok, reason) => jumped = ok ? "ok" : reason);
            yield return WaitFor(() => jumped != null, 5f);
            yield return new WaitForSeconds(0.5f);
            int step = Cur.TutStep;
            Debug.Log($"parade {scene}: jump to the volley step: {jumped ?? "no answer"}, step {step} of {Cur.TutSteps}");
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 600 }, "give");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            // The spot around the fire farthest from every road cell.
            Vector2 far = new Vector2(hx, hy + 8f); float farD = -1f;
            if (cells != null)
                foreach (var c in Around(new Vector2(hx, hy), 3f, 5))
                {
                    float d = 99f; foreach (var rc in cells) d = Mathf.Min(d, Vector2.Distance(c, rc));
                    if (d > farD) { farD = d; far = c; }
                }
            Vector2? placed = null;
            yield return PlaceFirst("volley_tower", Around(far, 2f, 2), v => placed = v);
            yield return new WaitForSeconds(3f);
            string why = Cur.TutWhy; bool stayed = Cur.TutStep == step && Cur.TutActive;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null && placed.HasValue) { CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(placed.Value.x, placed.Value.y), 30f); }
            for (int f = 0; f < 15; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "1-volley-out-of-reach.png"));
            yield return new WaitForEndOfFrame();
            Debug.Log($"parade {scene}: volley at {placed}, {farD:0.0} m from the nearest road cell; step {Cur.TutStep} (was {step}), why '{why}'");
            if (!stayed)
                Check("a volley tower out of reach of the road shows too_far_from_road and the step stays open", false, $"the step moved on at the first tower ({farD:0.0} m from the road): content's volley step passes on placing (buildingPlaced), not towerCovers; why '{why}'");
            else
                Check("a volley tower out of reach of the road shows too_far_from_road and the step stays open", why == "too_far_from_road", $"why '{why}', {farD:0.0} m from the road; 1-volley-out-of-reach.png");
        }
    }
}
