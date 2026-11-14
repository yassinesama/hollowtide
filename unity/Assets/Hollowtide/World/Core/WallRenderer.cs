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
                at.y = Ground.At(at.x, at.z);   // on the ground under it, the cliff top included (was always 0)
                bool stone = kind == "stone";
                var mat = stone ? (stoneMat ??= WorldKit.Toon(new Color(0.62f, 0.6f, 0.57f)))
                    : kind == "plank" ? (plankMat ??= WorldKit.Toon(WorkBenches.Planed)) : (woodMat ??= WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f)));
                var size = stone ? new Vector3(0.6f, 2.1f, 0.6f) : new Vector3(0.5f, 1.5f, 0.5f);
                WorldKit.Box(root, at + Vector3.up * size.y / 2f, Quaternion.LookRotation(d0), size, mat);
                if (stone) WorldKit.Box(root, at + Vector3.up * (size.y + 0.08f), Quaternion.LookRotation(d0), new Vector3(0.95f, 0.16f, 0.95f), mat);
            }
            ends.Clear();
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
            var holder = new GameObject("wall").transform;
            holder.SetParent(parent, false);
            for (int k = 0; k < n; k++)
            {
                var spot = new GameObject("piece").transform;
                spot.SetParent(holder, false);
                var mid = a + dir * (len * (k + 0.5f) / n);
                var (low, high) = GroundSpan(a + dir * (len * k / n), a + dir * (len * (k + 1) / n));
                mid.y = low;
                spot.position = mid;
                spot.rotation = Quaternion.LookRotation(dir);
                look.Piece(spot);
                if (high - low > ClimbMin)
                {
                    // Up the cliff: stretched straight up from the low ground to the top, plus its own height above the top.
                    float h = WorldKit.Bounds(spot).size.y;
                    if (h > 0.05f) { var sc = spot.localScale; sc.y *= (h + high - low) / h; spot.localScale = sc; }
                }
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

        // A piece taller than this between the low and high ground under it is drawn as a pier up the cliff.
        const float ClimbMin = 0.3f;
        // The lowest and highest ground along a piece's span (world x, z), sampled every 0.25 m.
        static (float low, float high) GroundSpan(Vector3 from, Vector3 to)
        {
            float low = float.MaxValue, high = float.MinValue;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.25f));
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)steps);
                float h = Ground.At(p.x, p.z);
                low = Mathf.Min(low, h); high = Mathf.Max(high, h);
            }
            return (low, high);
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
