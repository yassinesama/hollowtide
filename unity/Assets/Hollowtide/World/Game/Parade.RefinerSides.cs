using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "refinersides" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_refinersides = Scene("refinersides", "maps/test-flat-arena", "proof", "-", "-", p => p.RefinerSidesScene());

        IEnumerator RefinerSidesScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/refinersides" : "../../../../Logs/refinersides");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("ui and camera", false, "missing"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block", "stone" }) Send(new DebugGive { item = it, count = 900 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            Vector2? at = null;
            yield return PlaceFirst(RefinerKind, Around(new Vector2(hx + 12f, hy - 6f), 4f, 3), v => at = v);   // 11:20 run: "refiner" is no kind; the sawmill is one
            if (at == null) { Check("a belt into the refiner's front is refused, its three other sides take", false, "SETUP FAILED: no refiner placed"); yield break; }
            yield return new WaitForSeconds(5f);
            int id = 0; float half = 1.5f, rot = 0f;
            foreach (var b in hud.Game.State.buildings) if (b.kind == RefinerKind) { id = b.id; }
            for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) { half = Cur.BuildingHalf[i]; rot = Cur.BuildingRotation[i]; }
            var c = at.Value; var answers = new List<string>(); int taken = 0, refused = 0;
            foreach (var (name, dir2) in new[] { ("north", Vector2.up), ("east", Vector2.right), ("south", Vector2.down), ("west", Vector2.left) })
            {
                // 11:24 run: ending 0.5 m off the edge is a belt beside it (sim): the last point on the footprint's edge row is "into" it.
                var from = c + dir2 * (half + 4f); var to = c + dir2 * Mathf.Max(0.5f, half - 0.5f);
                string why = null;
                ui.Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(from), RealSim.SnapTile(to) } }, r => why = r.ok ? "ok" : r.reason);
                yield return WaitFor(() => why != null, 3f);
                answers.Add($"{name} {why ?? "no answer"}");
                if (why == "ok") taken++; else if (why != null) refused++;
                yield return new WaitForSeconds(0.5f);
            }
            rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(c.x, c.y), 22f);
            for (int f = 0; f < 15; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "1-belts-at-each-side.png"));
            yield return new WaitForEndOfFrame();
            // At rotation 0 the sawmill's out side is south (content's "out": ["south"]): that one must answer into_out_side.
            bool southRefused = answers.Contains("south into_out_side");
            Check("a belt into the refiner's front is refused, its three other sides take", taken == 3 && refused == 1 && (rot != 0f || southRefused), $"rotation {rot:0}; " + string.Join(", ", answers) + "; 1-belts-at-each-side.png");
            // The placing ghost with its arrows (ui's in and out arrows from BuildingInSides/OutSides).
            hud.PickTool(RefinerKind);
            var cam = Camera.main; var spot = c + new Vector2(0f, -10f);
            for (int f = 0; f < 20; f++) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(spot.x, spot.y)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; yield return null; }
            Photo(System.IO.Path.Combine(dir, "2-placing-ghost-arrows.png"));
            yield return new WaitForEndOfFrame();
            hud.ScriptedInput = new UiInput { mouse = Vector2.zero, cancel = true }; yield return null; hud.ScriptedInput = null;
            Check("the refiner's placing ghost is pictured with its arrows", true, "2-placing-ghost-arrows.png (judged by eye)");
        }
    }
}
