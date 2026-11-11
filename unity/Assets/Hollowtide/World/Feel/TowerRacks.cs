using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A starving tower shows it (design, 10 Nov, "do all of the animation"): a small ammo rack leans on each tower's
    // camera side with six bolts standing in it, and the bolts go as the tower's rack empties (FeelHooks.TowerAmmo,
    // the shots it holds over the most its lines hold): six at full, none when dry. The drooping head is world's
    // (TowerMotion, on IsDry) and the dry click is a SoundPlayer row (TowerDry), so this is only the rack.
    public sealed class TowerRacks
    {
        const int Bolts = 6;
        const float Width = 0.5f, Height = 0.42f, Gap = 0.12f;

        sealed class Rack { public Transform Home, Root; public GameObject[] Bolts; public int Shown = -1; }
        readonly Dictionary<int, Rack> racks = new Dictionary<int, Rack>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly Transform parent;
        static Material wood, bolt;

        public TowerRacks(Transform parent) { this.parent = parent; }

        public void Show()
        {
            seen.Clear();
            foreach (var id in FeelHooks.TowerIds)
            {
                float full = FeelHooks.TowerAmmo(id);
                if (full < 0f) continue;
                var home = FeelHooks.Building(id);
                if (home == null || !home.gameObject.activeInHierarchy || home.localScale.y < 1f) continue;   // fogged or still rising
                var p = home.position;
                if (!FeelHooks.InSight(p.x, p.z)) continue;
                seen.Add(id);
                if (!racks.TryGetValue(id, out var rack) || rack.Home != home)
                {
                    if (rack != null) Object.Destroy(rack.Root.gameObject);
                    racks[id] = rack = Make(home, FeelHooks.BuildingHalf(id));
                }
                int shown = Mathf.CeilToInt(Mathf.Clamp01(full) * Bolts - 0.001f);
                if (shown == rack.Shown) continue;
                rack.Shown = shown;
                for (int b = 0; b < Bolts; b++) rack.Bolts[b].SetActive(b < shown);
            }
            gone.Clear();
            foreach (var id in racks.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { if (racks[id].Root != null) Object.Destroy(racks[id].Root.gameObject); racks.Remove(id); }
        }

        public void Clear()
        {
            foreach (var r in racks.Values) if (r.Root != null) Object.Destroy(r.Root.gameObject);
            racks.Clear();
        }

        // Two posts and a bar on the ground just off the tower's south face (the usual camera's side), the bolts
        // standing in a row behind the bar, points up.
        // Where the tower model has its own quiver (a node named <kind>_quiver, which world hides; 11 Nov, one ammo
        // display per tower), the bolts stand there instead, in a bundle of two rows, with no posts.
        Rack Make(Transform home, float half)
        {
            if (half <= 0f) half = 1f;
            wood ??= WorldKit.Toon(new Color(0.55f, 0.36f, 0.2f), null, 2f);
            bolt ??= WorldKit.Toon(new Color(0.85f, 0.7f, 0.45f), null, 2f);
            var cube = WorldKit.Primitive(PrimitiveType.Cube);
            var root = new GameObject("feel: ammo rack").transform;
            root.SetParent(parent, false);
            var quiver = Quiver(home);
            if (quiver != null)
            {
                root.SetPositionAndRotation(quiver.position, Quaternion.Euler(0f, quiver.eulerAngles.y, 0f));
                var bundle = new GameObject[Bolts];
                for (int b = 0; b < Bolts; b++)
                {
                    float x = ((b % 3) - 1) * 0.07f, z = (b / 3 - 0.5f) * 0.07f;
                    bundle[b] = Box(root, cube, bolt, new Vector3(x, Height * 0.5f, z), new Vector3(0.03f, Height * 0.95f, 0.03f));
                }
                return new Rack { Home = home, Root = root, Bolts = bundle };
            }
            root.position = home.position + Vector3.back * (half + Gap);
            Box(root, cube, wood, new Vector3(-Width / 2f, Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f));
            Box(root, cube, wood, new Vector3(Width / 2f, Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f));
            Box(root, cube, wood, new Vector3(0f, Height * 0.55f, 0f), new Vector3(Width + 0.05f, 0.05f, 0.05f));
            var bolts = new GameObject[Bolts];
            for (int b = 0; b < Bolts; b++)
            {
                float x = Mathf.Lerp(-Width / 2f + 0.07f, Width / 2f - 0.07f, b / (Bolts - 1f));
                bolts[b] = Box(root, cube, bolt, new Vector3(x, Height * 0.5f, 0.05f), new Vector3(0.03f, Height * 0.95f, 0.03f));
            }
            return new Rack { Home = home, Root = root, Bolts = bolts };
        }

        static Transform Quiver(Transform home)
        {
            foreach (var t in home.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("_quiver")) return t;
            return null;
        }

        static GameObject Box(Transform root, Mesh mesh, Material mat, Vector3 at, Vector3 size)
        {
            var go = new GameObject("part");
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
