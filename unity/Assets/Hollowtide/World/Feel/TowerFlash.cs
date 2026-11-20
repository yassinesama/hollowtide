using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A small flash at a tower's muzzle on the frame its shot leaves (shift-feel): a few balls thrown
    // forward in a narrow cone, fading as they go. Arrow tower a pale wood and dust puff, catapult brown
    // grit, flame tower orange sparks, frost tower a white blue puff, tesla tower blue white sparks that
    // jitter, holy tower a soft gold flare that swells and fades in place. Any other tower gets the arrow
    // puff. Only in sight; a fixed pool reused round robin, one instanced batch per look.
    public sealed class TowerFlash
    {
        const int Pool = 96, Balls = 5, Directions = 64;

        sealed class Look
        {
            public Color Color; public float Size, Reach, Life, Cone, Rise; public bool Jitter, Swell;
            public InstancedBatch Batch;
        }

        struct Burst { public Look Look; public Vector3 At, Dir; public float Born; public int Seed; }

        readonly Burst[] bursts = new Burst[Pool];
        readonly Vector3[] spread = new Vector3[Directions];
        readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        readonly Look arrow;
        int next;

        public TowerFlash()
        {
            var r = new System.Random(11);
            for (int i = 0; i < Directions; i++)
                spread[i] = new Vector3((float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 2 - 1);
            arrow = new Look { Color = new Color(0.82f, 0.74f, 0.6f, 0.85f), Size = 0.12f, Reach = 0.6f, Life = 0.25f, Cone = 0.35f, Rise = 0.1f };
            looks["arrow"] = arrow;   // keyed by the flash word of the tower's look row, never by its kind
            looks["rock"] = new Look { Color = new Color(0.5f, 0.4f, 0.3f, 0.9f), Size = 0.2f, Reach = 0.9f, Life = 0.45f, Cone = 0.6f, Rise = 0.3f };
            looks["flame"] = new Look { Color = new Color(1f, 0.55f, 0.15f, 0.95f), Size = 0.1f, Reach = 0.8f, Life = 0.25f, Cone = 0.45f, Rise = 0.25f };
            looks["frost"] = new Look { Color = new Color(0.82f, 0.92f, 1f, 0.85f), Size = 0.16f, Reach = 0.6f, Life = 0.35f, Cone = 0.5f, Rise = 0.05f };
            looks["spark"] = new Look { Color = new Color(0.7f, 0.85f, 1f, 0.95f), Size = 0.07f, Reach = 0.5f, Life = 0.2f, Cone = 0.9f, Jitter = true };
            looks["holy"] = new Look { Color = new Color(1f, 0.88f, 0.5f, 0.8f), Size = 0.3f, Reach = 0.12f, Life = 0.35f, Cone = 1f, Swell = true };
        }

        public void Clear() { for (int i = 0; i < Pool; i++) bursts[i].Look = null; }

        public void Shot(string kind, Vector3 muzzle, Vector3 direction)
        {
            if (!FeelHooks.InSight(muzzle.x, muzzle.z)) return;
            string flash = FeelKinds.Word(kind, "flash");
            if (flash == null || !looks.TryGetValue(flash, out var look)) look = arrow;
            var dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            bursts[next] = new Burst { Look = look, At = muzzle, Dir = dir, Born = Time.time, Seed = Random.Range(0, Directions) };
            next = (next + 1) % Pool;
        }

        public void Show()
        {
            foreach (var look in looks.Values)
            {
                look.Batch ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Sphere), WorldKit.Flat(look.Color), false);
                look.Batch.Clear();
            }
            float now = Time.time;
            for (int i = 0; i < Pool; i++)
            {
                var b = bursts[i];
                if (b.Look == null) continue;
                var look = b.Look;
                float k = (now - b.Born) / look.Life;
                if (k < 0f || k >= 1f) { bursts[i].Look = null; continue; }
                float dist = look.Reach * (1f - (1f - k) * (1f - k));
                float size = look.Swell ? look.Size * Mathf.Sin(k * Mathf.PI) : look.Size * (1f - k * 0.7f);
                for (int n = 0; n < Balls; n++)
                {
                    var dir = (b.Dir + spread[(b.Seed + n) % Directions] * look.Cone).normalized;
                    var at = b.At + dir * dist + Vector3.up * look.Rise * k;
                    if (look.Jitter) at += Random.insideUnitSphere * 0.06f;
                    look.Batch.Add(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * size));
                }
            }
            foreach (var look in looks.Values) look.Batch.Draw();
        }
    }
}
