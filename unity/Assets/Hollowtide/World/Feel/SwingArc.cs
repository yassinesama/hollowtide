using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The hero's axe hits every enemy in a slice in front of him (sim's MeleeSwing, event 51: the arc in degrees,
    // the aim in whole degrees with 0 east and 90 north, the reach in metres). This shows that slice for a moment:
    // a flat warm fan on the ground that sweeps across the slice as the axe comes round (0.12 s) and fades (0.08 s),
    // and a small burst of sparks on each enemy struck in the next moment. Everything is placed from the drawn
    // bodies (the hero's model, the enemy's anchor), never from a ground lookup, so it sits right on high ground.
    public sealed class SwingArc
    {
        const float Sweep = 0.12f, Fade = 0.08f, SparkLife = 0.25f, HitWindow = 0.3f, Inner = 0.55f;
        const int SparkBits = 6, Steps = 16;

        // 14 Nov (design's rule, nothing made or destroyed per event): Fans fan objects are made once and reused, the
        // oldest taken again when all are busy; sparks are no objects at all, only points drawn in one instanced batch.
        const int Fans = 3, MostBits = 60;
        sealed class Fan { public GameObject Go; public Mesh Mesh; public float At = -99f, Aim, Arc, Reach; public bool Busy; }
        struct Bit { public Vector3 Pos, Vel; public float At; }

        readonly Transform parent;
        readonly Fan[] fans = new Fan[Fans];
        readonly List<Bit> bits = new List<Bit>(MostBits);
        InstancedBatch sparks;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        Vector3 swingAt;
        float swingTime = -99f, swingReach;
        static Material fanMat, sparkMat;

        public SwingArc(Transform parent)
        {
            this.parent = parent;
            fanMat ??= WorldKit.NoSnow(WorldKit.Toon(new Color(1f, 0.62f, 0.2f), null, 0f, new Color(1f, 0.5f, 0.15f)));   // deeper amber (12 Nov: cream was pale on the sand)
            sparkMat ??= WorldKit.Toon(new Color(1f, 0.92f, 0.6f), null, 0f, new Color(1f, 0.8f, 0.4f));
            sparks = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), sparkMat, false);
            for (int i = 0; i < Fans; i++)
            {
                var go = new GameObject("feel: swing arc");
                go.transform.SetParent(parent, false);
                var mesh = new Mesh { name = "feel swing arc" };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = fanMat;
                go.SetActive(false);
                fans[i] = new Fan { Go = go, Mesh = mesh };
            }
            FeelHooks.EnemyHit += EnemyHit;
            FeelHooks.MeleeSwing += Swung;
        }

        public void Dispose() { FeelHooks.EnemyHit -= EnemyHit; FeelHooks.MeleeSwing -= Swung; Clear(); }

        // id: the swinger. pos: his sim position, used only when his drawn body is not found.
        public void Swung(int id, Vector3 pos, float aim, float arc, float reach)
        {
            var body = Body(id);
            var at = body != null ? body.position : pos;
            if (!FeelHooks.InSight(at.x, at.z)) return;
            var f = fans[0];
            foreach (var x in fans) { if (!x.Busy) { f = x; break; } if (x.At < f.At) f = x; }
            f.Busy = true; f.At = Time.time; f.Aim = aim; f.Arc = Mathf.Clamp(arc, 10f, 360f); f.Reach = Mathf.Max(0.5f, reach);
            f.Go.transform.position = at + Vector3.up * 0.07f;
            f.Go.SetActive(true);
            Build(f, 0f, 0.05f);
            swingAt = at; swingTime = Time.time; swingReach = f.Reach;
            FeelClips.Event("hero_swing");
        }

        static Transform Body(int id)
        {
            // sim gives the hero's unit id, which may or may not be one of world's unit models: try both
            var unit = SimIds.IsUnit(id) ? FeelHooks.UnitModel(id) : null;
            if (unit != null) return unit;
            return FeelHooks.HeroModel != null ? FeelHooks.HeroModel : FeelHooks.Hero;
        }

        // An enemy hit just after a swing and within its reach (plus a body width) is one the axe struck.
        void EnemyHit(int id, Vector3 from, float amount)
        {
            var enemy = FeelHooks.Creature(id);
            if (enemy == null) return;
            if (Time.time - swingTime > HitWindow)
            {
                // Not the blade: an arrow or bolt. A moment for the sound clips (13 Nov, shift-sound), only near the hero, where the camera is.
                var hero = FeelHooks.HeroModel;
                if (hero != null && (enemy.position - hero.position).sqrMagnitude < 14f * 14f) FeelClips.Event("arrow_hit");
                return;
            }
            var flat = enemy.position - swingAt; flat.y = 0f;
            if (flat.magnitude > swingReach + 1f) return;
            Spark(enemy.position, swingAt);
            FeelClips.Event("sword_hit");   // the blade landing (the swing's own moment is hero_swing, the same tick or just before)
        }

        void Spark(Vector3 enemy, Vector3 hero)
        {
            var away = enemy - hero; away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward;
            var at = enemy + Vector3.up * 1f - away * 0.25f;   // on the side the axe came from, at chest height
            var side = Vector3.Cross(Vector3.up, away);
            for (int i = 0; i < SparkBits && bits.Count < MostBits; i++)
            {
                var vel = away * Random.Range(1.5f, 3f) + side * Random.Range(-1.5f, 1.5f) + Vector3.up * Random.Range(1.5f, 3f);
                bits.Add(new Bit { Pos = at, Vel = vel, At = Time.time });
            }
        }

        public void Tick()
        {
            float now = Time.time, dt = Time.deltaTime;
            foreach (var f in fans)
            {
                if (!f.Busy) continue;
                float t = now - f.At;
                if (t > Sweep + Fade) { f.Busy = false; f.Go.SetActive(false); continue; }
                float lead = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Sweep));
                // once the lead edge is round, the trailing edge follows, so the slice thins away from where the swing began
                float tail = t < Sweep ? 0f : Mathf.Clamp01((t - Sweep) / Fade);
                Build(f, tail, Mathf.Max(lead, tail + 0.01f));
            }
            sparks.Clear();
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                float t = now - b.At;
                if (t > SparkLife) { bits.RemoveAt(i); continue; }
                b.Vel += Vector3.down * 9f * dt;
                b.Pos += b.Vel * dt;
                bits[i] = b;
                sparks.Add(Matrix4x4.TRS(b.Pos, Quaternion.identity, Vector3.one * 0.07f * (1f - t / SparkLife)));
            }
            sparks.Draw();
        }

        public void Clear()
        {
            foreach (var f in fans) { f.Busy = false; f.At = -99f; f.Go.SetActive(false); }
            bits.Clear();
            swingTime = -99f;
        }

        // Fills the slice between from and to (0..1 across the arc, from his left edge round to his right, as a
        // right-handed swing goes). A band from Inner of the reach out to the reach, so the zone's edge reads and his
        // own feet stay clear. Aim: 0 east (+x), 90 north (+z).
        void Build(Fan f, float from, float to)
        {
            verts.Clear(); tris.Clear();
            float left = f.Aim + f.Arc * 0.5f;
            int n = Mathf.Max(1, Mathf.CeilToInt(Steps * (to - from)));
            for (int i = 0; i <= n; i++)
            {
                float a = (left - f.Arc * Mathf.Lerp(from, to, i / (float)n)) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(d * f.Reach); verts.Add(d * f.Reach * Inner);
                if (i == 0) continue;
                int o = (i - 1) * 2;
                // wound so the face points up as the angle falls
                tris.Add(o); tris.Add(o + 2); tris.Add(o + 1);
                tris.Add(o + 1); tris.Add(o + 2); tris.Add(o + 3);
            }
            f.Mesh.Clear();
            f.Mesh.SetVertices(verts);
            f.Mesh.SetTriangles(tris, 0);
            f.Mesh.RecalculateNormals();
            f.Mesh.RecalculateBounds();
        }
    }
}
