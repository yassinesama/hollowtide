using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Content's detail props (a98ba55: grass tufts, flowers, pebbles, logs, reeds at the shores, bones and dead trees
    // in the blight): drawn instanced, one batch a kind, no GameObject and no collider per prop. Only what is in view
    // is drawn, and a prop under a building, belt or wall placed later is hidden (a 1 m grid of what stands, redone
    // twice a second). The phone draws every other prop.
    public sealed class PropLayer
    {
        sealed class Kind { public InstancedBatch Batch; public Matrix4x4 Local = Matrix4x4.identity; public readonly List<(Vector2 at, Matrix4x4 m)> Items = new List<(Vector2, Matrix4x4)>(); }
        readonly List<Kind> kinds = new List<Kind>();
        public int Drawn { get; private set; }

        // The 1 m grid of covered cells, over the map.
        float originX, originY; int gw, gh;
        bool[] covered = new bool[0];
        float coverAt = -9f;
        const float CoverEvery = 0.5f;

        public void Build(MapView map)
        {
            kinds.Clear();
            if (map.Props.Count == 0) return;
            var mat = Oak.Palette();
            foreach (var name in map.PropKinds)
            {
                var file = "prop_" + name;
                // The mesh with its place in the file (an import may turn or scale the node), applied under every item.
                var mf = MeshOf(file);
                var root = ArtTable.Model(file);
                kinds.Add(new Kind
                {
                    Batch = mf != null ? new InstancedBatch(mf.sharedMesh, mat, false) : null,
                    Local = mf != null && root != null ? root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix : Matrix4x4.identity,
                });
            }
            bool phone = Application.platform == RuntimePlatform.WebGLPlayer;
            for (int i = 0; i < map.Props.Count; i++)
            {
                if (phone && (i & 1) == 1) continue;
                var (k, x, y, yaw, scale) = map.Props[i];
                if (k < 0 || k >= kinds.Count || kinds[k].Batch == null) continue;
                var m = Matrix4x4.TRS(WorldKit.ToWorld(x, y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale) * kinds[k].Local;
                kinds[k].Items.Add((new Vector2(x, y), m));
            }
            originX = -map.Width / 2f; originY = -map.Height / 2f;
            gw = Mathf.CeilToInt(map.Width); gh = Mathf.CeilToInt(map.Height);
            covered = new bool[gw * gh];
            coverAt = -9f;
        }

        // The node named like the file (content: one mesh named prop_<kind>), else the first mesh in it.
        static MeshFilter MeshOf(string file)
        {
            var prefab = ArtTable.Model(file);
            if (prefab == null) return null;
            var named = Oak.Find(prefab.transform, file);
            var mf = named != null ? named.GetComponent<MeshFilter>() : null;
            if (mf == null) mf = prefab.GetComponentInChildren<MeshFilter>();
            return mf != null && mf.sharedMesh != null ? mf : null;
        }

        public void Show(RenderSnapshot s, Camera cam)
        {
            if (kinds.Count == 0) return;
            if (Time.time - coverAt >= CoverEvery) { coverAt = Time.time; Cover(s); }
            var view = WorldKit.GroundRect(cam, 2f);
            int drawn = 0;
            foreach (var k in kinds)
            {
                if (k.Batch == null) continue;
                k.Batch.Clear();
                foreach (var (at, m) in k.Items)
                {
                    if (!view.Contains(at) || Covered(at.x, at.y)) continue;
                    k.Batch.Add(m); drawn++;
                }
                k.Batch.Draw();
            }
            Drawn = drawn;
        }

        bool Covered(float x, float y)
        {
            int cx = (int)(x - originX), cy = (int)(y - originY);
            return cx >= 0 && cy >= 0 && cx < gw && cy < gh && covered[cy * gw + cx];
        }

        void Mark(float x, float y, float r)
        {
            int x0 = (int)(x - r - originX), x1 = (int)(x + r - originX), y0 = (int)(y - r - originY), y1 = (int)(y + r - originY);
            for (int cy = Mathf.Max(0, y0); cy <= Mathf.Min(gh - 1, y1); cy++)
                for (int cx = Mathf.Max(0, x0); cx <= Mathf.Min(gw - 1, x1); cx++) covered[cy * gw + cx] = true;
        }

        void Line(float ax, float ay, float bx, float by, float r)
        {
            float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f));
            for (int i = 0; i <= steps; i++) { float t = i / (float)steps; Mark(ax + (bx - ax) * t, ay + (by - ay) * t, r); }
        }

        void Cover(RenderSnapshot s)
        {
            System.Array.Clear(covered, 0, covered.Length);
            for (int i = 0; i < s.BuildingCount; i++) Mark(s.BuildingX[i], s.BuildingY[i], (s.BuildingHalf[i] > 0f ? s.BuildingHalf[i] : 1f) + 0.3f);
            for (int i = 0; i < s.BeltCount; i++) Line(s.BeltFromX[i], s.BeltFromY[i], s.BeltToX[i], s.BeltToY[i], 0.6f);
            for (int i = 0; i < s.WallCount; i++) Line(s.WallFromX[i], s.WallFromY[i], s.WallToX[i], s.WallToY[i], 0.7f);
        }
    }
}
