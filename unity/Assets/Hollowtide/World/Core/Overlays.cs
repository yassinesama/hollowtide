using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Health bars over hurt movers: a dark back and a coloured fill, both instanced quads that face
    // the camera. Only movers below full health get one.
    public sealed class BarLayer : MonoBehaviour
    {
        public float Height = 2.4f, Width = 1.0f;
        public Color Fill = new Color(0.9f, 0.25f, 0.2f);
        // Per enemy kind, set by the game layer: how high above the ground the bar sits, so it clears
        // that kind's own model, how wide it is, and whether it shows before the first hit (bosses).
        public struct KindBar { public float Top, Width; public bool Always; }
        public KindBar[] Kinds;
        InstancedBatch back, fill;

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, Rect view, Camera cam)
        {
            if (back == null)
            {
                var quad = WorldKit.Primitive(PrimitiveType.Quad);
                back = new InstancedBatch(quad, WorldKit.Flat(new Color(0.05f, 0.04f, 0.06f, 0.85f)), false);
                fill = new InstancedBatch(quad, WorldKit.Flat(Fill), false);
            }
            back.Clear(); fill.Clear();
            var face = cam != null ? cam.transform.rotation : Quaternion.identity;
            var right = face * Vector3.right;
            var c = cur.Enemies;
            for (int slot = 0; slot < c.High; slot++)
            {
                if (!c.Alive[slot]) continue;
                int kind = c.Kind[slot];
                var bar = Kinds != null && kind >= 0 && kind < Kinds.Length ? Kinds[kind] : new KindBar { Top = Height, Width = Width };
                if (c.Hp01[slot] >= 0.999f && !bar.Always) continue;
                WorldKit.Between(prev.Enemies, c, slot, alpha, out float x, out float y, out _);
                if (!view.Contains(new Vector2(x, y)) || !FogRenderer.Revealed(cur, x, y)) continue;
                var at = BarPoint(slot, x, y, ref bar);
                back.Add(Matrix4x4.TRS(at, face, new Vector3(bar.Width + 0.08f, 0.2f, 1)));
                float hp = Mathf.Clamp01(c.Hp01[slot]);
                fill.Add(Matrix4x4.TRS(at - right * (bar.Width * (1 - hp) / 2f) - face * Vector3.forward * 0.01f, face, new Vector3(bar.Width * hp, 0.13f, 1)));
            }
            // The Hearthfire's bar, above the flame, whenever it has taken damage.
            if (cur.HearthMaxHp > 0f && cur.HearthHp < cur.HearthMaxHp - 0.01f)
            {
                var at = WorldKit.ToWorld(cur.HearthX, cur.HearthY, 5.2f);
                float hp = Mathf.Clamp01(cur.HearthHp / cur.HearthMaxHp), w = 3f;
                back.Add(Matrix4x4.TRS(at, face, new Vector3(w + 0.12f, 0.32f, 1)));
                fill.Add(Matrix4x4.TRS(at - right * (w * (1 - hp) / 2f) - face * Vector3.forward * 0.01f, face, new Vector3(w * hp, 0.22f, 1)));
            }
            back.Draw(); fill.Draw();
        }

        // Where an enemy's bar sits: BarGap over the top of its drawn body (the one body box) when the drawer knows it, else at the kind's
        // measured height. 12 Nov: the box alone decides; the old rule took the higher of the box and the kind's crowd height, so the
        // golem (a live model over a tall crowd bake) had its bar 2 m over its head. The parade check reads this same point.
        public const float BarGap = 0.35f;
        public static Vector3 BarPoint(int slot, float x, float y, ref KindBar bar)
        {
            var box = BodyPicks.EnemyBox(slot);
            if (!box.HasValue) return WorldKit.ToWorld(x, y, bar.Top);
            var bb = box.Value;
            bar.Width = Mathf.Clamp(Mathf.Max(bb.size.x, bb.size.z) * 0.9f, 1f, 3f);
            return new Vector3(bb.center.x, bb.max.y + BarGap, bb.center.z);
        }
    }

    // Pooled hit sparks: a fixed number of bursts reused round robin, each a few small balls flying
    // out and shrinking, all drawn in one instanced call. More hits than the pool in one moment just
    // reuse the oldest bursts; nobody can see hundreds of sparks at once anyway.
    public sealed class HitEffects : MonoBehaviour
    {
        const int Pool = 64, Balls = 6;
        public float Life = 0.35f;
        public Color Color = new Color(1f, 0.75f, 0.25f, 0.9f);
        public float Size = 0.16f, Reach = 1.4f, Fall;
        readonly Vector3[] at = new Vector3[Pool];
        readonly float[] born = new float[Pool];
        readonly Vector3[] dirs = new Vector3[Pool * Balls];
        int next;
        InstancedBatch batch;

        void Awake()
        {
            for (int i = 0; i < Pool; i++) born[i] = -10f;
            var r = new System.Random(7);
            for (int i = 0; i < dirs.Length; i++)
                dirs[i] = new Vector3((float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 1.2f - 0.2f, (float)r.NextDouble() * 2 - 1).normalized;
        }

        public void Spawn(Vector3 p) { at[next] = p; born[next] = Time.time; next = (next + 1) % Pool; }

        // One pool of puffs under a parent, with its colour, ball size, how far the balls fly, how fast they fall and how long they last.
        public static HitEffects Make(Transform parent, string name, Color color, float size, float reach, float fall, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<HitEffects>();
            fx.Color = color; fx.Size = size; fx.Reach = reach; fx.Fall = fall; fx.Life = life;
            return fx;
        }

        void LateUpdate()
        {
            if (batch == null) batch = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Sphere), WorldKit.Flat(Color), false);
            batch.Clear();
            float now = Time.time;
            for (int i = 0; i < Pool; i++)
            {
                float k = (now - born[i]) / Life;
                if (k < 0 || k >= 1) continue;
                float dist = Reach * (1 - (1 - k) * (1 - k));
                float size = Size * (1 - k * 0.6f);
                var drop = Vector3.down * Fall * k * k;
                for (int b = 0; b < Balls; b++)
                    batch.Add(Matrix4x4.TRS(at[i] + dirs[i * Balls + b] * dist + drop, Quaternion.identity, Vector3.one * size));
            }
            batch.Draw();
        }
    }

}
