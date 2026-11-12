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

        sealed class Fan { public GameObject Go; public Mesh Mesh; public float At, Aim, Arc, Reach; }
        sealed class Bit { public GameObject Go; public Vector3 Vel; public float At; }

        readonly Transform parent;
        readonly List<Fan> fans = new List<Fan>();
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        Vector3 swingAt;
        float swingTime = -99f, swingReach;
        static Material fanMat, sparkMat;
        static Mesh cube;

        public SwingArc(Transform parent)
        {
            this.parent = parent;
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
            fanMat ??= WorldKit.NoSnow(WorldKit.Toon(new Color(1f, 0.62f, 0.2f), null, 0f, new Color(1f, 0.5f, 0.15f)));   // deeper amber (12 Nov: cream was pale on the sand)
            var go = new GameObject("feel: swing arc");
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.07f;
            var mesh = new Mesh { name = "feel swing arc" };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = fanMat;
            var f = new Fan { Go = go, Mesh = mesh, At = Time.time, Aim = aim, Arc = Mathf.Clamp(arc, 10f, 360f), Reach = Mathf.Max(0.5f, reach) };
            Build(f, 0f, 0.05f);
            fans.Add(f);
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
            if (Time.time - swingTime > HitWindow) return;
            var enemy = FeelHooks.Creature(id);
            if (enemy == null) return;
            var flat = enemy.position - swingAt; flat.y = 0f;
            if (flat.magnitude > swingReach + 1f) return;
            Spark(enemy.position, swingAt);
        }

        void Spark(Vector3 enemy, Vector3 hero)
        {
            sparkMat ??= WorldKit.Toon(new Color(1f, 0.92f, 0.6f), null, 0f, new Color(1f, 0.8f, 0.4f));
            cube ??= Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var away = enemy - hero; away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward;
            var at = enemy + Vector3.up * 1f - away * 0.25f;   // on the side the axe came from, at chest height
            var side = Vector3.Cross(Vector3.up, away);
            for (int i = 0; i < SparkBits; i++)
            {
                var go = new GameObject("feel: hit spark");
                go.transform.SetParent(parent, false);
                go.transform.position = at;
                go.transform.localScale = Vector3.one * 0.07f;
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                go.AddComponent<MeshRenderer>().sharedMaterial = sparkMat;
                var vel = away * Random.Range(1.5f, 3f) + side * Random.Range(-1.5f, 1.5f) + Vector3.up * Random.Range(1.5f, 3f);
                bits.Add(new Bit { Go = go, Vel = vel, At = Time.time });
            }
        }

        public void Tick()
        {
            float now = Time.time, dt = Time.deltaTime;
            for (int i = fans.Count - 1; i >= 0; i--)
            {
                var f = fans[i];
                float t = now - f.At;
                if (t > Sweep + Fade) { Object.Destroy(f.Mesh); Object.Destroy(f.Go); fans.RemoveAt(i); continue; }
                float lead = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Sweep));
                // once the lead edge is round, the trailing edge follows, so the slice thins away from where the swing began
                float tail = t < Sweep ? 0f : Mathf.Clamp01((t - Sweep) / Fade);
                Build(f, tail, Mathf.Max(lead, tail + 0.01f));
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                float t = now - b.At;
                if (t > SparkLife) { Object.Destroy(b.Go); bits.RemoveAt(i); continue; }
                b.Vel += Vector3.down * 9f * dt;
                b.Go.transform.position += b.Vel * dt;
                b.Go.transform.localScale = Vector3.one * 0.07f * (1f - t / SparkLife);
            }
        }

        public void Clear()
        {
            foreach (var f in fans) { Object.Destroy(f.Mesh); Object.Destroy(f.Go); }
            foreach (var b in bits) Object.Destroy(b.Go);
            fans.Clear(); bits.Clear();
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
