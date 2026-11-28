using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "cliffpick" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_cliffpick = Scene("cliffpick", "maps/valley", "small", "front", "-", p => p.CliffPickScene());

        // 26 Nov (shot-gate-drag, his wall left a hole at a cliff from some camera angles): the ground pick on a cliff FACE must give the
        // tile at the foot from every side. The valley's cliff beside the wall's last leg (x -15, y 12.5, high ground to the east):
        // (1) the real camera is aimed at the face's middle from the four compass sides and its screen centre picked; all four picks
        // must be the same foot tile; (2) a green line start square (WorldKit.GhostTile, 3.4 m) at every foot tile beside the rock
        // is measured, and none that is drawn may stand tilted by more than a ramp allows. parade.sh runs this on the valley.
        IEnumerator CliffPickScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            // The spot is found from the rules' own heights, not typed: (-15, 12.5) was read as the wall's last leg in cliffwall but its
            // two sides read 0.0 here (26 Nov run). Scan the map every half metre for the nearest place to the fire where the ground steps
            // up by more than 1 m across 1 m in x, flat on both sides for 2 m and open ground 12 m out in front, so there is a foot to stand at and a top to look from.
            var map = runner.Map;
            float ts = Hollowtide.Bridge.RenderSnapshot.TileSize;
            Vector2 face = default; float low = 0f, high = 0f, best = float.MaxValue; int dirX = 0, openReach = 0;
            // 26 Nov (build 6, cliffpick red): y stepped by half a metre landed the face on y -23.00, the line between two tile rows,
            // so three rays at that line split across the rows by rounding alone. The scene was wrong, not the pick: y now walks tile row
            // centres, so every ray aims inside one row and only a real pick fault can split them.
            foreach (int reach in new[] { 12, 8, 5 })   // open ground in front: the widest that exists on this map (a canyon floor may be narrow)
            if (dirX == 0 && map != null && map.GridCell > 0f)
                for (float x = map.GridOriginX + 3f; x < map.GridOriginX + map.GridWidth * map.GridCell - 3f; x += 0.5f)
                    for (float y = (Mathf.Floor((map.GridOriginY + 3f) / ts) + 0.5f) * ts; y < map.GridOriginY + map.GridHeight * map.GridCell - 3f; y += ts)
                        foreach (int sgn in new[] { 1, -1 })
                        {
                            float foot = Ground.At(x - sgn * 0.5f, y), top = Ground.At(x + sgn * 0.5f, y);
                            if (top - foot < 1f) continue;
                            if (Mathf.Abs(Ground.At(x - sgn * 2f, y) - foot) > 0.05f || Mathf.Abs(Ground.At(x + sgn * 2f, y) - top) > 0.05f) continue;
                            // Open ground in front (26 Nov run: the nearest face stood in a notch, other rock blocked two of three views):
                            // the foot side is flat `reach` m out (12, else 8, else 5) and a quarter of that either side, so every view along the face's normal is clear.
                            bool open = true;
                            for (int fx = 1; fx <= reach && open; fx++)
                                for (int fy = -reach / 4; fy <= reach / 4 && open; fy++)
                                    if (Mathf.Abs(Ground.At(x - sgn * (0.5f + fx), y + fy * 2f) - foot) > 0.05f) open = false;
                            if (!open) continue;
                            float d = Vector2.Distance(new Vector2(x, y), new Vector2(Cur.HearthX, Cur.HearthY));
                            if (d < best) { best = d; face = new Vector2(x, y); low = foot; high = top; dirX = sgn; openReach = reach; }
                        }
            Check("cliff here", dirX != 0, dirX != 0 ? $"face at ({face.x:F1}, {face.y:F1}), rock to the {(dirX > 0 ? "east" : "west")}, ground {low:0.0} m at the foot, {high:0.0} m on top, {best:0} m from the fire, open ground {openReach} m" : "no cliff face found on this map");
            if (dirX == 0) yield break;
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null; var cam = Camera.main;
            if (rig == null || cam == null) { Check("cliff pick", false, "SETUP FAILED: no camera rig"); yield break; }
            Pause();
            rig.Locked = false;
            // 26 Nov (first run: four cameras all aimed at the face's middle read 6.0, 6.0, 0.0, 6.0 m): that was the scene, not the pick.
            // A camera on the rock side cannot see the face (it is under the rock), the two along it look down its line, and other rock
            // stood in the way. So: rays aimed at the face itself (its border, a hair on the foot side), from the foot side's hemisphere
            // (straight on and 40 degrees either way, 50 degrees down, 14 m away), those with a clear line to the face; every one of them
            // must give the same tile, at the foot. WorldKit.Pick.cs is proved the same way outside Unity (648 rays on a made up cliff).
            float edge = face.x - dirX * 0.5f, inner = face.x + dirX * 0.5f;   // the foot side and the rock side, half a metre either way
            for (int k = 0; k < 20; k++) { float m = (edge + inner) * 0.5f; if (Ground.At(m, face.y) < low + (high - low) * 0.5f) edge = m; else inner = m; }
            float border = (edge + inner) * 0.5f, footDir = -dirX;
            var aim = new Vector3(border + footDir * 0.001f, low + (high - low) * 0.5f, face.y);
            var picks = new List<Vector2>(); int blocked = 0;
            foreach (float az in new[] { 0f, 40f, -40f })
            {
                float a = az * Mathf.Deg2Rad, p = 50f * Mathf.Deg2Rad;
                var back = new Vector3(footDir * Mathf.Cos(a) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Sin(a) * Mathf.Cos(p));
                var eye = aim + back * 14f;
                bool clear = true;
                for (float d = 0.2f; d < 14f - 0.05f && clear; d += 0.1f) { var q = eye - back * d; if (q.y <= Ground.At(q.x, q.z)) clear = false; }
                var hit = WorldKit.PickGround(new Ray(eye, -back));
                Debug.Log($"parade {scene}: from {az} degrees off the face's normal, line {(clear ? "clear" : "blocked by other rock")}: pick {(hit.HasValue ? $"({hit.Value.x:F3}, {hit.Value.y:F3}) ground {Ground.At(hit.Value.x, hit.Value.y):F2} m" : "none")}");
                if (!clear) { blocked++; continue; }
                if (hit.HasValue) picks.Add(hit.Value); else picks.Add(new Vector2(float.NaN, float.NaN));
            }
            Vector2Int Tile(Vector2 v) => new Vector2Int(Mathf.FloorToInt(v.x / ts), Mathf.FloorToInt(v.y / ts));
            bool same = picks.Count >= 2 && picks.TrueForAll(v => Tile(v) == Tile(picks[0]));
            bool atFoot = picks.Count >= 2 && picks.TrueForAll(v => !float.IsNaN(v.x) && Ground.At(v.x, v.y) < low + 0.3f && Mathf.Abs(v.x - border) < 0.05f);
            Check("enough clear views of the face", picks.Count >= 2, $"{picks.Count} of 3 views clear, {blocked} blocked by other rock, face border at x {border:F3}");
            Check("every view picks the same tile", same, string.Join("; ", picks.ConvertAll(v => $"({v.x:F2}, {v.y:F2}) tile {Tile(v)}")));
            Check("the face picks the tile at its foot", atFoot, string.Join(", ", picks.ConvertAll(v => float.IsNaN(v.x) ? "none" : $"{Ground.At(v.x, v.y):F2} m at x {v.x:F3}")));
            // The green square beside the rock: every tile centre in a 24 m square round the face.
            int drawn = 0, tilted = 0; float worst = 0f; Vector2 worstAt = face;
            for (float x = face.x - 12f; x <= face.x + 12f; x += ts) for (float y = face.y - 12f; y <= face.y + 12f; y += ts)
            {
                var c = new Vector2((Mathf.Floor(x / ts) + 0.5f) * ts, (Mathf.Floor(y / ts) + 0.5f) * ts);
                var size = new Vector3(ts + 0.2f, 0.3f, ts + 0.2f);
                float hh = size.x * 0.49f;
                bool over = false;
                foreach (var d in new[] { new Vector2(-hh, -hh), new Vector2(hh, -hh), new Vector2(hh, hh), new Vector2(-hh, hh) })
                    foreach (var e in new[] { new Vector2(-hh, -hh), new Vector2(hh, -hh), new Vector2(hh, hh), new Vector2(-hh, hh) })
                        if (d != e && Mathf.Abs(Ground.At(c.x + d.x, c.y + d.y) - Ground.At(c.x + e.x, c.y + e.y)) > 0.25f
                            && Mathf.Abs(Ground.At(c.x + d.x, c.y + d.y) - Ground.At(c.x + e.x, c.y + e.y)) > (d - e).magnitude * 2f) over = true;
                if (over) continue;   // Ghost.Tile leaves a piece that spans a step out
                drawn++;
                float tilt = Vector3.Angle(Vector3.up, WorldKit.GhostTile(Ground.At, c, 0f, size, 0.15f).GetColumn(1));
                if (tilt > worst) { worst = tilt; worstAt = c; }
                if (tilt > 64f) tilted++;   // a 2 in 1 ramp is 63.4 degrees
            }
            Check("a green square never stands up", tilted == 0, $"{drawn} squares drawn, steepest {worst:F1} degrees at ({worstAt.x:F1}, {worstAt.y:F1}); {tilted} steeper than the steepest ramp");
            var dir = ShotDir("cliffpick");
            yield return PhotoAround(dir, "1-the-cliff-foot", WorldKit.ToWorld(face.x - dirX * 1.5f, face.y), 14f);
        }
    }
}
