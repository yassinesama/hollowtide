using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide
{
    // What one character looks like: which model, which props to hide or add, which colours.
    public class CastDef
    {
        public string Name;
        public string Model;          // file name under Resources/Characters, no extension
        public string Texture;        // texture under Resources/Characters
        public Color LabelColor = Color.white;
        public string[] Hide = new string[0];
        public (string bone, string prop, Vector3 offset, Vector3 rot)[] Attach = new (string, string, Vector3, Vector3)[0];
        public Color Tint = Color.white;
        public string[] TintParts = new string[0];   // empty means tint everything
        public float Alpha = 1f;
        public Color Glow = Color.black;
        public float Speed = 1.5f;
        public string Walk = "Walking_A";
        public string Idle = "Idle";
        public float Float = 0f;
    }

    // One character on the field. Same behaviour as the Godot cast_member.gd: it wanders to random
    // points outside the ring, idles a moment, repeats; or the sparring ring moves it (Wander = false).
    public class CastMember : MonoBehaviour
    {
        static readonly string[] Looped = {
            "Idle", "Idle_B", "Idle_Combat", "Unarmed_Idle", "2H_Melee_Idle", "Blocking",
            "Walking_A", "Walking_B", "Walking_C", "Walking_D_Skeletons", "Walking_Backwards",
            "Running_A", "Running_B", "Running_C", "Running_Strafe_Left", "Running_Strafe_Right",
        };

        public CastDef Def;
        public bool Wander = true;
        public float LabelHeight = 2.6f;
        public Transform Model;
        public string CurrentAnim = "";

        Animation anim;
        Vector3 target;
        float idleLeft;
        float time;
        System.Random rng;
        const float Bounds = 12.5f;
        // Places nobody wanders into: the ring and the two yard lanes. Centre and radius.
        public static readonly List<(Vector3 centre, float radius)> Avoid = new List<(Vector3, float)> { (Vector3.zero, 4.5f) };
        readonly List<(Material m, Color glow)> bodyMats = new List<(Material, Color)>();
        float flash;

        public void Setup(CastDef def, Shader toon, int seed)
        {
            Def = def;
            rng = new System.Random(seed);
            time = (float)rng.NextDouble() * 10f;
            var prefab = Resources.Load<GameObject>("Characters/" + def.Model);
            Model = Instantiate(prefab, transform).transform;
            Model.localPosition = Vector3.zero;
            anim = Model.GetComponentInChildren<Animation>();
            foreach (var n in Looped)
                if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;

            var all = Model.GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
                foreach (var h in def.Hide)
                    if (t.name == h) t.gameObject.SetActive(false);
            foreach (var a in def.Attach)
            {
                Transform bone = null;
                foreach (var t in all) if (t.name == a.bone) { bone = t; break; }
                if (bone == null) { Debug.LogWarning($"{def.Name}: no bone {a.bone}"); continue; }
                var prop = Instantiate(Resources.Load<GameObject>("Props/" + a.prop), bone).transform;
                prop.localPosition = a.offset;
                prop.localRotation = Quaternion.Euler(a.rot);
            }

            Restyle(toon);
            LabelHeight = MeasureHeight() + 0.35f + def.Float;
            Play(def.Idle);
            idleLeft = Rand(0.2f, 2f);
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        float MeasureHeight()
        {
            float top = 0f;
            foreach (var r in Model.GetComponentsInChildren<Renderer>())
                if (r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
            return top;
        }

        void Restyle(Shader toon)
        {
            var mainTex = Resources.Load<Texture2D>("Characters/" + Def.Texture);
            foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
            {
                bool tinted = Def.TintParts.Length == 0;
                foreach (var p in Def.TintParts) if (r.name.Contains(p)) tinted = true;
                var mats = r.sharedMaterials;
                var copies = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = new Material(toon);
                    var tex = mats[i] != null && mats[i].mainTexture != null ? mats[i].mainTexture : mainTex;
                    m.SetTexture("_BaseMap", tex);
                    var c = tinted ? Def.Tint : Color.white;
                    c.a = Def.Alpha;
                    m.SetColor("_BaseColor", c);
                    if (tinted && Def.Glow != Color.black) m.SetColor("_EmissionColor", Def.Glow);
                    if (Def.Alpha < 1f)
                    {
                        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite", 0f);
                        m.renderQueue = 3000;
                        m.SetShaderPassEnabled("SRPDefaultUnlit", false);
                        m.SetShaderPassEnabled("ShadowCaster", false);
                    }
                    copies[i] = m;
                    bodyMats.Add((m, tinted ? Def.Glow : Color.black));
                }
                r.sharedMaterials = copies;
            }
        }

        // A quick white flash over the whole body, for the moment a hit lands.
        public void Flash() => flash = 1f;

        // Freeze the animation for a split second, the "hit stop" that makes a blow feel heavy.
        public void HitStop(float seconds) => StartCoroutine(HitStopRoutine(seconds));

        System.Collections.IEnumerator HitStopRoutine(float seconds)
        {
            var saved = new List<(AnimationState s, float speed)>();
            foreach (AnimationState st in anim) { saved.Add((st, st.speed)); st.speed = 0f; }
            yield return new WaitForSeconds(seconds);
            foreach (var (st, sp) in saved) st.speed = sp;
        }

        public Transform FindPart(string contains)
        {
            foreach (var t in Model.GetComponentsInChildren<Transform>())
                if (t.name.Contains(contains) && t.GetComponent<MeshFilter>() != null) return t;
            return null;
        }

        public void Play(string name, float blend = 0.2f, float speed = 1f, bool restart = false)
        {
            if (name == CurrentAnim && !restart) return;
            if (name == CurrentAnim && restart) { anim.Rewind(name); return; }
            if (anim[name] == null) { Debug.LogWarning($"{Def.Name} has no animation {name}"); return; }
            CurrentAnim = name;
            anim[name].speed = speed;
            if (anim[name].wrapMode != WrapMode.Loop) anim[name].time = 0f;
            anim.CrossFade(name, blend);
        }

        public void Face(Vector3 dir, float dt, float sharpness = 10f)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) return;
            var want = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-sharpness * dt));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - dt * 6f);
                foreach (var (m, g) in bodyMats) m.SetColor("_EmissionColor", Color.Lerp(g, new Color(0.7f, 0.7f, 0.7f), flash));
            }
            if (Def.Float > 0f) Model.localPosition = new Vector3(0, Def.Float + Mathf.Sin(time * 2f) * 0.12f, 0);
            if (!Wander) return;
            if (idleLeft > 0f)
            {
                idleLeft -= dt;
                if (idleLeft <= 0f) { PickTarget(); Play(Def.Walk); }
                return;
            }
            var to = target - transform.position;
            to.y = 0;
            float dist = to.magnitude;
            if (dist < 0.05f) { idleLeft = Rand(1f, 2.5f); Play(Def.Idle); return; }
            transform.position += to / dist * Mathf.Min(Def.Speed * dt, dist);
            Face(to, dt);
        }

        void PickTarget()
        {
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector3(Rand(-Bounds, Bounds), 0, Rand(-Bounds, Bounds));
                bool blocked = false;
                foreach (var (c, r) in Avoid)
                {
                    bool startsInside = (transform.position - c).magnitude < r;
                    if ((p - c).magnitude < r) blocked = true;
                    else if (!startsInside && SegmentDistanceToOrigin(transform.position - c, p - c) < r - 0.5f) blocked = true;
                }
                if (blocked) continue;
                target = p;
                return;
            }
            target = new Vector3(8f, 0, 0);
        }

        static float SegmentDistanceToOrigin(Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f) return a.magnitude;
            float t = Mathf.Clamp01(-Vector3.Dot(a, ab) / len2);
            return (a + ab * t).magnitude;
        }
    }
}
