using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Draws thousands of movers (enemies, or units) with no Animator: at start each kind's walk,
    // attack and death animations are baked into a few still meshes (a flipbook), then every frame
    // each mover is one instance of the frame that matches its state and the time. Positions are
    // blended between the previous and the current tick, so 20 ticks a second look smooth.
    public sealed class CrowdRenderer : MonoBehaviour
    {
        /// <summary>16 Nov, a test's picture of the four forms side by side: the form for a body by its slot and x (null: the sim's).</summary>
        public static System.Func<int, float, int?> FormOverride;
        /// <summary>The draw scale a forced form takes (content limits.json: night 1.1, full moon 1.15, blood moon 1.3).</summary>
        public static readonly float[] FormSizes = { 1f, 1.1f, 1.15f, 1.3f };

        public const int Frames = 8;
        // 0 walking, 1 attacking, 2 dying (the snapshot's state byte); 3 to 6 the archer's baked poses (12 Nov: the skinned
        // crowd baked with feel's pose push): aim, reload, shoot and holding the fire arrow. A kind without them reuses its walk.
        public const int States = 7;
        public const int Aim = 3, Reload = 4, Shoot = 5, FireDraw = 6;

        // Four looks per body: as it is, a white flash for a hit, orange while burning, blue while
        // slowed or frozen. Each is its own material so the crowd still draws in a few calls.
        public const int Tints = 4;
        static readonly Color[] TintColors = { Color.white, new Color(3f, 3f, 3f, 1f), new Color(1.6f, 0.7f, 0.35f, 1f), new Color(0.55f, 0.85f, 1.6f, 1f) };

        public sealed class KindLook
        {
            public string Source; public Texture SourceTex; public Color SourceTint = Color.white; public string[] Clips;
            public Mesh[] Meshes = new Mesh[States * Frames];
            public float[] FramesPerSecond = new float[States];
            public Material Material;
            Material[] tinted;
            public Material Tinted(int t)
            {
                if (t == 0 || Material == null) return Material;
                if (tinted == null) tinted = new Material[Tints];
                if (tinted[t] == null)
                {
                    tinted[t] = new Material(Material);
                    var c = Material.HasProperty("_BaseColor") ? Material.GetColor("_BaseColor") : Color.white;
                    tinted[t].SetColor("_BaseColor", new Color(c.r * TintColors[t].r, c.g * TintColors[t].g, c.b * TintColors[t].b, c.a));
                }
                return tinted[t];
            }
            public float Scale = 1f, Lift;
            // The same baked body for another kind: its poses, hand points, timings, size and pose textures shared, its own material.
            public KindLook WithMaterial(Material material, float scale, float lift)
            {
                var k = new KindLook { Material = material, Scale = scale, Lift = lift, Meshes = Meshes, FramesPerSecond = FramesPerSecond, HasPoses = HasPoses, Height = Height, Width = Width,
                    VatMesh = VatMesh, VatPos = VatPos, VatNrm = VatNrm, VatVerts = VatVerts, VatW = VatW };
                System.Array.Copy(Seconds, k.Seconds, Seconds.Length);
                System.Array.Copy(Hands, k.Hands, Hands.Length);
                return k;
            }
            // The extra materials of a body made of several (submesh i + 1 draws with Subs[i]): a skeleton's glow eyes.
            public Material[] Subs;
            // Baked poses (aim, reload, shoot, fire arrow) exist for this kind, and each state's clip length in seconds.
            public bool HasPoses;
            public readonly float[] Seconds = new float[States];
            // The right hand's point in each baked frame (the body's own space, unscaled), for the fire arrow's flame.
            public readonly Vector3[] Hands = new Vector3[States * Frames];
            // The body's size over its walk (height and width in the body's own space, unscaled), for the one body box.
            public float Height = 1.8f, Width = 0.9f;
            // Every pose in one texture for the one call a kind draw (CrowdVat, 14 Nov); null when the kind keeps the old batches.
            public Mesh VatMesh; public Texture2D VatPos, VatNrm; public int VatVerts, VatW;
            public Material[] VatMats; public Material VatFor;
        }

        public readonly List<KindLook> Looks = new List<KindLook>();
        // Kinds drawn elsewhere (the bosses with a model of their own, BossLook): not drawn here, no corpse.
        public HashSet<int> SkipKinds;
        public bool HideInFog = true;
        public bool UseUnits;            // false: draw the snapshot's enemies, true: its units

        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        public int Drawn { get; private set; }

        // When each slot was last hit, for the flash and the flinch (slot = the id's low 16 bits).
        readonly float[] hitAt = new float[8192];
        readonly Vector2[] hitFrom = new Vector2[8192];
        // The dead: the sim frees a slot the tick it dies, so the death is played here, from the Died
        // event: the dying frames once, then the last frame held a moment, then gone.
        struct Corpse { public int Kind; public float X, Y, Face, Born, Dawn, Raise; public bool Laid; }   // Raise, Laid: see ShowCorpses
        // 19 Nov (Yassine: dead bodies left "so that it becomes a battlefield"): an enemy's body lies on its last frame until dawn, at
        // most MaxBodies (the oldest goes first), then sinks out over DawnSink. Off: the old 3 s bodies (units always keep those).
        public static bool Battlefield = true;
        public const int MaxBodies = 300;
        const float DawnSink = 1.5f;
        public void ClearBodiesAtDawn() { float t = Time.time; for (int i = 0; i < corpses.Count; i++) { var c = corpses[i]; if (c.Dawn <= 0f) { c.Dawn = t; corpses[i] = c; } } }
        // Bodies stay (feel, 10 Nov): after the death clip a body lies on its last frame for CorpseSeconds in all
        // (the sim's corpse lifetime once it keeps corpses), sinking SinkDepth into the ground over the last SinkSeconds.
        // 17 Nov (Yassine: the dead stayed "like they are still here"): no more the sim's 60 s; a body goes 2.6 s after it died at most.
        public static float CorpseSeconds = 2.6f;
        float pruneAt;
        const float SinkSeconds = 1.2f, SinkDepth = 0.8f, RiseSeconds = 0.7f;
        readonly float[] riseAt = new float[8192];
        // An enemy came up from a corpse (FeelHooks.EnemyRaised): the nearest body within 2 m goes, and the new one
        // stands up, its death clip played backwards over RiseSeconds.
        public void Raised(int slot, float x, float y)
        {
            int best = -1; float bd = 4f;
            for (int i = 0; i < corpses.Count; i++) { float dx = corpses[i].X - x, dy = corpses[i].Y - y, d = dx * dx + dy * dy; if (d < bd) { bd = d; best = i; } }
            if (best >= 0) corpses.RemoveAt(best);
            if (slot >= 0 && slot < riseAt.Length) riseAt[slot] = Time.time;
        }
        readonly List<Corpse> corpses = new List<Corpse>();
        public int CorpseCount => corpses.Count;   // bodies still drawn (the parade's dead body check)
        public int CorpseCountOf(int kind) { int n = 0; foreach (var c in corpses) if (c.Kind == kind) n++; return n; }
        public void AddCorpse(int kind, float x, float y, float face)
        {
            if (kind < 0 || kind >= Looks.Count || (SkipKinds != null && SkipKinds.Contains(kind))) return;
            if (corpses.Count >= MaxBodies) corpses.RemoveAt(0);
            corpses.Add(new Corpse { Kind = kind, X = x, Y = y, Face = face, Born = Time.time });
        }

        // stop: fire, rock and holy hits freeze the body's frame for 50 ms (hit stop, VFX brief 3).
        public void Hit(int slot, Vector2 awayFrom, bool stop = false)
        {
            if (slot < 0 || slot >= hitAt.Length) return;
            hitAt[slot] = Time.time; hitFrom[slot] = awayFrom;
            if (stop) { holdUntil[slot] = Time.time + 0.05f; heldFrame[slot] = -1; }
        }
        readonly float[] holdUntil = new float[8192];
        // The drawn rock's top at a world point (set by WorldGame), each slot's eased lift over it, and what barshots reads.
        public static System.Func<float, float, float> RockTop;
        readonly float[] rockLift = new float[8192];
        // 18 Nov (Yassine: the shoving in a big crowd at a wall; sim's body spacing push moves each one back and forth ~76 times a night):
        // the drawn body eases toward the sim's place and ignores small back and forth. Its net speed is the sim's motion averaged over
        // about half a second; at walking pace the body follows the sim at once, below it the body eases slowly, keeps the facing it
        // had while it walked (or while it fights) and sways in place on a slow walk frame instead of walking.
        readonly float[] calmX = new float[8192], calmY = new float[8192], netVx = new float[8192], netVy = new float[8192], lastSimX = new float[8192], lastSimY = new float[8192], calmFace = new float[8192];
        readonly int[] calmGen = new int[8192], calmFrame = new int[8192];
        readonly float[] lastSimDx = new float[8192], lastSimDy = new float[8192], lastDrawDx = new float[8192], lastDrawDy = new float[8192];
        public static int SimFlips, DrawnFlips;   // reversals of the sim's step and of the drawn step (the crowd scene's count)
        public static bool CalmCrowd = true;      // off: drawn at the sim's place as before (the before count)
        const float WalkPace = 0.45f;             // metres a second of net movement that counts as really going somewhere
        void Calm(int slot, int gen, float simX, float simY, ref float x, ref float y, ref float face, ref bool idle, bool fighting)
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            bool fresh = calmGen[slot] != gen || calmFrame[slot] < Time.frameCount - 2;
            calmGen[slot] = gen;
            calmFrame[slot] = Time.frameCount;
            if (fresh) { calmX[slot] = x; calmY[slot] = y; netVx[slot] = netVy[slot] = 0f; lastSimX[slot] = simX; lastSimY[slot] = simY; calmFace[slot] = face; lastSimDx[slot] = lastSimDy[slot] = lastDrawDx[slot] = lastDrawDy[slot] = 0f; return; }
            float sdx = simX - lastSimX[slot], sdy = simY - lastSimY[slot];
            lastSimX[slot] = simX; lastSimY[slot] = simY;
            if (sdx * sdx + sdy * sdy > 1e-6f)
            {
                if (sdx * lastSimDx[slot] + sdy * lastSimDy[slot] < 0f) SimFlips++;
                lastSimDx[slot] = sdx; lastSimDy[slot] = sdy;
            }
            float k = 1f - Mathf.Exp(-dt / 0.5f);
            netVx[slot] = Mathf.Lerp(netVx[slot], sdx / dt, k); netVy[slot] = Mathf.Lerp(netVy[slot], sdy / dt, k);
            float net = Mathf.Sqrt(netVx[slot] * netVx[slot] + netVy[slot] * netVy[slot]);
            float ox = calmX[slot], oy = calmY[slot];
            if (!CalmCrowd) { calmX[slot] = x; calmY[slot] = y; }
            else if (net >= WalkPace) { float e = 1f - Mathf.Exp(-15f * dt); calmX[slot] += (x - calmX[slot]) * e; calmY[slot] += (y - calmY[slot]) * e; }   // going somewhere: follows at once (a 70 ms ease, no jump)
            else
            {
                // Jitter: ease slowly; a gap of more than a body's width (a real push) closes fast.
                float gx = x - calmX[slot], gy = y - calmY[slot], gap = Mathf.Sqrt(gx * gx + gy * gy);
                float rate = gap > 0.6f ? 8f : 1.2f;
                float e = 1f - Mathf.Exp(-rate * dt);
                calmX[slot] += gx * e; calmY[slot] += gy * e;
                idle = !fighting;
            }
            float ddx = calmX[slot] - ox, ddy = calmY[slot] - oy;
            if (ddx * ddx + ddy * ddy > 0.004f * 0.004f)   // a step the eye can see (4 mm a frame, about 0.25 m a second)
            {
                if (ddx * lastDrawDx[slot] + ddy * lastDrawDy[slot] < 0f) DrawnFlips++;
                lastDrawDx[slot] = ddx; lastDrawDy[slot] = ddy;
            }
            if (CalmCrowd && net < WalkPace && !fighting) face = calmFace[slot]; else calmFace[slot] = face;
            x = calmX[slot]; y = calmY[slot];
        }
        public static float MostRockLift; public static int FramesInRock;
        public delegate bool PileShapeFn(int slot, float x, float y, out Vector3 offset, out Quaternion tilt);
        public static PileShapeFn PileShape;   // where a body on a runner pile is drawn and how it is tipped (WorldGame.Piles)
        // A wind-up (the sim's AttackWindup): the body holds its frame, weapon raised, until the blow.
        public void Hold(int slot, float seconds) { if (slot >= 0 && slot < holdUntil.Length) { holdUntil[slot] = Time.time + seconds; heldFrame[slot] = -1; } }
        readonly int[] heldFrame = new int[8192];
        // Where each enemy was drawn last frame, for the click pick (BodyPicks, 11 Nov): its feet and size, stamped
        // with the frame so a slot not drawn (out of view, in fog, gone) answers nothing.
        readonly Vector3[] drawnAt = new Vector3[8192];
        // Each slot's placing and pose index (state * Frames + frame) as drawn, for its parts (EnemyPresence.EnemyParts).
        readonly Matrix4x4[] drawnPlace = new Matrix4x4[8192];
        readonly int[] drawnPose = new int[8192];
        System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool> parts;
        bool Parts(int slot, List<(Mesh mesh, Matrix4x4 place)> into)
        {
            if (slot < 0 || slot >= drawnFrame.Length || Time.frameCount - drawnFrame[slot] > 1) return false;
            var look = Looks[drawnKind[slot]];
            var mesh = look.Meshes[drawnPose[slot]] ?? look.VatMesh;   // the vertex animated mesh is its rest shape
            if (mesh == null) return false;
            into.Add((mesh, drawnPlace[slot]));
            return true;
        }
        readonly float[] drawnScale = new float[8192];
        readonly int[] drawnFrame = new int[8192], drawnKind = new int[8192], drawnState = new int[8192], drawnStateFrame = new int[8192];
        System.Func<int, Bounds?> picks;
        // The one body box (12 Nov): the kind's measured baked size, not a guess.
        Bounds? Body(int slot)
        {
            if (slot < 0 || slot >= drawnFrame.Length || drawnFrame[slot] < Time.frameCount - 1) return null;
            var look = drawnKind[slot] >= 0 && drawnKind[slot] < Looks.Count ? Looks[drawnKind[slot]] : null;
            float h = (look != null ? look.Height : 1.8f) * drawnScale[slot], w = (look != null ? look.Width : 0.9f) * drawnScale[slot];
            return new Bounds(drawnAt[slot] + Vector3.up * (h * 0.5f), new Vector3(w, h, w));
        }

        // The archer's shot timeline (12 Nov, the baked crowd): ShotFired starts shoot then reload then aim; FireArrowDraw holds
        // the fire arrow drawn for its seconds, its flame at the baked hand. Slots whose kind has no baked poses ignore these.
        readonly float[] shotAt = new float[8192], drawFrom = new float[8192], drawUntil = new float[8192];
        public void Shot(int slot) { if (slot >= 0 && slot < shotAt.Length) { shotAt[slot] = Time.time; drawUntil[slot] = 0f; } }
        // The baked state this slot was drawn in on the last frame it was queued (walk 0, attack 1, die 2, Aim, Reload, Shoot, FireDraw), or
        // -1 when it was not queued in the last two frames. The parade check reads it: no picture needed to know the pose (12 Nov).
        // Where this slot's baked hand was drawn on the last frame it was queued: a crowd archer's shot leaves from it (12 Nov).
        readonly Vector3[] drawnHand = new Vector3[8192];
        public bool HandOf(int slot, out Vector3 at)
        {
            bool ok = slot >= 0 && slot < drawnHand.Length && Time.frameCount - drawnStateFrame[slot] <= 1;
            at = ok ? drawnHand[slot] : default;
            return ok;
        }
        public int ShownState(int slot) => slot >= 0 && slot < drawnState.Length && Time.frameCount - drawnStateFrame[slot] <= 1 ? drawnState[slot] : -1;
        public void StartFireDraw(int slot, float seconds) { if (slot >= 0 && slot < drawFrom.Length) { drawFrom[slot] = Time.time; drawUntil[slot] = Time.time + Mathf.Max(0.1f, seconds); } }
        // Slots drawn elsewhere this frame (the near skinned set, CreatureLook): skipped here, alive or not.
        public System.Func<int, bool> SkipSlot;
        void OnDestroy() { if (picks != null) BodyPicks.Enemy.Remove(picks); if (parts != null) EnemyPresence.NoPartsFrom(parts); }
        // A swing timed by the sim (design, 10 Nov: the small monsters hurt only at the end of a wind-up). The
        // AttackWindup event starts the attack clip at its first frame and plays it so its middle frame, where the
        // weapon comes down, lands when the wind-up ends (that is when the sim deals the damage); then the rest of the
        // clip plays at its own speed.
        public const int StrikeFrame = Frames / 2;
        readonly float[] swingAt = new float[8192], swingLen = new float[8192];
        public void Swing(int slot, float seconds) { if (slot >= 0 && slot < swingAt.Length) { swingAt[slot] = Time.time; swingLen[slot] = Mathf.Max(0.05f, seconds); holdUntil[slot] = 0f; } }
        readonly bool[] wasFrozen = new bool[8192];

        // The status looks (VFX brief 3), drawn with the ground marks' pictures when set.
        public GroundMarks Marks;
        // The kind names (the sim's enemy names), for the per-kind looks below.
        public IReadOnlyList<string> KindNames;
        // Slots of ghosts caught in light (SunburnStarted), until when: warm white, shedding wisps.
        public readonly Dictionary<int, float> SunburnUntil = new Dictionary<int, float>();
        const float FlashSeconds = 0.1f, FlinchSeconds = 0.14f;

        // Bakes one kind from a model with clips played by name. Clip names per state; a missing clip
        // falls back to the walk.
        // What an effect adds over the body: flames and smoke when burning, mist when slowed, an
        // ice block and two crystals when frozen (and four chips when it melts), three stars circling
        // the head when stunned, rising wisps when a ghost burns in the light.
        public void StatusLooks(int slot, byte fx, bool sunburnt, Vector3 at, float scale, float t)
        {
            float body = 1.8f * scale, dt = Time.deltaTime;
            // The pictures stand in front of the body (toward the camera), or the body hides them.
            var cam = Camera.main;
            var front = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - at, Vector3.up).normalized * 0.45f : Vector3.zero;
            at += front;
            if ((fx & 1) != 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    float flick = 0.85f + 0.25f * Mathf.Sin(t * 17f + slot * 1.7f + i * 2.1f);
                    var side = new Vector3(i == 0 ? -0.22f : 0.22f, body * (0.35f + 0.15f * i), 0.05f);
                    Marks.Now(GroundMarks.Kind.Flame, at + side, 0.45f * flick, 0.9f);
                }
                if (Random.value < dt) Marks.Spawn(GroundMarks.Kind.Smoke, at + Vector3.up * body, 0.35f, 0.8f, 1f, 1f, 0.6f, default, 1.2f);
            }
            if ((fx & 2) != 0 && (fx & 4) == 0 && Random.value < dt)
                Marks.Spawn(GroundMarks.Kind.Mist, at + Vector3.up * 0.3f, 0.5f, 1f, 1f, 1f, 0.6f, default, 0.4f);
            bool frozen = (fx & 4) != 0;
            if (frozen)
            {
                Marks.Now(GroundMarks.Kind.IceBlock, at - Vector3.up * 0.1f, body * 1.25f, 0.85f);
                Marks.Now(GroundMarks.Kind.Crystal, at + new Vector3(-0.45f, 0, 0.2f), 0.3f);
                Marks.Now(GroundMarks.Kind.Crystal, at + new Vector3(0.4f, 0, -0.15f), 0.25f);
            }
            else if (wasFrozen[slot])
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + 0.4f;
                    Marks.Spawn(GroundMarks.Kind.IceChip, at + Vector3.up * body * 0.6f, 0.2f, 0.2f, 0.45f, 0f, 0.15f, new Vector3(Mathf.Cos(a), 0.6f, Mathf.Sin(a)) * 2.5f);
                }
            wasFrozen[slot] = frozen;
            if ((fx & 8) != 0 && (fx & (byte)Hollowtide.Core.Effects.Shocked) == 0)   // stars for a stun arrow; a lightning stun shows the shock instead
                for (int i = 0; i < 3; i++)
                {
                    float a = t * 5f + i * Mathf.PI * 2f / 3f;
                    Marks.Now(GroundMarks.Kind.Star, at + new Vector3(Mathf.Cos(a) * 0.35f, body + 0.4f, Mathf.Sin(a) * 0.35f), 0.22f);
                }
            if (sunburnt && Random.value < dt * 3f)
                Marks.Spawn(GroundMarks.Kind.Wisp, at + new Vector3(Random.Range(-0.3f, 0.3f), body * 0.6f, Random.Range(-0.3f, 0.3f)), 0.25f, 0.15f, 0.9f, 0.9f, 0.6f, default, 1.5f);
        }

        // What some enemies carry all the time (VFX brief 5b), named in the look table ("effects": kind: "aura"): "purple" is the rift
        // mother's glow and wisps, so she is never lost in a crowd. (The auras of the fire and ice elementals, the ghost and the crowd's
        // bat went with those kinds, 19 Nov.)
        void KindLooks(int kind, int slot, Vector3 at, float scale, float t)
        {
            if (KindNames == null || kind >= KindNames.Count) return;
            float dt = Time.deltaTime, body = 1.8f * scale;
            var ground = new Vector3(at.x, at.y - Looks[kind].Lift, at.z);
            switch (LookTable.Effect(KindNames[kind], "aura"))
            {
                case "purple":
                    Marks.Now(GroundMarks.Kind.PurpleGlow, ground, 4f, 0.9f);
                    if (Random.value < dt * 2f) Marks.Spawn(GroundMarks.Kind.PurpleWisp, at + new Vector3(Random.Range(-0.6f, 0.6f), body * 0.6f, Random.Range(-0.6f, 0.6f)), 0.4f, 0.15f, 1.2f, 1.2f, 0.8f, default, 1.2f);
                    break;
            }
        }

        // 18 Nov (the encyclopedia portrait): a baked kind remembers its source model, picture, tint and clips, so a live copy can be posed.
        public static string LastBakePath;   // checks: the body the last crowd look was baked from
        public static KindLook Bake(string modelPath, Texture tex, Color tint, Color glow, string walk, string attack, string die, float scale = 1f, float lift = 0f)
        {
            LastBakePath = modelPath;
            var kl = BakeFrom(modelPath, tex, tint, glow, walk, attack, die, scale, lift);
            if (kl != null) { kl.Source = modelPath; kl.SourceTex = tex; kl.SourceTint = tint; kl.Clips = new[] { walk, attack, die }; }
            return kl;
        }

        static KindLook BakeFrom(string modelPath, Texture tex, Color tint, Color glow, string walk, string attack, string die, float scale, float lift)
        {
            var prefab = Resources.Load<GameObject>(modelPath);
            // Loud on every way a bake can come out empty or frozen (9 Nov: pyromancers seen as none), so a missing
            // model, clip or mesh shows in the log as an error, never as an invisible unit.
            if (prefab == null)
            {
                Debug.LogError("crowd bake: missing model " + modelPath + ", this kind draws nothing");
                var empty = new KindLook { Material = WorldKit.BodySnow(WorldKit.Toon(tint, tex, 3f, glow)), Scale = scale, Lift = lift };
                empty.Material.renderQueue = WorldKit.BodyQueue;
                return empty;
            }
            var material = WorldKit.BodySnow(WorldKit.Toon(tint, tex, 3f, glow));
            // Kinds drawn from the same model with the same clips share one bake: only their colour differs, and that is their
            // material (21 Nov, shift-audit's memory count on his iPhone: one model's pose textures were baked 16 times).
            string key = NextAttackPose == null ? modelPath + "|" + walk + "|" + attack + "|" + die : null;
            if (key != null && sharedBodies.TryGetValue(key, out var body))
            {
                material.renderQueue = WorldKit.BodyQueue; material.enableInstancing = true;
                return body.WithMaterial(material, scale, lift);
            }
            var fresh = BakeModel(modelPath, prefab, go => { foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = material; r.sharedMaterials = mats; } },
                walk, attack, die, null, null, scale, lift);
            if (key != null) sharedBodies[key] = fresh;
            return fresh;
        }

        // What the bakes of one world made (each pose's mesh, the pose textures): freed when the world is built again, with the
        // shared bodies (21 Nov: nothing freed them, about 5800 meshes a world, his iPhone's page killed on the third world).
        static readonly Dictionary<string, KindLook> sharedBodies = new Dictionary<string, KindLook>();
        static readonly List<Object> made = new List<Object>();
        public static void FreeBakes()
        {
            foreach (var o in made) if (o != null) Object.Destroy(o);
            made.Clear(); sharedBodies.Clear();
        }

        // The general bake (12 Nov, the skinned crowd): the prefab dressed as the live one (dress: its materials, a staff or a
        // crossbow in the hand), each clip sampled Frames times into one mesh per frame, one submesh per material. poses: the
        // extra baked states (Aim, Reload, Shoot, FireDraw) with their clip and pose name; between the clip's sample and the
        // bake, pose(poseName, t01, the node holding the Animation) lets feel push its bones (CrossbowShot.PoseAt), so every
        // body of the crowd shows the same aim, reload and drawn fire arrow as a live one.
        // 19 Nov (feel: the exploder's laugh is Cheer plus a head and chest overlay): set just before a bake, it moves bones on every
        // sampled frame of the attack clip (the body's root, how far through the clip 0 to 1), between the sample and the snapshot.
        public static System.Action<Transform, float> NextAttackPose;
        public static KindLook BakeModel(string name, GameObject prefab, System.Action<GameObject> dress, string walk, string attack, string die,
            (int state, string clip, string pose)[] poses, System.Action<string, float, Transform> pose, float scale = 1f, float lift = 0f)
        {
            var look = new KindLook { Scale = scale, Lift = lift };
            var attackPose = NextAttackPose; NextAttackPose = null;   // taken by this bake only
            var go = Object.Instantiate(prefab, new Vector3(0, -1000, 0), Quaternion.identity);
            dress?.Invoke(go);
            go.transform.localScale = Vector3.one;   // the crowd scales each instance; the bake stays in the model's own size
            var anim = go.GetComponentInChildren<Animation>();
            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            var statics = go.GetComponentsInChildren<MeshFilter>();
            Transform hand = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "handslot.r") { hand = t; break; }
            // The materials in order of first use: the body first, the rest (eyes, staff) as submeshes.
            var materials = new List<Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials) if (m != null && !materials.Contains(m)) materials.Add(m);
            if (materials.Count == 0) materials.Add(WorldKit.BodySnow(WorldKit.Toon(Color.white, null, 3f)));
            // After the see-through silhouette (SilhouetteFirst); and drawn instanced, which a material from a model file (the
            // archer's crossbow, 12 Nov) does not allow until told: without it every crowd draw threw and the whole crowd vanished.
            foreach (var m in materials) { m.renderQueue = WorldKit.BodyQueue; m.enableInstancing = true; }
            look.Material = materials[0];
            look.Subs = materials.Count > 1 ? materials.GetRange(1, materials.Count - 1).ToArray() : null;
            if (anim != null) { anim.playAutomatically = false; anim.Stop(); }
            string[] clips = { walk, attack, die };
            if (anim == null) Debug.LogError($"crowd bake: {name} has no Animation (import it as Legacy), it stands still");
            else foreach (var c in clips) if (anim[c] == null) Debug.LogError($"crowd bake: {name} has no clip {c}, the walk is used instead");
            if (skinned.Length == 0 && statics.Length == 0) Debug.LogError($"crowd bake: {name} has no mesh, this kind draws nothing");
            var toRoot = go.transform.worldToLocalMatrix;
            void BakeState(int st, string clip, string poseName)
            {
                if (anim == null || anim[clip] == null) clip = walk;
                float len = anim != null && anim[clip] != null ? anim[clip].length : 1f;
                look.FramesPerSecond[st] = Frames / Mathf.Max(0.1f, len);
                look.Seconds[st] = len;
                for (int f = 0; f < Frames; f++)
                {
                    if (anim != null && anim[clip] != null)
                    {
                        var state = anim[clip];
                        state.enabled = true;
                        state.weight = 1f;
                        state.time = len * f / Frames;
                        anim.Sample();
                        state.enabled = false;
                    }
                    if (poseName != null && pose != null && anim != null) pose(poseName, f / (float)(Frames - 1), anim.transform);
                    if (st == 1 && attackPose != null && anim != null) attackPose(anim.transform, f / (float)(Frames - 1));   // 19 Nov: the exploder's laugh
                    var frame = Combine(go.transform, skinned, statics, materials);
                    frame.name = $"crowd {name} pose {st}.{f}";
                    made.Add(frame);
                    look.Meshes[st * Frames + f] = frame;
                    look.Hands[st * Frames + f] = hand != null ? toRoot.MultiplyPoint3x4(hand.position) : new Vector3(0.3f, 1f, 0.2f);
                }
            }
            for (int st = 0; st < 3; st++) BakeState(st, clips[st], null);
            // States the kind has no pose for reuse the walk (meshes shared, nothing more in memory).
            for (int st = 3; st < States; st++)
            {
                for (int f = 0; f < Frames; f++) { look.Meshes[st * Frames + f] = look.Meshes[f]; look.Hands[st * Frames + f] = look.Hands[f]; }
                look.FramesPerSecond[st] = look.FramesPerSecond[0]; look.Seconds[st] = look.Seconds[0];
            }
            if (poses != null) foreach (var (st, clip, poseName) in poses) if (st >= 3 && st < States) BakeState(st, clip, poseName);
            look.HasPoses = poses != null && poses.Length > 0;
            // Its size over the walk, for the one body box.
            float tall = 0f, wide = 0f;
            for (int f = 0; f < Frames; f++) { var m = look.Meshes[f]; if (m == null) continue; tall = Mathf.Max(tall, m.bounds.max.y); wide = Mathf.Max(wide, Mathf.Max(m.bounds.size.x, m.bounds.size.z)); }
            if (tall > 0.05f) { look.Height = tall; look.Width = Mathf.Max(0.3f, wide); }
            if (CrowdVat.On) CrowdVat.Bake(look, name);
            if (look.VatMesh != null) { made.Add(look.VatMesh); made.Add(look.VatPos); made.Add(look.VatNrm); }
            Object.Destroy(go);
            return look;
        }

        // One mesh per baked frame, one submesh per material (in the order of materials), in the root's own space.
        static readonly List<Mesh> temps = new List<Mesh>();
        static Mesh Combine(Transform root, SkinnedMeshRenderer[] skinned, MeshFilter[] statics, List<Material> materials)
        {
            var toRoot = root.worldToLocalMatrix;
            var groups = new List<CombineInstance>[materials.Count];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<CombineInstance>();
            void Add(Mesh mesh, Material[] mats, Matrix4x4 m)
            {
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var mat = mats != null && sub < mats.Length ? mats[sub] : null;
                    int g = mat != null ? materials.IndexOf(mat) : 0;
                    groups[g < 0 ? 0 : g].Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = m });
                }
            }
            foreach (var s in skinned)
            {
                if (!s.gameObject.activeInHierarchy || !s.enabled) continue;
                var m = new Mesh { name = "crowd bake part" };
                temps.Add(m);
                Add(m, s.sharedMaterials, toRoot * EnemyPresence.BakeDrawn(s, m));
            }
            foreach (var f in statics)
            {
                if (!f.gameObject.activeInHierarchy || f.sharedMesh == null) continue;
                var r = f.GetComponent<Renderer>();
                if (r != null && !r.enabled) continue;
                Add(f.sharedMesh, r != null ? r.sharedMaterials : null, toRoot * f.transform.localToWorldMatrix);
            }
            var parts = new List<CombineInstance>();
            foreach (var g in groups)
            {
                var part = new Mesh { name = "crowd bake group", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                temps.Add(part);
                if (g.Count > 0) part.CombineMeshes(g.ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), false, false);
            mesh.RecalculateBounds();
            // The pieces it was merged from: copied into it, thrown away now (21 Nov: kept, they were most of the 5800 nameless
            // meshes a world left behind).
            foreach (var t in temps) Object.DestroyImmediate(t);
            temps.Clear();
            return mesh;
        }

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, Rect view)
        {
            bool vat = PrepareBatches();
            var eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            bool anyCliff = Ground.Rims.Count > 0 && Camera.main != null;
            var p = UseUnits ? prev.Units : prev.Enemies;
            var c = UseUnits ? cur.Units : cur.Enemies;
            float t = Time.time;
            int drawn = 0;
            if (!UseUnits && picks == null) { picks = Body; BodyPicks.Enemy.Add(picks); }
            if (!UseUnits && parts == null) { parts = Parts; EnemyPresence.PartsFrom(parts); }
            for (int slot = 0; slot < c.High; slot++)
            {
                if (!c.Alive[slot]) continue;
                int kind = c.Kind[slot];
                if (kind < 0 || kind >= Looks.Count || (SkipKinds != null && SkipKinds.Contains(kind))) continue;
                if (SkipSlot != null && SkipSlot(slot)) continue;   // the near skinned set draws this one (CreatureLook)
                WorldKit.Between(p, c, slot, alpha, out float x, out float y, out float face);
                bool calmIdle = false;
                if (!UseUnits && slot < calmX.Length && c.State[slot] != 2) Calm(slot, c.Generation[slot], c.X[slot], c.Y[slot], ref x, ref y, ref face, ref calmIdle, c.State[slot] == 1);
                if (!UseUnits) { var shove = FeelHooks.ShoveOffset(slot, c.Generation[slot]); x += shove.x; y += shove.y; }   // feel's pierce shove (17 Nov)
                if (!view.Contains(new Vector2(x, y))) continue;
                if (HideInFog && !FogRenderer.Revealed(cur, x, y)) continue;
                var look = Looks[kind];
                var (st, frame, drawing) = PoseOf(look, c, slot, t, calmIdle);
                // Hit: a white flash for a tenth of a second and a small flinch away from the shot.
                // Burning: orange; slowed or frozen: blue (the effect bits: 1 burning, 2 slowed, 4 frozen).
                float since = t - (slot < hitAt.Length ? hitAt[slot] : -9f);
                byte fx = UseUnits ? (byte)0 : c.Effects[slot];
                bool sunburnt = !UseUnits && SunburnUntil.TryGetValue(slot, out var sbEnd) && t < sbEnd;
                int tint = since < FlashSeconds || sunburnt ? 1 : (fx & 1) != 0 ? 2 : (fx & 14) != 0 ? 3 : 0;
                var pos = WorldKit.ToWorld(x, y, look.Lift);
                // 26 Nov (shock-body-look): the lightning stun's flicker, soot and shake, one rule for every drawer (WorldKit.Shock.cs)
                var bodyColour = UseUnits ? TintColors[tint] : WorldKit.ShockApply(slot, fx, c.ShockItem[slot], t, since < FlashSeconds || sunburnt, TintColors[tint], ref tint, ref pos, 1.8f * look.Scale);
                // 17 Nov (design: flyers never inside rock; the 22:25 pass found bats are drawn here, not by CreatureLook): a flyer
                // (a look lifted over 1 m) rises over the drawn rock under it and 3 m ahead, eased, as CreatureLook does.
                // 19 Nov: the one flight rule every flyer shares (EnemyPresence.FlightLift), posed or crowd.
                Vector3 size; Quaternion pileTilt; int form; float formScale;
                (pos, size, pileTilt, form, formScale) = Shaped(look, c, slot, x, y, st, since, pos);
                // 21 Nov: with the reach of this frame's mesh at its size, so the wings clear the ground under them too.
                // A walker at the foot of raised ground stands back from it by its reach (EnemyPresence.OffSteps), so no arm or lean goes
                // into the step's side.
                if (look.Lift <= 1f && st != 2)
                {
                    var walkMesh = look.Meshes[st * Frames + frame] ?? look.VatMesh;
                    if (walkMesh != null) pos = EnemyPresence.OffSteps(pos, EnemyPresence.Reach(walkMesh.bounds, size).across);
                }
                // A body the pile tips (a climb's lean, a duck, a landing) is lifted by what of its drawn points is still under the ground.
                if (pileTilt != Quaternion.identity && look.Lift <= 1f && st != 2)
                {
                    var tipMesh = look.Meshes[st * Frames + frame] ?? look.VatMesh;
                    if (tipMesh != null) pos.y += EnemyPresence.UnderGround(tipMesh, Matrix4x4.TRS(pos, WorldKit.Facing(face) * pileTilt, size));
                }
                if (look.Lift > 1f && !UseUnits && st != 2)
                {
                    var poseMesh = look.Meshes[st * Frames + frame] ?? look.VatMesh;
                    var (below, across) = poseMesh != null ? EnemyPresence.Reach(poseMesh.bounds, size) : (0f, 0f);
                    pos.y += EnemyPresence.FlightLift(slot, pos, WorldKit.Facing(face), below, across); MostRockLift = EnemyPresence.MostRockLift; FramesInRock = EnemyPresence.FramesInRock;
                    // Then its drawn points against the ground under each, the measure lying bodies use: what is still under lifts it
                    // (22 Nov, the sinking scene: a bat's wing tip 0.5 m out, over a raised cell's edge, 15 cm into its top for a frame,
                    // its reach read from its box).
                    if (poseMesh != null) pos.y += EnemyPresence.UnderGround(poseMesh, Matrix4x4.TRS(pos, WorldKit.Facing(face) * pileTilt, size));
                }
                var m = Matrix4x4.TRS(pos, WorldKit.Facing(face) * pileTilt, size);   // the climb's lean is about the body's own axes
                bool asVat = vat && look.VatMesh != null;
                if (asVat) vatBatches[kind].Add(m, st * Frames + frame + form * 1000, bodyColour);
                // From his play height the eyes are too small (design, 16 Nov): a full moon or blood moon body also lays a soft glow on
                // the ground under it, pale blue or red, drawn with every other ground mark in the marks' own batch.
                if (form >= 2 && st != 2 && Marks != null) Marks.Now(form == 3 ? GroundMarks.Kind.BloodGlow : GroundMarks.Kind.MoonGlow, new Vector3(pos.x, pos.y - look.Lift, pos.z), 1.6f * look.Scale * formScale, form == 3 ? 0.95f : 0.85f);
                else batches[((kind * States + st) * Frames + frame) * Tints + tint].Add(m);
                SeenBehindCliff(anyCliff, eye, look, kind, slot, st, frame, pos, m, asVat);
                if (st != 2 && slot < drawnFrame.Length) { drawnAt[slot] = pos; drawnScale[slot] = look.Scale * formScale; drawnFrame[slot] = Time.frameCount; drawnKind[slot] = kind; drawnPlace[slot] = m; drawnPose[slot] = st * Frames + frame; }
                if (slot < drawnState.Length) { drawnState[slot] = st; drawnStateFrame[slot] = Time.frameCount; drawnHand[slot] = m.MultiplyPoint3x4(look.Hands[st * Frames + frame]); }
                drawn++;
                BodyMarks(look, kind, slot, st, frame, pos, m, face, t, fx, sunburnt, drawing);
            }
            ShowCorpses(cur, view, t, vat);
            DrawAll(drawn, vat);
        }

        // The batches the bodies are added to this frame, made once and emptied; true when enemies go in one call per kind (CrowdVat).
        bool PrepareBatches()
        {
            int need = Looks.Count * States * Frames * Tints;
            while (batches.Count < need)
            {
                int i = batches.Count;
                var look = Looks[i / (States * Frames * Tints)];
                int mesh = (i / Tints) % (States * Frames);
                batches.Add(new InstancedBatch(look.Meshes[mesh], look.Tinted(i % Tints), UseUnits || CrowdVat.EnemyShadows) { Subs = look.Subs });
            }
            if (PlainBodies && !plained)
            {
                plained = true;   // look checks only: every body's texture off, its tinted copies too
                foreach (var l in Looks) for (int k = 0; k < Tints; k++) { var m = l.Tinted(k); if (m != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null); }
            }
            foreach (var b in batches) b.Clear();
            foreach (var b in hiddenBatches) b?.Clear();
            seenBehind ??= WorldKit.SilhouetteFirst(UseUnits ? WorldKit.UnitSeen : WorldKit.EnemySeen);
            // Enemies one call per kind (CrowdVat): every pose of a kind in its texture, each body's pose and colour its own.
            bool vat = CrowdVat.On && !UseUnits && CrowdVat.Shader != null;
            if (vat)
            {
                while (vatBatches.Count < Looks.Count) { vatBatches.Add(new CrowdVatBatch()); vatHidden.Add(new CrowdVatBatch()); }
                foreach (var b in vatBatches) b.Clear();
                foreach (var b in vatHidden) b.Clear();
            }
            return vat;
        }

        // Which pose a body shows now: its state and frame, with the sim's swing, a rise, a held frame, and the baked archer's shoot, reload, aim and fire arrow draw.
        (int st, int frame, bool drawing) PoseOf(KindLook look, Movers c, int slot, float t, bool calmIdle)
        {
            int st = Mathf.Min(c.State[slot], States - 1);
            // The slot number shifts each mover's frame, so the crowd does not step in time.
            byte fxBits = UseUnits ? (byte)0 : c.Effects[slot];
            // Frozen (4) or stunned (8): the body stops on its frame; slowed (2): half speed.
            float fps = look.FramesPerSecond[st] * ((fxBits & 2) != 0 ? 0.5f : 1f) * (calmIdle && st == 0 ? 0.15f : 1f);   // jostled in place: a slow sway, not a walk
            // Frozen or stunned, or standing still by the sim (Standing, the sweep of 12 Nov: idle enemies walked on the spot): one still frame.
            bool still = (fxBits & 12) != 0 || (!UseUnits && c.Standing[slot]);
            int frame = still ? (slot * 3) % Frames : ((int)(t * fps) + slot * 3) % Frames;
            // 18 Nov (the shield husk's blows drawn with no attack pose): a swing the sim timed wins over a short hold (a shield's
            // bounce holds the frame 0.05 s, and each bounce restarted it mid swing).
            bool swinging = swingLen[slot] > 0f && t - swingAt[slot] >= 0f && t - swingAt[slot] < swingLen[slot] + 0.6f;
            if (t < holdUntil[slot] && !swinging) { if (heldFrame[slot] < 0) heldFrame[slot] = frame; frame = heldFrame[slot]; }
            else if (st != 2 && riseAt[slot] > 0f && t - riseAt[slot] < RiseSeconds)
            {
                st = 2; frame = Mathf.Clamp(Frames - 1 - (int)((t - riseAt[slot]) / RiseSeconds * Frames), 0, Frames - 1);
            }
            else if (st != 2 && (fxBits & 12) == 0 && swingLen[slot] > 0f)
            {
                float into = t - swingAt[slot], len = swingLen[slot];
                float after = (Frames - StrikeFrame) / Mathf.Max(1f, look.FramesPerSecond[1]);
                if (into >= 0f && into < len) { st = 1; frame = Mathf.Min(StrikeFrame, (int)(into / len * StrikeFrame)); }
                else if (into >= len && into < len + after) { st = 1; frame = Mathf.Min(Frames - 1, StrikeFrame + (int)((into - len) * look.FramesPerSecond[1])); }
                else swingLen[slot] = 0f;
            }
            // The baked archer (12 Nov): its shot plays shoot, then reload, then holds the aim while it fights; the fire
            // arrow is drawn and held for its seconds. All from the baked poses, so the whole crowd shows them.
            bool drawing = false;
            if (look.HasPoses && st != 2 && slot < shotAt.Length)
            {
                float sinceShot = t - shotAt[slot], sLen = look.Seconds[Shoot], rLen = look.Seconds[Reload];
                if (t < drawUntil[slot]) { st = FireDraw; frame = Mathf.Clamp((int)((t - drawFrom[slot]) / (drawUntil[slot] - drawFrom[slot]) * Frames), 0, Frames - 1); drawing = true; }
                else if (shotAt[slot] > 0f && sinceShot < sLen) { st = Shoot; frame = Mathf.Clamp((int)(sinceShot / sLen * Frames), 0, Frames - 1); }
                else if (shotAt[slot] > 0f && sinceShot < sLen + rLen) { st = Reload; frame = Mathf.Clamp((int)((sinceShot - sLen) / rLen * Frames), 0, Frames - 1); }
                else if (c.State[slot] == 1) { st = Aim; frame = ((int)(t * look.FramesPerSecond[Aim]) + slot * 3) % Frames; }
            }
            return (st, frame, drawing);
        }

        // Where and how big a body is drawn: heaped on a pile, flinching from a hit, and the sim's own size and form for the night.
        (Vector3 pos, Vector3 size, Quaternion pileTilt, int form, float formScale) Shaped(KindLook look, Movers c, int slot, float x, float y, int st, float since, Vector3 pos)
        {
            // 19 Nov (sim rules 51, the runner pile): heaped against a wall where a pile formed, climbing over each other.
            Quaternion pileTilt = Quaternion.identity;
            if (!UseUnits && PileShape != null && st != 2 && PileShape(slot, x, y, out var pileOff, out pileTilt)) pos += pileOff;
            var size = Vector3.one * look.Scale;
            if (since < FlinchSeconds && st != 2)
            {
                float k = 1f - since / FlinchSeconds;
                var away = new Vector3(x - hitFrom[slot].x, 0, y - hitFrom[slot].y);
                if (away.sqrMagnitude > 0.0001f) pos += away.normalized * 0.18f * k;
                size = new Vector3(look.Scale * (1f + 0.06f * k), look.Scale * (1f - 0.1f * k), look.Scale * (1f + 0.06f * k));
            }
            // 16 Nov, monster forms (sim 6e91c9a, Yassine: "everything baked so that we save in graphics"): the sim's draw scale for
            // this body (night, own soil, full and blood moons) scales the same matrix, and its form rides in the pose row
            // (row + form * 1000) to the crowd shader: blue eyes at night and under a full moon, red eyes and a red rim on a blood
            // moon. No renderer, light or particle per body: the same instanced call as before.
            int form = 0; float formScale = 1f;
            if (!UseUnits && slot < c.Form.Length) { form = c.Form[slot]; if (c.Size[slot] > 0f) formScale = c.Size[slot]; }
            if (!UseUnits && FormOverride != null && FormOverride(slot, x) is int forced) { form = forced; formScale = FormSizes[Mathf.Clamp(forced, 0, 3)]; }
            size *= formScale;
            return (pos, size, pileTilt, form, formScale);
        }

        // A body a cliff hides from the camera is drawn once more as a flat silhouette.
        void SeenBehindCliff(bool anyCliff, Vector3 eye, KindLook look, int kind, int slot, int st, int frame, Vector3 pos, Matrix4x4 m, bool asVat)
        {
            // The see-through outline only for a body a cliff really hides from the camera (11 Nov night: drawn for every
            // body, it painted red where runners overlap each other in plain view; pictures eighth-4, outline on and off).
            // Each body is tested every fourth frame, staggered by slot, and keeps its answer between (200 runners stay cheap).
            if (anyCliff && st != 2 && !NoSeen && slot < hiddenNow.Length)
            {
                if ((slot + Time.frameCount) % 4 == 0) hiddenNow[slot] = HiddenByTerrain(eye, pos, look.Height * look.Scale);
                if (hiddenNow[slot]) { if (asVat) vatHidden[kind].Add(m, st * Frames + frame, Color.white); else Hidden((kind * States + st) * Frames + frame, look).Add(m); }
            }
        }

        // The marks a body carries: the fire arrow's flame at its hand, its status and kind looks, a soldier's hand flame.
        void BodyMarks(KindLook look, int kind, int slot, int st, int frame, Vector3 pos, Matrix4x4 m, float face, float t, byte fx, bool sunburnt, bool drawing)
        {
            // The drawn fire arrow's flame at the baked hand (the live archer's flame is feel's, on the near set).
            if (drawing && Marks != null)
            {
                var handAt = m.MultiplyPoint3x4(look.Hands[st * Frames + frame]);
                Marks.Now(GroundMarks.Kind.Flame, handAt, 0.3f * (0.85f + 0.25f * Mathf.Sin(t * 14f + slot)), 0.95f);
            }
            if (Marks != null && !UseUnits) { StatusLooks(slot, fx, sunburnt, pos, look.Scale, t); KindLooks(kind, slot, pos, look.Scale, t); }
            // A soldier whose look says handFlame (the fire mage's staff tip): a small flickering flame by its right hand.
            if (Marks != null && UseUnits && st != 2 && KindNames != null && kind < KindNames.Count && LookTable.Unit(KindNames[kind])?.HandFlame == true)
            {
                float bodyH = 1.8f * look.Scale, flick = 0.8f + 0.3f * Mathf.Sin(t * 13f + slot);
                var tip = pos + WorldKit.Facing(face) * new Vector3(0.28f * bodyH, 0.72f * bodyH, 0.12f * bodyH);
                Marks.Now(GroundMarks.Kind.Flame, tip, 0.22f * flick, 0.95f);
            }
        }

        // The bodies on the ground: each plays its death, lies its time (until dawn on the battlefield), sinks and goes.
        void ShowCorpses(RenderSnapshot cur, Rect view, float t, bool vat)
        {
            bool prune = t >= pruneAt;
            if (prune) pruneAt = t + 0.25f;
            for (int i = corpses.Count - 1; i >= 0; i--)
            {
                var d = corpses[i];
                var look = Looks[d.Kind];
                float fps = Mathf.Max(1f, look.FramesPerSecond[2]);
                // An enemy's body lies the sim's corpse lifetime and only while the sim keeps it (a boss, a flyer or a
                // raised one leaves none; a raised body is gone). A unit's body lies 3 s after its death plays.
                float age = t - d.Born, playTime = Frames / fps, life = UseUnits ? playTime + 3f : Mathf.Min(2.9f, Mathf.Max(playTime + 0.5f, CorpseSeconds));   // 17 Nov: gone within 3 s
                float sink;
                if (Battlefield && !UseUnits)
                {
                    // Lies until dawn (a body the necromancer stood up is taken by Raised).
                    if (d.Dawn > 0f) { float f = (t - d.Dawn) / DawnSink; if (f >= 1f) { corpses.RemoveAt(i); continue; } sink = SinkDepth * f; }
                    else sink = 0f;
                }
                else
                {
                    if (age > life) { corpses.RemoveAt(i); continue; }
                    if (!UseUnits && prune && age > playTime + 0.5f && !cur.HasCorpseNear(d.Kind, d.X, d.Y)) { corpses.RemoveAt(i); continue; }
                    sink = life - age < SinkSeconds ? SinkDepth * (1f - (life - age) / SinkSeconds) : 0f;
                }
                if (!view.Contains(new Vector2(d.X, d.Y)) || (HideInFog && !FogRenderer.Revealed(cur, d.X, d.Y))) continue;
                int frame = Mathf.Min(Frames - 1, (int)(age * fps));
                // 19 Nov (design: bodies as flattened skeletons, not upright last frames): once its death has played, a battlefield body
                // settles flat over 0.4 s (its height squashed to a quarter), a heap of bones on the ground.
                float flat = Battlefield && !UseUnits ? Mathf.Clamp01((age - playTime) / 0.4f) : 0f;
                // 19 Nov (Yassine: bats died in the air): a flyer's body falls from its height to the ground under it (the rock top over a
                // ridge) in EnemyPresence's fall time, the same rule as the posed and creature flyers.
                var bodyAt = WorldKit.ToWorld(d.X, d.Y);
                float under = EnemyPresence.GroundUnder(bodyAt.x, bodyAt.z);
                bodyAt.y = under + look.Lift * (1f - EnemyPresence.FallK(age));
                if (look.Lift > 1f && age > EnemyPresence.FallSeconds + 0.1f && sink == 0f) EnemyPresence.Rested(bodyAt.y, bodyAt.x, bodyAt.z);
                var turn = WorldKit.Facing(d.Face);
                var bodySize = new Vector3(look.Scale, look.Scale * (1f - 0.75f * flat), look.Scale);
                var frameMesh = look.Meshes[2 * Frames + frame] ?? look.VatMesh;
                // 21 Nov: lifted by its lowest drawn point (EnemyPresence.UnderGround), the rule every lying body shares, measured while
                // its death plays, it falls and flattens, then kept (hundreds lie until dawn).
                if (!d.Laid)
                {
                    d.Raise = EnemyPresence.UnderGround(frameMesh, Matrix4x4.TRS(bodyAt, turn, bodySize));
                    d.Laid = age > Mathf.Max(playTime + 0.4f, EnemyPresence.FallSeconds);
                    corpses[i] = d;
                }
                bodyAt.y += d.Raise;
                var m = Matrix4x4.TRS(bodyAt + Vector3.down * sink, turn, bodySize);
                if (frameMesh != null) EnemyPresence.DeadBody(KindNames != null && d.Kind < KindNames.Count ? KindNames[d.Kind] : null, m, frameMesh, sink > 0f);
                if (vat && look.VatMesh != null) vatBatches[d.Kind].Add(m, 2 * Frames + frame, Color.white);
                else batches[((d.Kind * States + 2) * Frames + frame) * Tints].Add(m);
            }
        }

        // Every batch drawn: the bodies, then the silhouettes of the ones behind a cliff.
        void DrawAll(int drawn, bool vat)
        {
            Drawn = drawn;
            foreach (var b in batches) b.Draw();
            if (vat) for (int k = 0; k < Looks.Count; k++) if (vatBatches[k].Count > 0) vatBatches[k].Draw(Looks[k], VatMats(Looks[k]), CrowdVat.EnemyShadows);
            // Behind a cliff they stay seen (11 Nov): the living again as a flat blue (units) or red (enemies) silhouette,
            // drawn only where terrain is in front of them; the dying and the bodies are left out.
            // Drawn before the bodies (queue 2001, bodies at BodyQueue), so only terrain can light it: drawn after, it lit every
            // place a body hides its own parts (11 Nov night: runners' chests red under their skulls in plain view, as the hero's face was).
            seenBehind ??= WorldKit.SilhouetteFirst(UseUnits ? WorldKit.UnitSeen : WorldKit.EnemySeen);
            if (!queuesLogged && batches.Count > 0)
            {
                queuesLogged = true;
                var bq = Looks.Count > 0 && Looks[0].Material != null ? Looks[0].Material.renderQueue : -1;
                Debug.Log($"crowd {(UseUnits ? "units" : "enemies")}: body queue {bq} (tinted {Looks[0].Tinted(1)?.renderQueue}), outline queue {seenBehind.renderQueue}, outline {(NoSeen ? "off" : "on")}");
            }
            foreach (var b in hiddenBatches) b?.Draw();
            if (vat)
            {
                seenMats ??= new[] { seenBehind };
                for (int k = 0; k < Looks.Count; k++) if (vatHidden[k].Count > 0) vatHidden[k].Draw(Looks[k], seenMats, false);
            }
        }

        readonly List<CrowdVatBatch> vatBatches = new List<CrowdVatBatch>(), vatHidden = new List<CrowdVatBatch>();
        Material[] seenMats;

        // A kind's crowd materials, made once from its own (again if feel gives it another, the portals' look).
        static Material[] VatMats(KindLook look)
        {
            if (look.VatMats != null && look.VatFor == look.Material) return look.VatMats;
            int parts = look.VatMesh.subMeshCount;
            var mats = new Material[parts];
            for (int sub = 0; sub < parts; sub++)
            {
                var src = sub == 0 ? look.Material : look.Subs != null && sub - 1 < look.Subs.Length ? look.Subs[sub - 1] : null;
                mats[sub] = CrowdVat.From(src, sub == 0);
                if (PlainBodies && mats[sub] != null) mats[sub].SetTexture("_BaseMap", null);
            }
            look.VatMats = mats; look.VatFor = look.Material;
            return mats;
        }

        readonly List<InstancedBatch> hiddenBatches = new List<InstancedBatch>();
        readonly bool[] hiddenNow = new bool[8192];
        InstancedBatch Hidden(int index, KindLook look)
        {
            while (hiddenBatches.Count <= index) hiddenBatches.Add(null);
            return hiddenBatches[index] ??= new InstancedBatch(look.Meshes[index % (States * Frames)], seenBehind, false);
        }

        // Whether the ground (a plateau or a cliff) stands between the camera and this body's feet or head: a walk along the
        // line from the body toward the eye, 1 m at a time over the first 40 m, against the drawn ground height.
        // The head is the kind's measured height (the one body box, sweep 12 Nov), not a 1.6 m guess: a golem's head stood
        // over a cliff edge while its guessed head was hidden, and it lost its silhouette.
        static bool HiddenByTerrain(Vector3 eye, Vector3 feet, float tall)
        {
            var head = feet + Vector3.up * tall;
            return Blocked(eye, feet + Vector3.up * 0.3f) || Blocked(eye, head);
        }

        static bool Blocked(Vector3 eye, Vector3 from)
        {
            var d = eye - from;
            float len = d.magnitude;
            if (len < 0.01f) return false;
            d /= len;
            float most = Mathf.Min(len, 40f);
            for (float t = 1f; t < most; t += 1f)
            {
                var q = from + d * t;
                if (Ground.At(q.x, q.z) > q.y) return true;
            }
            return false;
        }
        Material seenBehind;
        // Look checks only (noseen=1): no see-through outline, to tell it apart from any other red on a body.
        public static bool NoSeen;
        // Look checks only (plainbody=1): bodies without their texture, plain white, to tell a texture's colour from an effect.
        public static bool PlainBodies;
        bool plained;
        bool queuesLogged;
    }

    // Shots: each one flies on an arc from where it left to where it is headed (the height from how
    // far along it is), turned along the arc. Flame, frost, fire arrows, pots and rocks leave a short
    // trail of shrinking balls; the brightest few carry a point light.
    public sealed class ProjectileRenderer : MonoBehaviour
    {
        // Look checks only (-noshotlight): no point light on the shots, to see a tower's own fire without the glow.
        public static bool LightsOff;
        public sealed class Look
        {
            public Mesh Mesh; public Material Material; public Vector3 Scale = Vector3.one; public Quaternion Turn = Quaternion.identity; public float Speed = 18f;
            // The arc's top as a part of the throw's length (the sim's rock: a quarter, 8 Nov night); 0: Arc in metres.
            public float ArcOfThrow;
            public float Arc = 2.5f;            // metres above the straight line at the middle of the flight
            public Material Trail;              // null: no trail
            public Color Light;                 // alpha 0: no light
            public float Fireball;              // >0: a camera-facing fire picture this wide with a tail (VFX brief 2a)
            public bool Hidden;                 // the mesh is not drawn (the flame cone draws itself)
            public float Spin;                  // 18 Nov (feel's rock): whole turns over its flight, tumbling about a sideways axis
        }
        public GroundMarks Marks;
        public readonly List<Look> Looks = new List<Look>();
        // 17 Nov (Yassine's ballista: "a big arrow (made of wood) that pierce"): the look the bolt is drawn with (-1 none), set by the world.
        public int BoltLook = -1;
        // A piercing bolt after its first target: on through the bodies it pierced (sim's Pierced, in order) at BoltSpeed, to its rest
        // point (BoltRest); a flyer last, it falls to the ground first; then it stands stuck at 40 degrees, its tip 0.3 m in, quivers,
        // stays 1 s and sinks 0.3 m over 0.4 s.
        const float BoltSpeed = 30f, BoltFall = 0.3f, BoltQuiver = 0.25f, BoltStay = 1f, BoltSink = 0.4f, BoltTilt = 40f, BoltBury = 0.3f;
        sealed class BoltRun { public List<Vector3> path = new List<Vector3>(); public Vector3 rest; public bool air; public float start; public float flyTime; }
        readonly Dictionary<int, List<Vector3>> pierceChain = new Dictionary<int, List<Vector3>>();
        readonly List<BoltRun> boltRuns = new List<BoltRun>();
        void OnPierced(int enemy, int place, int shooter, Vector3 at)
        {
            if (place == 0 || !pierceChain.TryGetValue(shooter, out var chain)) pierceChain[shooter] = chain = new List<Vector3>();
            chain.Add(at);
        }
        void OnBoltRest(int shooter, Vector3 at, bool air)
        {
            if (!pierceChain.TryGetValue(shooter, out var chain) || chain.Count == 0 || boltRuns.Count >= 16) { pierceChain.Remove(shooter); return; }
            var run = new BoltRun { air = air, start = Time.time };
            run.path.AddRange(chain);
            var last = chain[chain.Count - 1];
            run.rest = air ? new Vector3(at.x, last.y, at.z) : at;   // in the air it carries on level, then falls
            run.path.Add(run.rest);
            float len = 0f; for (int i = 1; i < run.path.Count; i++) len += Vector3.Distance(run.path[i - 1], run.path[i]);
            run.flyTime = Mathf.Max(0.06f, len / BoltSpeed);
            boltRuns.Add(run);
            pierceChain.Remove(shooter);
        }
        void OnEnable() { FeelHooks.Pierced += OnPierced; FeelHooks.BoltRest += OnBoltRest; }
        void OnDisable() { FeelHooks.Pierced -= OnPierced; FeelHooks.BoltRest -= OnBoltRest; }
        public int BoltsStuck;   // for the scenes: bolts that reached the ground

        void DrawBolts()
        {
            if (BoltLook < 0 || BoltLook >= Looks.Count) { boltRuns.Clear(); return; }
            var look = Looks[BoltLook];
            for (int r = boltRuns.Count - 1; r >= 0; r--)
            {
                var run = boltRuns[r];
                float t = Time.time - run.start;
                var dirFlat = run.path[run.path.Count - 1] - run.path[0]; dirFlat.y = 0f;
                if (dirFlat.sqrMagnitude < 1e-4f) dirFlat = Vector3.forward;
                dirFlat.Normalize();
                Vector3 pos; Quaternion rot;
                if (t < run.flyTime)
                {
                    // Along the chain, at a steady pace through every body.
                    float want = t / run.flyTime, total = 0f;
                    for (int i = 1; i < run.path.Count; i++) total += Vector3.Distance(run.path[i - 1], run.path[i]);
                    float go = want * total; pos = run.path[0]; var seg = dirFlat;
                    for (int i = 1; i < run.path.Count; i++)
                    {
                        float d = Vector3.Distance(run.path[i - 1], run.path[i]);
                        if (go <= d || i == run.path.Count - 1) { seg = (run.path[i] - run.path[i - 1]).sqrMagnitude > 1e-4f ? (run.path[i] - run.path[i - 1]).normalized : dirFlat; pos = run.path[i - 1] + seg * Mathf.Min(go, d); break; }
                        go -= d;
                    }
                    rot = Quaternion.LookRotation(seg) * look.Turn;
                }
                else
                {
                    float after = t - run.flyTime;
                    var ground = new Vector3(run.rest.x, WorldKit.ToWorld(run.rest.x, run.rest.z).y, run.rest.z);
                    float fall = run.air ? BoltFall : 0f;
                    var down = Quaternion.AngleAxis(BoltTilt, Vector3.Cross(Vector3.up, dirFlat)) * dirFlat;   // nose 40 degrees down
                    if (after < fall)
                    {
                        float k = after / fall;
                        pos = Vector3.Lerp(run.rest, ground, k * k);
                        rot = Quaternion.LookRotation(Vector3.Slerp(dirFlat, down, k)) * look.Turn;
                    }
                    else
                    {
                        float stuck = after - fall;
                        if (stuck > BoltQuiver + BoltStay + BoltSink) { boltRuns.RemoveAt(r); continue; }
                        if (stuck - Time.deltaTime <= 0f) BoltsStuck++;
                        float quiver = stuck < BoltQuiver ? Mathf.Sin(stuck * 70f) * 6f * (1f - stuck / BoltQuiver) : 0f;
                        float sink = stuck > BoltQuiver + BoltStay ? (stuck - BoltQuiver - BoltStay) / BoltSink * 0.3f : 0f;
                        var axis = Quaternion.AngleAxis(quiver, Vector3.Cross(Vector3.up, dirFlat)) * down;
                        pos = ground + down * BoltBury + Vector3.down * sink;   // the tip (the model's origin) 0.3 m into the ground along the shaft
                        rot = Quaternion.LookRotation(axis) * look.Turn;
                    }
                }
                Graphics.DrawMesh(look.Mesh, Matrix4x4.TRS(pos, rot, look.Scale), look.Material, 0);
            }
        }
        public float Height = 1.6f;
        // Each shot where it is drawn this frame (the shooter's id, where it left in the sim, the drawn point, how far along 0 to 1),
        // for the headless parade check: it starts at the weapon and ends in the target (12 Nov). Null in play.
        public static System.Action<int, Vector2, Vector3, float> Drawn;
        // Where a shot from the shooter standing at (x, y) left its muzzle (the tower's firing loop), or
        // false: the drawn shot starts there and blends into the sim's path over its first BlendMetres.
        public delegate bool MuzzleFn(float x, float y, out Vector3 muzzle);
        public MuzzleFn Muzzle;
        // Where a shot from this shooter (its sim id: the hero, a unit, an enemy) leaves its weapon, or false (12 Nov: shots from bodies
        // started at a fixed 1.6 m over the shooter's feet and climbed the line to the target's ground, 2 m over the hero's head a fifth
        // of the way up a cliff). Tried before Muzzle; the shot blends from it into the sim's path over BlendMetres, as from a tower.
        public delegate bool ShooterMuzzleFn(int source, out Vector3 muzzle);
        public ShooterMuzzleFn ShooterMuzzle;
        // A shot's first drawn frame: its shooter, whether a weapon point was found, that point, the drawn point, the metres flown.
        // For the parade check (null in play).
        public static System.Action<int, bool, Vector3, Vector3, float> Launched;
        readonly HashSet<(int, Vector2)> launched = new HashSet<(int, Vector2)>();
        // Each shot's flown metres when first drawn, by shooter and start; forgotten once it is gone.
        readonly Dictionary<(int, Vector2), float> firstDone = new Dictionary<(int, Vector2), float>();
        readonly HashSet<(int, Vector2)> seenShots = new HashSet<(int, Vector2)>();
        readonly List<(int, Vector2)> goneShots = new List<(int, Vector2)>();
        const float BlendMetres = 3f;
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        readonly Dictionary<Material, InstancedBatch> trails = new Dictionary<Material, InstancedBatch>();
        Light[] lights;
        const int Lights = 6, TrailBalls = 4;

        public void Show(RenderSnapshot cur, float alpha, Rect view)
        {
            DrawBolts();
            while (batches.Count < Looks.Count) { var l = Looks[batches.Count]; batches.Add(new InstancedBatch(l.Mesh, l.Material, false)); }
            if (lights == null)
            {
                lights = new Light[Lights];
                for (int i = 0; i < Lights; i++) { var go = new GameObject("shot light"); go.transform.SetParent(transform, false); lights[i] = go.AddComponent<Light>(); lights[i].type = LightType.Point; lights[i].range = 5f; lights[i].intensity = 2.2f; lights[i].enabled = false; }
            }
            foreach (var b in batches) b.Clear();
            foreach (var t in trails.Values) t.Clear();
            int lit = 0;
            seenShots.Clear();
            for (int i = 0; i < cur.ProjectileCount; i++)
            {
                int k = cur.ProjKind[i];
                if (k < 0 || k >= Looks.Count) continue;
                var look = Looks[k];
                // Ahead between ticks at the shot's own speed from the sim (not a guess per kind).
                float ahead = cur.ProjSpeed[i] * alpha * 0.05f;
                float x = cur.ProjX[i] + cur.ProjDirX[i] * ahead, y = cur.ProjY[i] + cur.ProjDirY[i] * ahead;
                // Its flown metres when it first appeared in the sim, kept even while off screen, so a shot that comes into view
                // later never snaps back to its shooter.
                var key = (cur.ProjSource[i], new Vector2(cur.ProjStartX[i], cur.ProjStartY[i]));
                float flown = Vector2.Distance(key.Item2, new Vector2(x, y));
                if (!firstDone.TryGetValue(key, out float from)) firstDone[key] = from = flown;
                seenShots.Add(key);
                if (!view.Contains(new Vector2(x, y))) continue;
                // A shot over the fog would give the hidden fight away: drawn, and lit, only where seen.
                if (!FogRenderer.Revealed(cur, x, y)) continue;
                // How far along: the distance flown over the whole distance, start to target.
                float sx = cur.ProjStartX[i], sy = cur.ProjStartY[i];
                float done = Vector2.Distance(new Vector2(sx, sy), new Vector2(x, y));
                float total = done + Vector2.Distance(new Vector2(x, y), new Vector2(cur.ProjTargetX[i], cur.ProjTargetY[i]));
                float t = total > 0.01f ? Mathf.Clamp01(done / total) : 1f;
                float arc = look.ArcOfThrow > 0f ? total * look.ArcOfThrow : look.Arc * Mathf.Min(1f, total / 12f);   // short shots arc less
                float h = Height + arc * 4f * t * (1f - t);
                // Turned along the arc: the climb or fall per metre, from the curve's slope.
                var dir = new Vector3(cur.ProjDirX[i], 0, cur.ProjDirY[i]);
                float slope = total > 0.01f ? arc * 4f * (1f - 2f * t) / total : 0f;
                var along = dir.sqrMagnitude > 0.0001f ? (dir + Vector3.up * slope).normalized : Vector3.forward;
                // The line runs from the ground under the shooter to the ground under the target, not the ground under the shot
                // (Yassine, 11 Nov: from high ground "the arrow goes from like if he was at level 0": over the cliff foot it
                // dropped to the floor's height at once).
                float g0 = Ground.At(sx, sy), g1 = Ground.At(cur.ProjTargetX[i], cur.ProjTargetY[i]);
                var pos = new Vector3(x, Mathf.Lerp(g0, g1, t) + h, y);
                if (total > 0.01f && dir.sqrMagnitude > 0.0001f) along = (dir.normalized * total + Vector3.up * (g1 - g0 + arc * 4f * (1f - 2f * t))).normalized;
                Vector3 muzzle = default; bool hasMuzzle = false;
                // The blend counts from where the shot was first seen (sixth parade run: a crossbow bolt is already 1.3 m out at its
                // first tick, so it appeared 2.6 m off the tip): the first frame it is drawn sits on the weapon, then it eases onto
                // the sim's path over BlendMetres.
                float since = done - from;
                if (since < BlendMetres)
                {
                    hasMuzzle = (ShooterMuzzle != null && cur.ProjSource[i] != 0 && ShooterMuzzle(cur.ProjSource[i], out muzzle)) || (Muzzle != null && Muzzle(sx, sy, out muzzle));
                    if (hasMuzzle)
                    {
                        float w = 1f - since / BlendMetres;
                        pos = Vector3.Lerp(pos, muzzle, w * w * (3f - 2f * w));
                    }
                }
                // 25 Nov (red scene "shots", 18 of 19 hero shots had "no weapon point found", on the last good build too): the weapon
                // point is only asked while the shot is inside BlendMetres of where it was first seen. A shot first DRAWN later than that
                // (it was fired while off screen or under fog, then flew into view) is past the blend, so it never had a point to find
                // and nothing jumps on screen. The report skips it; a shot that is blended and finds no point still reports as red.
                if (Launched != null && launched.Add((cur.ProjSource[i], new Vector2(sx, sy))) && since < BlendMetres) Launched(cur.ProjSource[i], hasMuzzle, muzzle, pos, done);
                Drawn?.Invoke(cur.ProjSource[i], new Vector2(sx, sy), pos, t);
                if (!look.Hidden) batches[k].Add(Matrix4x4.TRS(pos, Quaternion.LookRotation(along) * look.Turn * (look.Spin != 0f ? Quaternion.Euler(t * look.Spin * 360f + i * 47f, i * 31f, 0f) : Quaternion.identity), look.Scale));
                if (look.Fireball > 0f && Marks != null)
                {
                    // White-yellow ball, a tail of six of the same picture behind it, smaller and fainter,
                    // and now and then a puff of smoke peeling off and rising.
                    float fb = look.Fireball;
                    Marks.Now(GroundMarks.Kind.Fireball, pos - Vector3.up * fb * 0.5f, fb);
                    for (int b = 1; b <= 6; b++)
                    {
                        float k2 = 1f - b / 7f;
                        Marks.Now(GroundMarks.Kind.FireTail, pos - along * (fb * 0.45f * b) - Vector3.up * fb * 0.5f * k2, fb * (0.25f + 0.7f * k2), k2);
                    }
                    if (Random.value < Time.deltaTime * 2.5f) Marks.Spawn(GroundMarks.Kind.Smoke, pos - along * fb * 2f, fb * 0.5f, fb * 1.1f, 1f, 1f, 0.6f, Vector3.up * 0.3f, 0.8f);
                }
                if (!look.Hidden && look.Trail != null)
                {
                    if (!trails.TryGetValue(look.Trail, out var tb)) trails[look.Trail] = tb = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Sphere), look.Trail, false);
                    for (int b = 1; b <= TrailBalls; b++)
                        tb.Add(Matrix4x4.TRS(pos - along * (0.35f * b), Quaternion.identity, Vector3.one * (0.26f - 0.05f * b)));
                }
                if (look.Light.a > 0f && lit < Lights && !LightsOff)
                {
                    lights[lit].enabled = true;
                    lights[lit].color = look.Light;
                    lights[lit].transform.position = pos;
                    lit++;
                }
            }
            for (int i = lit; i < Lights; i++) lights[i].enabled = false;
            goneShots.Clear();
            foreach (var key in firstDone.Keys) if (!seenShots.Contains(key)) goneShots.Add(key);
            foreach (var key in goneShots) { firstDone.Remove(key); launched.Remove(key); }
            foreach (var b in batches) b.Draw();
            foreach (var t in trails.Values) t.Draw();
        }
    }
}
