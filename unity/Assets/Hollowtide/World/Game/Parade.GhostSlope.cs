using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "ghostslope" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_ghostslope = Scene("ghostslope", "maps/abbey", "proof", "-", "-", p => p.GhostSlopeScene());

        IEnumerator GhostSlopeScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/ghostslope" : "../../../../Logs/ghostslope");
            System.IO.Directory.CreateDirectory(dir);
            // 20 Nov (Yassine: "when I select smtg on a slope, it highlights the base but based on a square ... it doesn't fit the building"):
            // a square outline laid the way ui lays it (Ghost.Square: four bars, each a unit cube of size (length + width, height, width)
            // turned along its side, through the Ghost.GroundTile hook, WorldKit.GhostTile) on made up ramps with a foot and a top, at the rules' default grade
            // and one in one. Each side's two corners must sit on the ground (3 cm). A side's middle over the ramp's foot or top bends
            // only when ui lays a long side as tile long bars; its worst is written beside, not judged.
            {
                float worstCorner = 0f, worstMiddle = 0f; string at = "";
                foreach (float grade in new[] { Hollowtide.Game.MapRow.DefaultPlateauHeight / Hollowtide.Core.Grid.RampRunMetres, 1f })
                {
                    float run = 6f;
                    float Slope(float x, float y) => grade * Mathf.Clamp(y, 0f, run);
                    foreach (float cy in new[] { -0.7f, 0f, 0.6f, 3f, run - 0.3f, run + 0.2f })
                        foreach (float side in new[] { 1f, 2.6f, 3.4f })
                        {
                            var c = new Vector2(0.3f, cy); float hs = side / 2f, width = 0.12f, height = 0.06f;
                            var corners = new[] { c + new Vector2(-hs, -hs), c + new Vector2(hs, -hs), c + new Vector2(hs, hs), c + new Vector2(-hs, hs) };
                            for (int k = 0; k < 4; k++)
                            {
                                // 20 Nov (screens 54ec9501): each side laid as ui lays it now, tile long pieces (TilePlan.BarPieces); each
                                // piece's ends and middle are judged.
                                Vector2 a = corners[k], b = corners[(k + 1) % 4], d = b - a; float len = d.magnitude;
                                var along = d / len; float yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                                foreach (var (from, to) in TilePlan.BarPieces(len, width, PlacementTool.Tile, t => { var q = a + along * Mathf.Clamp(t, 0f, len); return Slope(q.x, q.y); }))   // cut at the ramp's foot and top too, as Ghost.Bar does
                                {
                                    float plen = to - from;
                                    var m = WorldKit.GhostTile(Slope, a + along * ((from + to) / 2f), yaw, new Vector3(plen, height, width), height / 2f);
                                    float u = 0.5f * Mathf.Max(0f, plen - width) / plen;
                                    foreach (float t in new[] { -u, u })
                                    {
                                        var p = m.MultiplyPoint3x4(new Vector3(t, -0.5f, 0f));
                                        float off = p.y - Slope(p.x, p.z);
                                        if (Mathf.Abs(off) > Mathf.Abs(worstCorner)) { worstCorner = off; at = $"grade {grade:0.00}, square {side} m at y {cy}"; }
                                    }
                                    var mp = m.MultiplyPoint3x4(new Vector3(0f, -0.5f, 0f));
                                    float moff = mp.y - Slope(mp.x, mp.z);
                                    if (Mathf.Abs(moff) > Mathf.Abs(worstMiddle)) worstMiddle = moff;
                                }
                            }
                        }
                }
                Check("a selection or ghost square on a slope lies on the ground, its pieces' ends and middles (made up ramps, 3 cm)", Mathf.Abs(worstCorner) <= 0.03f && Mathf.Abs(worstMiddle) <= 0.03f,
                      $"worst piece end {worstCorner * 100f:+0.0;-0.0} cm ({at}); worst piece middle {worstMiddle * 100f:+0.0;-0.0} cm");
            }
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var map = runner.Map;
            if (map == null || map.Plateaus.Count == 0 || map.Plateaus[0].ramps.Count == 0) { Check("a plateau with a ramp", false, "none on this map"); yield break; }
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("the ui", false, "none"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block", "stone" }) Send(new DebugGive { item = it, count = 900 }, it);
            float Drop(Vector2 c, float half) { float lo = 1e9f, hi = -1e9f; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { float g = Ground.At(c.x + i * half, c.y + j * half); lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g); } return hi - lo; }
            // The footprint as the game reads it: its edges at 0.95 of the half width (Ground.Footprint).
            float Highest(Vector2 c, float half) { float hi = -1e9f, r = half * 0.95f; for (int i = -4; i <= 4; i++) for (int j = -4; j <= 4; j++) hi = Mathf.Max(hi, Ground.At(c.x + i * r / 4f, c.y + j * r / 4f)); return hi; }
            // A ramp spot (16:50 run: the steepest drop was a rock face, "That is solid rock"): every point of a 3 m square on ramp cells.
            bool RampCell(float x, float y) { int cx = Mathf.FloorToInt((x - map.GridOriginX) / map.GridCell), cy = Mathf.FloorToInt((y - map.GridOriginY) / map.GridCell); return cx >= 0 && cy >= 0 && cx < map.GridWidth && cy < map.GridHeight && map.GridRamp.Length == map.GridWidth * map.GridHeight && map.GridRamp[cy * map.GridWidth + cx]; }
            bool AllRamp(Vector2 c) { for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (!RampCell(c.x + i * 1.5f, c.y + j * 1.5f)) return false; return true; }
            Vector2 slope = default; float best = 0f;
            foreach (var pl in map.Plateaus)
                foreach (var (ax, ay, bx, by) in pl.ramps)
                {
                    var mid = new Vector2((ax + bx) / 2f, (ay + by) / 2f);
                    for (float dx = -12f; dx <= 12f; dx += 0.5f)
                        for (float dy = -12f; dy <= 12f; dy += 0.5f) { var c = mid + new Vector2(dx, dy); if (!AllRamp(c)) continue; float d = Drop(c, 1.5f); if (d > best) { best = d; slope = c; } }
                }
            if (best <= 0f) { Check("a ramp spot 3 m wide", false, "no spot on ramp cells near any plateau's ramp"); yield break; }
            Vector2 flat = slope + new Vector2(0f, -25f);
            for (int tries = 0; tries < 20 && Drop(flat, 1.5f) > 0.05f; tries++) flat += new Vector2(3f, -2f);
            Debug.Log($"parade {scene}: ramp spot ({slope.x:0.0}, {slope.y:0.0}) drops {best:0.00} m over 3 m; flat spot ({flat.x:0.0}, {flat.y:0.0}) drops {Drop(flat, 1.5f):0.00} m");
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "none"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            int n = 0, buried = 0; var lines = new List<string>();
            foreach (var (tool, half) in new[] { ("arrow_tower", 1f), ("stake_trap", 0.5f), ("belt", 0.5f), ("stone", 0.5f) })
                foreach (var (where, at) in new[] { ("ramp", slope), ("flat", flat) })
                {
                    hud.PickTool(tool);
                    rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(at.x, at.y), 40f);
                    for (int f = 0; f < 20; f++) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(at.x, at.y)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; yield return null; }
                    n++;
                    Photo(System.IO.Path.Combine(dir, $"{n}-{tool}-ghost-{where}.png"));
                    yield return new WaitForEndOfFrame();
                    float foot = Ghost.FootHeight(at, half), top = Highest(at, half);
                    if (foot < top - 0.02f) buried++;
                    lines.Add($"{tool} {where}: foot {foot:0.00}, highest ground {top:0.00}");
                    hud.ScriptedInput = new UiInput { mouse = Vector2.zero, cancel = true }; yield return null;
                    hud.ScriptedInput = null; yield return null;
                }
            Check("every ghost stands on the highest ground under its footprint, on a ramp and on flat ground", buried == 0 && best > 0.3f, $"{buried} buried of {n}; ramp drop {best:0.00} m; " + string.Join("; ", lines) + "; pictures 1 to 8");
            // 20 Nov (screens 2cd7a2ac, his ghost-look card): a sawmill ghost in its own colours on flat ground and on the ramp, its
            // price floating over it (the "On a slope" line on the ramp), and refused, red, on the Hearthfire's own spot.
            {
                var answers = new List<string>(); bool redRefused = false, rampPriced = false;
                var hearth = new Vector2(Cur.HearthX, Cur.HearthY);
                // The slope extra is paid in stone, open from base level 2 (rules c67de2c5): at level 1 the ramp ghost is refused
                // (slope_needs_stone_2) and its own colours never show (first run), so the base levels up first; the pile is full.
                Send(new GrowHearthfire(), "base level 2");
                yield return new WaitForSeconds(0.5f);
                foreach (var (where, at) in new[] { ("flat", flat), ("ramp", slope), ("refused", hearth) })
                {
                    hud.PickTool("sawmill");
                    rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(at.x, at.y), 32f);
                    for (int f = 0; f < 20; f++) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(at.x, at.y)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; yield return null; }
                    n++;
                    Photo(System.IO.Path.Combine(dir, $"{n}-sawmill-ghost-{where}.png"));
                    yield return new WaitForEndOfFrame();
                    var pl = hud.Placement;
                    if (where == "refused") redRefused = pl.CursorColor == UiKit.Bad;
                    if (where == "ramp") rampPriced = pl.SlopeExtra != null && pl.SlopeExtra.Count > 0;
                    answers.Add($"{where}: \"{pl.CursorText}\"{(pl.SlopeExtra != null ? ", slope extra " + string.Join(" ", pl.SlopeExtra.Select(kv => kv.Value + " " + kv.Key)) : "")}");
                    hud.ScriptedInput = new UiInput { mouse = Vector2.zero, cancel = true }; yield return null;
                    hud.ScriptedInput = null; yield return null;
                }
                Check("a building ghost on a ramp shows its slope price, and a refused one is red", rampPriced && redRefused, string.Join("; ", answers) + $"; pictures {n - 2} to {n}");
            }
            // A tower placed on the ramp: its model stands on the same rule.
            Vector2? placedAt = null;
            yield return PlaceFirst("arrow_tower", Around(slope, 1f, 2), v => placedAt = v);
            yield return new WaitForSeconds(1f);
            Debug.Log($"parade {scene}: tower on the ramp at {(placedAt.HasValue ? placedAt.Value.ToString() : "nowhere")}, drop there {(placedAt.HasValue ? Drop(placedAt.Value, 1f) : 0f):0.00} m");
            Transform root = null; foreach (var b in hud.Game.State.buildings) if (b.kind == "arrow_tower") { var go = GameObject.Find("building " + b.id); if (go != null) root = go.transform; }
            if (root == null) { Check("a tower placed on the ramp stands on the ground under it", false, "not placed (see the refusal above); the ghost check stands alone"); yield break; }
            float rootY = root.position.y, under = Highest(new Vector2(root.position.x, root.position.z), 0.95f);
            rig.Yaw = 90f; rig.Jump(root.position, 14f);
            for (int f = 0; f < 20; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "9-tower-placed-on-ramp-side.png"));
            yield return new WaitForEndOfFrame();
            Check("a tower placed on the ramp stands on the ground under it", rootY >= under - 0.05f, $"base {rootY:0.00} m, highest ground under it {under:0.00} m; 9-tower-placed-on-ramp-side.png");
        }
    }
}
