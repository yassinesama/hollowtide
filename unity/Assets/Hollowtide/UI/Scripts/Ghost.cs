using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // See through boxes on the ground: the placement ghost, belt and wall lines while drawing,
    // the dismantle highlight and the selection marker. A small pool, reused every frame.
    public class Ghost
    {
        readonly Transform root;
        readonly List<(Transform t, Material m)> pieces = new List<(Transform, Material)>();
        readonly Mesh cube;
        readonly Shader shader;
        int used;

        // Pieces drawn over everything, belts and buildings included: the ghost's arrows.
        public Ghost Over { get; private set; }

        readonly bool overAll;

        public Ghost(string name) : this(name, "Hollowtide/Glow") { Over = new Ghost(name + "Over", "Hollowtide/GhostOver"); }

        // Every piece drawn over the world, cliffs included (11 Nov, the valley's 6 m walls): the
        // selection marks, so a selected unit at the foot of a cliff still shows its square.
        public static Ghost OnTop(string name) => new Ghost(name, "Hollowtide/GhostOver");

        Ghost(string name, string shaderName)
        {
            root = new GameObject(name).transform;
            overAll = shaderName == "Hollowtide/GhostOver";
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Hollowtide/Glow");
            if (shader == null) shader = Shader.Find("UI/Default");
        }

        public void Begin() { used = 0; Over?.Begin(); }

        // center and size in Unity metres, yaw in Unity degrees around up.
        public void Box(Vector3 center, Vector3 size, float yaw, Color color)
        {
            if (used == pieces.Count)
            {
                var go = new GameObject("piece");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                var m = new Material(shader);
                m.renderQueue = 3100;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pieces.Add((go.transform, m));
            }
            var (t, mat) = pieces[used++];
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            t.position = center; t.localScale = size; t.rotation = Quaternion.Euler(0, yaw, 0);
            if (overAll) mat.renderQueue = 4000 + used;   // drawn in call order: an arrow's dark edge, then the arrow
            mat.SetColor("_BaseColor", color);
            mat.color = color;
        }

        // A flat bar on the ground from a to b (sim metres).
        public void Bar(Vector2 a, Vector2 b, float width, float height, Color color)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) { Box(Ground(a, height / 2f), new Vector3(width, height, width), 0, color); return; }
            float yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Box(Ground((a + b) / 2f, height / 2f), new Vector3(len + width, height, width), yaw, color);
        }

        // A square outline on the ground, for selection and dismantle.
        public void Square(Vector2 c, float side, Color color)
        {
            float h = side / 2f, w = 0.12f;
            Bar(c + new Vector2(-h, -h), c + new Vector2(h, -h), w, 0.06f, color);
            Bar(c + new Vector2(-h, h), c + new Vector2(h, h), w, 0.06f, color);
            Bar(c + new Vector2(-h, -h), c + new Vector2(-h, h), w, 0.06f, color);
            Bar(c + new Vector2(h, -h), c + new Vector2(h, h), w, 0.06f, color);
        }

        // A round outline on the ground: an attacked enemy (13 Nov).
        public void Ring(Vector2 c, float r, Color color)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Bar(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, 0.12f, 0.06f, color);
            }
        }

        public void End()
        {
            Over?.End();
            for (int i = used; i < pieces.Count; i++)
                if (pieces[i].t.gameObject.activeSelf) pieces[i].t.gameObject.SetActive(false);
        }

        // The ground's height under a point (11 Nov, the valley's high ground is 3 m up): set by the
        // world (WorldKit), unset means flat ground at 0. Every ghost, mark, bar and float stands on it.
        public static System.Func<Vector2, float> HeightAt;
        public static Vector3 Ground(Vector2 p, float y = 0f) => new Vector3(p.x, (HeightAt != null ? HeightAt(p) : 0f) + y, p.y);
    }
}
