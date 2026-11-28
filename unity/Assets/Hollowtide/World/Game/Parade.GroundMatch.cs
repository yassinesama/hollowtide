using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "groundmatch" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_groundmatch = Scene("groundmatch", "maps/abbey", "proof", "-", "-", p => p.GroundMatchScene());

        // groundmatch -map maps/abbey (19 Nov, his "teleporting belt": the sim had a ramp where the screen drew a plateau edge; his 13:11 shot
        // shows a dark wedge where the raised ground's top is drawn across a notch of its outline): every cell's centre, the drawn terrain
        // height (a test-only ray on the terrain meshes) against the sim's own height (level and ramp rise, Ground.SimHeight). Fails beyond
        // 0.3 m; ramp cells listed apart, since a ramp drawn flat or as a cliff is the worst kind. The worst cell is pictured.
        IEnumerator GroundMatchScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/groundmatch" : "../../../../Logs/groundmatch");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            yield return new WaitForSeconds(1f);
            int colliders = 0;
            foreach (var mf in WorldGame.Current.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name.ToLowerInvariant();
                if (!(n.Contains("plateau") || n.Contains("ramp") || n.Contains("ground") || n.Contains("terrain") || n.Contains("lip"))) continue;
                if (mf.GetComponent<Collider>() != null || mf.sharedMesh == null) continue;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; colliders++;
            }
            Physics.SyncTransforms();
            var map = runner.Map; int gw = map.GridWidth, gh = map.GridHeight; float gc = map.GridCell;
            int cells = 0, bad = 0, rampCells = 0, rampBad = 0; float worst = 0f; Vector2 worstAt = default; bool worstRamp = false;
            var listed = new List<string>();
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    int i = y * gw + x;
                    if (map.GridTerrain.Length == gw * gh && map.GridTerrain[i] == 3) continue;   // rock: drawn as mountain, nobody stands there
                    float px = map.GridOriginX + (x + 0.5f) * gc, py = map.GridOriginY + (y + 0.5f) * gc;
                    float sim = Ground.SimHeight(map, px, py);
                    if (!Physics.Raycast(new Vector3(px, 60f, py), Vector3.down, out var hit, 120f)) continue;
                    // The ground mesh is flat at 0 and drawn under everything: the highest surface is the one seen.
                    float drawn = hit.point.y;
                    bool ramp = map.GridRamp.Length == gw * gh && map.GridRamp[i];
                    cells++; if (ramp) rampCells++;
                    float gap = drawn - sim;
                    if (Mathf.Abs(gap) > 0.3f)
                    {
                        bad++; if (ramp) rampBad++;
                        if (listed.Count < 40) listed.Add($"({px:0.0}, {py:0.0}){(ramp ? " ramp" : "")} drawn {drawn:0.0} sim {sim:0.0}");
                    }
                    if (Mathf.Abs(gap) > Mathf.Abs(worst)) { worst = gap; worstAt = new Vector2(px, py); worstRamp = ramp; }
                }
            Debug.Log($"parade {scene}: {colliders} terrain meshes; {cells} cells measured, {bad} off by over 0.3 m ({rampBad} of {rampCells} ramp cells); worst {worst:+0.0;-0.0} m at ({worstAt.x:0.0}, {worstAt.y:0.0}){(worstRamp ? " (ramp)" : "")}");
            foreach (var l in listed) Debug.Log($"parade {scene}: off: {l}");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null && bad > 0)
            {
                CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(worstAt.x, worstAt.y), 26f);
                for (int f = 0; f < 30; f++) yield return null;
                WorldGame.Current.MarkCell(WorldKit.ToWorld(worstAt.x, worstAt.y, 0.1f), true);
                yield return null;
                Photo(System.IO.Path.Combine(dir, "1-worst-cell.png"));
                yield return new WaitForEndOfFrame();
            }
            // 19 Nov (Yassine: "why isn't it plane anymore?"): a sim ramp cell further than its plateau's run from content's ramp edge is a
            // rise he would not recognise as a ramp.
            int strayRamps = 0; var strays = new List<string>();
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++)
            {
                int i = y * gw + x; if (map.GridRamp.Length != gw * gh || !map.GridRamp[i]) continue;
                var c = new Vector2(map.GridOriginX + (x + 0.5f) * gc, map.GridOriginY + (y + 0.5f) * gc); float near = 1e9f;
                foreach (var pl in map.Plateaus) foreach (var (ax, ay, bx, by) in pl.ramps) { var A = new Vector2(ax, ay); var d = new Vector2(bx, by) - A; float tt = Mathf.Clamp01(Vector2.Dot(c - A, d) / Mathf.Max(1e-4f, d.sqrMagnitude)); near = Mathf.Min(near, Vector2.Distance(A + d * tt, c)); }
                // 20 Nov (map: the abbey pad ramp runs 15 m): each ramp cell is measured against its own plateau's run, as HeightAt does.
                if (near > map.PlateauRun(map.RampPlateauAt(i)) + 1.5f) { strayRamps++; if (strays.Count < 15) strays.Add($"({c.x:0.0}, {c.y:0.0}) {near:0} m from a ramp edge"); }
            }
            Debug.Log($"parade {scene}: {strayRamps} ramp cells away from any content ramp: " + string.Join("; ", strays));
            Check("every sloping cell belongs to a ramp he would recognise", strayRamps == 0, $"{strayRamps} ramp cells further than a ramp's run from content's ramp edges: " + string.Join("; ", strays));
            // 19 Nov (Yassine: "the trace of the path should be right in the middle of the path"): the drawn dirt band's centre against the
            // corridor's middle across it.
            int roadPts = 0, offCentre = 0; float worstOff = 0f;
            foreach (var line in EnemyRoad.Centred)
                for (int i = 1; i + 1 < line.Length; i++)
                {
                    var d = line[i + 1] - line[i - 1]; if (d.sqrMagnitude < 1e-4f || EnemyRoad.Open == null) continue;
                    var across = new Vector2(-d.y, d.x).normalized; float a = 0f, b = 0f; bool ha = false, hb = false;
                    for (float s = 0.5f; s <= 15f && !(ha && hb); s += 0.5f) { if (!ha && !EnemyRoad.Open(line[i] - across * s, line[i])) { a = s; ha = true; } if (!hb && !EnemyRoad.Open(line[i] + across * s, line[i])) { b = s; hb = true; } }
                    if (!(ha && hb)) continue;
                    roadPts++; float off = Mathf.Abs(b - a) * 0.5f; if (off > 1.5f) offCentre++; worstOff = Mathf.Max(worstOff, off);
                }
            Check("the road's dirt band runs down the corridor's middle (1.5 m)", roadPts > 0 && offCentre <= roadPts / 10, $"{roadPts} points between walls, {offCentre} more than 1.5 m off the middle, worst {worstOff:0.0} m");
            Check("the drawn ground matches the sim's ground on every cell (0.3 m), ramps drawn as slopes", cells > 0 && bad == 0,
                  $"{cells} cells, {bad} off ({rampBad} of {rampCells} ramp cells); worst {worst:+0.0;-0.0} m at ({worstAt.x:0.0}, {worstAt.y:0.0}); first ones: " + string.Join("; ", listed.Take(12)));
        }
    }
}
