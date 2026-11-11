using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Seasons you see (design, 10 Nov, "do all of the animation"): in winter snow falls round the camera's view and
    // each building in sight wears a cap of snow on its top; in autumn orange leaves drift down. World turns the
    // ground white and the trees orange (its own materials); this adds what falls and what settles. All from
    // FeelHooks.Season, so a season change shows at once.
    public sealed class SeasonLooks
    {
        const int Flakes = 260, Leaves = 70;
        const float Box = 22f, Top = 9f;

        readonly InstancedBatch snow, leaves;
        readonly Vector3[] flake = new Vector3[Flakes], leaf = new Vector3[Leaves];
        readonly float[] leafSeed = new float[Leaves];
        readonly Transform parent;
        readonly Dictionary<int, (Transform home, Transform cap)> caps = new Dictionary<int, (Transform, Transform)>();
        readonly HashSet<int> seen = new HashSet<int>(), rising = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        static Material capWhite;

        public SeasonLooks(Transform parent)
        {
            this.parent = parent;
            snow = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.95f, 0.97f, 1f)), false);
            leaves = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.92f, 0.45f, 0.12f)), false);
            var r = new System.Random(11);
            for (int i = 0; i < Flakes; i++) flake[i] = new Vector3((float)r.NextDouble() * Box, (float)r.NextDouble() * Top, (float)r.NextDouble() * Box);
            for (int i = 0; i < Leaves; i++) { leaf[i] = new Vector3((float)r.NextDouble() * Box, (float)r.NextDouble() * Top, (float)r.NextDouble() * Box); leafSeed[i] = (float)r.NextDouble() * 10f; }
        }

        public void Show(Rect view, float dt)
        {
            string season = FeelHooks.Season ?? "";
            bool winter = season == "winter", autumn = season == "autumn";
            // Round the middle of what the camera sees, wrapped in a box that follows it, so nothing pops.
            var mid = new Vector3(view.center.x, 0f, view.center.y);
            float ground = WorldKit.ToWorld(mid.x, mid.z).y;
            var corner = mid - new Vector3(Box / 2f, 0f, Box / 2f);
            if (winter)
            {
                snow.Clear();
                for (int i = 0; i < Flakes; i++)
                {
                    var f = flake[i];
                    f.y -= 1.1f * dt;
                    f.x += 0.25f * dt * Mathf.Sin(i + Time.time * 0.7f);
                    if (f.y < 0f) f.y += Top;
                    flake[i] = f;
                    var at = new Vector3(corner.x + Mathf.Repeat(f.x - corner.x, Box), ground + f.y, corner.z + Mathf.Repeat(f.z - corner.z, Box));
                    snow.Add(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * 0.05f));
                }
                snow.Draw();
            }
            if (autumn)
            {
                leaves.Clear();
                for (int i = 0; i < Leaves; i++)
                {
                    var l = leaf[i];
                    float s = leafSeed[i];
                    l.y -= 0.7f * dt;
                    l.x += 0.6f * dt * Mathf.Sin(s + Time.time * 1.3f);
                    l.z += 0.3f * dt;
                    if (l.y < 0f) l.y += Top;
                    leaf[i] = l;
                    var at = new Vector3(corner.x + Mathf.Repeat(l.x - corner.x, Box), ground + l.y, corner.z + Mathf.Repeat(l.z - corner.z, Box));
                    var turn = Quaternion.Euler(Time.time * 90f + s * 36f, s * 50f, Mathf.Sin(Time.time * 2f + s) * 40f);
                    leaves.Add(Matrix4x4.TRS(at, turn, new Vector3(0.12f, 0.012f, 0.08f)));
                }
                leaves.Draw();
            }
            Caps(winter);
        }

        // A white slab over the top of each building in sight, the size of its top: a cap of settled snow.
        void Caps(bool winter)
        {
            seen.Clear();
            if (winter)
            {
                rising.Clear();
                var sites = FeelHooks.Worksites;
                for (int i = 0; i < sites.Count; i++) if (sites[i].Rising || sites[i].Wrecked) rising.Add(sites[i].BuildingId);
            }
            if (winter)
                foreach (var id in FeelHooks.BuildingIds)
                {
                    if (rising.Contains(id)) continue;   // an unfinished frame or a wreck holds no snow
                    var home = FeelHooks.Building(id);
                    if (home == null || !home.gameObject.activeInHierarchy || home.localScale.y < 1f) continue;
                    var p = home.position;
                    if (!FeelHooks.InSight(p.x, p.z)) continue;
                    seen.Add(id);
                    if (caps.TryGetValue(id, out var c) && c.home == home && c.cap != null) continue;
                    if (c.cap != null) Object.Destroy(c.cap.gameObject);
                    caps[id] = (home, Cap(home, parent));
                }
            gone.Clear();
            foreach (var id in caps.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { if (caps[id].cap != null) Object.Destroy(caps[id].cap.gameObject); caps.Remove(id); }
        }

        // Under feel's own object, not the building (whose turn and scale would bend it), the size of the top of its
        // bounds in world axes; it goes when the building does (the dictionary is checked each frame).
        static Transform Cap(Transform home, Transform parent)
        {
            capWhite ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.40f, 0.43f, 0.50f), null, 2f));   // world's shader snow (11 Nov), so caps and ground snow match
            var b = new Bounds(home.position, Vector3.zero);
            bool any = false;
            foreach (var r in home.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("feel:")) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;   // no particles, lines or trails
                if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000) continue;   // no see-through range cones or glows (11 Nov)
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var go = new GameObject("feel: snow cap");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(b.center.x, b.max.y - 0.04f, b.center.z);   // sunk a little into a peak
            var slab = WorldKit.Primitive(PrimitiveType.Cube);
            go.AddComponent<MeshFilter>().sharedMesh = slab;
            go.AddComponent<MeshRenderer>().sharedMaterial = capWhite;
            // 0.15 m short of each roof edge, so the roof shows at the eaves (11 Nov, world)
            go.transform.localScale = new Vector3(Mathf.Max(0.1f, b.size.x - 0.3f), 0.16f, Mathf.Max(0.1f, b.size.z - 0.3f));
            return go.transform;
        }

        public void Clear()
        {
            foreach (var c in caps.Values) if (c.cap != null) Object.Destroy(c.cap.gameObject);
            caps.Clear();
        }
    }
}
