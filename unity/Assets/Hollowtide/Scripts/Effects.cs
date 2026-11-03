using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide
{
    // The same hand made effects as the Godot effects.gd: glowing puffs, a short light flash, a
    // fireball with its own light and trail, a crossbow bolt in an arc. The sword trail uses Unity's
    // own TrailRenderer, because Unity has one built in and Godot does not.
    public static class Effects
    {
        static Mesh sphere;
        static Shader glow;

        public static Mesh Sphere()
        {
            if (sphere == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere = go.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(go);
            }
            return sphere;
        }

        public static Material GlowMaterial(Color c, bool additive = false)
        {
            if (glow == null) glow = Resources.Load<Shader>("HollowtideGlow");
            var m = new Material(glow);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            return m;
        }

        public static GameObject Ball(Transform parent, float size, Material m)
        {
            var go = new GameObject("ball");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Sphere();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public static void Burst(Vector3 at, int count, Color color, float speed, float size, float life, float rise = 0f)
        {
            var go = new GameObject("puff");
            go.transform.position = at;
            go.AddComponent<Puff>().Setup(count, color, speed, size, life, rise);
        }

        public static void Flash(Vector3 at, Color color, float energy, float radius)
        {
            var go = new GameObject("flash");
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = radius;
            l.intensity = energy;
            go.AddComponent<FlashFade>().Peak = energy;
        }

        // The far end of a weapon along its longest side, in the weapon's own space.
        public static Vector3 WeaponTip(Transform weapon)
        {
            var mf = weapon.GetComponentInChildren<MeshFilter>();
            var b = mf.sharedMesh.bounds;
            var size = b.size;
            int axis = size.x > size.y ? (size.x > size.z ? 0 : 2) : (size.y > size.z ? 1 : 2);
            var lo = b.min; var hi = b.max;
            var tip = b.center;
            tip[axis] = Mathf.Abs(hi[axis]) > Mathf.Abs(lo[axis]) ? hi[axis] : lo[axis];
            return mf.transform == weapon ? tip : weapon.InverseTransformPoint(mf.transform.TransformPoint(tip));
        }
    }

    public class Puff : MonoBehaviour
    {
        class B { public Transform t; public Material m; public Vector3 vel; public float size; public Color c; }
        readonly List<B> balls = new List<B>();
        float life, age;

        public void Setup(int count, Color color, float speed, float size, float lifetime, float rise)
        {
            life = lifetime;
            for (int i = 0; i < count; i++)
            {
                var c = Color.Lerp(color, new Color(1f, 0.9f, 0.3f, color.a), UnityEngine.Random.value * 0.5f);
                var m = Effects.GlowMaterial(c);
                var dir = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.3f, 1f), UnityEngine.Random.Range(-1f, 1f)).normalized;
                var go = Effects.Ball(transform, size, m);
                balls.Add(new B { t = go.transform, m = m, c = c, vel = dir * speed * UnityEngine.Random.Range(0.5f, 1f) + Vector3.up * rise, size = size * UnityEngine.Random.Range(0.6f, 1.2f) });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            float k = Mathf.Clamp01(age / life);
            foreach (var b in balls)
            {
                b.vel *= Mathf.Exp(-4f * dt);
                b.t.localPosition += b.vel * dt;
                b.t.localScale = Vector3.one * b.size * (1f - k * 0.8f);
                var c = b.c; c.a = b.c.a * (1f - k);
                b.m.SetColor("_BaseColor", c);
            }
            if (age >= life) Destroy(gameObject);
        }
    }

    public class FlashFade : MonoBehaviour
    {
        public float Peak = 4f, Life = 0.35f;
        float age;
        Light l;
        void Start() => l = GetComponent<Light>();
        void Update()
        {
            age += Time.deltaTime;
            l.intensity = Peak * Mathf.Max(0f, 1f - age / Life);
            if (age >= Life) Destroy(gameObject);
        }
    }

    public class Fireball : MonoBehaviour
    {
        public Vector3 Target;
        public float Speed = 9f;
        public Action<Vector3> OnHit;
        float trailT;

        public void Setup(Vector3 to, Action<Vector3> hit)
        {
            Target = to;
            OnHit = hit;
            Effects.Ball(transform, 0.32f, Effects.GlowMaterial(new Color(1f, 0.95f, 0.6f)));
            Effects.Ball(transform, 0.68f, Effects.GlowMaterial(new Color(1f, 0.4f, 0.05f, 0.6f)));
            var l = gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.55f, 0.2f);
            l.intensity = 1.2f;
            l.range = 4f;
        }

        void Update()
        {
            var to = Target - transform.position;
            float step = Speed * Time.deltaTime;
            trailT -= Time.deltaTime;
            if (trailT <= 0f)
            {
                trailT = 0.03f;
                Effects.Burst(transform.position, 1, new Color(0.95f, 0.3f, 0.05f), 0.3f, 0.3f, 0.4f, 0.6f);
            }
            if (to.magnitude <= step)
            {
                transform.position = Target;
                OnHit?.Invoke(Target);
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
        }
    }

    public class Bolt : MonoBehaviour
    {
        Vector3 start, target;
        float time = 0.35f, arc = 0.6f, age;
        bool stuck;
        Action<Vector3> onHit;

        public void Setup(Vector3 from, Vector3 to, GameObject model, Action<Vector3> hit)
        {
            start = from; target = to; onHit = hit;
            var arrow = Instantiate(model, transform).transform;
            // The arrow model points along its own up axis; turn it to point along this object's forward.
            arrow.localRotation = Quaternion.Euler(90, 0, 0);
            arrow.localScale = Vector3.one * 1.3f;
            transform.position = from;
        }

        Vector3 At(float k) => Vector3.Lerp(start, target, k) + Vector3.up * arc * 4f * k * (1f - k);

        void Update()
        {
            age += Time.deltaTime;
            if (stuck) { if (age > 0.9f) Destroy(gameObject); return; }
            float k = Mathf.Min(age / time, 1f);
            var pos = At(k);
            var dir = pos - At(Mathf.Max(k - 0.05f, 0f));
            transform.position = pos;
            if (dir.sqrMagnitude > 0.000001f) transform.rotation = Quaternion.LookRotation(dir);
            if (k >= 1f) { stuck = true; age = 0f; onHit?.Invoke(target); }
        }
    }
}
