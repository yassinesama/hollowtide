using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The four bosses (Art/Models/bosses, README there), each a live model, not the crowd's baked frames:
    // the crowd bakes one material and three clips, and a boss has two materials (bone and blue glow)
    // and clips of its own (the hound's leap, the dragon's breath). Bosses are few, so one model each.
    // The skinned three play their pack's clips by name; the colossus has none and walks in code, legs
    // swung in diagonal pairs; the ox tows its cart along the road it walked. A boss kind with no file
    // stays with the crowd, which draws the golem three times as big.
    public sealed class BossLook : MonoBehaviour
    {
        // The hit flash is soft, short and rare: towers hit a boss every 0.2 s, and a full flash on each kept it white all fight.
        const float DeathSeconds = 2.6f, DeathSink = 0.8f, DeathSinkDepth = 1.5f, FlashSeconds = 0.06f, FlashEvery = 0.4f, TowBack = 2.4f, WheelRadius = 0.42f;

        sealed class Boss
        {
            public int Slot, Kind, Generation;
            public string Name;
            public GameObject Go;
            public Animation Anim;
            public string Playing;
            public readonly List<Material> Bone = new List<Material>();
            public float HitAt = -9f, SpecialUntil, LeapStart = -9f, LeapSeconds, DiedAt = -1f, Walked, LastSeen;
            public string Special;
            public Vector3 LastPos;
            public bool HasPos;
            // The dragon's fire breath: until when, which way (radians, world x and z), the cone, the head it comes from.
            public float BreathUntil = -9f, BreathAngle, BreathHalf, BreathLength, NextFlame;
            public Transform Head;
            // The ox's charge: until when, the next hoof dust.
            public float ChargeUntil = -9f, NextDust;
            // A breath or a headbutt turns the body to it: the way (degrees about up) and until when.
            public float FaceYaw, FaceUntil = -9f, NextLog;
            // The colossus.
            public Transform Crystal, LegFl, LegFr, LegBl, LegBr;
            public Quaternion LegFl0, LegFr0, LegBl0, LegBr0;
            public float StompAt = -9f;
            // The ox's cart and the road behind the ox.
            public Transform Cart, WheelL, WheelR;
            public readonly List<Vector3> Road = new List<Vector3>();
            public float CartRolled;
            // 15 Nov: a kind drawn with another kind's file (the ember drake on the bone dragon): its scale and its own colour.
            public float Scale = 1f;
            public float SeatLift;   // 19 Nov (enemykinds: the colossus's feet 0.6 m under the ground): raised so its lowest part meets the ground
            public Color Own = Color.white;
            public string KindName;
            // From its model's row in the look table (World/Looks.json), set once in Traits: no boss is named in this file.
            public string AttackClip = "Attack", MoveClip, FireFrom, CartModel;   // its blow's clip; a clip it moves with, paced by its stride; the bone its fire comes from; a cart it pulls
            public bool Procedural;   // "motion": "procedural": no clips, moved part by part (the colossus)
            public byte Form;   // 16 Nov: 0 day, 1 night, 2 full moon, 3 blood moon
        }

        // 15 Nov, the abbey: kinds drawn with another boss's file, scaled to content's size against that file's
        // (ember_drake 2.4 against bone_dragon 4) and tinted ember red with an orange glow in place of the blue.
        public static string BorrowedFile(string kind) => Borrowed(kind, out var b) ? b.file : null;   // the encyclopedia portrait
        public static System.Func<int, float> KindRadius;   // RealSim.EnemyRadius
        // From the look table (World/Looks.json), "by": "boss" rows: "ownScale" is a file's own scale against its model size; "file" is
        // another boss's model the kind is drawn with, at "scale", tinted "tint" with the glow "glow".
        static bool OwnScale(string file, out (float scale, float modelSize) own)
        {
            bool has = LookTable.Pair(file, "ownScale", out float scale, out float modelSize);
            own = (scale, modelSize);
            return has;
        }
        static bool Borrowed(string kind, out (string file, float scale, Color tint, Color glow) b)
        {
            b = default;
            var row = LookTable.Row(kind);
            if (row == null || row["file"] == null) return false;
            b = ((string)row["file"], LookTable.F(row, "scale", 1f), LookTable.Colour(row["tint"], Color.white), LookTable.Colour(row["glow"], Color.white));
            return true;
        }
        readonly Dictionary<int, string> borrowedBy = new Dictionary<int, string>();

        // Enemy kind index to its file, for the kinds that have one.
        readonly Dictionary<int, string> files = new Dictionary<int, string>();
        public IReadOnlyList<string> KindNames;
        public GroundMarks Marks;
        readonly Dictionary<int, Boss> bySlot = new Dictionary<int, Boss>();
        readonly List<Boss> dying = new List<Boss>();
        readonly List<int> gone = new List<int>();
        static readonly Color Frozen = new Color(0.55f, 0.85f, 1.6f, 1f), Flash = new Color(1.5f, 1.5f, 1.5f, 1f);

        // The kinds the crowd must leave alone: those with a model here.
        public HashSet<int> Kinds()
        {
            if (TestRun.Muted)
            {
                var args = System.Environment.GetCommandLineArgs();
                int at = System.Array.IndexOf(args, "-bossshots");
                if (at >= 0 && at + 1 < args.Length) { shotFolder = args[at + 1]; System.IO.Directory.CreateDirectory(shotFolder); }
            }
            files.Clear(); borrowedBy.Clear();
            var set = new HashSet<int>();
            if (KindNames == null) return set;
            for (int k = 0; k < KindNames.Count; k++)
            {
                string n = KindNames[k];
                if (LookTable.By(n) == "boss" && !Borrowed(n, out _) && ArtTable.Model(n) != null) { files[k] = n; set.Add(k); }
                else if (Borrowed(n, out var bw) && ArtTable.Model(bw.file) != null) { files[k] = bw.file; borrowedBy[k] = n; set.Add(k); }
            }
            return set;
        }

        // What its model's look row says of it (attack clip, move clip, where its fire comes from, a cart, moved by hand).
        static Boss Traits(Boss b)
        {
            var row = LookTable.Row(b.Name);
            if (row == null) return b;
            b.AttackClip = (string)row["attackClip"] ?? "Attack";
            b.MoveClip = (string)row["moveClip"]; b.FireFrom = (string)row["fireFrom"]; b.CartModel = (string)row["cart"];
            b.Procedural = (string)row["motion"] == "procedural";
            return b;
        }

        // The click pick (BodyPicks, 11 Nov): a living boss's box from its model, so a click on its body picks it.
        System.Func<int, Bounds?> picks;
        // A live one's drawn parts for the sinking check (EnemyPresence.EnemyParts).
        System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool> parts;
        bool Parts(int slot, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            if (!bySlot.TryGetValue(slot, out var b) || b.DiedAt >= 0f || b.Go == null) return false;
            EnemyPresence.RendererParts(b.Go.transform, into);
            return true;
        }
        Bounds? Body(int slot) => bySlot.TryGetValue(slot, out var b) && b.Go != null && b.DiedAt < 0f ? BodyPicks.Of(b.Go.transform) : null;
        void OnDestroy() { if (picks != null) BodyPicks.Enemy.Remove(picks); if (parts != null) EnemyPresence.NoPartsFrom(parts); }

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            float t = Time.time, dt = Mathf.Max(0.0001f, Time.deltaTime);
            if (picks == null) { picks = Body; BodyPicks.Enemy.Add(picks); }
            if (parts == null) { parts = Parts; EnemyPresence.PartsFrom(parts); }
            var p = prev.Enemies; var c = cur.Enemies;
            gone.Clear();
            foreach (var kv in bySlot)
            {
                int s = kv.Key;
                var b = kv.Value;
                if (s >= c.High || !c.Alive[s] || c.Generation[s] != b.Generation || c.Kind[s] != b.Kind) gone.Add(s);
            }
            // Gone from the snapshot: it died this tick (the sim frees the slot as it dies). It plays its death and lies a moment.
            foreach (var s in gone) { var b = bySlot[s]; bySlot.Remove(s); if (b.DiedAt < 0f) Die(b); dying.Add(b); }

            for (int s = 0; s < c.High; s++)
            {
                if (!c.Alive[s] || !files.TryGetValue(c.Kind[s], out var file)) continue;
                if (!bySlot.TryGetValue(s, out var b)) { b = Make(s, c.Kind[s], c.Generation[s], file); if (b == null) continue; bySlot[s] = b; }
                WorldKit.Between(p, c, s, alpha, out float x, out float y, out float face);
                bool seen = FogRenderer.Revealed(cur, x, y);
                if (b.Go.activeSelf != seen) b.Go.SetActive(seen);
                if (b.Cart != null && b.Cart.gameObject.activeSelf != seen) b.Cart.gameObject.SetActive(seen);
                var at = WorldKit.ToWorld(x, y);
                // The hound's leap: up on an arc over the wall for its seconds in the air.
                float flown = (t - b.LeapStart) / Mathf.Max(0.1f, b.LeapSeconds);
                if (flown >= 0f && flown <= 1f) at.y += 4f * 1.6f * flown * (1f - flown);
                // The colossus's crush: the body drops StompSink and comes back over half a second.
                float stomp = t - b.StompAt;
                if (stomp >= 0f && stomp < 0.5f) at.y -= StompSink * Mathf.Sin(stomp / 0.5f * Mathf.PI);
                float moved = b.HasPos ? new Vector2(at.x - b.LastPos.x, at.z - b.LastPos.z).magnitude : 0f;
                b.LastPos = at; b.HasPos = true;
                b.Walked += moved;
                // A breath or a headbutt turns the whole body to it for its moment; otherwise the sim's facing.
                var turn = t < b.FaceUntil ? Quaternion.Euler(0f, b.FaceYaw, 0f) : WorldKit.Facing(face);
                b.Go.transform.SetPositionAndRotation(at + Vector3.up * b.SeatLift, turn);
                // 16 Nov, monster forms (sim 6e91c9a): the sim's draw scale on the boss's own scale; the form for its colour (Tint).
                float formSize = s < c.Size.Length && c.Size[s] > 0f ? c.Size[s] : 1f;
                b.Form = s < c.Form.Length ? c.Form[s] : (byte)0;
                var want = Vector3.one * (b.Scale * formSize);
                if (b.Go.transform.localScale != want) b.Go.transform.localScale = want;
                if (TestRun.Muted && t >= b.NextLog) { b.NextLog = t + 0.5f; LogState(b, c.State[s], moved / dt, face); }
                if (!walkShotsQueued && b.Walked > 6f && moved / dt > 0.5f && t > b.SpecialUntil)
                {
                    walkShotsQueued = true;
                    // A third of a stride apart, from the clip playing and its pace, so the three poses differ.
                    float stride = 0.9f;
                    if (b.Anim != null && b.Playing != null) { var st = b.Anim[b.Playing]; stride = st.length / Mathf.Max(0.1f, Mathf.Abs(st.speed)); }
                    float gap = Mathf.Clamp(stride / 3f, 0.08f, 0.5f);
                    Due(t, "walk-1"); Due(t + gap, "walk-2"); Due(t + 2f * gap, "walk-3");
                }
                Tint(b, t, c.Effects[s]);
                Animate(b, c.State[s], moved / dt, t, dt);
                if (b.Cart != null) Tow(b, at);
                if (seen && t < b.BreathUntil) Breath(b, t);
                // The charge: dust kicked up behind the hooves every 0.15 s of the run.
                if (seen && t < b.ChargeUntil && t >= b.NextDust)
                {
                    b.NextDust = t + 0.15f;
                    Marks?.Spawn(GroundMarks.Kind.DustRing, at - b.Go.transform.forward * 1.2f, 0.6f, 2.2f, 0.5f, 0.5f, 0.4f);
                }
            }

            if (breathLight != null && breathLight.enabled && t > lightUntil) breathLight.enabled = false;
            TakeDueShots(t);

            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var b = dying[i];
                if (t - b.DiedAt > DeathSeconds) { Destroy(b); dying.RemoveAt(i); continue; }
                // 17 Nov (every body gone within 3 s): the last DeathSink seconds it sinks into the ground instead of vanishing upright.
                float left = DeathSeconds - (t - b.DiedAt);
                if (left < DeathSink && b.Go != null) b.Go.transform.position += Vector3.down * (DeathSinkDepth * Time.deltaTime / DeathSink);
                if (b.Go != null) EnemyPresence.DeadBody(b.KindName, b.Go.transform, left < DeathSink);
            }
        }

        // The pack's clip whose name ends with this word ("AnimalArmature|Gallop", "Armature|Stegosaurus_Run").
        static string Clip(Animation anim, params string[] words)
        {
            if (anim == null) return null;
            foreach (var w in words)
                foreach (AnimationState st in anim)
                    if (st.name == w || st.name.EndsWith("|" + w) || st.name.EndsWith("_" + w)) return st.name;
            return null;
        }

        void Play(Boss b, string clip, bool once = false)
        {
            if (b.Anim == null || clip == null || clip == b.Playing) return;
            b.Playing = clip;
            b.Anim[clip].speed = 1f;   // a charge doubles it; every new clip starts at its own pace
            b.Anim[clip].wrapMode = once ? WrapMode.ClampForever : WrapMode.Loop;
            b.Anim.CrossFade(clip, 0.15f);
        }

        const float DragonStride = 6f;   // 19 Nov: 3.2 m for the old 4.3 m body, scaled to the winged 8 m one (feel d99ab24a); judged in the dragon scene's pictures

        // Test runs with -bossshots <folder>: pictures timed on the boss's own moments. walk-1 to 3 are 0.3 s
        // apart once it has walked 6 s; breath-side at 0.75 s into the first breath (the cone at full length),
        // breath-above 0.2 s later from high above; headbutt 0.25 s after a charge lands. LookChecks reads
        // WantDistance to pull the camera up for the picture from above.
        public static float WantDistance;
        static string shotFolder;
        readonly List<(float at, string name, float distance)> shotsDue = new List<(float, string, float)>();
        bool walkShotsQueued, breathShotsQueued, butShotQueued;
        void Due(float at, string name, float distance = 0f) { if (shotFolder != null) shotsDue.Add((at, name, distance)); }
        void TakeDueShots(float t)
        {
            if (shotFolder == null) return;
            for (int i = shotsDue.Count - 1; i >= 0; i--)
            {
                var (at, name, distance) = shotsDue[i];
                if (distance > 0f && t >= at - 0.15f) WantDistance = distance;   // the camera moves a few frames early
                if (t < at) continue;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, name + ".png"));
                Debug.Log("boss shot: " + name + " at " + t.ToString("F2"));
                shotsDue.RemoveAt(i);
                if (distance > 0f) WantDistance = 0f;
            }
        }

        // Test runs only: what each boss does twice a second, to see why a clip does or does not play.
        void LogState(Boss b, byte state, float speed, float face)
        {
            string clip = b.Playing ?? "none", bone = "";
            if (b.Anim != null && b.Playing != null)
            {
                var st = b.Anim[b.Playing];
                clip += $" playing {b.Anim.IsPlaying(b.Playing)} time {st.time:F2} pace {st.speed:F2} culling {b.Anim.cullingType}";
            }
            if (b.Head != null) bone = $" head {b.Head.localEulerAngles}";
            Debug.Log($"boss state: {b.Name} at {Time.time:F1} state {state} speed {speed:F2} facing {face:F0} special {b.Special ?? "none"} clip {clip}{bone}");
        }

        void Animate(Boss b, byte state, float speed, float t, float dt)
        {
            if (b.Procedural) { Colossus(b, t, dt); return; }
            if (b.Special != null && t < b.SpecialUntil) return;   // a leap, a breath: it plays out
            b.Special = null;
            string clip;
            if (state == 1) clip = Clip(b.Anim, b.AttackClip);
            else if (b.MoveClip != null && speed > 0.2f) clip = Clip(b.Anim, b.MoveClip);   // the dragon: its Walk is one 5.21 s step, the feet slid
            else if (speed > 3f) clip = Clip(b.Anim, "Gallop", "Run", "Walk");
            else if (speed > 0.2f) clip = Clip(b.Anim, "Walk", "Gallop", "Run");
            else clip = Clip(b.Anim, "Idle");
            Play(b, clip);
            // The dragon's steps match the ground it covers: one Run cycle (1.46 s) per DragonStride metres.
            if (b.MoveClip != null && clip != null && speed > 0.2f && b.Anim != null)
                b.Anim[clip].speed = Mathf.Clamp(speed * b.Anim[clip].length / (DragonStride * b.Scale), 0.6f, 2.5f);   // a smaller body takes shorter strides
        }

        // The fire cone: flames thrown from the head along the breath's facing, spread over its half angle,
        // flying out to its length, a burst every 0.05 s while the breath lasts.
        // The breath, drawn whole every frame while it lasts (one-frame cards, so the cone keeps its shape):
        // a white-yellow core at the jaws, a dense stream of flames that widens to the cone's half angle and
        // thins out toward its length, sinking from the mouth to just over the ground, a warm glow lit on the
        // ground under it, smoke rising off the far end, and a light that lights what it touches.
        const int BreathRows = 16, BreathAcross = 5;
        Light breathLight;
        // 18 Nov (sim bb8755ee, rules 35): the flame stops on the first stone wall or gate (FireBreath's length is then shorter). Where a
        // stone piece stands at the stream's end, the fire is drawn crashing on it: a burst splashing sideways along the stone, sparks
        // and smoke, every 0.12 s while the breath lasts. Set by the world: this frame's snapshot and the wall kinds' names.
        public RenderSnapshot WallsFrom; public IReadOnlyList<string> WallNames;
        public int FlameCrashes { get; private set; }
        bool StoneAt(Vector3 p)
        {
            var c = WallsFrom; if (c == null || WallNames == null) return false;
            var q = new Vector2(p.x, p.z);
            for (int i = 0; i < c.WallCount; i++)
            {
                int k = c.WallKind[i]; string n = k >= 0 && k < WallNames.Count ? WallNames[k] : null;
                if (!LookTable.Is(LookTable.Wall(n), "masonry")) continue;   // a stone piece ("masonry" on its walls row)
                var a = new Vector2(c.WallFromX[i], c.WallFromY[i]); var e = new Vector2(c.WallToX[i], c.WallToY[i]);
                var ab = e - a; float u = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                if (Vector2.Distance(q, a + ab * u) < 1.3f) return true;
            }
            return false;
        }

        // 19 Nov (the winged dragon came in with Mecanim clips and stood frozen): each skinned boss file's clip count as imported, so a
        // re-export that loses them is caught. The colossus is moved part by part and has none by design.
        public static string ClipReport(out bool allOk)
        {
            allOk = true; var sb = new System.Text.StringBuilder();
            foreach (var n in LookTable.Kinds("boss").Where(k => !Borrowed(k, out _) && (string)LookTable.Row(k)["motion"] != "procedural"))
            {
                var m = ArtTable.Model(n);
                var an = m != null ? m.GetComponentInChildren<Animation>(true) : null;
                int c = an != null ? an.GetClipCount() : 0;
                if (c == 0) allOk = false;
                sb.Append($"{n} {(m == null ? "no model" : c + " clips")}; ");
            }
            return sb.ToString();
        }

        public static int BreathFrames, BreathNoMarks;   // checks: frames a breath was drawn, frames it could not be (no marks)
        public static Vector3 LastMouth;
        public static float LastBreathUntil = -9f, LastBreathDrawnAt = -9f;   // checks: when the last breath ends, the last frame it was drawn
        void Breath(Boss b, float t)
        {
            if (Marks == null) { BreathNoMarks++; return; }
            BreathFrames++;
            // 19 Nov (feel d99ab24a, the winged dragon, 8 m): the mouth is 2.3 m ahead of the Head joint and 0.65 m below it; 5.1 m ahead
            // and 3.8 m up from the root when no head is found.
            var mouth = b.Head != null ? b.Head.position + b.Go.transform.forward * (2.3f * b.Scale) - Vector3.up * (0.65f * b.Scale) : b.Go.transform.position + Vector3.up * (3.8f * b.Scale) + b.Go.transform.forward * (5.1f * b.Scale);
            float ground = b.Go.transform.position.y;
            LastMouth = mouth; LastBreathUntil = b.BreathUntil; LastBreathDrawnAt = t;
            float left = b.BreathUntil - t, fade = Mathf.Clamp01(left / 0.25f) * Mathf.Clamp01((BreathSeconds - left) / 0.15f);
            // Out to full length over the first 0.3 s, so the stream visibly leaves the jaws.
            float reach = b.BreathLength * Mathf.Clamp01((BreathSeconds - left) / 0.3f);
            var dir = new Vector3(Mathf.Cos(b.BreathAngle), 0f, Mathf.Sin(b.BreathAngle));
            var side = new Vector3(-dir.z, 0f, dir.x);
            for (int r = 0; r < BreathRows; r++)
            {
                float f = (r + 0.5f) / BreathRows, d = reach * f;
                float width = Mathf.Tan(b.BreathHalf) * d;
                float h = Mathf.Lerp(mouth.y, ground + 0.35f, Mathf.Sqrt(f));
                var centre = new Vector3(mouth.x, h, mouth.z) + dir * d;
                int across = Mathf.Max(1, Mathf.RoundToInt(1 + (BreathAcross - 1) * f));
                for (int k = 0; k < across; k++)
                {
                    float u = across == 1 ? 0f : (k / (float)(across - 1)) * 2f - 1f;
                    float jitter = Mathf.PerlinNoise(t * 9f + r * 1.7f, k * 3.1f) - 0.5f;
                    var at = centre + side * (u * width + jitter * 0.5f) + dir * (jitter * 0.6f);
                    float size = Mathf.Lerp(0.5f, 1.8f, f) * (0.85f + 0.3f * Mathf.PerlinNoise(t * 12f, r + k));
                    Marks.Now(GroundMarks.Kind.Flame, at, size, fade * Mathf.Lerp(1f, 0.55f, f));
                }
                if (r < 4) Marks.Now(GroundMarks.Kind.Fireball, centre, Mathf.Lerp(0.5f, 0.9f, f), fade);
                if (r % 3 == 1) Marks.Now(GroundMarks.Kind.WarmGlow, new Vector3(centre.x, ground + 0.05f, centre.z), width * 2f + 1.5f, fade * 0.8f);
            }
            if (t >= b.NextFlame)
            {
                b.NextFlame = t + 0.08f;
                var end = new Vector3(mouth.x, ground + 0.6f, mouth.z) + dir * reach + side * Random.Range(-1f, 1f) * Mathf.Tan(b.BreathHalf) * reach;
                Marks.Spawn(GroundMarks.Kind.Smoke, end, 0.8f, 2.4f, 1.2f, 1.2f, 0.8f, default, 1.2f);
                var tip = new Vector3(mouth.x, ground + 0.9f, mouth.z) + dir * b.BreathLength;
                if (reach >= b.BreathLength * 0.95f && StoneAt(tip))
                {
                    // The crash: the stream flattens on the stone and splashes out to both sides, low; sparks fly back off the face.
                    FlameCrashes++;
                    Marks.Spawn(GroundMarks.Kind.FireBurst, tip - dir * 0.3f, 1.2f, 2.6f, 0.35f, 0.3f, 0.9f);
                    foreach (float sgn in new[] { -1f, 1f })
                        Marks.Spawn(GroundMarks.Kind.Flame, tip - dir * 0.4f + side * sgn * Random.Range(0.8f, 2.2f), 1.3f, 0.6f, 0.4f, 0.35f, 0.9f, side * sgn * 3f);
                    Marks.Spawn(GroundMarks.Kind.Spark, tip - dir * 0.5f + Vector3.up * Random.Range(0f, 1f), 0.5f, 0.15f, 0.3f, 0.3f, 0.2f, -dir * 4f + Vector3.up * 2f);
                }
            }
            if (breathLight == null)
            {
                var go = new GameObject("breath light");
                go.transform.SetParent(transform, false);
                breathLight = go.AddComponent<Light>();
                breathLight.type = LightType.Point;
                breathLight.color = new Color(1f, 0.55f, 0.2f);
            }
            breathLight.enabled = true;
            breathLight.transform.position = new Vector3(mouth.x, ground + 1.5f, mouth.z) + dir * (reach * 0.5f);
            breathLight.range = reach + 3f;
            breathLight.intensity = 6f * fade * (0.85f + 0.3f * Mathf.PerlinNoise(t * 15f, 0f));
            lightUntil = Time.time + 0.05f;
        }
        float lightUntil;

        // Diagonal pairs swing together, one stride every StrideMetres walked; the crystal turns.
        // Tuned for the size 6 model (Art 4d989e3): three times the first model's stride.
        const float StrideMetres = 4.8f, StompSink = 0.45f;
        void Colossus(Boss b, float t, float dt)
        {
            float swing = 20f * Mathf.Sin(b.Walked / StrideMetres * Mathf.PI);
            if (b.LegFl != null) b.LegFl.localRotation = b.LegFl0 * Quaternion.AngleAxis(swing, Vector3.right);
            if (b.LegBr != null) b.LegBr.localRotation = b.LegBr0 * Quaternion.AngleAxis(swing, Vector3.right);
            if (b.LegFr != null) b.LegFr.localRotation = b.LegFr0 * Quaternion.AngleAxis(-swing, Vector3.right);
            if (b.LegBl != null) b.LegBl.localRotation = b.LegBl0 * Quaternion.AngleAxis(-swing, Vector3.right);
            if (b.Crystal != null) b.Crystal.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
            // 20 Nov (enemykinds, pictured: its clawed feet 0.6 m under the grass while walking): a leg swung on its hip reaches lower
            // than at rest, so the body rides up by what the lowest foot would sink: the feet stay on the ground through the stride.
            var box = Hollowtide.Bridge.BodyPicks.Of(b.Go.transform);
            float ground = b.Go.transform.position.y - b.SeatLift;
            if (box.HasValue && box.Value.min.y < ground) b.Go.transform.position += Vector3.up * (ground - box.Value.min.y);
        }

        // The cart keeps TowBack behind the ox along the road it walked, so it follows round corners.
        void Tow(Boss b, Vector3 ox)
        {
            if (b.Road.Count == 0 || (ox - b.Road[b.Road.Count - 1]).sqrMagnitude > 0.04f) b.Road.Add(ox);
            if (b.Road.Count > 64) b.Road.RemoveAt(0);
            float left = TowBack;
            var at = b.Road[b.Road.Count - 1];
            var ahead = at;
            for (int i = b.Road.Count - 2; i >= 0 && left > 0f; i--)
            {
                float d = Vector3.Distance(b.Road[i], at);
                if (d >= left) { at = Vector3.Lerp(at, b.Road[i], left / d); left = 0f; break; }
                left -= d; at = b.Road[i];
            }
            if (left > 0f) at = ox - b.Go.transform.forward * TowBack;   // just out of the rift: straight behind
            var was = b.Cart.position;
            var look = ox - at; look.y = 0f;
            b.Cart.SetPositionAndRotation(at, look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : b.Go.transform.rotation);
            b.CartRolled += new Vector2(at.x - was.x, at.z - was.z).magnitude;
            var spin = Quaternion.AngleAxis(b.CartRolled / WheelRadius * Mathf.Rad2Deg, Vector3.right);
            if (b.WheelL != null) b.WheelL.localRotation = spin;
            if (b.WheelR != null) b.WheelR.localRotation = spin;
        }

        // White for a moment when hit, blue while slowed or frozen, its own colour otherwise.
        void Tint(Boss b, float t, byte fx)
        {
            // A blood moon boss is flushed red (its eyes and glow mesh go red in Dress's glow below); otherwise its own colour.
            var own = b.Form == 3 ? new Color(b.Own.r * 1.3f, b.Own.g * 0.7f, b.Own.b * 0.7f, 1f) : b.Own;
            var tint = t - b.HitAt < FlashSeconds ? Flash : (fx & 14) != 0 ? Frozen : own;
            foreach (var m in b.Bone) m.SetColor("_BaseColor", tint);
        }

        // The sim's events for a boss, by its enemy slot.
        public void Hit(int slot)
        {
            if (!bySlot.TryGetValue(slot, out var b)) return;
            if (Time.time - b.HitAt >= FlashEvery) b.HitAt = Time.time;
            if (LogHits) Debug.Log("boss hit: " + b.Name + " at " + Time.time.ToString("F2"));
        }
        // Test runs only (TestRun.Muted): every hit in the log, to tell the white flash from a lost picture.
        public static bool LogHits => TestRun.Muted;
        public bool Owns(int kind) => files.ContainsKey(kind);

        public int DyingCount => dying.Count;   // bodies still drawn (the parade's dead body check)
        public void Died(int slot) { if (bySlot.TryGetValue(slot, out var b) && b.DiedAt < 0f) Die(b); }

        void Die(Boss b)
        {
            b.DiedAt = Time.time;
            if (b.Procedural) { Marks?.Spawn(GroundMarks.Kind.DustRing, b.Go.transform.position, 1f, 9f, 0.8f, 0.6f, 0.4f); return; }
            Play(b, Clip(b.Anim, "Death"), true);
        }

        public void Leapt(int slot, float seconds)
        {
            if (!bySlot.TryGetValue(slot, out var b)) return;
            b.LeapStart = Time.time; b.LeapSeconds = seconds;
            Special(b, Clip(b.Anim, "Gallop_Jump", "Jump"), seconds);
        }

        // The dragon breathes fire: (facing in the sim's degrees, half angle in degrees, length in metres).
        // The sim's facing is counter-clockwise from east, the same as world x and z, so it maps straight to radians.
        public const float BreathSeconds = 1.5f;
        public void Breathed(int slot, float facingDeg, float halfDeg, float length)
        {
            if (!bySlot.TryGetValue(slot, out var b)) return;
            Special(b, Clip(b.Anim, "Attack"), BreathSeconds);
            b.BreathUntil = Time.time + BreathSeconds;
            b.BreathAngle = facingDeg * Mathf.Deg2Rad;
            b.BreathHalf = Mathf.Max(5f, halfDeg) * Mathf.Deg2Rad;
            b.BreathLength = Mathf.Max(2f, length);
            // The body, and with it the head, turns to the breath for its seconds.
            b.FaceYaw = WorldKit.Facing(facingDeg).eulerAngles.y;
            b.FaceUntil = b.BreathUntil;
            if (TestRun.Muted) Debug.Log($"boss breath: {b.Name} at {Time.time:F1}, facing {facingDeg:F0}, half {halfDeg:F0}, length {length:F1}");
            if (!breathShotsQueued) { breathShotsQueued = true; Due(Time.time + 0.75f, "breath-side"); Due(Time.time + 0.95f, "breath-above", 70f); }
        }

        // The charge lands: a wide dust burst where it hit, wider when the piece broke.
        public void ChargeLanded(int slot, Vector3 at, bool broke)
        {
            if (bySlot.TryGetValue(slot, out var b))
            {
                // The run ends in the headbutt, horns on the piece: the gallop stops and the body faces the hit.
                b.ChargeUntil = Time.time;
                b.Special = null;
                Special(b, Clip(b.Anim, "Attack_Headbutt"), 0.8f);
                var look = at - b.Go.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) { b.FaceYaw = Quaternion.LookRotation(look).eulerAngles.y; b.FaceUntil = Time.time + 0.8f; }
                if (TestRun.Muted) Debug.Log($"boss charge hit: {b.Name} at {Time.time:F1}, broke {broke}");
                if (!butShotQueued) { butShotQueued = true; Due(Time.time + 0.15f, "headbutt"); }
            }
            Marks?.Spawn(GroundMarks.Kind.DustRing, at, 0.8f, broke ? 5f : 3f, 0.8f, 0.6f, 0.4f);
        }

        // The colossus crushes the ground: a dust ring out to its full reach (metres).
        public void Stomped(int slot, float reach)
        {
            if (!bySlot.TryGetValue(slot, out var b)) return;
            b.StompAt = Time.time;
            Marks?.Spawn(GroundMarks.Kind.DustRing, b.Go.transform.position, 1f, Mathf.Max(1f, reach), 0.7f, 0.5f, 0.35f);
        }

        // The ox charges a wall: it gallops at twice the clip's pace for the run's seconds, dust at its hooves.
        public void Charged(int slot, float seconds)
        {
            if (!bySlot.TryGetValue(slot, out var b)) return;
            string clip = Clip(b.Anim, "Gallop");
            Special(b, clip, Mathf.Max(0.3f, seconds));
            if (clip != null) b.Anim[clip].speed = 2f;
            b.ChargeUntil = Time.time + Mathf.Max(0.3f, seconds);
        }

        // 17 Nov (design: the ox head butt on every hit): a blow the sim dealt plays the attack now, started at its impact, facing
        // what it hit; never over a leap, breath or charge, which play out.
        public int Strikes { get; private set; }
        public void Struck(int slot, Vector3 at)
        {
            if (!bySlot.TryGetValue(slot, out var b) || b.DiedAt >= 0f || b.Procedural) return;
            if (b.Special != null && Time.time < b.SpecialUntil && !b.Special.Contains("Attack")) return;
            string clip = Clip(b.Anim, b.AttackClip);
            if (clip == null) return;
            b.Special = null;
            Special(b, clip, 0.6f);
            if (b.Anim != null) b.Anim[clip].time = b.Anim[clip].length * 0.3f;   // the horns already coming down: the impact is now
            var look = at - b.Go.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) { b.FaceYaw = Quaternion.LookRotation(look).eulerAngles.y; b.FaceUntil = Time.time + 0.6f; }
            Strikes++;
        }
        // Clip names carry the armature ("AnimalArmature|Attack_Headbutt"): matched by containing Attack.
        public bool Attacking(int slot) => bySlot.TryGetValue(slot, out var b) && (b.Playing != null && b.Playing.Contains("Attack") || b.Special != null && b.Special.Contains("Attack") && Time.time < b.SpecialUntil);

        // Where a boss stands now, for the feel hooks; false when it is not one of these.
        public bool Where(int slot, out Vector3 at)
        {
            at = default;
            if (!bySlot.TryGetValue(slot, out var b) || b.Go == null) return false;
            at = b.Go.transform.position;
            return true;
        }

        void Special(Boss b, string clip, float seconds)
        {
            if (clip == null) return;
            b.Special = clip; b.SpecialUntil = Time.time + seconds;
            b.Playing = null;
            Play(b, clip, true);
        }

        Boss Make(int slot, int kind, int generation, string file)
        {
            var prefab = ArtTable.Model(file);
            if (prefab == null) return null;
            var b = Traits(new Boss { Slot = slot, Kind = kind, Generation = generation, Name = file });
            b.Go = Instantiate(prefab, transform, false);
            b.Go.name = file;
            b.KindName = file;
            Color? ownGlow = null;
            // 19 Nov (Yassine: "the dragon is too big, make it 2, 3x smaller"): drawn at its own scale (8 m long to 3 m); the flame's mouth,
            // the stride, the click box and the flight follow b.Scale.
            // 19 Nov (sim: content gives it "size": 1.5): drawn from content's size, the model being 8 m long at size 4; my 0.375 only
            // until a smaller size lands (so the build he gets next is never back to 8 m).
            if (OwnScale(file, out var own))
            {
                float r = KindRadius != null ? KindRadius(kind) : 0f;
                b.Scale = r > 0f && r * 2f < own.modelSize ? r * 2f / own.modelSize : own.scale;
            }
            if (borrowedBy.TryGetValue(kind, out var kn) && Borrowed(kn, out var bw))
            {
                b.KindName = kn; b.Go.name = kn;
                b.Scale = bw.scale; b.Own = bw.tint; ownGlow = bw.glow;
                b.Go.transform.localScale = Vector3.one * bw.scale;
                Debug.Log($"boss look: {kn} drawn with {file} at {bw.scale:0.00} of its size");
            }
            Dress(b, b.Go, ownGlow);
            b.Anim = b.Go.GetComponentInChildren<Animation>();
            // Always animate: a skinned boss whose bounds read off screen must not freeze mid stride.
            if (b.Anim != null) b.Anim.cullingType = AnimationCullingType.AlwaysAnimate;
            if (b.Anim != null && TestRun.Muted) { var names = new List<string>(); foreach (AnimationState st in b.Anim) names.Add(st.name); Debug.Log("boss clips: " + file + ": " + string.Join(", ", names)); }
            if (b.Anim == null && !b.Procedural) Debug.LogWarning("boss look: " + file + " has no Animation component (glTFast imported its clips another way)");
            // One line per boss for the check log: its meshes, whether the glow mesh was found, its clips.
            int meshes = 0, glows = 0, clips = 0;
            foreach (var r in b.Go.GetComponentsInChildren<Renderer>(true)) { meshes++; if (r.name.EndsWith("_glow")) glows++; }
            if (b.Anim != null) foreach (AnimationState _ in b.Anim) clips++;
            Debug.Log("boss look: " + file + " meshes " + meshes + ", glow meshes " + glows + ", clips " + clips);
            // Each mesh's material as drawn, so a white boss can be told apart from a lost picture.
            foreach (var r in b.Go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { Debug.Log("boss material: " + file + " " + r.name + " none"); continue; }
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    string pic = tex != null ? tex.name + " " + tex.width + "x" + tex.height + " filter " + tex.filterMode : "no picture";
                    string tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "no tint";
                    Debug.Log("boss material: " + file + " " + r.name + " shader " + m.shader.name + ", " + pic + ", tint " + tint);
                }
            if (b.Procedural) SeatProcedural(b, file);
            // The dragon's fire comes from its head bone.
            if (b.FireFrom != null)
            {
                foreach (var tr in b.Go.GetComponentsInChildren<Transform>(true))
                    if (tr.name.Contains(b.FireFrom) && !tr.name.Contains("end")) { b.Head = tr; break; }
                Debug.Log("boss look: " + file + " head " + (b.Head != null ? b.Head.name : "not found, fire from the body"));
            }
            if (b.CartModel != null && ArtTable.Model(b.CartModel) is GameObject cart)
            {
                var cg = Instantiate(cart, transform, false);
                cg.name = b.CartModel;
                Dress(b, cg);
                b.Cart = cg.transform;
                b.WheelL = Oak.Find(b.Cart, b.CartModel + "_wheel_l");
                b.WheelR = Oak.Find(b.Cart, b.CartModel + "_wheel_r");
            }
            return b;
        }

        // A boss moved part by part (no clips): raised so its feet meet the ground, its legs and crystal found once.
        static void SeatProcedural(Boss b, string file)
        {
            // Its parts reach under its root in the file: measured once at rest, the whole body raised by that much.
            var rest = Hollowtide.Bridge.BodyPicks.Of(b.Go.transform);
            if (rest.HasValue) b.SeatLift = Mathf.Max(0f, b.Go.transform.position.y - rest.Value.min.y);
            Debug.Log($"boss look: skull_colossus raised {b.SeatLift:0.00} m so its feet meet the ground");
            var r = b.Go.transform;
            b.Crystal = Oak.Find(r, "skull_colossus_crystal");
            b.LegFl = Oak.Find(r, "skull_colossus_leg_fl"); b.LegFr = Oak.Find(r, "skull_colossus_leg_fr");
            b.LegBl = Oak.Find(r, "skull_colossus_leg_bl"); b.LegBr = Oak.Find(r, "skull_colossus_leg_br");
            if (b.LegFl != null) b.LegFl0 = b.LegFl.localRotation;
            if (b.LegFr != null) b.LegFr0 = b.LegFr.localRotation;
            if (b.LegBl != null) b.LegBl0 = b.LegBl.localRotation;
            if (b.LegBr != null) b.LegBr0 = b.LegBr.localRotation;
        }

        /// <summary>16 Nov (IconRender, ui's boss icons): the boss models this look draws, by kind; a borrowed kind (the ember drake)
        /// comes out at its scale and colours. Null when the kind is not one of them or its model is missing.</summary>
        public static GameObject Picture(Transform parent, string kind)
        {
            string file = kind; float scale = 1f; Color own = Color.white; Color? glowOf = null;
            if (Borrowed(kind, out var bw)) { file = bw.file; scale = bw.scale; own = bw.tint; glowOf = bw.glow; }
            else if (LookTable.By(kind) != "boss") return null;
            var prefab = ArtTable.Model(file);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = kind;
            go.transform.localScale = Vector3.one * scale;
            var b = Traits(new Boss { Name = file });
            Dress(b, go, glowOf);
            foreach (var m in b.Bone) m.SetColor("_BaseColor", own);
            return go;
        }

        // Our toon look over content's two materials: the bone keeps its palette picture (one material
        // per boss, so its hit flash is its own), the glow is bright blue.
        static Material glow;
        static void Dress(Boss b, GameObject go, Color? ownGlow = null)
        {
            glow ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.45f, 0.8f, 1f), null, 0f, new Color(0.4f, 0.75f, 1.4f)));
            var useGlow = ownGlow is Color g ? WorldKit.NoSnow(WorldKit.Toon(new Color(g.r * 0.6f, g.g * 0.6f, g.b * 0.6f), null, 0f, g)) : glow;
            Material bone = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    // The glow: its own skinned mesh (<boss>_glow, round two) or a material named for it.
                    bool isGlow = r.name.EndsWith("_glow") || (mats[i] != null && mats[i].name.Contains("glow"));
                    if (isGlow) { mats[i] = useGlow; continue; }
                    if (bone == null)
                    {
                        Texture tex = null;
                        if (mats[i] != null) tex = mats[i].HasProperty("baseColorTexture") ? mats[i].GetTexture("baseColorTexture") : mats[i].mainTexture;
                        if (tex != null) tex.filterMode = FilterMode.Point;
                        bone = WorldKit.BodySnow(WorldKit.Toon(Color.white, tex, 3f));
                        b.Bone.Add(bone);
                    }
                    mats[i] = bone;
                }
                r.sharedMaterials = mats;
            }
        }

        void Destroy(Boss b)
        {
            if (b.Go != null) Object.Destroy(b.Go);
            if (b.Cart != null) Object.Destroy(b.Cart.gameObject);
        }

        // A new run: every boss model goes.
        public void Clear()
        {
            foreach (var b in bySlot.Values) Destroy(b);
            foreach (var b in dying) Destroy(b);
            bySlot.Clear(); dying.Clear();
        }
    }
}
