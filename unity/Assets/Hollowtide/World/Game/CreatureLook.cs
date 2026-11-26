using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The second wave's five creatures (Art/Models/creatures, README there): carrion_kite, mire_eel, drowned,
    // bone_archer, shield_husk. One live model each, like the bosses, since they are built from parts with no
    // rig. This class owns the anchor only: one GameObject per live creature, put every frame where the sim
    // says (on the ground, on the water's surface for a swimmer in water (the sim's InWater), FlyHeight up for a flyer), turned to its facing, hidden in the
    // fog, its toon material tinted for a hit or a freeze. Every part inside the anchor (flying height, wing
    // flaps, walks, the archer's draw, the eel's wave) is feel's Feel/CreatureMotion, which reads
    // FeelHooks.Creatures after this has run. A dead one keeps its anchor DeathSeconds with the state Dying,
    // so feel can play its fall, then goes.
    public sealed class CreatureLook : MonoBehaviour
    {
        // 19 Nov night: the shield husk is feel's bone giant now, drawn from its pose table (WorldGame.Giant), not here.
        public static string[] Names => LookTable.Kinds("creature");   // the look table's "by": "creature" rows (World/Looks.json)
        public const byte Dying = 255;   // the State a dead creature's row carries while its anchor lingers
        const float DeathSeconds = 2f, FlashSeconds = 0.06f, FlashEvery = 0.4f, WaterTop = 0.02f;
        static readonly Color Frozen = new Color(0.55f, 0.85f, 1.6f, 1f), Flash = new Color(1.5f, 1.5f, 1.5f, 1f);

        public sealed class Creature
        {
            public int Id, Slot, Kind, Generation;
            public string Name;
            public Transform Anchor;
            public byte State, Effects; public bool Jolt;   // Jolt: its lightning stun is the short one (no soot after)
            public bool InWater, Flies; public float RockLift, FallFrom = float.NaN;
            public int Target, Carry = -1;   // what it attacks now (0 none), the item it carries off (-1 none)
            public float HitAt = -9f, DiedAt = -1f;
            // Raised from a corpse (feel, 10 Nov: the necromancer): when it stood up, -1 for one that came out of a
            // rift. Feel plays the death clip backwards over RiseSeconds from then.
            public float RaisedAt = -1f, Sunk, Raise;   // Raise: the lift of a lying body off its lowest drawn point (EnemyPresence.UnderGround)
            // 17 Nov (Yassine: "when the shield ones die, they stay still where they die like they are still here"): its standing height
            // when it died and its turn then; a body still standing tall after its death clip had time to play is tipped over here.
            public float AliveHeight = -1f, Tip;
            public Quaternion DeathTurn;
            // The shield husk's shield burnt away (sim e06fbbb, Enemies.ShieldGone): feel draws it without from then on.
            public bool ShieldGone;
            public Renderer[] Renderers;
            // A skinned kind (Skinned below): its legacy Animation, which feel's SkinnedMotion plays by hand. Null for a parts model.
            public Animation Anim;
            // The tinted parts' own materials, and which colour they wear now (0 own, 1 hit flash, 2 frozen or slowed).
            public Material[][] Base;
            public int TintNow;
        }

        // The parts drawn in batches (14 Nov, batching: at night about 280 of these creatures stood in view, 12 parts each, every part
        // its own draw call three times over). Their materials are looked at every frame, since the hit flash lasts 0.06 s.
        readonly RendererBatcher batcher = new RendererBatcher(1);
        public void DrawBatched() { batcher.Shadows = CrowdVat.EnemyShadows; batcher.Draw(); }

        // On the default human skeleton (design, 11 Nov evening): content builds them skinned with legacy clips, feel
        // drives the clips by hand. This class only finds the Animation and turns its autoplay off; it plays nothing.
        public static string[] Skinned => LookTable.KindsWith("skinned");   // the look table's rows with a "skinned" block
        // Their bodies (design and content, 11 Nov evening): the pack's skeletons retextured, not content's glbs. The archer on
        // Skeleton_Rogue (sky-blue hood), the necromancer on Skeleton_Mage (violet robe) at boss size with the pack's staff.
        // The eyes are the pack's separate Glow material, drawn glow blue.
        public static (string model, string tex, float size) SkinnedSource(string file)
        {
            var sk = LookTable.Row(file)?["skinned"];
            return sk == null ? (null, null, 1f) : ((string)sk["model"], (string)sk["texture"], LookTable.F(sk, "size", 1f) * LookTable.SizeShare(file));
        }
        static readonly Color EyeGlow = new Color(0.44f, 0.85f, 1f);   // 6fd8ff

        // The model a kind is drawn from: the pack skeleton for a skinned kind, else content's glb.
        public static GameObject PortraitSource(string kind) => Source(kind);   // the encyclopedia portrait (Portraits)
        static GameObject Source(string file)
        {
            var sk = SkinnedSource(file);
            return sk.model != null ? Resources.Load<GameObject>(sk.model) : ArtTable.Model(file);
        }

        static readonly Dictionary<string, Material> skinnedBody = new Dictionary<string, Material>();
        static Material eyes, staffMat;

        // A skinned kind's materials (its texture, the glow eyes), its size, and the necromancer's staff in its right hand.
        public static void DressSkinned(GameObject go, string file)
        {
            var sk = SkinnedSource(file);
            if (!skinnedBody.TryGetValue(file, out var body))
                skinnedBody[file] = body = WorldKit.BodySnow(WorldKit.Toon(Color.white, Repainted(Resources.Load<Texture2D>(sk.tex), file), 3f));
            eyes ??= WorldKit.NoSnow(WorldKit.Toon(EyeGlow, null, 0f, EyeGlow * 1.3f));
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) { var m = r.sharedMaterials[i]; mats[i] = m != null && m.name.Contains("Glow") ? eyes : body; }
                r.sharedMaterials = mats;
            }
            go.transform.localScale *= sk.size;
            // What it holds, named in its look row ("held": a model, the hand slot it sits in, its texture): the necromancer's staff.
            var holds = LookTable.Row(file)?["skinned"]?["held"];
            if (holds == null) return;
            string slot = (string)holds["slot"];
            Transform hand = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == slot) { hand = t; break; }
            var staff = Resources.Load<GameObject>((string)holds["model"]);
            if (hand == null || staff == null) { Debug.LogWarning(file + ": nothing held (the hand slot " + slot + " or the model " + (string)holds["model"] + " is missing)"); return; }
            var held = Object.Instantiate(staff, hand, false);
            held.name = "staff";
            staffMat ??= WorldKit.NoSnow(WorldKit.Toon(Color.white, Resources.Load<Texture2D>((string)holds["texture"]), 3f));
            foreach (var r in held.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = staffMat;
                r.sharedMaterials = mats;
            }
        }
        static readonly HashSet<string> saidNoAnim = new HashSet<string>();

        // 23 Nov, two archers (Yassine: the red one is "exact same with a repaint of the blue side of the other one"): a skinned kind's
        // look row may say "repaint": {"hues": [from, to], "to": hue}, degrees on the colour wheel. Its picture is copied once and every
        // coloured pixel whose hue lies in that span takes the new hue, its lightness and strength kept, so the gradients stay. Two kinds
        // then share one model and one picture file and differ only by this word in their rows.
        public static Texture2D Repainted(Texture2D src, string kind)
        {
            if (src == null || !LookTable.Repaint(kind, out float fromDeg, out float tillDeg, out float toDeg)) return src;
            float lo = fromDeg / 360f, hi = tillDeg / 360f, to = Mathf.Repeat(toDeg / 360f, 1f);
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var was = RenderTexture.active; RenderTexture.active = rt;
            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, false) { name = src.name + "-repainted", filterMode = src.filterMode, wrapMode = src.wrapMode };
            copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            var px = copy.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out float h, out float s, out float v);
                if (s < 0.15f || h < lo || h > hi) continue;
                var c = (Color32)Color.HSVToRGB(to, s, v); c.a = px[i].a; px[i] = c;
            }
            copy.SetPixels32(px); copy.Apply(false, true);
            return copy;
        }

        // Bodies stay (feel, 10 Nov): a dead creature lies on its last death frame CorpseSeconds after it died (the
        // sim's corpse lifetime once it keeps corpses), sinking SinkDepth into the ground over the last SinkSeconds.
        // 17 Nov (Yassine: the dead "should be removed like others"): a body no longer lies the sim's 60 s corpse time; it goes 2.6 s
        // after it died, like the crowd's, whatever the sim keeps for the necromancer (that one stands up from the sim's corpse anyway).
        public static float CorpseSeconds = 2.6f;
        public const float SinkSeconds = 1.2f, SinkDepth = 0.8f, RiseSeconds = 0.7f;
        // The fallback fall: a body still above StandShare of its living height TipAfter seconds into its death (a skinned kind with
        // no death clip in its file, or a parts model feel does not lay down) is tipped forward 85 degrees over TipSeconds, from the feet.
        const float TipAfter = 0.7f, TipSeconds = 0.45f, StandShare = 0.6f;
        public int TippedBodies { get; private set; }   // for the parade's check
        public int DyingCount => dying.Count;
        static float HeightOf(Creature b)
        {
            if (b.Renderers == null || b.Anchor == null) return 0f;
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var r in b.Renderers) { if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue; var bb = r.bounds; top = Mathf.Max(top, bb.max.y); bottom = Mathf.Min(bottom, bb.min.y); }
            return top > bottom ? top - Mathf.Min(bottom, b.Anchor.position.y) : 0f;
        }
        readonly Dictionary<int, float> raisedAt = new Dictionary<int, float>();

        // An enemy came up from a corpse (FeelHooks.EnemyRaised): the nearest body within 2 m of where it stands goes
        // (it is the one that stood up), and the new creature is marked raised now.
        public void Raised(int slot, Vector3 at)
        {
            Creature best = null; float bd = 4f;
            foreach (var d in dying) { if (d.Anchor == null) continue; float dd = (d.Anchor.position - at).sqrMagnitude; if (dd < bd) { bd = dd; best = d; } }
            if (best != null) { Object.Destroy(best.Anchor.gameObject); dying.Remove(best); }
            if (bySlot.TryGetValue(slot, out var b)) b.RaisedAt = Time.time; else raisedAt[slot] = Time.time;
        }

        public IReadOnlyList<string> KindNames;
        // Per enemy kind: flies (the sim's EnemyFlying). A flyer's anchor is FlyHeight up until feel takes the
        // height over (feel sets FlyHeight to 0 and lifts the parts itself).
        public IReadOnlyList<bool> Flying;
        public static float FlyHeight = 3.6f;
        // The flight height as drawn (feel lifts the parts 3.6 m when it sets FlyHeight to 0), and the room kept over a rock.
        public const float FlownHeight = 3.6f, RockClearance = 1.2f;
        public static float MostLift;   // the highest rock lift given this run, for barshots
        readonly Dictionary<int, string> files = new Dictionary<int, string>();
        readonly Dictionary<int, Creature> bySlot = new Dictionary<int, Creature>();
        readonly List<Creature> dying = new List<Creature>();
        readonly List<int> gone = new List<int>();
        // This frame's creatures, live and dying, for feel (FeelHooks.Creatures).
        public readonly List<Creature> All = new List<Creature>();
        static Material skin, glow;
        // A ..._glow part's colour and emission per creature kind; a kind not listed keeps the blue (glow).
        // From the look table: a creature row's "glow": [colour, light] (red, green, blue, twice): the golem's dull amber.
        static bool GlowOf(string file, out (Color color, Color emission) g)
        {
            g = default;
            var row = LookTable.Row(file);
            if (row == null || row["glowColour"] == null) return false;
            g = (LookTable.Colour(row["glowColour"], Color.white), LookTable.Colour(row["glowLight"], Color.white));
            return true;
        }
        static readonly Dictionary<string, Material> glowByKind = new Dictionary<string, Material>();

        // The kinds the crowd must leave alone: those with a model here.
        public HashSet<int> Kinds()
        {
            files.Clear();
            var set = new HashSet<int>();
            if (KindNames == null) return set;
            for (int k = 0; k < KindNames.Count; k++)
                if (System.Array.IndexOf(Names, KindNames[k]) >= 0 && Source(KindNames[k]) != null) { files[k] = KindNames[k]; set.Add(k); }
            return set;
        }

        public bool Owns(int kind) => files.ContainsKey(kind);

        // The skinned crowd (12 Nov): these kinds are baked into the instanced crowd; only the NearPerKind nearest to the camera
        // of each stay live skinned bodies here (feel's full motion on them), taken from a pool made at start and given back
        // when they leave the near set or die (no Instantiate or Destroy during a wave). The crowd skips exactly these slots.
        public const int NearPerKind = 6;
        public static bool Baked(string file) => LookTable.Row(file)?["baked"] != null;   // the look table's rows with a "baked" block
        public HashSet<int> BakedKinds()
        {
            var set = new HashSet<int>();
            foreach (var kv in files) if (Baked(kv.Value)) set.Add(kv.Key);
            return set;
        }
        readonly HashSet<int> near = new HashSet<int>();
        public bool IsNear(int slot) => near.Contains(slot);
        readonly Dictionary<string, Stack<Creature>> pool = new Dictionary<string, Stack<Creature>>();
        readonly List<(float d, int slot)> nearby = new List<(float, int)>();
        bool pooled;

        void PickNear(RenderSnapshot cur)
        {
            near.Clear();
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            var c = cur.Enemies;
            foreach (var kv in files)
            {
                if (!Baked(kv.Value)) continue;
                nearby.Clear();
                for (int s = 0; s < c.High; s++)
                {
                    if (!c.Alive[s] || c.Kind[s] != kv.Key) continue;
                    float dx = c.X[s] - eye.x, dz = c.Y[s] - eye.z;
                    nearby.Add((dx * dx + dz * dz, s));
                }
                nearby.Sort((a, b) => a.d.CompareTo(b.d));
                for (int i = 0; i < nearby.Count && i < NearPerKind; i++) near.Add(nearby[i].slot);
            }
        }

        // A live body back to its pool: hidden, out of the slot table, ready for the next near one.
        void Release(Creature b)
        {
            if (b.Anchor != null) b.Anchor.gameObject.SetActive(false);
            if (!pool.TryGetValue(b.Name, out var stack)) pool[b.Name] = stack = new Stack<Creature>();
            stack.Push(b);
        }

        Creature Take(int slot, int kind, int generation, string file)
        {
            if (!pool.TryGetValue(file, out var stack) || stack.Count == 0) return Make(slot, kind, generation, file);
            var b = stack.Pop();
            b.Id = SimIds.Enemy(slot, generation); b.Slot = slot; b.Kind = kind; b.Generation = generation;
            b.DiedAt = -1f; b.HitAt = -9f; b.RaisedAt = -1f; b.Sunk = 0f; b.State = 0; b.Effects = 0;
            if (b.Anchor != null) { b.Anchor.name = file + " " + b.Id; b.Anchor.gameObject.SetActive(true); }
            return b;
        }

        // The click pick (BodyPicks, 11 Nov): a living creature's box from its switched-on renderers, so a flyer up high
        // or a golem's chest picks it; null for a dying one or one hidden in the fog.
        System.Func<int, Bounds?> picks;
        // A live one's drawn parts for the sinking check (EnemyPresence.EnemyParts).
        System.Func<int, List<(Mesh mesh, Matrix4x4 place)>, bool> parts;
        bool Parts(int slot, List<(Mesh mesh, Matrix4x4 place)> into) =>
            EnemyPresence.LiveParts(bySlot.TryGetValue(slot, out var b) && b.DiedAt < 0f ? b.Anchor : null, into);
        Bounds? Body(int slot)
        {
            if (!bySlot.TryGetValue(slot, out var b) || b.DiedAt >= 0f || b.Renderers == null) return null;
            Bounds? all = null;
            foreach (var r in b.Renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (all.HasValue) { var a = all.Value; a.Encapsulate(r.bounds); all = a; } else all = r.bounds;
            }
            return all;
        }
        void OnDestroy() { if (picks != null) BodyPicks.Enemy.Remove(picks); if (parts != null) EnemyPresence.NoPartsFrom(parts); }

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            float t = Time.time;
            if (picks == null) { picks = Body; BodyPicks.Enemy.Add(picks); }
            if (parts == null) { parts = Parts; EnemyPresence.PartsFrom(parts); }
            var p = prev.Enemies; var c = cur.Enemies;
            if (!pooled)
            {
                pooled = true;   // the near set's bodies made once, before any wave
                foreach (var kv in files) if (Baked(kv.Value)) for (int i = 0; i < NearPerKind; i++) { var b = Make(0, kv.Key, 0, kv.Value); if (b != null) Release(b); }
            }
            PickNear(cur);
            gone.Clear();
            foreach (var kv in bySlot)
            {
                var b = kv.Value;
                int s = kv.Key;
                if (s >= c.High || !c.Alive[s] || c.Generation[s] != b.Generation || c.Kind[s] != b.Kind || (Baked(b.Name) && !near.Contains(s))) gone.Add(s);
            }
            foreach (var s in gone)
            {
                var b = bySlot[s]; bySlot.Remove(s);
                // A baked kind's live body goes back to the pool at once; the crowd plays its death and draws it on.
                if (Baked(b.Name)) { Release(b); continue; }
                if (b.DiedAt < 0f) b.DiedAt = t; b.State = Dying; dying.Add(b);
                b.AliveHeight = HeightOf(b); b.Tip = 0f; b.DeathTurn = b.Anchor != null ? b.Anchor.rotation : Quaternion.identity;
            }

            All.Clear();
            for (int s = 0; s < c.High; s++)
            {
                if (!c.Alive[s] || !files.TryGetValue(c.Kind[s], out var file)) continue;
                if (Baked(file) && !near.Contains(s)) continue;
                if (!bySlot.TryGetValue(s, out var b))
                {
                    b = Take(s, c.Kind[s], c.Generation[s], file); if (b == null) continue; bySlot[s] = b;
                    if (raisedAt.TryGetValue(s, out var up)) { b.RaisedAt = up; raisedAt.Remove(s); }
                }
                WorldKit.Between(p, c, s, alpha, out float x, out float y, out float face);
                bool seen = FogRenderer.Revealed(cur, x, y);
                if (b.Anchor.gameObject.activeSelf != seen) b.Anchor.gameObject.SetActive(seen);
                b.InWater = c.InWater[s]; b.ShieldGone = c.ShieldGone[s];
                b.Target = c.Target[s]; b.Carry = c.Carry[s];
                var at = b.InWater ? new Vector3(x, WaterTop, y) : WorldKit.ToWorld(x, y);
                if (b.Flies)
                {
                    at.y += FlyHeight;
                    // 17 Nov (design: flyers never inside rock): lifted over the drawn rocks under it and 3 m ahead, eased so a bat climbs
                    // before a ridge and sinks after it. FlownHeight is the flight height feel draws (FlyHeight or its own lift).
                    // 19 Nov (enemykinds: the kite 2.6 m inside a 7.8 m rock; a third copy of the flight rule): the one shared rule, measured
                    // from the anchor itself, so a kite whose parts hang under its anchor still clears the rock.
                    var (below, across) = EnemyPresence.Reach(b.Anchor);   // 21 Nov: its parts as drawn, so the wings clear the ground too
                    b.RockLift = EnemyPresence.FlightLift(s, at, WorldKit.Facing(face), below, across);
                    at.y += b.RockLift;
                    if (b.RockLift > MostLift) MostLift = b.RockLift;
                }
                b.Jolt = WorldKit.IsJolt(c.ShockItem[s]);
                b.Anchor.SetPositionAndRotation(at + WorldKit.ShockShake(b.Slot, c.Effects[s], 1.8f, t), WorldKit.Facing(face));   // the stiff shake while shocked (WorldKit.Shock.cs)
                if (b.Flies) b.RockLift += EnemyPresence.LiftOverGround(b.Anchor);   // its drawn points, so a wing never ends in a step's edge
                b.State = c.State[s]; b.Effects = c.Effects[s];
                // One bad creature never stops the rest (11 Nov): it is skipped this frame and said once in the log.
                try { Tint(b, t); }
                catch (System.Exception ex) { if (!tintFailed) { tintFailed = true; Debug.LogWarning($"creature {b.Name} {b.Id}: tint skipped: {ex.Message}"); } }
                All.Add(b);
            }
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var b = dying[i];
                float dead = t - b.DiedAt;
                // A body the sim keeps none of (a flyer, a boss, one raised before) goes once its death has played.
                if (dead > Mathf.Max(DeathSeconds, CorpseSeconds) || b.Anchor == null) { if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject); dying.RemoveAt(i); continue; }
                // Still standing after its death had time to play: tipped over from the feet (a flyer falls by feel, never tipped here).
                if (!b.Flies && b.Tip == 0f && dead > TipAfter && b.AliveHeight > 0.3f && HeightOf(b) > StandShare * b.AliveHeight) { b.Tip = 0.001f; TippedBodies++; }
                if (b.Tip > 0f)
                {
                    b.Tip = Mathf.Min(1f, b.Tip + Time.deltaTime / TipSeconds);
                    float k = b.Tip * b.Tip * (3f - 2f * b.Tip);
                    b.Anchor.rotation = b.DeathTurn * Quaternion.Euler(85f * k, 0f, 0f);
                }
                // 19 Nov (Yassine: flyers died in the air): a flyer falls to the ground under it (the rock top over a ridge), the shared rule.
                if (b.Flies && b.Anchor != null)
                {
                    var fp = b.Anchor.position;
                    if (float.IsNaN(b.FallFrom)) b.FallFrom = fp.y;
                    float under = EnemyPresence.GroundUnder(fp.x, fp.z);
                    b.Anchor.position = new Vector3(fp.x, Mathf.Lerp(b.FallFrom, under, EnemyPresence.FallK(dead)) - b.Sunk + b.Raise, fp.z);
                    if (dead > EnemyPresence.FallSeconds + 0.1f && b.Sunk == 0f) EnemyPresence.Rested(b.Anchor.position.y - b.Raise, fp.x, fp.z);
                }
                // 21 Nov: lifted by its lowest drawn point (EnemyPresence.UnderGround), the same rule as every lying body, measured each
                // frame as it falls, tips and plays its death, kept once it starts sinking.
                if (b.Anchor != null && b.Sunk == 0f)
                {
                    var ap = b.Anchor.position;
                    float lifted = b.Raise;
                    b.Anchor.position = new Vector3(ap.x, ap.y - lifted, ap.z);   // where it lies without the lift
                    b.Anchor.position = new Vector3(ap.x, ap.y - lifted + (b.Raise = EnemyPresence.UnderGround(b.Anchor)), ap.z);
                }
                // Sinking into the ground over the last SinkSeconds (the toon look has no see-through fade).
                float left = Mathf.Max(DeathSeconds, CorpseSeconds) - dead;
                float sinkNow = left < SinkSeconds ? SinkDepth * (1f - left / SinkSeconds) : 0f;
                if (b.Anchor != null) { var ap = b.Anchor.position; b.Anchor.position = new Vector3(ap.x, ap.y - (sinkNow - b.Sunk), ap.z); b.Sunk = sinkNow; }
                if (b.Anchor != null) EnemyPresence.DeadBody(KindNames != null && b.Kind < KindNames.Count ? KindNames[b.Kind] : b.Name, b.Anchor, sinkNow > 0f);
                All.Add(b);
            }
        }

        // White for a moment when hit, blue while slowed or frozen, its own colour otherwise.
        bool tintFailed;

        // The colour by material, not by a colour block (14 Nov, batching): a part with a colour block cannot be drawn with the others,
        // so each tint is a copy of the material made once, and a part changes material only when its creature's colour changes.
        void Tint(Creature b, float t)
        {
            // 26 Nov (shock-body-look): states 3 and up are the shock's levels (WorldKit.ShockLevel + 2): bright, dark, then the soot fading.
            int shock = WorldKit.ShockLevel(b.Slot, b.Effects, b.Jolt, t);
            int state = t - b.HitAt < FlashSeconds ? 1 : shock != 0 ? 2 + shock : (b.Effects & 14) != 0 ? 2 : 0;
            if (state == b.TintNow || b.Base == null) return;
            b.TintNow = state;
            // A part can be gone (11 Nov: feel's burnt shield falls off and is destroyed later, and the husk kept tinting it,
            // which threw every frame and hid every creature after it): skip it, and drop it from the list once.
            bool gone = false;
            for (int i = 0; i < b.Renderers.Length; i++)
            {
                var r = b.Renderers[i];
                if (r == null) { gone = true; continue; }
                var src = b.Base[i];
                var mats = new Material[src.Length];
                for (int j = 0; j < src.Length; j++) mats[j] = Tinted(src[j], state);
                r.sharedMaterials = mats;
            }
            if (gone)
            {
                var keep = new List<int>();
                for (int i = 0; i < b.Renderers.Length; i++) if (b.Renderers[i] != null) keep.Add(i);
                b.Renderers = keep.ConvertAll(i => b.Renderers[i]).ToArray();
                b.Base = keep.ConvertAll(i => b.Base[i]).ToArray();
            }
        }

        static readonly Dictionary<(Material, int), Material> tintCopies = new Dictionary<(Material, int), Material>();
        static Material Tinted(Material m, int state)
        {
            if (state == 0 || m == null || !m.HasProperty("_BaseColor")) return m;
            if (tintCopies.TryGetValue((m, state), out var copy) && copy != null) return copy;
            copy = new Material(m) { name = m.name + (state == 1 ? " (hit)" : state == 2 ? " (frozen)" : " (shock " + (state - 2) + ")") };
            var c = m.GetColor("_BaseColor"); var by = state == 1 ? Flash : state == 2 ? Frozen : WorldKit.ShockColour(state - 2);
            copy.SetColor("_BaseColor", new Color(c.r * by.r, c.g * by.g, c.b * by.b, c.a));
            tintCopies[(m, state)] = copy;
            return copy;
        }

        public void Hit(int slot)
        {
            if (bySlot.TryGetValue(slot, out var b) && Time.time - b.HitAt >= FlashEvery) b.HitAt = Time.time;
        }

        public void Died(int slot)
        {
            if (bySlot.TryGetValue(slot, out var b) && b.DiedAt < 0f) { b.DiedAt = Time.time; b.State = Dying; }
        }

        public Transform Anchor(int id)
        {
            foreach (var b in All) if (b.Id == id) return b.Anchor;
            return null;
        }

        // A still creature for a picture (the icons, 10 Nov: the necromancer drew as a plain skeleton): the model
        // in its own palette and glow, scaled to tall metres, standing on the parent. Null when the file is missing.
        // 19 Nov (design: the ram carrier came out cream and olive, feel's is grey armour, brown log): feel's new kit exports (the ram
        // carrier, the bone catapult, the exploder's TNT) keep glTF's top-down v on their uvs, so the palette is read upside down
        // unless the picture is flipped; measured by sampling the file's uvs both ways (as stored: grey, brown, red; flipped: cream,
        // green). Their toon reads content's palette with v flipped.
        // 19 Nov, later (feel 1aa596e0): not a flip after all. Content had rebuilt its palette after feel's first export, so the old file
        // pointed at cells holding other colours; re-exported, every file reads straight like every other creature. The set stays
        // empty, and FlippedPalette is now the plain palette.
        public static readonly HashSet<string> FlipVFiles = new HashSet<string>();
        public static bool FlipsV(string file) => file != null && FlipVFiles.Contains(file);
        static Material flipped;
        public static Material FlippedPalette()
        {
            if (flipped != null) return flipped;
            flipped = WorldKit.Toon(Color.white, Oak.Picture("creature_palette"), 2f);
            return flipped;
        }

        public static GameObject Picture(Transform parent, string file, float tall = 2f)
        {
            var prefab = Source(file);
            if (prefab == null) return null;
            var root = new GameObject(file).transform;
            root.SetParent(parent, false);
            var go = Object.Instantiate(prefab, root, false);
            go.name = prefab.name;
            var body = FlipsV(file) ? FlippedPalette() : WorldKit.Toon(Color.white, Oak.Picture("creature_palette"), 2f);
            var shine = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
            if (GlowOf(file, out var gc)) shine = WorldKit.Toon(gc.color, null, 0f, gc.emission);
            if (SkinnedSource(file).model != null) DressSkinned(go, file);
            else foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = r.name.EndsWith("_glow") ? shine : body;
                r.sharedMaterials = mats;
            }
            // A skinned one stands in its idle's first frame, not the bind pose (arms out).
            var still = go.GetComponentInChildren<Animation>(true);
            if (still != null)
            {
                still.playAutomatically = false; still.Stop();
                var idle = still[Clips.Idle] != null ? still[Clips.Idle].clip : still.clip;
                if (idle == null) foreach (AnimationState st in still) { idle = st.clip; break; }
                if (idle != null) idle.SampleAnimation(still.gameObject, 0f);
            }
            // Scaled to tall metres, then moved so its feet stand centred on the parent.
            var b = Measure(go);
            if (b.size.y > 0.001f) root.localScale = Vector3.one * (tall / b.size.y);
            b = Measure(go);
            root.position += parent.position - new Vector3(b.center.x, b.min.y, b.center.z);
            return root.gameObject;
        }

        static Bounds Measure(GameObject go)
        {
            var b = new Bounds(); bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        Creature Make(int slot, int kind, int generation, string file)
        {
            var prefab = Source(file);
            if (prefab == null) return null;
            var anchor = new GameObject(file + " " + SimIds.Enemy(slot, generation)).transform;
            anchor.SetParent(transform, false);
            // Not Oak.Make: that renames the top node to the file and zeroes its pose, right for a building, but a
            // creature's top node is a moving part at its joint (<walker>_hips at hip height, carrion_kite_body,
            // mire_eel_head; feel, 8 Nov). Kept as built: its own name and its local pose from the glb.
            var go = Object.Instantiate(prefab, anchor, false);
            go.name = prefab.name;
            bool skinnedKind = SkinnedSource(file).model != null;
            if (skinnedKind) DressSkinned(go, file);
            // Content's one "creature" material over its palette picture, in our toon look (point filter, as the oak set).
            skin ??= WorldKit.BodySnow(WorldKit.Toon(Color.white, Oak.Picture("creature_palette"), 2f));
            // A part named ..._glow (the eyes, the husk's visor slit) takes the bright glow instead and no tint.
            glow ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f)));
            var all = go.GetComponentsInChildren<Renderer>(true);
            var tinted = new List<Renderer>();
            foreach (var r in all)
            {
                if (skinnedKind) { if (r.sharedMaterial != eyes && r.name != "staff") tinted.Add(r); continue; }
                bool isGlow = r.name.EndsWith("_glow");
                var mats = new Material[r.sharedMaterials.Length];
                var glowHere = glow;
                if (isGlow && GlowOf(file, out var gc) && !glowByKind.TryGetValue(file, out glowHere))
                    glowByKind[file] = glowHere = WorldKit.NoSnow(WorldKit.Toon(gc.color, null, 0f, gc.emission));
                for (int i = 0; i < mats.Length; i++) mats[i] = isGlow ? glowHere : skin;
                r.sharedMaterials = mats;
                if (!isGlow) tinted.Add(r);
            }
            var renderers = tinted.ToArray();
            var baseMats = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) baseMats[i] = renderers[i].sharedMaterials;
            Animation anim = null;
            if (System.Array.IndexOf(Skinned, file) >= 0)
            {
                anim = go.GetComponentInChildren<Animation>(true);
                if (anim != null) { anim.playAutomatically = false; anim.Stop(); anim.cullingType = AnimationCullingType.AlwaysAnimate; }
                else if (saidNoAnim.Add(file)) Debug.LogWarning($"creature {file}: skinned kind with no Animation (its glb wants animationMethod Legacy)");
            }
            bool flies = Flying != null && kind >= 0 && kind < Flying.Count && Flying[kind];
            batcher.Take(anchor);
            return new Creature { Id = SimIds.Enemy(slot, generation), Slot = slot, Kind = kind, Generation = generation, Name = file, Anchor = anchor, Renderers = renderers, Base = baseMats, Flies = flies, Anim = anim };
        }

        // A new run: every creature goes.
        public void Clear()
        {
            foreach (var b in bySlot.Values) if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            foreach (var b in dying) if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            foreach (var st in pool.Values) foreach (var b in st) if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            pool.Clear(); pooled = false; near.Clear();
            bySlot.Clear(); dying.Clear(); All.Clear(); raisedAt.Clear();
        }
    }
}
