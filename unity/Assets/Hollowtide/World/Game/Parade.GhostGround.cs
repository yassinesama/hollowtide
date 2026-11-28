using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "ghostground" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_ghostground = Scene("ghostground", "maps/abbey", "proof", "-", "420", p => p.GhostGroundScene());

        // ghostground -map maps/abbey (19 Nov, Yassine: "Still the ghost on slope isn't doing well. Fix that."; ghostslope only read the
        // footprint height number at one ramp spot with four tools): every placing tool (junction 1x1, trap, tower 2x2, sawmill 3x3, wall
        // drag, belt drag, gate) at a ramp tile, the tile at its top and at its foot, a cliff edge (half up, half down), the new west and
        // east raised ground, the tower plateau's slope and flat ground, each footprint in its four turns. For every drawn ghost piece meant
        // to sit on the ground (ui's Ghost.GroundBoxes) its four bottom corners are compared with the DRAWN ground under them (a test-only
        // ray on the terrain meshes). A case fails when a corner is more than 5 cm inside the floor or above it, unless the ghost is red
        // (the rules refuse that spot). The worst case is pictured.
        IEnumerator GhostGroundScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/ghostground" : "../../../../Logs/ghostground");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("ghosts on the ground", false, "no ui or camera"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "block", "stone" }) Send(new DebugGive { item = it, count = 3000 }, it);
            CameraRig.NoInput = true; rig.Locked = false;
            yield return new WaitForSeconds(1f);
            // The drawn ground: test-only colliders on the terrain meshes, a ray straight down.
            int colliders = 0;
            foreach (var mf in WorldGame.Current.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name.ToLowerInvariant();
                if (!(n.Contains("plateau") || n.Contains("ramp") || n.Contains("ground") || n.Contains("terrain") || n.Contains("cliff") || n.Contains("wall top") || n.Contains("lip"))) continue;
                if (mf.GetComponent<Collider>() != null || mf.sharedMesh == null) continue;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; colliders++;
            }
            Physics.SyncTransforms();
            float Drawn(float x, float z) => Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out var hit, 120f) ? hit.point.y : Ground.At(x, z);
            Debug.Log($"parade {scene}: {colliders} terrain meshes given a test collider");
            // The spots, from the sim's own cells.
            var map = runner.Map; int gw = map.GridWidth, gh = map.GridHeight; float gc = map.GridCell;
            bool In(int x, int y) => x >= 0 && y >= 0 && x < gw && y < gh;
            int Lv(int x, int y) => In(x, y) ? map.GridLevel[y * gw + x] : -1;
            bool Rp(int x, int y) => In(x, y) && map.GridRamp[y * gw + x];
            Vector2 C(int x, int y) => new Vector2(map.GridOriginX + (x + 0.5f) * gc, map.GridOriginY + (y + 0.5f) * gc);
            var hero = new Vector2(Cur.HeroX, Cur.HeroY);
            var spots = new List<(string name, Vector2 at)>();
            Vector2? Nearest(System.Func<int, int, bool> ok) { Vector2? best = null; float bd = 1e9f; for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) if (ok(x, y)) { var c = C(x, y); float d = (c - hero).sqrMagnitude; if (d < bd) { bd = d; best = c; } } return best; }
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            bool Near(int x, int y, System.Func<int, int, bool> ok) { for (int i = 0; i < 4; i++) if (ok(x + dx[i], y + dy[i])) return true; return false; }
            void Add(string name, Vector2? at) { if (at.HasValue) spots.Add((name, at.Value)); else Debug.Log($"parade {scene}: no {name} on this map"); }
            Add("ramp tile", Nearest((x, y) => Rp(x, y) && Lv(x, y) == 0));
            Add("top of a ramp", Nearest((x, y) => Lv(x, y) > 0 && !Rp(x, y) && Near(x, y, (a, b) => Rp(a, b))));
            Add("foot of a ramp", Nearest((x, y) => Lv(x, y) == 0 && !Rp(x, y) && Near(x, y, (a, b) => Rp(a, b))));
            var edge = Nearest((x, y) => Lv(x, y) > 0 && !Rp(x, y) && Near(x, y, (a, b) => Lv(a, b) == 0 && !Rp(a, b)));
            if (edge.HasValue) { var e = edge.Value; Vector2 low = e; float bestLow = 1e9f; for (int i = 0; i < 4; i++) { var q = e + new Vector2(dx[i], dy[i]) * gc; if (Ground.At(q.x, q.y) < 0.5f) { float d = (q - e).sqrMagnitude; if (d < bestLow) { bestLow = d; low = q; } } } spots.Add(("cliff edge, half up half down", (e + low) * 0.5f)); }
            Vector2 west = default, east = default; int nw = 0, ne = 0; float hx = Cur.HearthX;
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) if (Lv(x, y) > 0 && !Rp(x, y)) { var c = C(x, y); if (c.x < hx) { west += c; nw++; } else { east += c; ne++; } }
            if (nw > 0) spots.Add(("new west raised ground", west / nw)); if (ne > 0) spots.Add(("new east raised ground", east / ne));
            if (map.Plateaus.Count > 0 && map.Plateaus[0].ramps.Count > 0) { var (ax, ay, bx, by) = map.Plateaus[0].ramps[0]; var mid = new Vector2((ax + bx) / 2f, (ay + by) / 2f); Add("tower plateau slope", Nearest((x, y) => Rp(x, y) && (C(x, y) - mid).sqrMagnitude < 100f)); }
            Add("flat ground", Nearest((x, y) => Lv(x, y) == 0 && !Rp(x, y) && (C(x, y) - hero).sqrMagnitude > 36f && !Near(x, y, (a, b) => Lv(a, b) != 0 || Rp(a, b))));
            var tools = new[] { ("junction", "belt_junction", 1, false), ("trap", "stake_trap", 1, false), ("tower", "arrow_tower", 2, false), ("building", "sawmill", 3, false), ("wall", "stone", 1, true), ("belt", "belt", 1, true), ("gate", "gate", 1, false) };
            var fails = new List<string>(); int cases = 0; float worst = 0f; string worstName = null; (string tool, Vector2 at, int turn) worstCase = default;
            // 15:50 run: 214 to 331 pieces and the same 3 m gap at every spot: pieces of other ghosts far from the cursor (the step's
            // demo line, the cell tiles round the base) were measured too. Only pieces within 8 m of the spot count for the case; the
            // worst far piece is logged with its place, a finding of its own.
            Vector2 caseAt = default; float farWorst = 0f; Vector3 farAt = default;
            // 22 Nov (belt-edge): the worst piece of each case, so the code that drew it can be found (its centre, size and the ground there).
            Matrix4x4 worstPiece = default; Vector3 worstCorner = default;
            float Measure(out int boxes)
            {
                float w = 0f; boxes = 0;
                foreach (var m in Ghost.GroundBoxes)
                {
                    var centre = m.MultiplyPoint3x4(Vector3.zero);
                    bool near = (new Vector2(centre.x, centre.z) - caseAt).magnitude <= 8f;
                    if (near) boxes++;
                    for (int i = 0; i < 4; i++)
                    {
                        // 22 Nov (belt-edge, red since before: 3 m "gaps" at steps): a corner just inside the piece, not on its edge. A point
                        // on a cell's edge reads the next cell's ground, so a piece beside a step measured the step's top or foot.
                        var corner = m.MultiplyPoint3x4(new Vector3(i % 2 == 0 ? -0.49f : 0.49f, -0.5f, i < 2 ? -0.49f : 0.49f));
                        float gap = corner.y - Drawn(corner.x, corner.z);
                        if (near) { if (Mathf.Abs(gap) > Mathf.Abs(w)) { w = gap; worstPiece = m; worstCorner = corner; } }
                        else if (Mathf.Abs(gap) > Mathf.Abs(farWorst)) { farWorst = gap; farAt = corner; }
                    }
                }
                return w;
            }
            foreach (var (tool, kind, size, drag) in tools)
                foreach (var (where, at) in spots)
                    for (int turn = 0; turn < (drag ? 1 : (size > 1 || kind == "stake_trap" ? 4 : 1)); turn++)
                    {
                        hud.PickTool(kind); caseAt = at;
                        rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(at.x, at.y), 30f);
                        for (int f = 0; f < 8; f++) yield return null;
                        Vector2 Screen(Vector2 w2) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(w2.x, w2.y)); return new Vector2(sp.x, sp.y); }
                        for (int r = 0; r < turn; r++) { hud.ScriptedInput = new UiInput { mouse = Screen(at), rotate = true }; yield return null; hud.ScriptedInput = new UiInput { mouse = Screen(at) }; yield return null; }
                        float gap; int boxes;
                        if (drag)
                        {
                            var a = at + new Vector2(-2f * gc, 0f); var b = at + new Vector2(2f * gc, 0f);
                            hud.ScriptedInput = new UiInput { mouse = Screen(a), leftDown = true, leftHeld = true }; yield return null;
                            for (int f = 0; f < 10; f++) { hud.ScriptedInput = new UiInput { mouse = Screen(Vector2.Lerp(a, b, f / 9f)), leftHeld = true }; yield return null; }
                            yield return null;
                            gap = Measure(out boxes);
                            hud.ScriptedInput = new UiInput { mouse = Screen(b), cancel = true }; yield return null;
                        }
                        else
                        {
                            for (int f = 0; f < 10; f++) { hud.ScriptedInput = new UiInput { mouse = Screen(at) }; yield return null; }
                            gap = Measure(out boxes);
                            hud.ScriptedInput = new UiInput { mouse = Screen(at), cancel = true }; yield return null;
                        }
                        hud.ScriptedInput = null; yield return null;
                        cases++;
                        string name = $"{tool} at {where}{(turn > 0 ? $", turned {turn * 90}" : "")}";
                        Debug.Log($"parade {scene}: {name}: {boxes} ground pieces, worst corner {gap * 100f:+0;-0} cm from the drawn ground");
                        if (Mathf.Abs(gap) > 0.05f)
                        {
                            var pc = worstPiece.MultiplyPoint3x4(Vector3.zero);
                            Debug.Log($"parade {scene}: {name}: worst piece centre ({pc.x:0.00}, {pc.y:0.00}, {pc.z:0.00}), size ({worstPiece.GetColumn(0).magnitude:0.00} x {worstPiece.GetColumn(1).magnitude:0.00} x {worstPiece.GetColumn(2).magnitude:0.00}), {(new Vector2(pc.x, pc.z) - at).magnitude:0.0} m from the cursor; its corner at ({worstCorner.x:0.00}, {worstCorner.y:0.00}, {worstCorner.z:0.00}) over drawn ground {Drawn(worstCorner.x, worstCorner.z):0.00}, rules ground {Ground.At(worstCorner.x, worstCorner.z):0.00}, rules ground under its centre {Ground.At(pc.x, pc.z):0.00}");
                        }
                        if (boxes == 0) { Debug.Log($"parade {scene}: {name}: no ghost drawn (tool refused or not on the bar)"); continue; }
                        if (Mathf.Abs(gap) > 0.05f) fails.Add($"{name} {gap * 100f:+0;-0} cm");
                        if (Mathf.Abs(gap) > Mathf.Abs(worst)) { worst = gap; worstName = name; worstCase = (kind, at, turn); }
                    }
            // The worst case again, pictured from his camera.
            if (worstName != null)
            {
                hud.PickTool(worstCase.tool); rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(worstCase.at.x, worstCase.at.y), 22f);
                for (int f = 0; f < 10; f++) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(worstCase.at.x, worstCase.at.y)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; yield return null; }
                Photo(System.IO.Path.Combine(dir, "1-worst-case.png"));
                yield return new WaitForEndOfFrame();
                hud.ScriptedInput = new UiInput { cancel = true }; yield return null; hud.ScriptedInput = null;
            }
            Debug.Log($"parade {scene}: the worst ghost piece away from the cursor: {farWorst * 100f:+0;-0} cm at ({farAt.x:0.0}, {farAt.z:0.0})");
            Check("no ghost piece anywhere sits more than 5 cm off the drawn ground", Mathf.Abs(farWorst) <= 0.05f, $"worst {farWorst * 100f:+0;-0} cm at ({farAt.x:0.0}, {farAt.z:0.0}) (a ghost other than the one under the cursor)");
            Check("every ghost piece sits on the drawn ground (5 cm) at ramps, ramp tops and feet, cliff edges, the raised ground, the slope and flat, in every turn", cases > 0 && fails.Count == 0,
                  $"{cases} cases, {fails.Count} off; worst {worst * 100f:+0;-0} cm at {worstName ?? "none"}" + (fails.Count > 0 ? "; off: " + string.Join("; ", fails.Take(30)) : "") + "; 1-worst-case.png");
        }
    }
}
