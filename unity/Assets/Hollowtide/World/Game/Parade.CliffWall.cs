using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "cliffwall" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_cliffwall = Scene("cliffwall", "maps/valley", "small", "front", "-", p => p.CliffWallScene());

        // A wall at a cliff (13 Nov, his stone wall up the face; 14 Nov, his valley wall ending in a pier up the rock): see below.
        IEnumerator CliffWallScene()
        {
            // 14 Nov, Yassine's valley wall (run 2026-11-14-135512-valley, tick 9445): from the lake to the right cliff, its last leg
            // (-15,13) to (-15,12) on the cell border at the cliff foot. It showed a tall leaning piece up the face. Wanted: the wall
            // stops at the foot of the cliff, flush against the rock, nothing drawn on the face or on top. parade.sh runs this on the valley.
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 400 }, "give");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(-24f, 13f), to = new Vector2(-15f, 12f),
                points = new List<Vector2> { new Vector2(-24f, 13f), new Vector2(-15f, 13f), new Vector2(-15f, 12f) } }, "his valley wall");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(10f);
            float lowGround = Mathf.Min(Ground.At(-20f, 12.7f), Ground.At(-20f, 13.3f));
            float highGround = Mathf.Max(Ground.At(-14.7f, 12.5f), Ground.At(-15.3f, 12.5f));
            Check("cliff here", highGround - lowGround > 1f, $"ground {lowGround:0.0} m along the wall, {highGround:0.0} m beside its last leg");
            var wallsDrawn = WorldGame.Current != null ? WorldGame.Current.GetComponentInChildren<WallRenderer>() : null;
            var walls = wallsDrawn != null ? wallsDrawn.GetComponentsInChildren<Transform>(true).Where(t => t.name == "piece").ToList() : new List<Transform>();
            Check("wall pieces drawn", walls.Count > 0, $"{walls.Count} pieces");
            if (walls.Count == 0) yield break;
            int tilted = 0, high = 0;
            foreach (var p in walls)
            {
                if (Mathf.Abs(p.forward.y) > 0.01f) tilted++;
                var bb = WorldKit.Bounds(p);
                if (bb.min.y > lowGround + 0.3f || bb.max.y > lowGround + 2.5f) high++;
            }
            Check("pieces upright", tilted == 0, $"{tilted} of {walls.Count} pieces tilted");
            Check("nothing on the face or top", high == 0, $"{high} of {walls.Count} pieces stand above the cliff foot or reach up the face");
            float top = float.MinValue;
            foreach (var r in wallsDrawn.GetComponentsInChildren<Renderer>(false)) top = Mathf.Max(top, r.bounds.max.y);
            Check("posts at the foot", top < lowGround + 2.5f, $"the highest drawn part of any wall or post is at {top:0.0} m, the foot at {lowGround:0.0} m");
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(-17f, 12.5f), 16f); yield return null; yield return null; Picture(cam, "cliff-wall.png"); }
            yield return host.StartCoroutine(RampChecks(cam, rig));
        }

        // The valley's south ramp (x 19 to 25, from the plateau edge at y -40 down to about -49; 14 Nov evening, Yassine: "the enemies go
        // under, they went under earth somehow. When I build a wall on that slope ... it builds on level 0 (down) and level 1 being up").
        // The drawn surface is read by casting down onto the terrain's own meshes (plateau, cliff, ramp, given colliders for the check):
        // (1) over the whole ramp, every quarter metre, the height bodies are drawn at (Ground.At) against that surface; (2) the hero walking
        // up it, each frame; (3) a wall across the ramp and one along it, each piece standing on the ground under its own span (no piece
        // left out, none above it, none sunk).
        IEnumerator RampChecks(Camera cam, CameraRig rig)
        {
            var added = new List<Collider>();
            foreach (var mf in WorldGame.Current.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                if (mf.transform.parent != WorldGame.Current.transform || !(n.StartsWith("plateau") || n.StartsWith("cliff") || n.StartsWith("ramp"))) continue;
                if (mf.GetComponent<Collider>() == null) added.Add(mf.gameObject.AddComponent<MeshCollider>());
            }
            float Surface(float x, float y) => Physics.Raycast(new Vector3(x, 60f, y), Vector3.down, out var hit, 120f) ? hit.point.y - 0.02f : 0f;   // the ramp mesh is laid 0.02 m up
            int samples = 0, off = 0; float worst = 0f; Vector2 worstAt = default;
            for (float x = 19.125f; x < 25f; x += 0.25f)
                for (float y = -49.875f; y < -38f; y += 0.25f)
                {
                    float d = Ground.At(x, y) - Surface(x, y);
                    samples++;
                    if (Mathf.Abs(d) > Mathf.Abs(worst)) { worst = d; worstAt = new Vector2(x, y); }
                    if (Mathf.Abs(d) > 0.15f) off++;
                }
            Check("ramp: bodies drawn on the surface", samples > 0 && off == 0, $"{samples} spots, {off} more than 0.15 m off the drawn ramp, the worst {worst:+0.00;-0.00} m at ({worstAt.x}, {worstAt.y}) (minus: drawn under it)");

            // The hero walks up it.
            var start = new Vector2(22f, -52f); var top = new Vector2(22f, -36f);
            Send(new HeroMove { pos = start }, "hero to the ramp foot");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return WaitFor(() => Vector2.Distance(new Vector2(Cur.HeroX, Cur.HeroY), start) < 1f, 40f);
            Send(new HeroMove { pos = top }, "hero up the ramp");
            Send(new SetSpeed { speed = 1 }, "speed 1");
            int frames = 0, under = 0; float worstHero = 0f;
            float until = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < until && Vector2.Distance(new Vector2(Cur.HeroX, Cur.HeroY), top) > 0.7f)
            {
                yield return null;
                float hx = Cur.HeroX, hy = Cur.HeroY;
                if (hx < 19f || hx > 25f || hy < -50f || hy > -39f) continue;
                frames++;
                float d = Ground.At(hx, hy) - Surface(hx, hy);
                if (Mathf.Abs(d) > Mathf.Abs(worstHero)) worstHero = d;
                if (d < -0.15f) under++;
            }
            Check("ramp: the hero walking up stays on it", frames > 0 && under == 0, $"{frames} frames on the ramp, {under} drawn more than 0.15 m under it, the worst {worstHero:+0.00;-0.00} m");

            // Walls across and along the ramp.
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 400 }, "give");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(18f, -45f), to = new Vector2(26f, -45f) }, "wall across the ramp");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(20f, -50f), to = new Vector2(20f, -40f) }, "wall up the ramp");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(8f);
            var wr = WorldGame.Current.GetComponentInChildren<WallRenderer>();
            int pieces = 0, bad = 0; string worstPiece = null; float worstGap = 0f;
            foreach (var p in wr.GetComponentsInChildren<Transform>(true))
            {
                if (p.name != "piece") continue;
                var pos = p.position;
                if (pos.x < 17.5f || pos.x > 26.5f || pos.z < -50.5f || pos.z > -39.5f) continue;
                pieces++;
                var bb = WorldKit.Bounds(p);
                float groundUnder = float.MaxValue;
                for (float f = -0.45f; f <= 0.45f; f += 0.15f) groundUnder = Mathf.Min(groundUnder, Ground.At(pos.x + p.forward.x * f, pos.z + p.forward.z * f));
                float gap = bb.min.y - groundUnder;
                if (Mathf.Abs(gap) > Mathf.Abs(worstGap)) { worstGap = gap; worstPiece = $"({pos.x:0.0},{pos.z:0.0})"; }
                if (Mathf.Abs(gap) > 0.15f) bad++;
            }
            // Across: 8 pieces; up the ramp: 10. Each on the ground under it.
            Check("ramp: walls across and up the ramp, every piece on its ground", pieces >= 16 && bad == 0, $"{pieces} pieces drawn of 18, {bad} more than 0.15 m off the ground under them, the worst {worstGap:+0.00;-0.00} m at {worstPiece}");
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(22f, -45f), 18f); yield return null; yield return null; Picture(cam, "ramp-wall.png"); }
            foreach (var c in added) Object.Destroy(c);
        }
    }
}
