using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Landings at full size and the marks they leave on the ground (VFX brief, section 2 and 7.1):
    // flat pictures lying on the ground (or standing, for holy shafts and ice crystals), each kind one
    // texture drawn in code, faded by drawing them in eight see-through steps (one material per step,
    // so it all stays a few instanced calls). A mark grows from Start to End size over Grow seconds,
    // then holds, and fades out over its last Fade seconds.
    public sealed class GroundMarks : MonoBehaviour
    {
        public enum Kind { Scorch, FireBurst, FrostRing, Rime, Crystal, DustRing, Crack, Chip, HolyRing, HolyShaft, SpawnRing, SpawnHole }

        struct Mark { public Kind Kind; public Vector3 At; public float Born, Life, Fade, Grow, Start, End, Turn, Rise; public Vector3 Fly; }
        const int Steps = 8, Max = 2048;
        readonly List<Mark> marks = new List<Mark>();
        readonly Dictionary<Kind, InstancedBatch[]> batches = new Dictionary<Kind, InstancedBatch[]>();
        Mesh quad;

        public void Spawn(Kind kind, Vector3 at, float startSize, float endSize, float life, float grow = 0f, float fade = 0.5f, Vector3 fly = default, float rise = 0f)
        {
            if (marks.Count >= Max) marks.RemoveAt(0);
            marks.Add(new Mark { Kind = kind, At = at, Born = Time.time, Life = life, Fade = Mathf.Min(fade, life), Grow = grow, Start = startSize, End = endSize, Turn = Random.Range(0f, 360f), Fly = fly, Rise = rise });
        }

        void Awake()
        {
            quad = WorldKit.Primitive(PrimitiveType.Quad);
        }

        InstancedBatch Batch(Kind kind, int step)
        {
            if (!batches.TryGetValue(kind, out var set))
            {
                set = new InstancedBatch[Steps];
                var (tex, colour) = Look(kind);
                var shader = Resources.Load<Shader>("World/WorldMark");
                for (int s = 0; s < Steps; s++)
                {
                    var m = new Material(shader) { enableInstancing = true };
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", new Color(colour.r, colour.g, colour.b, colour.a * (s + 1) / Steps));
                    set[s] = new InstancedBatch(quad, m, false);
                }
                batches[kind] = set;
            }
            return set[step];
        }

        void LateUpdate()
        {
            foreach (var set in batches.Values) foreach (var b in set) b.Clear();
            float now = Time.time;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                float age = now - m.Born;
                if (age >= m.Life) { marks.RemoveAt(i); continue; }
                float size = m.Grow > 0f ? Mathf.Lerp(m.Start, m.End, Mathf.Clamp01(age / m.Grow)) : m.End;
                float alpha = age > m.Life - m.Fade ? (m.Life - age) / m.Fade : 1f;
                int step = Mathf.Clamp(Mathf.CeilToInt(alpha * Steps) - 1, 0, Steps - 1);
                Matrix4x4 mx;
                var at = m.At + m.Fly * age + Vector3.up * (m.Rise * age);
                if (m.Kind == Kind.Chip) at += Vector3.down * 6f * age * age;   // thrown out, then falling
                bool upright = m.Kind == Kind.Crystal || m.Kind == Kind.HolyShaft || m.Kind == Kind.Chip;
                if (upright)
                {
                    // Standing pictures turn to the camera around the vertical, so they read as thin pillars.
                    var cam = Camera.main;
                    var face = cam != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(at - cam.transform.position, Vector3.up).normalized) : Quaternion.identity;
                    float h = m.Kind == Kind.HolyShaft ? size * 3f : size * 1.6f;
                    mx = Matrix4x4.TRS(at + Vector3.up * h / 2f, face, new Vector3(size, h, 1f));
                }
                else mx = Matrix4x4.TRS(at + Vector3.up * (0.04f + (int)m.Kind * 0.004f), Quaternion.Euler(90f, m.Turn, 0f), new Vector3(size, size, 1f));
                Batch(m.Kind, step).Add(mx);
            }
            foreach (var set in batches.Values) foreach (var b in set) b.Draw();
        }

        // Each kind's picture, drawn once, and its colour.
        static (Texture2D, Color) Look(Kind kind)
        {
            switch (kind)
            {
                case Kind.Scorch: return (Blotch(0.55f, 0.35f, 3), new Color(0.12f, 0.07f, 0.04f, 0.85f));
                case Kind.FireBurst: return (Disc(0.15f), new Color(1f, 0.6f, 0.15f, 0.95f));
                case Kind.FrostRing: return (Ring(0.82f, 0.12f), new Color(0.7f, 0.92f, 1f, 0.95f));
                case Kind.Rime: return (Blotch(0.85f, 0.15f, 9), new Color(0.82f, 0.94f, 1f, 0.7f));
                case Kind.Crystal: return (Shard(), new Color(0.75f, 0.92f, 1f, 0.95f));
                case Kind.DustRing: return (Ring(0.7f, 0.3f), new Color(0.6f, 0.53f, 0.45f, 0.8f));
                case Kind.Crack: return (Cracks(), new Color(0.15f, 0.12f, 0.1f, 0.85f));
                case Kind.Chip: return (Disc(0.4f), new Color(0.5f, 0.48f, 0.45f, 1f));
                case Kind.HolyRing: return (Ring(0.88f, 0.08f), new Color(1f, 0.95f, 0.7f, 0.95f));
                case Kind.SpawnRing: return (Ring(0.8f, 0.15f), new Color(0.75f, 0.3f, 1f, 0.95f));
                case Kind.SpawnHole: return (Blotch(0.6f, 0.25f, 5), new Color(0.15f, 0.03f, 0.2f, 0.9f));
                default: return (Shaft(), new Color(1f, 0.93f, 0.6f, 0.85f));
            }
        }

        const int Size = 64;
        static Texture2D New() => new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        static float R(int x, int y) { float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f; return Mathf.Sqrt(dx * dx + dy * dy); }
        static float A(int x, int y) => Mathf.Atan2((y + 0.5f) / Size * 2f - 1f, (x + 0.5f) / Size * 2f - 1f);

        // A soft round spot: solid in the middle, fading at the edge.
        static Texture2D Disc(float soft)
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { float r = R(x, y); px[y * Size + x] = new Color(1, 1, 1, Mathf.Clamp01((1f - r) / Mathf.Max(0.01f, soft))); }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A ring: radius r (0 to 1 of the half size), thickness w, soft both sides.
        static Texture2D Ring(float r0, float w)
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { float r = R(x, y); float a = Mathf.Clamp01(1f - Mathf.Abs(r - r0) / w); px[y * Size + x] = new Color(1, 1, 1, a * a); }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A ragged blotch: darkest in the middle, an uneven edge (seed changes the ragged pattern).
        static Texture2D Blotch(float edge, float jag, int seed)
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float a = A(x, y);
                float rim = edge + jag * 0.5f * (Mathf.Sin(a * seed) * 0.6f + Mathf.Sin(a * (seed + 4) + 1.3f) * 0.4f);
                float r = R(x, y);
                px[y * Size + x] = new Color(1, 1, 1, Mathf.Clamp01((rim - r) / 0.12f) * (0.55f + 0.45f * (1f - r)));
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // Cracks: a few jagged lines out from the middle.
        static Texture2D Cracks()
        {
            var t = New(); var px = new Color32[Size * Size];
            var rng = new System.Random(5);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + (float)rng.NextDouble() * 0.6f;
                float x = Size / 2f, y = Size / 2f;
                for (int s = 0; s < Size / 2 - 2; s++)
                {
                    a += ((float)rng.NextDouble() - 0.5f) * 0.6f;
                    x += Mathf.Cos(a); y += Mathf.Sin(a);
                    int ix = (int)x, iy = (int)y;
                    for (int dy = -1; dy <= 0; dy++) for (int dx = -1; dx <= 0; dx++)
                    {
                        int px2 = ix + dx, py2 = iy + dy;
                        if (px2 >= 0 && py2 >= 0 && px2 < Size && py2 < Size) px[py2 * Size + px2] = new Color(1, 1, 1, 1f - s / (float)Size);
                    }
                }
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // An ice shard: a thin pointed shape, bright in the middle.
        static Texture2D Shard()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { float half = 0.5f * (1f - (float)y / Size); float dx = Mathf.Abs((x + 0.5f) / Size - 0.5f); px[y * Size + x] = new Color(1, 1, 1, dx < half * 0.6f ? 1f - dx / (half * 0.6f + 0.001f) * 0.5f : 0f); }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A light shaft: bright down the middle, fading to the sides and to the top.
        static Texture2D Shaft()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { float dx = Mathf.Abs((x + 0.5f) / Size - 0.5f) * 2f; px[y * Size + x] = new Color(1, 1, 1, Mathf.Clamp01(1f - dx) * (1f - (float)y / Size)); }
            t.SetPixels32(px); t.Apply(); return t;
        }
    }
}
