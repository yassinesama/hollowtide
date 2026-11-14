using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A starving tower shows it (design, 10 Nov, "do all of the animation"): a small ammo rack leans on each tower's
    // camera side with six bolts standing in it, and the bolts go as the tower's rack empties (FeelHooks.TowerAmmo,
    // the shots it holds over the most its lines hold): six at full, none when dry. The drooping head is world's
    // (TowerMotion, on IsDry) and the dry click is a SoundPlayer row (TowerDry), so this is only the rack.
    // Drawn, not built (14 Nov, design's perf breakdown: 191 rack parts, one object and one draw call each, for every
    // tower the fog showed, on screen or not): each rack's pieces are worked out once per tower as matrices, and every
    // frame the racks on the camera's ground view go into two instanced batches, wood and bolts, two draw calls in all.
    public sealed class TowerRacks
    {
        const int Bolts = 6;
        const float Width = 0.5f, Height = 0.42f, Gap = 0.12f;

        sealed class Rack { public Transform Home; public Vector3 At; public Matrix4x4[] Wood; public Matrix4x4[] Bolts; }
        readonly Dictionary<int, Rack> racks = new Dictionary<int, Rack>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        static Material wood, bolt;
        InstancedBatch woods, bolts;

        public TowerRacks(Transform parent) { }

        public void Show(Rect view)
        {
            if (woods == null)
            {
                wood ??= WorldKit.Toon(new Color(0.55f, 0.36f, 0.2f), null, 2f);
                bolt ??= WorldKit.Toon(new Color(0.85f, 0.7f, 0.45f), null, 2f);
                var cube = WorldKit.Primitive(PrimitiveType.Cube);
                woods = new InstancedBatch(cube, wood, true);
                bolts = new InstancedBatch(cube, bolt, true);
            }
            woods.Clear(); bolts.Clear();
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
                if (!racks.TryGetValue(id, out var rack) || rack.Home != home || rack.At != p)
                    racks[id] = rack = Make(home, FeelHooks.BuildingHalf(id));
                if (!view.Contains(new Vector2(p.x, p.z))) continue;   // kept, not drawn, while off screen
                int shown = Mathf.CeilToInt(Mathf.Clamp01(full) * Bolts - 0.001f);
                for (int w = 0; w < rack.Wood.Length; w++) woods.Add(rack.Wood[w]);
                for (int b = 0; b < shown; b++) bolts.Add(rack.Bolts[b]);
            }
            gone.Clear();
            foreach (var id in racks.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) racks.Remove(id);
            woods.Draw(); bolts.Draw();
        }

        public void Clear() => racks.Clear();

        // Two posts and a bar on the ground just off the tower's south face (the usual camera's side), the bolts
        // standing in a row behind the bar, points up.
        // Where the tower model has its own quiver (a node named <kind>_quiver, which world hides; 11 Nov, one ammo
        // display per tower), the bolts stand there instead, in a bundle of two rows, with no posts.
        static Rack Make(Transform home, float half)
        {
            if (half <= 0f) half = 1f;
            var quiver = Quiver(home);
            var bolts = new Matrix4x4[Bolts];
            if (quiver != null)
            {
                var place = Matrix4x4.TRS(quiver.position, Quaternion.Euler(0f, quiver.eulerAngles.y, 0f), Vector3.one);
                for (int b = 0; b < Bolts; b++)
                {
                    float x = ((b % 3) - 1) * 0.07f, z = (b / 3 - 0.5f) * 0.07f;
                    bolts[b] = place * Part(new Vector3(x, Height * 0.5f, z), new Vector3(0.03f, Height * 0.95f, 0.03f));
                }
                return new Rack { Home = home, At = home.position, Wood = new Matrix4x4[0], Bolts = bolts };
            }
            var at = Matrix4x4.Translate(home.position + Vector3.back * (half + Gap));
            var woodParts = new[]
            {
                at * Part(new Vector3(-Width / 2f, Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f)),
                at * Part(new Vector3(Width / 2f, Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f)),
                at * Part(new Vector3(0f, Height * 0.55f, 0f), new Vector3(Width + 0.05f, 0.05f, 0.05f)),
            };
            for (int b = 0; b < Bolts; b++)
            {
                float x = Mathf.Lerp(-Width / 2f + 0.07f, Width / 2f - 0.07f, b / (Bolts - 1f));
                bolts[b] = at * Part(new Vector3(x, Height * 0.5f, 0.05f), new Vector3(0.03f, Height * 0.95f, 0.03f));
            }
            return new Rack { Home = home, At = home.position, Wood = woodParts, Bolts = bolts };
        }

        static Matrix4x4 Part(Vector3 at, Vector3 size) => Matrix4x4.TRS(at, Quaternion.identity, size);

        static Transform Quiver(Transform home)
        {
            foreach (var t in home.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("_quiver")) return t;
            return null;
        }
    }
}
