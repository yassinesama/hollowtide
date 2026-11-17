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
        public enum Kind { Scorch, FireBurst, FrostRing, Rime, Crystal, DustRing, Crack, Chip, HolyRing, HolyShaft, SpawnRing, SpawnHole,
            Flame, Smoke, IceBlock, IceChip, Star, Wisp, Mist, Fireball, FireTail,
            WarmGlow, Shadow, PurpleGlow, PurpleWisp, Bone, Wing, Spark, WarnRing, Empty, Paused, Heal, TargetArrow, GuideArrow, GuideRing,
            BloodGlow, MoonGlow, LandingRing }   // 16 Nov, monster forms: the soft glow on the ground under a blood moon body (red) and a full moon one (pale blue)

        // Pictures that stand up and turn to the camera (the rest lie on the ground), and how tall
        // each is for its width.
        static bool Upright(Kind k) => k == Kind.Crystal || k == Kind.HolyShaft || k == Kind.Chip || (k >= Kind.Flame && k != Kind.WarmGlow && k != Kind.Shadow && k != Kind.PurpleGlow && k != Kind.WarnRing && k != Kind.BloodGlow && k != Kind.MoonGlow && k != Kind.LandingRing);
        static float Tall(Kind k) => k == Kind.HolyShaft ? 3f : k == Kind.Crystal || k == Kind.Chip ? 1.6f : k == Kind.Flame ? 1.5f : 1f;

        // One frame only: a picture drawn this frame and gone the next (the status looks on an
        // enemy, redrawn every frame where the enemy stands). Base point at its feet.
        struct Once { public Kind Kind; public Vector3 At; public float Size, Alpha; }
        readonly List<Once> once = new List<Once>();
        public void Now(Kind kind, Vector3 at, float size, float alpha = 1f)
        {
            if (once.Count < 4096) once.Add(new Once { Kind = kind, At = at, Size = size, Alpha = alpha });
        }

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
                if (m.Kind == Kind.Chip || m.Kind == Kind.IceChip || m.Kind == Kind.Bone) at += Vector3.down * 6f * age * age;   // thrown out, then falling
                Batch(m.Kind, step).Add(Place(m.Kind, at, size, m.Turn));
            }
            foreach (var o in once)
            {
                int step = Mathf.Clamp(Mathf.CeilToInt(o.Alpha * Steps) - 1, 0, Steps - 1);
                Batch(o.Kind, step).Add(Place(o.Kind, o.At, o.Size, 0f));
            }
            once.Clear();
            foreach (var set in batches.Values) foreach (var b in set) b.Draw();
        }

        Matrix4x4 Place(Kind kind, Vector3 at, float size, float turn)
        {
            if (Upright(kind))
            {
                // Standing pictures turn to the camera around the vertical, so they read as thin pillars.
                var cam = Camera.main;
                var face = cam != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(at - cam.transform.position, Vector3.up).normalized) : Quaternion.identity;
                float h = size * Tall(kind);
                return Matrix4x4.TRS(at + Vector3.up * h / 2f, face, new Vector3(size, h, 1f));
            }
            return Matrix4x4.TRS(at + Vector3.up * (0.04f + (int)kind * 0.004f), Quaternion.Euler(90f, turn, 0f), new Vector3(size, size, 1f));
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
                case Kind.Flame: return (FlameTex(), new Color(1f, 0.62f, 0.15f, 1f));
                case Kind.Fireball: return (Hot(), Color.white);
                case Kind.WarmGlow: return (Disc(0.9f), new Color(1f, 0.55f, 0.2f, 0.45f));
                case Kind.Shadow: return (Disc(0.6f), new Color(0f, 0f, 0f, 0.4f));
                case Kind.PurpleGlow: return (Disc(0.9f), new Color(0.6f, 0.2f, 0.9f, 0.45f));
                case Kind.PurpleWisp: return (Disc(0.7f), new Color(0.75f, 0.4f, 1f, 0.8f));
                case Kind.Bone: return (Disc(0.2f), new Color(0.92f, 0.9f, 0.82f, 1f));
                case Kind.Wing: return (WingTex(), new Color(0.18f, 0.12f, 0.2f, 1f));
                case Kind.Spark: return (StarTex(), Color.white);
                case Kind.WarnRing: return (Ring(0.9f, 0.1f), new Color(1f, 0.2f, 0.15f, 0.9f));
                case Kind.Empty: return (NoSign(), new Color(0.95f, 0.15f, 0.12f, 1f));
                case Kind.Paused: return (PauseSign(), new Color(0.96f, 0.86f, 0.42f, 1f));
                case Kind.Heal: return (PlusSign(), new Color(0.45f, 0.85f, 0.35f, 1f));   // ui's Good green, as on the hero panel
                case Kind.TargetArrow: return (DownArrow(), new Color(1f, 0.3f, 0.2f, 1f));   // the hero's ordered enemy (11 Nov)
                case Kind.GuideArrow: return (DownArrow(), new Color(1f, 0.82f, 0.2f, 1f));   // the guided step's thing to look at (12 Nov)
                case Kind.GuideRing: return (Ring(0.9f, 0.08f), new Color(1f, 0.82f, 0.2f, 0.9f));
                case Kind.BloodGlow: return (Disc(0.9f), new Color(1f, 0.08f, 0.05f, 0.55f));
                case Kind.MoonGlow: return (Disc(0.9f), new Color(0.6f, 0.85f, 1f, 0.6f));   // stronger after the 18:19 pictures (barely seen)
                // 17 Nov, Yassine: "when a zone tower shoots, I wanna see the zone where it will land ... but have it light":
                // a thin pale ring at the blast's edge with a faint fill, drawn from the throw until the landing.
                case Kind.LandingRing: return (LandingTex(), new Color(1f, 0.96f, 0.86f, 0.7f));
                case Kind.FireTail: return (Hot(), new Color(1f, 0.55f, 0.2f, 0.85f));
                case Kind.Smoke: return (Disc(0.6f), new Color(0.25f, 0.23f, 0.22f, 0.55f));
                case Kind.IceBlock: return (Block(), new Color(0.72f, 0.9f, 1f, 0.6f));
                case Kind.IceChip: return (Disc(0.3f), new Color(0.8f, 0.95f, 1f, 1f));
                case Kind.Star: return (StarTex(), new Color(1f, 0.9f, 0.25f, 1f));
                case Kind.Wisp: return (Disc(0.7f), new Color(1f, 0.97f, 0.88f, 0.8f));
                case Kind.Mist: return (Disc(0.8f), new Color(0.75f, 0.9f, 1f, 0.45f));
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
        // A tower with nothing to shoot (11 Nov): a red ring with a bar across, the usual "none" sign.
        static Texture2D NoSign()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float r = R(x, y), dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.13f);
                float bar = r < 0.72f ? Mathf.Clamp01(1f - Mathf.Abs(dx + dy) * 0.7071f / 0.11f) : 0f;
                px[y * Size + x] = new Color(1, 1, 1, Mathf.Max(ring, bar));
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A building the player paused (11 Nov): the usual pause sign, two upright bars in a ring.
        static Texture2D PauseSign()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float r = R(x, y), dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.1f);
                float bars = Mathf.Abs(dy) < 0.4f && (Mathf.Abs(dx - 0.2f) < 0.1f || Mathf.Abs(dx + 0.2f) < 0.1f) ? 1f : 0f;
                px[y * Size + x] = new Color(1, 1, 1, Mathf.Max(ring, bars));
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A unit healing near the Hearthfire (11 Nov): a plain plus, the hero panel's sign.
        static Texture2D PlusSign()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / Size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / Size * 2f - 1f);
                float a = (dx < 0.2f && dy < 0.75f) || (dy < 0.2f && dx < 0.75f) ? 1f : 0f;
                px[y * Size + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // The enemy the hero was told to attack (11 Nov): a solid arrow pointing down at it, with a dark rim so it reads on snow.
        static Texture2D DownArrow()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size;   // v 0 bottom, 1 top
                float head = v < 0.55f ? 0.8f * (v / 0.55f) : -1f;           // the tip at the bottom, widening up
                bool inHead = v < 0.55f && Mathf.Abs(u) < head, inShaft = v >= 0.5f && v < 0.95f && Mathf.Abs(u) < 0.25f;
                bool rimHead = v < 0.6f && Mathf.Abs(u) < 0.8f * ((v + 0.06f) / 0.55f), rimShaft = v >= 0.45f && v < 0.99f && Mathf.Abs(u) < 0.33f;
                px[y * Size + x] = inHead || inShaft ? new Color(1, 1, 1, 1) : rimHead || rimShaft ? new Color(0.15f, 0.05f, 0.05f, 1f) : new Color(1, 1, 1, 0);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        static Texture2D Ring(float r0, float w)
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { float r = R(x, y); float a = Mathf.Clamp01(1f - Mathf.Abs(r - r0) / w); px[y * Size + x] = new Color(1, 1, 1, a * a); }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // The landing circle: a thin ring at LandingEdge of the half size, and a faint even fill inside it.
        public const float LandingEdge = 0.94f;
        static Texture2D LandingTex()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float r = R(x, y);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - LandingEdge) / 0.045f);
                float fill = r < LandingEdge ? 0.18f : 0f;
                px[y * Size + x] = new Color(1, 1, 1, Mathf.Max(ring * ring, fill));
            }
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

        // A flame: a teardrop, white hot at the bottom middle, fading up and out.
        static Texture2D FlameTex()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float v = (float)y / Size, half = 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - v)) * Mathf.Min(1f, v * 4f + 0.3f);
                float dx = Mathf.Abs((x + 0.5f) / Size - 0.5f);
                float a = dx < half ? (1f - dx / half) * (1f - v * 0.6f) : 0f;
                float hot = Mathf.Clamp01(1f - v * 1.6f) * (1f - dx / Mathf.Max(0.01f, half));
                px[y * Size + x] = new Color(1f, 0.75f + 0.25f * hot, 0.4f + 0.6f * hot, Mathf.Clamp01(a * 1.4f));
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A fireball: white-yellow in the middle, orange at the edge, soft rim.
        static Texture2D Hot()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float r = R(x, y);
                var c = Color.Lerp(new Color(1f, 0.97f, 0.75f), new Color(1f, 0.45f, 0.08f), Mathf.Clamp01((r - 0.2f) / 0.6f));
                c.a = Mathf.Clamp01((1f - r) / 0.35f);
                px[y * Size + x] = c;
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A bat wing: a fan with a scalloped lower edge.
        static Texture2D WingTex()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                float bottom = 0.25f + 0.12f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
                bool on = v > bottom && v < 0.95f - 0.5f * u;
                px[y * Size + x] = new Color(1, 1, 1, on ? 1f : 0f);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // An ice block: a pale square, a bright white edge.
        static Texture2D Block()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                int e = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y));
                bool edge = e < 3, shine = Mathf.Abs(x - y - 10) < 3 && x > 8 && x < 30;
                px[y * Size + x] = edge || shine ? new Color(1, 1, 1, 1) : new Color(0.8f, 0.92f, 1f, 0.55f);
            }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // A five pointed star.
        static Texture2D StarTex()
        {
            var t = New(); var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float a = A(x, y) + Mathf.PI / 2f, r = R(x, y);
                float rim = 0.45f + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 3f);
                px[y * Size + x] = new Color(1, 1, 1, Mathf.Clamp01((rim - r) / 0.08f));
            }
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
