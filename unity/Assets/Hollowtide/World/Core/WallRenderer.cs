using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Walls from the snapshot: each wall is a line from one point to another, drawn as one piece model
    // repeated along it (a table from the game layer maps a wall kind name to its piece and the piece
    // length). Rebuilt only when the wall list changes.
    public sealed class WallRenderer : MonoBehaviour
    {
        // How thick a wall is drawn, metres: the same as the sim blocks (DESIGN.md, 2026-11-04).
        public const float Thickness = 0.5f;
        // Exact: the piece is made to the wall's measures (the oak palisade and gate), so it is put on the
        // line as it is, not turned, squeezed or moved.
        public sealed class Look { public Func<Transform, GameObject> Piece; public float PieceLength = 1f; public bool Exact; }
        // The oak gates' bars, each with the middle of its gate, for the game layer to lift.
        public readonly List<(Transform bar, Vector3 at, Quaternion rest)> GateBars = new List<(Transform, Vector3, Quaternion)>();
        public readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>();
        public IReadOnlyList<string> KindNames;
        int version = -1;
        Transform root;
        // The walls and posts drawn in batches (14 Nov, batching step 1): one call per piece mesh and material instead of one per piece.
        readonly RendererBatcher batcher = new RendererBatcher();
        public int BatchedRenderers => batcher.Taken;
        public int BatchGroups => batcher.GroupsDrawn;

        // Draws the batched walls, after the gates were lifted this frame.
        public void DrawBatched() => batcher.Draw();

        public void Show(RenderSnapshot s)
        {
            if (s.WallVersion != version) Rebuild(s);
            ShowSites(s);
        }

        // One holder per wall on the ground, so a wall rises and comes down by its holder's height alone.
        readonly Dictionary<int, Transform> holders = new Dictionary<int, Transform>();
        HashSet<int> scaled = new HashSet<int>(), scaledBefore = new HashSet<int>();

        void ShowSites(RenderSnapshot s)
        {
            (scaled, scaledBefore) = (scaledBefore, scaled);
            scaled.Clear();
            for (int i = 0; i < s.SiteCount; i++)
            {
                if (!holders.TryGetValue(s.SiteId[i], out var holder)) continue;
                float high = s.SiteDown[i] ? 1f - s.SiteProgress[i] : s.SiteProgress[i];
                holder.localScale = new Vector3(1f, Mathf.Max(0.05f, high), 1f);
                scaled.Add(s.SiteId[i]);
            }
            foreach (int id in scaledBefore)
                if (!scaled.Contains(id) && holders.TryGetValue(id, out var holder)) holder.localScale = Vector3.one;
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.WallVersion;
            holders.Clear();
            GateBars.Clear();
            batcher.Clear();
            if (root != null) Destroy(root.gameObject);
            root = new GameObject("walls").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < s.WallCount; i++)
            {
                string kind = KindNames != null && s.WallKind[i] >= 0 && s.WallKind[i] < KindNames.Count ? KindNames[s.WallKind[i]] : null;
                var a = WorldKit.ToWorld(s.WallFromX[i], s.WallFromY[i]);
                var b = WorldKit.ToWorld(s.WallToX[i], s.WallToY[i]);
                var holder = Lay(kind, a, b, root, GateBars);
                if (holder == null) continue;
                holders[s.WallId[i]] = holder;
                var flatAb = new Vector3(b.x - a.x, 0f, b.z - a.z);   // the posts stand upright too
                var dir = flatAb.sqrMagnitude > 0.000001f ? flatAb.normalized : Vector3.right;
                AddEnd(s.WallFromX[i], s.WallFromY[i], dir, kind);
                AddEnd(s.WallToX[i], s.WallToY[i], -dir, kind);
            }
            // Posts: one at every end of a wall line (where the sim stops a wall at a building's edge
            // it stands flush against it), one at every corner where two lines meet at an angle.
            // Gates get none of their own; the wall next to them carries the post.
            foreach (var kv in ends)
            {
                var (count, kind, d0, d1) = kv.Value;
                bool corner = count >= 2 && Mathf.Abs(Vector3.Dot(d0, d1)) < 0.7f;
                bool end = count == 1;
                if (!corner && !end) continue;
                if (IsGate(kind)) continue;
                var at = new Vector3(kv.Key.x / 10f, 0, kv.Key.y / 10f);
                at.y = LowestNear(at.x, at.z);   // on the lowest ground beside it: at a cliff, its foot (14 Nov), not the top
                bool stone = kind == "stone";
                var mat = stone ? (stoneMat ??= WorldKit.Toon(new Color(0.62f, 0.6f, 0.57f)))
                    : kind == "plank" ? (plankMat ??= WorldKit.Toon(WorkBenches.Planed)) : (woodMat ??= WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f)));
                var size = stone ? new Vector3(0.6f, 2.1f, 0.6f) : new Vector3(0.5f, 1.5f, 0.5f);
                WorldKit.Box(root, at + Vector3.up * size.y / 2f, Quaternion.LookRotation(d0), size, mat);
                if (stone) WorldKit.Box(root, at + Vector3.up * (size.y + 0.08f), Quaternion.LookRotation(d0), new Vector3(0.95f, 0.16f, 0.95f), mat);
            }
            ends.Clear();
            batcher.Take(root);
        }

        // Any gate kind: the oak gate and each wall's own (gate_plank, gate_stone).
        public static bool IsGate(string kind) => kind != null && (kind == "gate" || kind.StartsWith("gate_"));

        // One wall line of a kind from a to b, under parent, with the same pieces the world draws:
        // the placement ghost and the upgrade preview use it too. Gate bars found go in bars when given.
        // Null when the kind has no look.
        public Transform Lay(string kind, Vector3 a, Vector3 b, Transform parent, List<(Transform bar, Vector3 at, Quaternion rest)> bars = null)
        {
            if (kind == null || !Looks.TryGetValue(kind, out var look)) return null;
            // Every piece stands upright on the ground under it (13 Nov, Yassine's stone wall closing the valley up the cliff: "it looks
            // weird going from the floor up to upstairs"). The line was laid along the 3D line between its ends, so a wall from the
            // low ground to the cliff top tilted each piece up the face. Now the line runs flat, each piece stands at the lowest ground
            // under its own span, and a piece whose span climbs the cliff is drawn taller, a pier from the low ground up to the top.
            var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = flat.magnitude;
            var dir = len > 0.001f ? flat / len : Vector3.right;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / look.PieceLength));
            // 14 Nov (Yassine, his valley wall ending at the cliff: a tall leaning piece up the face, "still there is a bug with the
            // walls"): a wall stops at the cliff foot. The ground is read a little to each side of the line too, since a leg laid on the
            // cell border at the foot of a cliff has the plateau on its line; a piece stands on the lowest ground beside its span, never
            // stretched up the face, and a piece whose ground is all higher than the line's lowest (on the face or the top) is not drawn.
            // 14 Nov evening (Yassine: "When I build a wall on that slope ... it builds on level 0 (down) and level 1 being up"): that rule is
            // for a cliff, a jump in the ground. On a ramp the ground climbs smoothly, so a piece there stands on the ground under its own span
            // and the wall steps up the slope piece by piece.
            float lineLow = GroundSpan(a, b, dir).low;
            var holder = new GameObject("wall").transform;
            holder.SetParent(parent, false);
            for (int k = 0; k < n; k++)
            {
                var (low, _, cliff, lineOnly) = GroundSpanFull(a + dir * (len * k / n), a + dir * (len * (k + 1) / n), dir);
                if (cliff) { if (low > lineLow + SkipAbove) continue; }   // at a cliff: on the foot, nothing on the face or the top
                else low = lineOnly;                                       // flat or a ramp: on the ground under its own span
                var spot = new GameObject("piece").transform;
                spot.SetParent(holder, false);
                var mid = a + dir * (len * (k + 0.5f) / n);
                mid.y = low;
                spot.position = mid;
                spot.rotation = Quaternion.LookRotation(dir);
                look.Piece(spot);
                WorldKit.SnowPatches(spot.gameObject);   // winter: snow patches on the wall tops, not a coat (13 Nov)
                var bar = Oak.Find(spot, "gate_bar");
                if (bar != null) bars?.Add((bar, mid, bar.localRotation));
                if (look.Exact) continue;
                // The art's pieces lie along different axes and some sit off their own centre
                // (the KayKit fence is long along z and 1 m to the side): measure, turn it to lie
                // along the line if it lies across, then put its middle on the line.
                var bb = WorldKit.Bounds(spot);
                var right = Vector3.Cross(Vector3.up, dir);
                float along = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(dir.x), 0, Mathf.Abs(dir.z))));
                float across = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
                if (across > along * 1.2f) { spot.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 90, 0); bb = WorldKit.Bounds(spot); }
                // Every wall is 0.5 m thick, as the sim blocks it: squeeze the piece across the line.
                float acr = Mathf.Abs(Vector3.Dot(bb.size, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
                if (acr > 0.01f)
                {
                    var sc = spot.localScale;
                    if (Mathf.Abs(Vector3.Dot(spot.right, right)) > 0.7f) sc.x *= Thickness / acr; else sc.z *= Thickness / acr;
                    spot.localScale = sc;
                    bb = WorldKit.Bounds(spot);
                }
                var off = mid - new Vector3(bb.center.x, mid.y, bb.center.z);
                spot.position += off;
            }
            return holder;
        }

        // The UI's wall ghost while dragging (14 Nov evening, shift-ui pooling its ghost): the same holder Lay made, fitted to new ends
        // instead of thrown away and made again every spot. An exact look (the oak pieces, the game's walls today) moves the pieces it has,
        // makes the extra ones and drops the rest; any other look is laid again inside the same holder. False for a kind with no look.
        public bool Refit(Transform holder, string kind, Vector3 a, Vector3 b)
        {
            if (holder == null || kind == null || !Looks.TryGetValue(kind, out var look)) return false;
            var have = new List<Transform>();
            foreach (Transform c in holder) if (c.name == "piece") have.Add(c);
            if (!look.Exact)
            {
                foreach (Transform c in holder) Destroy(c.gameObject);
                var fresh = Lay(kind, a, b, holder.parent);
                if (fresh == null) return false;
                while (fresh.childCount > 0) fresh.GetChild(0).SetParent(holder, false);
                Destroy(fresh.gameObject);
                return true;
            }
            var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = flat.magnitude;
            var dir = len > 0.001f ? flat / len : Vector3.right;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / look.PieceLength));
            float lineLow = GroundSpan(a, b, dir).low;
            int used = 0;
            for (int k = 0; k < n; k++)
            {
                var (low, _, cliff, lineOnly) = GroundSpanFull(a + dir * (len * k / n), a + dir * (len * (k + 1) / n), dir);
                if (cliff) { if (low > lineLow + SkipAbove) continue; } else low = lineOnly;
                Transform spot;
                if (used < have.Count) spot = have[used];
                else { spot = new GameObject("piece").transform; spot.SetParent(holder, false); look.Piece(spot); WorldKit.SnowPatches(spot.gameObject); have.Add(spot); }
                used++;
                var mid = a + dir * (len * (k + 0.5f) / n);
                mid.y = low;
                spot.SetPositionAndRotation(mid, Quaternion.LookRotation(dir));
            }
            for (int i = have.Count - 1; i >= used; i--) Destroy(have[i].gameObject);
            return true;
        }

        // A piece whose lowest ground is this much above its line's lowest stands on the cliff face or top: not drawn.
        const float SkipAbove = 0.3f;
        // How far to each side of the line the ground is read (a line on a cell border has a cell on each side).
        const float Side = 0.3f;
        // A jump in the ground bigger than this between two samples a quarter metre apart is a cliff; a ramp climbs far less (6 m over 9 m:
        // about 0.17 m a sample).
        const float CliffJump = 0.6f;
        static (float low, float high) GroundSpan(Vector3 from, Vector3 to, Vector3 dir) { var g = GroundSpanFull(from, to, dir); return (g.low, g.high); }
        // The lowest and highest ground along a piece's span (world x, z), sampled every 0.25 m on the line and Side to each side; whether a
        // cliff runs through it (a jump between neighbouring samples); and the lowest ground on the line itself.
        static (float low, float high, bool cliff, float lineLow) GroundSpanFull(Vector3 from, Vector3 to, Vector3 dir)
        {
            float low = float.MaxValue, high = float.MinValue, line = float.MaxValue;
            bool cliff = false;
            var across = Vector3.Cross(Vector3.up, dir) * Side;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(to.x, 0, to.z)) / 0.25f));
            float prevMid = float.NaN;
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)steps);
                float mid = Ground.At(p.x, p.z);
                line = Mathf.Min(line, mid);
                if (!float.IsNaN(prevMid) && Mathf.Abs(mid - prevMid) > CliffJump) cliff = true;
                prevMid = mid;
                for (int side = -1; side <= 1; side++)
                {
                    float h = side == 0 ? mid : Ground.At(p.x + across.x * side, p.z + across.z * side);
                    if (Mathf.Abs(h - mid) > CliffJump) cliff = true;
                    low = Mathf.Min(low, h); high = Mathf.Max(high, h);
                }
            }
            return (low, high, cliff, line);
        }

        // A post's ground: at a cliff (a jump within Side of it) the lowest, its foot; otherwise the ground right under it (on a ramp, its slope).
        static float LowestNear(float x, float z)
        {
            float here = Ground.At(x, z), low = here;
            for (int i = 0; i < 4; i++) low = Mathf.Min(low, Ground.At(x + (i < 2 ? (i == 0 ? Side : -Side) : 0f), z + (i >= 2 ? (i == 2 ? Side : -Side) : 0f)));
            return here - low > CliffJump ? low : here;
        }

        readonly Dictionary<Vector2Int, (int count, string kind, Vector3 d0, Vector3 d1)> ends = new Dictionary<Vector2Int, (int, string, Vector3, Vector3)>();
        Material stoneMat, woodMat, plankMat;

        // Counts the wall lines meeting at a point and keeps their directions (to tell a corner from
        // a straight join). A gate never decides the post's look over a wall.
        void AddEnd(float x, float y, Vector3 dir, string kind)
        {
            var key = new Vector2Int(Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(y * 10f));
            if (ends.TryGetValue(key, out var e))
                ends[key] = (e.count + 1, IsGate(e.kind) ? kind : e.kind, e.d0, dir);
            else
                ends[key] = (1, kind, dir, dir);
        }
    }
}
