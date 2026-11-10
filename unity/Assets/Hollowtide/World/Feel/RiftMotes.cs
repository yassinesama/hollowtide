using UnityEngine;

namespace Hollowtide.World
{
    // Slow violet motes rising off a rift, flickering faintly (design, 10 Nov: the glowing rift at night; shift-feel
    // for world). World adds this to each rift's object: AddComponent<RiftMotes>(), Radius to the rift's size,
    // Strength 0 by day up to 1 at night if it wants them stronger then. Drawn only while the rift is in sight.
    public sealed class RiftMotes : MonoBehaviour
    {
        public float Radius = 1.6f, Strength = 1f;
        public Color Color = new Color(0.75f, 0.35f, 1.6f, 1f);   // over 1 so the night's bloom catches it

        const int Count = 40;
        const float Rise = 0.55f, High = 3.2f, Size = 0.06f;
        readonly Vector3[] spot = new Vector3[Count];
        readonly float[] seed = new float[Count];
        InstancedBatch batch;

        void Awake()
        {
            var r = new System.Random(GetInstanceID());
            for (int i = 0; i < Count; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble());
                spot[i] = new Vector3(Mathf.Cos(a) * d, (float)r.NextDouble() * High, Mathf.Sin(a) * d);
                seed[i] = (float)r.NextDouble() * 10f;
            }
        }

        void LateUpdate()
        {
            var at = transform.position;
            if (Strength <= 0.01f || !FeelHooks.InSight(at.x, at.z)) return;
            batch ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Sphere), WorldKit.Flat(Color), false);
            batch.Clear();
            float t = Time.time, dt = Time.deltaTime * FeelHooks.GameSpeed;   // paused, they hold
            int shown = Mathf.RoundToInt(Count * Mathf.Clamp01(Strength));
            for (int i = 0; i < shown; i++)
            {
                var s = spot[i];
                s.y += Rise * dt * (0.7f + 0.3f * Mathf.Sin(seed[i]));
                if (s.y > High) s.y -= High;
                spot[i] = s;
                // Each drifts a little round its column and shrinks away near the top; a faint flicker in size.
                float sway = 0.15f * Mathf.Sin(t * 0.8f + seed[i]);
                float fade = 1f - s.y / High;
                float flicker = 0.75f + 0.25f * Mathf.Sin(t * 7f + seed[i] * 3f);
                var p = at + new Vector3(s.x * Radius + sway, s.y, s.z * Radius + sway * 0.5f);
                batch.Add(Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * Size * fade * flicker));
            }
            batch.Draw();
        }
    }
}
