using System.Collections.Generic;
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
        const float DeathSeconds = 3f, FlashSeconds = 0.06f, FlashEvery = 0.4f, TowBack = 2.4f, WheelRadius = 0.42f;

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
            // The colossus.
            public Transform Crystal, LegFl, LegFr, LegBl, LegBr;
            public Quaternion LegFl0, LegFr0, LegBl0, LegBr0;
            public float StompAt = -9f;
            // The ox's cart and the road behind the ox.
            public Transform Cart, WheelL, WheelR;
            public readonly List<Vector3> Road = new List<Vector3>();
            public float CartRolled;
        }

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
            files.Clear();
            var set = new HashSet<int>();
            if (KindNames == null) return set;
            for (int k = 0; k < KindNames.Count; k++)
            {
                string n = KindNames[k];
                if ((n == "bone_hound" || n == "rift_ox" || n == "bone_dragon" || n == "skull_colossus") && ArtTable.Model(n) != null) { files[k] = n; set.Add(k); }
            }
            return set;
        }

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            float t = Time.time, dt = Mathf.Max(0.0001f, Time.deltaTime);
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
                float x = c.X[s], y = c.Y[s], face = c.Facing[s];
                if (s < p.High && p.Alive[s] && p.Generation[s] == c.Generation[s])
                {
                    x = Mathf.Lerp(p.X[s], x, alpha); y = Mathf.Lerp(p.Y[s], y, alpha);
                    face = Mathf.LerpAngle(p.Facing[s], face, alpha);
                }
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
                b.Go.transform.SetPositionAndRotation(at, WorldKit.Facing(face));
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

            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var b = dying[i];
                if (t - b.DiedAt > DeathSeconds) { Destroy(b); dying.RemoveAt(i); }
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

        void Animate(Boss b, byte state, float speed, float t, float dt)
        {
            if (b.Name == "skull_colossus") { Colossus(b, t, dt); return; }
            if (b.Special != null && t < b.SpecialUntil) return;   // a leap, a breath: it plays out
            b.Special = null;
            string clip;
            if (state == 1) clip = Clip(b.Anim, b.Name == "rift_ox" ? "Attack_Headbutt" : "Attack");
            else if (speed > 3f) clip = Clip(b.Anim, "Gallop", "Run", "Walk");
            else if (speed > 0.2f) clip = Clip(b.Anim, "Walk", "Gallop", "Run");
            else clip = Clip(b.Anim, "Idle");
            Play(b, clip);
        }

        // The fire cone: flames thrown from the head along the breath's facing, spread over its half angle,
        // flying out to its length, a burst every 0.05 s while the breath lasts.
        void Breath(Boss b, float t)
        {
            if (Marks == null || t < b.NextFlame) return;
            b.NextFlame = t + 0.05f;
            var mouth = b.Head != null ? b.Head.position + b.Go.transform.forward * 0.6f : b.Go.transform.position + Vector3.up * 2.2f + b.Go.transform.forward * 2f;
            // Flames are upright cards 1.5 times their size: start small at the mouth and grow over their whole
            // flight, so the fire is thin at the jaws and wide at the far end, and sink only to half the
            // mouth's height, so the cone lies out along the ground instead of dropping as a column.
            float ground = b.Go.transform.position.y;
            for (int i = 0; i < 5; i++)
            {
                float a = b.BreathAngle + Random.Range(-b.BreathHalf, b.BreathHalf), len = b.BreathLength * Random.Range(0.6f, 1.05f);
                const float life = 0.5f;
                var fly = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (len / life) + Vector3.down * ((mouth.y - ground) * 0.5f / life);
                Marks.Spawn(GroundMarks.Kind.Flame, mouth, 0.25f, 0.6f + len * 0.12f, life, life, 0.2f, fly);
            }
        }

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
            var tint = t - b.HitAt < FlashSeconds ? Flash : (fx & 14) != 0 ? Frozen : Color.white;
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

        public void Died(int slot) { if (bySlot.TryGetValue(slot, out var b) && b.DiedAt < 0f) Die(b); }

        void Die(Boss b)
        {
            b.DiedAt = Time.time;
            if (b.Name == "skull_colossus") { Marks?.Spawn(GroundMarks.Kind.DustRing, b.Go.transform.position, 1f, 9f, 0.8f, 0.6f, 0.4f); return; }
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
        }

        // The charge lands: a wide dust burst where it hit, wider when the piece broke.
        public void ChargeLanded(int slot, Vector3 at, bool broke)
        {
            if (bySlot.TryGetValue(slot, out var b)) b.ChargeUntil = Time.time;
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
            var b = new Boss { Slot = slot, Kind = kind, Generation = generation, Name = file };
            b.Go = Instantiate(prefab, transform, false);
            b.Go.name = file;
            Dress(b, b.Go);
            b.Anim = b.Go.GetComponentInChildren<Animation>();
            if (b.Anim == null && file != "skull_colossus") Debug.LogWarning("boss look: " + file + " has no Animation component (glTFast imported its clips another way)");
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
            if (file == "skull_colossus")
            {
                var r = b.Go.transform;
                b.Crystal = Oak.Find(r, "skull_colossus_crystal");
                b.LegFl = Oak.Find(r, "skull_colossus_leg_fl"); b.LegFr = Oak.Find(r, "skull_colossus_leg_fr");
                b.LegBl = Oak.Find(r, "skull_colossus_leg_bl"); b.LegBr = Oak.Find(r, "skull_colossus_leg_br");
                if (b.LegFl != null) b.LegFl0 = b.LegFl.localRotation;
                if (b.LegFr != null) b.LegFr0 = b.LegFr.localRotation;
                if (b.LegBl != null) b.LegBl0 = b.LegBl.localRotation;
                if (b.LegBr != null) b.LegBr0 = b.LegBr.localRotation;
            }
            // The dragon's fire comes from its head bone.
            if (file == "bone_dragon")
            {
                foreach (var tr in b.Go.GetComponentsInChildren<Transform>(true))
                    if (tr.name.Contains("Head") && !tr.name.Contains("end")) { b.Head = tr; break; }
                Debug.Log("boss look: bone_dragon head " + (b.Head != null ? b.Head.name : "not found, fire from the body"));
            }
            if (file == "rift_ox" && ArtTable.Model("rift_ox_cart") is GameObject cart)
            {
                var cg = Instantiate(cart, transform, false);
                cg.name = "rift_ox_cart";
                Dress(b, cg);
                b.Cart = cg.transform;
                b.WheelL = Oak.Find(b.Cart, "rift_ox_cart_wheel_l");
                b.WheelR = Oak.Find(b.Cart, "rift_ox_cart_wheel_r");
            }
            return b;
        }

        // Our toon look over content's two materials: the bone keeps its palette picture (one material
        // per boss, so its hit flash is its own), the glow is bright blue.
        static Material glow;
        static void Dress(Boss b, GameObject go)
        {
            glow ??= WorldKit.Toon(new Color(0.45f, 0.8f, 1f), null, 0f, new Color(0.4f, 0.75f, 1.4f));
            Material bone = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    // The glow: its own skinned mesh (<boss>_glow, round two) or a material named for it.
                    bool isGlow = r.name.EndsWith("_glow") || (mats[i] != null && mats[i].name.Contains("glow"));
                    if (isGlow) { mats[i] = glow; continue; }
                    if (bone == null)
                    {
                        Texture tex = null;
                        if (mats[i] != null) tex = mats[i].HasProperty("baseColorTexture") ? mats[i].GetTexture("baseColorTexture") : mats[i].mainTexture;
                        if (tex != null) tex.filterMode = FilterMode.Point;
                        bone = WorldKit.Toon(Color.white, tex, 3f);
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
