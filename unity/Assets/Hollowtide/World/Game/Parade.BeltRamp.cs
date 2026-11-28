using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "beltramp" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltramp = Scene("beltramp", "maps/abbey", "proof", "-", "-", p => p.BeltRampScene());

        // beltramp -map maps/abbey (19 Nov, Yassine: "the ghost of belt in the slopes are wrong and look at the build"): a belt laid from a
        // ramp's foot up to its top along the slope; every drawn piece's two ends (its middle plus or minus half a tile along its way) must
        // be within 3 cm of the drawn ground and of the next piece's end. The worst is pictured.
        IEnumerator BeltRampScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/beltramp" : "../../../../Logs/beltramp");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            var map = runner.Map; int gw = map.GridWidth, gh = map.GridHeight; float gc = map.GridCell;
            // The ramp cell nearest the hero, its up direction: the belt runs from 2 tiles below its foot to 2 above its top.
            // 16:47 run: the nearest ramp's line crossed forest and the belt was refused. Every ramp cell is tried, nearest first, until
            // a belt from 3 m below its foot to 3 m above its top is accepted.
            var hero = new Vector2(Cur.HeroX, Cur.HeroY);
            var cands = new List<int>();
            for (int i = 0; i < gw * gh; i++) if (map.GridRamp.Length == gw * gh && map.GridRamp[i] && map.GridLevel[i] == 0) cands.Add(i);
            cands.Sort((p, q) => (new Vector2(map.GridOriginX + (p % gw + 0.5f) * gc, map.GridOriginY + (p / gw + 0.5f) * gc) - hero).sqrMagnitude.CompareTo((new Vector2(map.GridOriginX + (q % gw + 0.5f) * gc, map.GridOriginY + (q / gw + 0.5f) * gc) - hero).sqrMagnitude));
            Vector2 up = default, mid = default; PlaceBelt ask = null; string tried = ""; float rampRun = map.GridRampRun;
            foreach (var best in cands)
            {
                var u = new Vector2(map.GridRampUpX[best], map.GridRampUpY[best]); u = Mathf.Abs(u.x) > Mathf.Abs(u.y) ? new Vector2(Mathf.Sign(u.x), 0f) : new Vector2(0f, Mathf.Sign(u.y));
                var m = new Vector2(map.GridOriginX + (best % gw + 0.5f) * gc, map.GridOriginY + (best / gw + 0.5f) * gc);
                float run = map.PlateauRun(map.RampPlateauAt(best));   // this ramp's own run (20 Nov: the abbey pad ramp runs 15 m)
                var tryAsk = new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(m - u * (run + 3f)), RealSim.SnapTile(m + u * (run + 3f)) } };
                string ans = null;
                for (int f = 0; f < 30 && ans == null; f++) { if (ui.TryCheck(tryAsk, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok" : r.reason; yield return null; }
                if (ans == "ok") { up = u; mid = m; ask = tryAsk; rampRun = run; break; }
                if (tried.Length < 200) tried += ans + " ";
            }
            if (ask == null) { Check("a belt up a ramp lies on its slope", false, $"SETUP FAILED: no ramp takes a belt ({cands.Count} ramp cells; {tried})"); yield break; }
            string why = null;
            ui.Send(ask, r => why = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => why != null, 5f);
            yield return new WaitForSeconds(4f);
            var belts = Object.FindFirstObjectByType<BeltRenderer>();
            if (why != "ok" || belts == null || belts.PlacedCount == 0) { Check("a belt up a ramp lies on its slope", false, $"SETUP FAILED: belt {why}, {belts?.PlacedCount ?? 0} pieces"); yield break; }
            int colliders = 0;
            foreach (var mf in WorldGame.Current.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name.ToLowerInvariant();
                if (!(n.Contains("plateau") || n.Contains("ramp") || n.Contains("ground") || n.Contains("terrain"))) continue;
                if (mf.GetComponent<Collider>() != null || mf.sharedMesh == null) continue;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; colliders++;
            }
            Physics.SyncTransforms();
            float Drawn(Vector3 p) => Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f) ? hit.point.y : Ground.At(p.x, p.z);
            float worst = 0f; Vector3 worstAt = default; int onSlope = 0;
            float tile = RenderSnapshot.TileSize;
            var ends = new List<(Vector3 a, Vector3 b)>();
            // 20 Nov: the piece's REAL ends, its mesh's ends put through its matrix (half a tile over Fit in its own frame). The 19 Nov
            // check stepped half a tile along the turned piece, the same mistake as the drawing, and so passed while each join stepped.
            float halfLocal = tile * 0.5f / Mathf.Max(0.01f, belts.Fit);
            for (int i = 0; i < belts.PlacedCount; i++)
            {
                var m = belts.PlacedAt(i); var c = (Vector3)m.GetColumn(3);
                if ((new Vector2(c.x, c.z) - mid).magnitude > rampRun + 4f) continue;
                var e0 = m.MultiplyPoint3x4(new Vector3(0f, 0f, -halfLocal)); var e1 = m.MultiplyPoint3x4(new Vector3(0f, 0f, halfLocal));
                ends.Add((e0, e1));
                if (Mathf.Abs(Ground.At(c.x, c.z) - Ground.At(c.x + up.x * tile, c.z + up.y * tile)) > 0.05f) onSlope++;
                foreach (var e in new[] { e0, e1 }) { float g = e.y - Drawn(e); if (Mathf.Abs(g) > Mathf.Abs(worst)) { worst = g; worstAt = e; } }
            }
            // Neighbour ends: each end against the nearest end of another piece.
            float worstJoin = 0f, worstGap = 0f;
            for (int i = 0; i < ends.Count; i++)
                foreach (var e in new[] { ends[i].a, ends[i].b })
                {
                    float near = 1e9f, dy = 0f;
                    for (int j = 0; j < ends.Count; j++) if (j != i) foreach (var o in new[] { ends[j].a, ends[j].b }) { float d = new Vector2(o.x - e.x, o.z - e.z).magnitude; if (d < near) { near = d; dy = o.y - e.y; } }
                    if (near < 0.2f && Mathf.Abs(dy) > Mathf.Abs(worstJoin)) worstJoin = dy;
                    if (near < 0.2f && near > worstGap) worstGap = near;
                }
            // Any grade the rules allow: the same placement (WorldKit.GroundTile) on made up ramps, flat, then a slope, then flat, at the
            // steepest ramp of this map, the rules' default (a 6 m plateau over a 9 m run) and one in one. Pieces both up the slope and
            // across it; each end against the next piece's and against the ground (3 cm).
            float mapGrade = 0f;
            for (int i = 0; i < gw * gh; i++)
            {
                if (map.GridRamp.Length != gw * gh || !map.GridRamp[i] || map.GridLevel[i] != 0) continue;
                var cc = new Vector2(map.GridOriginX + (i % gw + 0.5f) * gc, map.GridOriginY + (i / gw + 0.5f) * gc);
                var uu = new Vector2(map.GridRampUpX[i], map.GridRampUpY[i]) * (gc * 0.25f);
                mapGrade = Mathf.Max(mapGrade, Mathf.Abs(map.HeightAt(cc.x + uu.x, cc.y + uu.y) - map.HeightAt(cc.x - uu.x, cc.y - uu.y)) / (gc * 0.5f));
            }
            string madeUp = ""; float madeWorst = 0f;
            foreach (float grade in new[] { mapGrade, Hollowtide.Game.MapRow.DefaultPlateauHeight / Hollowtide.Core.Grid.RampRunMetres, 1f })
            {
                if (grade <= 0f) continue;
                float run = 6f;
                float Slope(float x, float y) => grade * Mathf.Clamp(y, 0f, run);
                float gradeWorst = 0f;
                foreach (float yaw in new[] { 0f, 90f })
                {
                    Vector3 prevEnd = default; bool hasPrev = false;
                    for (float t = -3f * tile; t <= run + 3f * tile; t += tile)
                    {
                        var at = yaw == 0f ? new Vector2(0.5f * tile, t + 0.5f * tile) : new Vector2(t + 0.5f * tile, run * 0.5f + 0.5f * tile);
                        var m = WorldKit.GroundTile(Slope, at, yaw, new Vector3(belts.Fit, 1f, belts.Fit));
                        var a = m.MultiplyPoint3x4(new Vector3(0f, 0f, -halfLocal)); var b = m.MultiplyPoint3x4(new Vector3(0f, 0f, halfLocal));
                        float off = Mathf.Max(Mathf.Abs(a.y - Slope(a.x, a.z)), Mathf.Abs(b.y - Slope(b.x, b.z)));
                        float join = hasPrev ? Vector3.Distance(prevEnd, a) : 0f;
                        gradeWorst = Mathf.Max(gradeWorst, Mathf.Max(off, join));
                        prevEnd = b; hasPrev = true;
                    }
                }
                madeUp += $"grade {grade:0.00} ({Mathf.Atan(grade) * Mathf.Rad2Deg:0} degrees): worst {gradeWorst * 100f:0.0} cm; ";
                madeWorst = Mathf.Max(madeWorst, gradeWorst);
            }
            Check("a belt lies on any slope the rules allow: on made up ramps each piece's ends on the ground and on the next piece's (3 cm)", madeUp.Length > 0 && madeWorst <= 0.03f, madeUp);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(mid.x, mid.y, 1f), 14f); for (int f = 0; f < 25; f++) yield return null; Photo(System.IO.Path.Combine(dir, "1-belt-up-the-ramp-side.png")); yield return new WaitForEndOfFrame(); }
            Check("a belt up a ramp lies on its slope: each piece's ends on the drawn ground and on its neighbour's (3 cm)", onSlope > 0 && Mathf.Abs(worst) <= 0.03f && Mathf.Abs(worstJoin) <= 0.03f && worstGap <= 0.03f,
                  $"{ends.Count} pieces near the ramp, {onSlope} on its slope (steepest grade here {mapGrade:0.00}); worst end {worst * 100f:+0;-0} cm off the drawn ground at ({worstAt.x:0.0}, {worstAt.z:0.0}), worst join {worstJoin * 100f:+0;-0} cm up or down, {worstGap * 100f:0} cm apart; 1-belt-up-the-ramp-side.png");

            // 22 Nov (screens' ghostground: the abbey ramp's west side drawn 1.5 m under the rules' ground): the drawn ground against the
            // rules' (MapView.HeightAt) over the whole map, at every cell's middle and 5 cm inside each of its edges and corners (on an edge
            // itself the ground is either cell's). Only the ground meshes are hit (the colliders above).
            {
                float worstGround = 0f; Vector3 worstGroundAt = default; int points = 0, off = 0;
                var insets = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.5f), new Vector2(0.5f, 0.05f), new Vector2(0.5f, 0.95f), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), new Vector2(0.05f, 0.95f), new Vector2(0.95f, 0.05f) };
                for (int cy = 0; cy < gh; cy++)
                    for (int cx = 0; cx < gw; cx++)
                        foreach (var ins in insets)
                        {
                            float px = map.GridOriginX + (cx + ins.x) * gc, pz = map.GridOriginY + (cy + ins.y) * gc;
                            if (!Physics.Raycast(new Vector3(px, 60f, pz), Vector3.down, out var hit, 120f)) continue;
                            points++;
                            float gap = hit.point.y - Ground.At(px, pz);
                            if (Mathf.Abs(gap) > 0.05f) off++;
                            if (Mathf.Abs(gap) > Mathf.Abs(worstGround)) { worstGround = gap; worstGroundAt = new Vector3(px, Ground.At(px, pz), pz); }
                        }
                Check("the drawn ground is the rules' ground everywhere (every cell's middle and 5 cm inside its edges and corners, 5 cm)", points > 1000 && off == 0,
                      $"{points} points, {off} off by more than 5 cm; worst {worstGround * 100f:+0;-0} cm at ({worstGroundAt.x:0.00}, {worstGroundAt.z:0.00}), rules ground {worstGroundAt.y:0.00}");
            }

            // 22 Nov (belt-edge, his F12 shot: a belt beside raised ground hung tipped and dark over the step). Belts along the foot and
            // along the top of a step, one run on each of its four sides: every piece's four corners on its own cell's ground (3 cm), so no
            // piece takes the next cell's height. And a belt laid straight up a step with no ramp: the rules' answer is logged.
            var edgeLines = new List<string>(); float edgeWorst = 0f; Vector3 edgeWorstAt = default; int edgeRuns = 0, edgePieces = 0; Vector2? edgeShot = null;
            var sides = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            int Level(int x, int y) => x < 0 || y < 0 || x >= gw || y >= gh ? -1 : map.GridLevel[y * gw + x];
            bool Ramp(int x, int y) => x >= 0 && y >= 0 && x < gw && y < gh && map.GridRamp.Length == gw * gh && map.GridRamp[y * gw + x];
            Vector2 CellMid(int x, int y) => new Vector2(map.GridOriginX + (x + 0.5f) * gc, map.GridOriginY + (y + 0.5f) * gc);
            float edgeHalf = tile * 0.5f * 0.98f / Mathf.Max(0.01f, belts.Fit);
            string stepAnswer = null;
            foreach (bool top in new[] { false, true })
                foreach (var side in sides)
                {
                    // Cells whose neighbour on this side is the other level (no ramp either), with three more such cells in a line along the edge.
                    var along = new Vector2Int(-side.y, side.x);
                    var found = new List<(Vector2 a, Vector2 b, Vector2 mid, Vector2Int cell)>();
                    for (int y = 0; y < gh && found.Count < 40; y++)
                        for (int x = 0; x < gw && found.Count < 40; x++)
                        {
                            bool ok = true;
                            for (int k = 0; k < 4 && ok; k++)
                            {
                                int cx = x + along.x * k, cy = y + along.y * k, nx = cx + side.x, ny = cy + side.y;
                                int here = Level(cx, cy), there = Level(nx, ny);
                                ok = here >= 0 && there >= 0 && !Ramp(cx, cy) && !Ramp(nx, ny) && (top ? here > 0 && there < here : here == 0 && there > 0);
                            }
                            // The tile of each cell that touches the edge (a cell may hold several tiles).
                            var toEdge = (Vector2)side * (gc * 0.5f - tile * 0.5f);
                            if (ok) found.Add((CellMid(x, y) + toEdge, CellMid(x + along.x * 3, y + along.y * 3) + toEdge, CellMid(x + along.x * 1, y + along.y * 1) + toEdge, new Vector2Int(x, y)));
                        }
                    found.Sort((p, q) => (p.mid - hero).sqrMagnitude.CompareTo((q.mid - hero).sqrMagnitude));
                    foreach (var run in found)
                    {
                        var lay = new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(run.a), RealSim.SnapTile(run.b) } };
                        string ans = null;
                        for (int f = 0; f < 30 && ans == null; f++) { if (ui.TryCheck(lay, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok" : r.reason; yield return null; }
                        if (ans != "ok") continue;
                        // Up the step with no ramp, from this run's middle cell to the cell over the edge: only asked, never laid.
                        if (stepAnswer == null && !top)
                        {
                            var upStep = new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(run.mid - (Vector2)side * tile), RealSim.SnapTile(run.mid + (Vector2)side * tile) } };
                            for (int f = 0; f < 30 && stepAnswer == null; f++) { if (ui.TryCheck(upStep, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) stepAnswer = r.ok ? "ACCEPTED" : r.reason; yield return null; }
                        }
                        string laid = null; ui.Send(lay, r => laid = r.ok ? "ok" : r.reason);
                        yield return WaitFor(() => laid != null, 5f);
                        if (laid != "ok") continue;
                        yield return new WaitForSeconds(2.5f);
                        float runWorst = 0f; int pieces = 0;
                        for (int i = 0; i < belts.PlacedCount; i++)
                        {
                            var m = belts.PlacedAt(i); var c = (Vector3)m.GetColumn(3);
                            var c2 = new Vector2(c.x, c.z);
                            if (Vector2.Distance(c2, (run.a + run.b) * 0.5f) > Vector2.Distance(run.a, run.b) * 0.5f + 0.3f) continue;
                            pieces++;
                            foreach (var (u, v) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
                            {
                                var corner = m.MultiplyPoint3x4(new Vector3(u * edgeHalf, 0f, v * edgeHalf));
                                float off = corner.y - Ground.At(corner.x, corner.z);
                                if (Mathf.Abs(off) > Mathf.Abs(runWorst)) runWorst = off;
                                if (Mathf.Abs(off) > Mathf.Abs(edgeWorst)) { edgeWorst = off; edgeWorstAt = corner; }
                            }
                        }
                        edgeRuns++; edgePieces += pieces;
                        edgeLines.Add($"{(top ? "top" : "foot")} {(side.x != 0 ? (side.x > 0 ? "east" : "west") : (side.y > 0 ? "north" : "south"))}: {pieces} pieces, worst corner {runWorst * 100f:+0;-0} cm");
                        if (edgeShot == null && !top && (side.x > 0 || side.y > 0)) edgeShot = run.mid;
                        break;
                    }
                }
            Debug.Log($"parade {scene}: a belt straight up a step with no ramp: {stepAnswer ?? "not asked (no foot run taken)"}");
            if (edgeShot is Vector2 es) yield return PhotoAround(dir, "2-belt-at-step-foot", WorldKit.ToWorld(es.x, es.y, 0.3f), 9f);
            Check("a belt along a step lies on its own ground: each piece's four corners on its cell (3 cm), foot and top, every side", edgeRuns >= 4 && Mathf.Abs(edgeWorst) <= 0.03f,
                  $"{edgeRuns} runs, {edgePieces} pieces; {string.Join("; ", edgeLines)}; worst {edgeWorst * 100f:+0;-0} cm at ({edgeWorstAt.x:0.0}, {edgeWorstAt.z:0.0}); 2-belt-at-step-foot-*.png");

            // 22 Nov, level1-slope (rules 102: a slope's side is open where the step is a metre or less, limits "rampSideStepMetres"): a belt
            // laid sideways off a ramp, from a ramp cell's middle out over its side onto the flat, 3 cells out. Every piece's four corners
            // on its own cell's ground (3 cm): the ramp pieces tilt with the slope under them, the flat pieces lie flat, and the step
            // between them is a step, no piece hung over it. The first one laid is pictured from four sides (one square to the step).
            {
                var offLines = new List<string>(); float offWorst = 0f; Vector3 offWorstAt = default; int offRuns = 0, offPieces = 0, offAsked = 0; Vector2? offShot = null; string offRefused = "";
                var offCands = new List<(Vector2 a, Vector2 b, Vector2 step, float drop)>();
                for (int i = 0; i < gw * gh && offCands.Count < 60; i++)
                {
                    if (map.GridRamp.Length != gw * gh || !map.GridRamp[i]) continue;
                    int x = i % gw, y = i / gw;
                    var u = new Vector2(map.GridRampUpX[i], map.GridRampUpY[i]);
                    var u4 = Mathf.Abs(u.x) > Mathf.Abs(u.y) ? new Vector2Int((int)Mathf.Sign(u.x), 0) : new Vector2Int(0, (int)Mathf.Sign(u.y));
                    foreach (var s in new[] { new Vector2Int(-u4.y, u4.x), new Vector2Int(u4.y, -u4.x) })
                    {
                        bool flat = true;
                        for (int k = 1; k <= 3 && flat; k++) { int nx = x + s.x * k, ny = y + s.y * k; flat = Level(nx, ny) >= 0 && !Ramp(nx, ny) && Level(nx, ny) == Level(x + s.x, y + s.y); }
                        if (!flat) continue;
                        var edge = CellMid(x, y) + (Vector2)s * (gc * 0.5f);
                        float inside = map.HeightAt(edge.x - s.x * 0.05f, edge.y - s.y * 0.05f), outside = map.HeightAt(edge.x + s.x * 0.05f, edge.y + s.y * 0.05f);
                        float drop = inside - outside;
                        if (drop < 0.05f || drop > 1.05f) continue;   // the low side with a real step the rules may open
                        offCands.Add((CellMid(x, y), CellMid(x + s.x * 3, y + s.y * 3), edge, drop));
                    }
                }
                offCands.Sort((p, q) => (p.step - hero).sqrMagnitude.CompareTo((q.step - hero).sqrMagnitude));
                foreach (var run in offCands)
                {
                    if (offRuns >= 3) break;
                    var lay = new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(run.a), RealSim.SnapTile(run.b) } };
                    string ans = null; offAsked++;
                    for (int f = 0; f < 30 && ans == null; f++) { if (ui.TryCheck(lay, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) ans = r.ok ? "ok" : r.reason; yield return null; }
                    if (ans != "ok") { if (offRefused.Length < 200) offRefused += (ans ?? "no answer") + " "; continue; }
                    string laid = null; ui.Send(lay, r => laid = r.ok ? "ok" : r.reason);
                    yield return WaitFor(() => laid != null, 5f);
                    if (laid != "ok") continue;
                    yield return new WaitForSeconds(2.5f);
                    float runWorst = 0f; int pieces = 0;
                    for (int i = 0; i < belts.PlacedCount; i++)
                    {
                        var m = belts.PlacedAt(i); var c = (Vector3)m.GetColumn(3);
                        if (Vector2.Distance(new Vector2(c.x, c.z), (run.a + run.b) * 0.5f) > Vector2.Distance(run.a, run.b) * 0.5f + 0.3f) continue;
                        pieces++;
                        foreach (var (pu, pv) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
                        {
                            var corner = m.MultiplyPoint3x4(new Vector3(pu * edgeHalf, 0f, pv * edgeHalf));
                            float off = corner.y - Ground.At(corner.x, corner.z);
                            if (Mathf.Abs(off) > Mathf.Abs(runWorst)) runWorst = off;
                            if (Mathf.Abs(off) > Mathf.Abs(offWorst)) { offWorst = off; offWorstAt = corner; }
                        }
                    }
                    offRuns++; offPieces += pieces;
                    offLines.Add($"step {run.drop:0.00} m at ({run.step.x:0.0}, {run.step.y:0.0}): {pieces} pieces, worst corner {runWorst * 100f:+0;-0} cm");
                    offShot ??= run.step;
                }
                Debug.Log($"parade {scene}: off a ramp's side: {offCands.Count} low sides with a step of 1 m or less, {offAsked} asked, refused: {(offRefused.Length > 0 ? offRefused : "none")}");
                if (offShot is Vector2 os) yield return PhotoAround(dir, "3-belt-off-ramp-side", WorldKit.ToWorld(os.x, os.y, 0.3f), 9f);
                Check("a belt off a ramp's low side lies on its own ground: each piece's four corners on its cell (3 cm), on the slope and on the flat", offRuns >= 1 && Mathf.Abs(offWorst) <= 0.03f,
                      offRuns == 0 ? $"none laid: {offCands.Count} low sides found, refused: {offRefused} (limits rampSideStepMetres 0 keeps the sides shut)"
                                   : $"{offRuns} runs, {offPieces} pieces; {string.Join("; ", offLines)}; worst {offWorst * 100f:+0;-0} cm at ({offWorstAt.x:0.0}, {offWorstAt.z:0.0}); 3-belt-off-ramp-side-*.png");
            }
        }
    }
}
