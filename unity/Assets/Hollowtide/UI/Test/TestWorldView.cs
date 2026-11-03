using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI.Test
{
    // Plain coloured blocks for the UI test scene only, so there is something under the UI.
    // The real look is shift-world's job; nothing here ships in the game.
    public class TestWorldView : MonoBehaviour
    {
        public FakeGame game;
        public UiCatalog catalog;
        public System.Func<Vector2, bool> IsSeen;   // the same test the UI uses
        readonly Dictionary<int, GameObject> byId = new Dictionary<int, GameObject>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<GameObject> enemyPool = new List<GameObject>();
        readonly List<GameObject> unitPool = new List<GameObject>();
        Material baseMat;
        GameObject hero;
        readonly List<GameObject> heroStack = new List<GameObject>();

        static readonly Dictionary<string, Color> NodeColors = new Dictionary<string, Color>
        {
            { "woods", new Color(0.18f, 0.42f, 0.16f) }, { "quarry", new Color(0.6f, 0.6f, 0.62f) }, { "iron", new Color(0.55f, 0.3f, 0.2f) },
            { "coal", new Color(0.12f, 0.12f, 0.14f) }, { "lapis", new Color(0.2f, 0.35f, 0.85f) }, { "copper", new Color(0.85f, 0.45f, 0.15f) },
        };

        GameObject Prim(PrimitiveType t, Color c, string name)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            // The builder's toon shader (it lives in Resources, so it is always in the build).
            // The primitives' default material is the old built in kind and draws pink under URP.
            if (baseMat == null)
            {
                var toon = Shader.Find("Hollowtide/Toon");
                baseMat = toon != null ? new Material(toon) : r.sharedMaterial;
                Shader.SetGlobalColor("_HollowtideAmbient", new Color(0.45f, 0.45f, 0.5f));
            }
            var m = new Material(baseMat);
            m.SetColor("_BaseColor", c); m.color = c;
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", t == PrimitiveType.Cube && name != "ground" && name != "belt" ? 3f : 0f);
            r.sharedMaterial = m;
            go.transform.SetParent(transform, false);
            return go;
        }

        void Start()
        {
            var ground = Prim(PrimitiveType.Cube, new Color(0.36f, 0.5f, 0.26f), "ground");
            ground.transform.localScale = new Vector3(200, 0.2f, 200);
            ground.transform.position = new Vector3(0, -0.1f, 0);
            var fog = Prim(PrimitiveType.Cylinder, new Color(0.45f, 0.58f, 0.32f), "revealed");
            fog.transform.localScale = new Vector3(game.RevealRadius * 2, 0.01f, game.RevealRadius * 2);
            fog.transform.position = new Vector3(0, 0.005f, 0);
            var s = game.State;
            foreach (var n in s.nodes)
            {
                var go = Prim(PrimitiveType.Cylinder, NodeColors.TryGetValue(n.kind, out var c) ? c : Color.gray, "node " + n.kind);
                go.transform.position = Ghost.Ground(n.pos, 0.15f);
                go.transform.localScale = new Vector3(n.radius * 2, 0.15f, n.radius * 2);
            }
            var fire = Prim(PrimitiveType.Cylinder, new Color(1f, 0.5f, 0.1f), "hearthfire");
            fire.transform.position = Ghost.Ground(s.hearthfire.pos, 1f);
            fire.transform.localScale = new Vector3(3, 1, 3);
            foreach (var r in s.rifts)
            {
                var go = Prim(PrimitiveType.Cylinder, new Color(0.45f, 0.1f, 0.55f), "rift");
                go.transform.position = Ghost.Ground(r.pos, 0.2f);
                go.transform.localScale = new Vector3(5, 0.2f, 5);
            }
            foreach (var o in s.outposts)
            {
                var go = Prim(PrimitiveType.Cube, new Color(0.55f, 0.45f, 0.3f), "outpost");
                go.transform.position = Ghost.Ground(o.pos, 1f);
                go.transform.localScale = new Vector3(2.5f, 2f, 2.5f);
            }
        }

        void LateUpdate()
        {
            var s = game.State;
            seen.Clear();
            foreach (var b in s.buildings)
            {
                seen.Add(b.id);
                if (byId.ContainsKey(b.id)) continue;
                var row = catalog.Row(b.kind);
                float size = row != null ? row.size : 2f, h = row != null ? row.height : 2f;
                var go = Prim(PrimitiveType.Cube, row != null ? row.icon : Color.gray, b.kind);
                go.transform.position = Ghost.Ground(b.pos, h / 2f);
                go.transform.localScale = new Vector3(size * 0.9f, h, size * 0.9f);
                byId[b.id] = go;
            }
            foreach (var b in s.belts)
            {
                seen.Add(b.id);
                if (byId.ContainsKey(b.id)) continue;
                var go = Prim(PrimitiveType.Cube, new Color(0.25f, 0.2f, 0.16f), "belt");
                Segment(go.transform, b.from, b.to, 0.6f, 0.12f);
                byId[b.id] = go;
            }
            foreach (var w in s.walls)
            {
                seen.Add(w.id);
                if (byId.ContainsKey(w.id)) continue;
                var go = Prim(PrimitiveType.Cube, w.kind == "stone" ? new Color(0.55f, 0.55f, 0.58f) : new Color(0.5f, 0.33f, 0.18f), "wall");
                Segment(go.transform, w.from, w.to, 0.5f, 1.4f);
                byId[w.id] = go;
            }
            var gone = new List<int>();
            foreach (var kv in byId) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(byId[id]); byId.Remove(id); }

            if (hero == null) { hero = Prim(PrimitiveType.Capsule, new Color(1f, 0.8f, 0.2f), "hero"); hero.transform.localScale = new Vector3(1f, 1.1f, 1f); }
            hero.SetActive(!s.hero.dead);
            hero.transform.position = Ghost.Ground(s.hero.pos, 1.1f);
            while (heroStack.Count < s.hero.stackMax) { var c = Prim(PrimitiveType.Cube, Color.white, "stack"); c.transform.localScale = Vector3.one * 0.35f; heroStack.Add(c); }
            for (int i = 0; i < heroStack.Count; i++)
            {
                bool on = !s.hero.dead && i < s.hero.stackCount && s.hero.stackItem != null;
                if (heroStack[i].activeSelf != on) heroStack[i].SetActive(on);
                if (!on) continue;
                heroStack[i].transform.position = Ghost.Ground(s.hero.pos - new Vector2(0, 0.45f), 1.4f + i * 0.36f);
                var m = heroStack[i].GetComponent<Renderer>().sharedMaterial;
                var col = catalog.ItemColor(s.hero.stackItem);
                m.SetColor("_BaseColor", col); m.color = col;
            }

            Actors(s.enemies, s.enemyCount, enemyPool, new Color(0.85f, 0.2f, 0.2f));
            Actors(s.units, s.unitCount, unitPool, new Color(0.25f, 0.45f, 0.95f));
        }

        void Actors(UiActor[] a, int count, List<GameObject> pool, Color c)
        {
            while (pool.Count < count) { var go = Prim(PrimitiveType.Capsule, c, "actor"); go.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f); pool.Add(go); }
            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < count && (IsSeen == null || IsSeen(a[i].pos));
                if (pool[i].activeSelf != on) pool[i].SetActive(on);
                if (on) pool[i].transform.position = Ghost.Ground(a[i].pos, 0.8f);
            }
        }

        static void Segment(Transform t, Vector2 a, Vector2 b, float w, float h)
        {
            var d = b - a;
            t.position = Ghost.Ground((a + b) / 2f, h / 2f);
            t.rotation = Quaternion.Euler(0, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0);
            t.localScale = new Vector3(d.magnitude + w, h, w);
        }
    }
}
