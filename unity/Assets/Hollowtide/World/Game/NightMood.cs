using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Night as a mood (design, 10 Nov "The glowing side"): from dusk the base lights up. A torch burns on every gate
    // (one each side) and on every few wall pieces, with a warm pool on the ground under it; each standing tower
    // throws a soft cone of light from its top onto the ground, toward what it aims at, straight down when idle.
    // All of it fades in over dusk and out at dawn (Amount: 0 day, 1 full night). Nothing is made per thing: the
    // flames and pools are ground marks, the cones one instanced batch.
    public sealed class NightMood : MonoBehaviour
    {
        // A torch every TorchEvery wall pieces (gates always), TorchUp metres above the ground on a post.
        const int TorchEvery = 3;
        const float TorchUp = 1.9f, FlameSize = 0.55f, PoolSize = 3.2f;
        // A tower's cone: from its top to a pool ConeReach metres out toward its target, ConeWide across.
        const float ConeReach = 4f, ConeWide = 4.5f, ConeAlpha = 0.022f, PoolAlpha = 0.14f;   // 11 Nov: 25 cones made one muddy sheet; fainter, and only while aiming   // halved after the 10 Nov picture: it read as a flat yellow shape
        const float FadeSeconds = 3f;

        public IReadOnlyList<string> WallNames, BuildingNames;
        public GroundMarks Marks;
        // 0 by day, 1 at full night; dusk counts as night coming (it eases in over FadeSeconds).
        public static float Amount { get; private set; }
        InstancedBatch cones;

        public void Show(RenderSnapshot s, BuildingRenderer buildings, Camera cam)
        {
            float want = s.Phase >= 1 ? 1f : 0f;
            Amount = Mathf.MoveTowards(Amount, want, Time.deltaTime / FadeSeconds);
            if (Amount <= 0.01f || Marks == null || cam == null) return;
            var seen = WorldKit.GroundRect(cam);
            float t = Time.time;

            for (int i = 0; i < s.WallCount; i++)
            {
                string kind = WallNames != null && s.WallKind[i] >= 0 && s.WallKind[i] < WallNames.Count ? WallNames[s.WallKind[i]] : "";
                bool gate = WallRenderer.IsGate(kind);
                if (!gate && s.WallId[i] % TorchEvery != 0) continue;
                if (s.WallHp01[i] <= 0f) continue;
                var a = new Vector2(s.WallFromX[i], s.WallFromY[i]);
                var b = new Vector2(s.WallToX[i], s.WallToY[i]);
                if (!seen.Contains(a) && !seen.Contains(b)) continue;
                if (gate) { Torch(a, i, t); Torch(b, i + 7, t); }
                else Torch(a, i, t);
            }

            // Tower light cones and their pools were removed (Yassine, 11 Nov: "that's a stupid addition"); the torches stay.
        }

        void Torch(Vector2 at, int seed, float t)
        {
            var foot = WorldKit.ToWorld(at.x, at.y);
            float flick = 0.85f + 0.2f * Mathf.Sin(t * 11f + seed * 1.3f) + 0.08f * Mathf.Sin(t * 23f + seed);
            Marks.Now(GroundMarks.Kind.Flame, foot + Vector3.up * TorchUp, FlameSize * flick, 0.95f * Amount);
            Marks.Now(GroundMarks.Kind.WarmGlow, foot + Vector3.up * 0.03f, PoolSize * (0.95f + 0.05f * flick), 0.5f * Amount);
        }

        // A cone with its tip at the origin opening down to a unit-wide ring at y = -1, open at the bottom.
        static Mesh ConeMesh()
        {
            const int Sides = 16;
            var points = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int k = 0; k < Sides; k++)
            {
                float a = k * Mathf.PI * 2f / Sides;
                points.Add(new Vector3(Mathf.Cos(a) * 0.5f, -1f, Mathf.Sin(a) * 0.5f));
            }
            for (int k = 0; k < Sides; k++)
            {
                int p = 1 + k, q = 1 + (k + 1) % Sides;
                tris.Add(0); tris.Add(q); tris.Add(p);   // outside
                tris.Add(0); tris.Add(p); tris.Add(q);   // inside, seen from above through the open side
            }
            var m = new Mesh { name = "tower light cone" };
            m.SetVertices(points);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
