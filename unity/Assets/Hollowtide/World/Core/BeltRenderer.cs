using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Belts from the snapshot: a dark frame under every straight piece, a striped surface that scrolls
    // at the belt speed (so a belt reads as a belt even when empty), a plain square where two pieces
    // meet at a corner, and the items riding them drawn instanced, one batch per item kind.
    public sealed class BeltRenderer : MonoBehaviour
    {
        public float Speed = 2f;            // metres per second, from content/buildings.json belt.speed
        public float Width = 0.9f;
        public const float Top = 0.24f;

        // Per item kind: the mesh and material to draw it with, and its size. Filled by the game layer.
        public readonly List<ItemLook> Looks = new List<ItemLook>();

        int version = -1;
        Transform pieces;
        readonly List<Material> moving = new List<Material>();
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        Texture2D stripes;
        float stripePhase;

        public struct ItemLook { public Mesh Mesh; public Material Material; public Vector3 Scale; public float Lift; public Quaternion Turn; }

        public void Show(RenderSnapshot cur, float alpha, Rect view)
        {
            if (cur.BeltVersion != version || cur.ForkLinkSig != linkSig) Rebuild(cur);
            // The stripes move at the sim's belt speed for the season (slower in winter); the phase
            // adds up so a speed change does not make them jump.
            stripePhase = Mathf.Repeat(stripePhase - Time.deltaTime * Speed * cur.BeltSpeedScale * StripesPerMetre, 1f);
            foreach (var m in moving) m.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));
            // A backed up piece stands still (Yassine: a stopped belt looks stopped): its top swaps to
            // the still material, which keeps the offset it had.
            for (int i = 0; i < pieceTops.Count && i < cur.BeltCount; i++)
            {
                var r = pieceTops[i];
                if (r == null) continue;
                var want = cur.BeltStopped[i] ? stillMat : stripeMat;
                if (r.sharedMaterial != want) { if (want == stillMat) stillMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase)); r.sharedMaterial = want; }
            }

            while (batches.Count < Looks.Count) { var l = Looks[batches.Count]; batches.Add(new InstancedBatch(l.Mesh, l.Material, false)); }
            foreach (var b in batches) b.Clear();
            // Items move on between ticks along their direction, so they glide instead of stepping.
            // Items glide on between ticks at their own speed; a stopped belt's items stay put.
            for (int i = 0; i < cur.BeltItemCount; i++)
            {
                int k = cur.ItemKind[i];
                if (k < 0 || k >= batches.Count) continue;
                float ahead = cur.ItemSpeed[i] * alpha * 0.05f;
                float x = cur.ItemX[i] + cur.ItemDirX[i] * ahead, y = cur.ItemY[i] + cur.ItemDirY[i] * ahead;
                if (!view.Contains(new Vector2(x, y))) continue;
                if (!FogRenderer.Revealed(cur, x, y)) continue;   // seen before but not in sight: nothing moving
                var look = Looks[k];
                var dir = new Vector3(cur.ItemDirX[i], 0, cur.ItemDirY[i]);
                // In a corner tile the sim moves it in to the middle and out again; drawn on the curve.
                if (corners.Count > 0 && CornerAt(x, y, out var ci)) OnCurve(cur, ci, ref x, ref y, ref dir);
                var rot = (dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity) * look.Turn;
                batches[k].Add(Matrix4x4.TRS(WorldKit.ToWorld(x, y, Top + look.Lift), rot, look.Scale));
            }
            ForkLinks(cur, view);
            foreach (var b in batches) b.Draw();
        }

        // Forks pressed in a row: the bar between two linked forks scrolls just after an item passed
        // and stands still otherwise, and each pass glides an item along it at belt speed (the sim
        // hands it over at once; the glide is only what the eye sees).
        struct Glide { public Vector3 A, B; public float Born, Seconds; public int Item; }
        readonly List<Glide> glides = new List<Glide>();
        readonly List<MeshRenderer> linkTops = new List<MeshRenderer>();
        int[] linkSeen = new int[0];
        float[] linkFlow = new float[0], linkSpawn = new float[0];
        int linkSig = int.MinValue;
        const float ItemGap = 0.5f;   // at most one glide per link in this many seconds

        void ForkLinks(RenderSnapshot cur, Rect view)
        {
            float t = Time.time;
            int n = cur.ForkLinkCount;
            float speed = Mathf.Max(0.2f, Speed * cur.BeltSpeedScale);
            for (int i = 0; i < n && i < linkSeen.Length; i++)
            {
                if (cur.ForkLinkPassed[i] != linkSeen[i])
                {
                    linkSeen[i] = cur.ForkLinkPassed[i];
                    linkFlow[i] = t + 0.6f;
                    if (t - linkSpawn[i] >= ItemGap && cur.ForkLinkItem[i] >= 0)
                    {
                        linkSpawn[i] = t;
                        var a = WorldKit.ToWorld(cur.ForkLinkFromX[i], cur.ForkLinkFromY[i]);
                        var b = WorldKit.ToWorld(cur.ForkLinkToX[i], cur.ForkLinkToY[i]);
                        glides.Add(new Glide { A = a, B = b, Born = t, Seconds = Vector3.Distance(a, b) / speed, Item = cur.ForkLinkItem[i] });
                    }
                }
                if (i < linkTops.Count && linkTops[i] != null)
                {
                    var want = t < linkFlow[i] ? stripeMat : stillMat;
                    if (linkTops[i].sharedMaterial != want) { if (want == stillMat) stillMat.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase)); linkTops[i].sharedMaterial = want; }
                }
            }
            for (int i = glides.Count - 1; i >= 0; i--)
            {
                var g = glides[i];
                float u = (t - g.Born) / Mathf.Max(0.01f, g.Seconds);
                if (u >= 1f) { glides.RemoveAt(i); continue; }
                if (g.Item < 0 || g.Item >= batches.Count) continue;
                var p = Vector3.Lerp(g.A, g.B, u);
                if (!view.Contains(new Vector2(p.x, p.z)) || !FogRenderer.Revealed(cur, p.x, p.z)) continue;
                var look = Looks[g.Item];
                batches[g.Item].Add(Matrix4x4.TRS(p + Vector3.up * (Top + look.Lift), Quaternion.LookRotation(g.B - g.A) * look.Turn, look.Scale));
            }
        }

        // A bar between two linked forks: the belt's frame, rails and striped top, box edge to box edge.
        void LinkBars(RenderSnapshot s)
        {
            linkSig = s.ForkLinkSig;
            linkTops.Clear();
            int n = s.ForkLinkCount;
            if (linkSeen.Length < n) { linkSeen = new int[n + 16]; linkFlow = new float[n + 16]; linkSpawn = new float[n + 16]; }
            for (int i = 0; i < n; i++)
            {
                linkSeen[i] = s.ForkLinkPassed[i];
                var a = WorldKit.ToWorld(s.ForkLinkFromX[i], s.ForkLinkFromY[i]);
                var b = WorldKit.ToWorld(s.ForkLinkToX[i], s.ForkLinkToY[i]);
                var dir = (b - a).normalized;
                a += dir * 0.5f; b -= dir * 0.5f;
                float len = Vector3.Dot(b - a, dir);
                MeshRenderer topR = null;
                if (len > 0.01f && dir != Vector3.zero)
                {
                    var mid = (a + b) / 2f;
                    var rot = Quaternion.LookRotation(dir);
                    WorldKit.Box(pieces, mid + Vector3.up * (Top / 2f - 0.01f), rot, new Vector3(Width, Top - 0.02f, len), frameMat);
                    foreach (var side in new[] { -1f, 1f })
                        WorldKit.Box(pieces, mid + rot * new Vector3(side * (Width / 2f - 0.04f), Top + 0.02f, 0), rot, new Vector3(0.08f, 0.1f, len), railMat);
                    var top = new GameObject("fork link top");
                    top.transform.SetParent(pieces, false);
                    top.transform.SetPositionAndRotation(mid + Vector3.up * (Top + 0.005f), rot);
                    top.AddComponent<MeshFilter>().sharedMesh = StripeQuad(Width - 0.16f, len);
                    topR = top.AddComponent<MeshRenderer>();
                    topR.sharedMaterial = stillMat;
                }
                linkTops.Add(topR);
            }
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.BeltVersion;
            if (pieces != null) Destroy(pieces.gameObject);
            pieces = new GameObject("belt pieces").transform;
            pieces.SetParent(transform, false);
            moving.Clear();
            pieceTops.Clear();
            // Shared by every piece, made once: frame, rails, corners and the striped top.
            frameMat ??= WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            railMat ??= WorldKit.Toon(new Color(0.42f, 0.37f, 0.3f), null, 0f);
            cornerMat ??= WorldKit.Toon(new Color(0.22f, 0.2f, 0.18f), null, 0f);
            if (stripeMat == null) { stripeMat = WorldKit.Toon(Color.white, Stripes(), 0f); stillMat = WorldKit.Toon(Color.white, Stripes(), 0f); }
            moving.Add(stripeMat);
            // Corner tiles from the sim: each 1 m tile gets a curved piece, and the straight pieces stop
            // at its edge (half a metre short of the point). A straight joint (two pieces in a line) has
            // no tile of its own: the pieces simply meet.
            LinkBars(s);
            corners.Clear();
            for (int c = 0; c < s.CornerCount; c++)
            {
                corners[TileKey(s.CornerX[c], s.CornerY[c])] = c;
                Curve(s, c);
            }
            for (int i = 0; i < s.BeltCount; i++)
            {
                var a = WorldKit.ToWorld(s.BeltFromX[i], s.BeltFromY[i]);
                var b = WorldKit.ToWorld(s.BeltToX[i], s.BeltToY[i]);
                var dir = (b - a).normalized;
                if (dir == Vector3.zero) continue;
                // Shorten by half a metre where a corner tile or a fork sits (its curve or square fills it).
                if (IsCorner(s.BeltFromX[i], s.BeltFromY[i]) || AtFork(s, s.BeltFromX[i], s.BeltFromY[i])) a += dir * 0.5f;
                if (IsCorner(s.BeltToX[i], s.BeltToY[i]) || AtFork(s, s.BeltToX[i], s.BeltToY[i])) b -= dir * 0.5f;
                // A merge into the side of another piece (a T): stop at that piece's edge and put a
                // joint square on it, so the two read as joined.
                else if (s.BeltMerge[i])
                {
                    var joint = WorldKit.ToWorld(s.BeltToX[i], s.BeltToY[i]);
                    b -= dir * Width * 0.5f;
                    WorldKit.Box(pieces, joint + Vector3.up * (Top / 2f), Quaternion.LookRotation(dir), new Vector3(Width, Top, Width), frameMat);
                    WorldKit.Box(pieces, joint + Vector3.up * (Top + 0.01f), Quaternion.LookRotation(dir), new Vector3(Width - 0.16f, 0.02f, Width - 0.16f), cornerMat);
                }
                float len = Vector3.Distance(a, b);
                if (len < 0.01f) continue;
                // An open end (a belt that leads nowhere, where its items stop): a cap across it.
                if (s.BeltDeadEnd[i])
                    WorldKit.Box(pieces, b + Vector3.up * (Top / 2f + 0.03f), Quaternion.LookRotation(dir), new Vector3(Width + 0.04f, Top + 0.06f, 0.12f), cornerMat);
                var mid = (a + b) / 2f;
                var rot = Quaternion.LookRotation(dir);
                WorldKit.Box(pieces, mid + Vector3.up * (Top / 2f - 0.01f), rot, new Vector3(Width, Top - 0.02f, len), frameMat);
                foreach (var side in new[] { -1f, 1f })
                    WorldKit.Box(pieces, mid + rot * new Vector3(side * (Width / 2f - 0.04f), Top + 0.02f, 0), rot, new Vector3(0.08f, 0.1f, len), railMat);
                // The stripes repeat twice a metre: the piece's own mesh carries that in its UVs, so all
                // pieces share one material (one offset per frame moves them all).
                var top = new GameObject("belt top");
                top.transform.SetParent(pieces, false);
                top.transform.SetPositionAndRotation(mid + Vector3.up * (Top + 0.005f), rot);
                top.AddComponent<MeshFilter>().sharedMesh = StripeQuad(Width - 0.16f, len);
                var topR = top.AddComponent<MeshRenderer>();
                topR.sharedMaterial = stripeMat;
                while (pieceTops.Count < i) pieceTops.Add(null);
                pieceTops.Add(topR);

            }
        }

        readonly Dictionary<Vector2Int, int> corners = new Dictionary<Vector2Int, int>();
        static bool AtFork(RenderSnapshot s, float x, float y)
        {
            for (int k = 0; k < s.SplitterCount; k++) if (Mathf.Abs(s.SplitterX[k] - x) < 0.6f && Mathf.Abs(s.SplitterY[k] - y) < 0.6f) return true;
            return false;
        }
        // Belt points sit on whole metres, or on half metres beside a 3 m building, so tiles are keyed
        // on a half metre grid. An item is in the tile whose centre is within half a metre: its key is
        // the tile centre nearest it on the same grid offset (whole or half) as the belt line.
        static Vector2Int TileKey(float x, float y) => new Vector2Int(Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(y * 2f));
        // The corner tile an item stands in: its centre is a whole or a half metre on each axis, within
        // half a metre of the item; four candidates.
        bool CornerAt(float x, float y, out int ci)
        {
            float x0 = Mathf.Round(x), x1 = Mathf.Floor(x) + 0.5f, y0 = Mathf.Round(y), y1 = Mathf.Floor(y) + 0.5f;
            return corners.TryGetValue(TileKey(x0, y0), out ci) || corners.TryGetValue(TileKey(x1, y0), out ci)
                || corners.TryGetValue(TileKey(x0, y1), out ci) || corners.TryGetValue(TileKey(x1, y1), out ci);
        }
        bool IsCorner(float x, float y) => Mathf.Abs(x * 2f - Mathf.Round(x * 2f)) < 0.1f && Mathf.Abs(y * 2f - Mathf.Round(y * 2f)) < 0.1f && corners.ContainsKey(TileKey(x, y));

        // A side as a map direction: 0 north (+y), 1 east (+x), 2 south, 3 west.
        static Vector2 SideVec(byte side) => side == 0 ? Vector2.up : side == 1 ? Vector2.right : side == 2 ? Vector2.down : Vector2.left;

        // The quarter circle through a corner tile: centred on the tile's corner between the two sides,
        // radius half a metre, from the middle of the side items come in by to the middle of the side
        // they leave by. Returns the point and the way along it at u (0 in, 1 out), in map metres.
        static Vector2 Arc(Vector2 c, byte from, byte to, float u, out Vector2 along)
        {
            var sf = SideVec(from); var st = SideVec(to);
            var k = c + (sf + st) * 0.5f;
            Vector2 a0 = -st * 0.5f, a1 = -sf * 0.5f;
            float t = u * Mathf.PI / 2f;
            along = (-a0 * Mathf.Sin(t) + a1 * Mathf.Cos(t)).normalized;
            return k + a0 * Mathf.Cos(t) + a1 * Mathf.Sin(t);
        }

        // An item the sim has inside a corner tile, moved onto the curve: how far along the in leg and
        // the out leg it is (each half a metre) becomes how far round the quarter circle.
        static void OnCurve(RenderSnapshot s, int ci, ref float x, ref float y, ref Vector3 dir)
        {
            var c = new Vector2(s.CornerX[ci], s.CornerY[ci]);
            var d = new Vector2(x, y) - c;
            byte from = s.CornerFrom[ci], to = s.CornerTo[ci];
            float pin = Vector2.Dot(d, SideVec(from)), pout = Vector2.Dot(d, SideVec(to));
            float u = pin > pout ? 0.5f - Mathf.Clamp(pin, 0f, 0.5f) : 0.5f + Mathf.Clamp(pout, 0f, 0.5f);
            var p = Arc(c, from, to, u, out var along);
            x = p.x; y = p.y; dir = new Vector3(along.x, 0, along.y);
        }

        // The curved piece in one tile: a frame band with its outer and inner walls, and the striped
        // top following the curve (two stripes a metre along the middle line, like the straights).
        void Curve(RenderSnapshot s, int ci)
        {
            var c = new Vector2(s.CornerX[ci], s.CornerY[ci]);
            byte from = s.CornerFrom[ci], to = s.CornerTo[ci];
            const int Seg = 10;
            float half = Width / 2f, inner = 0.5f - half, outer = 0.5f + half;
            float th = (Width - 0.16f) / 2f;
            var frame = new List<Vector3>(); var frameTri = new List<int>();
            var top = new List<Vector3>(); var uv = new List<Vector2>(); var topTri = new List<int>();
            for (int i = 0; i <= Seg; i++)
            {
                float u = (float)i / Seg;
                var mid = Arc(c, from, to, u, out var along);
                var side = new Vector2(along.y, -along.x);   // across the belt
                var k = c + (SideVec(from) + SideVec(to)) * 0.5f;
                var outDir = (mid - k).normalized;
                Vector3 W(Vector2 p, float h) => WorldKit.ToWorld(p.x, p.y, h);
                var pIn = k + outDir * Mathf.Max(0.001f, inner); var pOut = k + outDir * outer;
                // frame: top in, top out, bottom in, bottom out
                frame.Add(W(pIn, Top - 0.02f)); frame.Add(W(pOut, Top - 0.02f)); frame.Add(W(pIn, 0f)); frame.Add(W(pOut, 0f));
                top.Add(W(k + outDir * (0.5f - th), Top + 0.005f)); top.Add(W(k + outDir * (0.5f + th), Top + 0.005f));
                float v = u * (Mathf.PI / 4f) * StripesPerMetre;   // arc length at the middle (pi/4 m), one seam a metre
                uv.Add(new Vector2(0, v)); uv.Add(new Vector2(1, v));
                if (i == 0) continue;
                int a = (i - 1) * 4, b = i * 4;
                // top face, outer wall, inner wall (both windings: the toon shader culls back faces)
                Quad(frameTri, a + 0, a + 1, b + 1, b + 0);
                Quad(frameTri, a + 1, a + 3, b + 3, b + 1);
                Quad(frameTri, a + 2, a + 0, b + 0, b + 2);
                int ta = (i - 1) * 2, tb = i * 2;
                Quad(topTri, ta, ta + 1, tb + 1, tb);
            }
            Piece("belt curve", frame, null, frameTri, frameMat);
            Piece("belt curve top", top, uv, topTri, stripeMat);
        }

        static void Quad(List<int> t, int a, int b, int c, int d)
        {
            t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d);
            t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c);
        }

        void Piece(string name, List<Vector3> v, List<Vector2> uv, List<int> tri, Material mat)
        {
            var m = new Mesh();
            m.SetVertices(v);
            if (uv != null) m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            var go = new GameObject(name);
            go.transform.SetParent(pieces, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        Material frameMat, railMat, cornerMat, stripeMat, stillMat;
        readonly List<MeshRenderer> pieceTops = new List<MeshRenderer>();
        // One seam a metre: each 1 m by 0.9 m tile reads as a near square, not thin slats.
        const float StripesPerMetre = 1f;

        // A flat quad lying on the belt, its v running 2 per metre along the piece.
        static Mesh StripeQuad(float width, float length)
        {
            var m = new Mesh();
            float w = width / 2f, l = length / 2f;
            m.SetVertices(new List<Vector3> { new Vector3(-w, 0, -l), new Vector3(w, 0, -l), new Vector3(w, 0, l), new Vector3(-w, 0, l) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, length * StripesPerMetre), new Vector2(0, length * StripesPerMetre) });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.RecalculateNormals();
            return m;
        }

        Texture2D Stripes()
        {
            if (stripes != null) return stripes;
            stripes = new Texture2D(2, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 2; x++)
                    stripes.SetPixel(x, y, y < 1 ? new Color(0.2f, 0.19f, 0.18f) : new Color(0.36f, 0.34f, 0.31f));
            stripes.Apply();
            return stripes;
        }
    }
}
