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
            if (cur.BeltVersion != version) Rebuild(cur);
            // The stripes move at the sim's belt speed for the season (slower in winter); the phase
            // adds up so a speed change does not make them jump.
            stripePhase = Mathf.Repeat(stripePhase - Time.deltaTime * Speed * cur.BeltSpeedScale * 2f, 1f);
            foreach (var m in moving) m.SetTextureOffset("_BaseMap", new Vector2(0f, stripePhase));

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
                var rot = Quaternion.LookRotation(new Vector3(cur.ItemDirX[i], 0, cur.ItemDirY[i])) * look.Turn;
                batches[k].Add(Matrix4x4.TRS(WorldKit.ToWorld(x, y, Top + look.Lift), rot, look.Scale));
            }
            foreach (var b in batches) b.Draw();
        }

        void Rebuild(RenderSnapshot s)
        {
            version = s.BeltVersion;
            if (pieces != null) Destroy(pieces.gameObject);
            pieces = new GameObject("belt pieces").transform;
            pieces.SetParent(transform, false);
            moving.Clear();
            // Shared by every piece, made once: frame, rails, corners and the striped top.
            frameMat ??= WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f), null, 0f);
            railMat ??= WorldKit.Toon(new Color(0.42f, 0.37f, 0.3f), null, 0f);
            cornerMat ??= WorldKit.Toon(new Color(0.22f, 0.2f, 0.18f), null, 0f);
            if (stripeMat == null) { stripeMat = WorldKit.Toon(Color.white, Stripes(), 0f); }
            moving.Add(stripeMat);
            var ends = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < s.BeltCount; i++)
            {
                Count(ends, s.BeltFromX[i], s.BeltFromY[i]);
                Count(ends, s.BeltToX[i], s.BeltToY[i]);
            }
            for (int i = 0; i < s.BeltCount; i++)
            {
                var a = WorldKit.ToWorld(s.BeltFromX[i], s.BeltFromY[i]);
                var b = WorldKit.ToWorld(s.BeltToX[i], s.BeltToY[i]);
                var dir = (b - a).normalized;
                if (dir == Vector3.zero) continue;
                // Shorten by half a width where another piece meets this one (a corner square sits there).
                if (Shared(ends, s.BeltFromX[i], s.BeltFromY[i])) a += dir * Width * 0.5f;
                if (Shared(ends, s.BeltToX[i], s.BeltToY[i])) b -= dir * Width * 0.5f;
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
                top.AddComponent<MeshRenderer>().sharedMaterial = stripeMat;

            }
            foreach (var kv in ends)
                if (kv.Value > 1)
                {
                    var p = new Vector3(kv.Key.x / 10f, 0, kv.Key.y / 10f);
                    WorldKit.Box(pieces, p + Vector3.up * (Top / 2f - 0.01f), Quaternion.identity, new Vector3(Width, Top - 0.02f, Width), frameMat);
                    WorldKit.Box(pieces, p + Vector3.up * (Top - 0.005f), Quaternion.identity, new Vector3(Width - 0.16f, 0.02f, Width - 0.16f), cornerMat);
                }
        }

        static Vector2Int Key(float x, float y) => new Vector2Int(Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(y * 10f));
        static void Count(Dictionary<Vector2Int, int> d, float x, float y) { var k = Key(x, y); d[k] = d.TryGetValue(k, out var n) ? n + 1 : 1; }
        static bool Shared(Dictionary<Vector2Int, int> d, float x, float y) => d.TryGetValue(Key(x, y), out var n) && n > 1;

        Material frameMat, railMat, cornerMat, stripeMat;

        // A flat quad lying on the belt, its v running 2 per metre along the piece.
        static Mesh StripeQuad(float width, float length)
        {
            var m = new Mesh();
            float w = width / 2f, l = length / 2f;
            m.SetVertices(new List<Vector3> { new Vector3(-w, 0, -l), new Vector3(w, 0, -l), new Vector3(w, 0, l), new Vector3(-w, 0, l) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, length * 2f), new Vector2(0, length * 2f) });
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
                    stripes.SetPixel(x, y, y < 2 ? new Color(0.2f, 0.19f, 0.18f) : new Color(0.36f, 0.34f, 0.31f));
            stripes.Apply();
            return stripes;
        }
    }
}
