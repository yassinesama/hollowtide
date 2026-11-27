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
        sealed class Kind
        {
            public InstancedBatch Batch; public Matrix4x4 Local = Matrix4x4.identity; public readonly List<(Vector2 at, Matrix4x4 m)> Items = new List<(Vector2, Matrix4x4)>();
            // 16 Nov, the abbey's decoration: a "decor_<file>" kind is a KayKit model of several meshes (Resources/Decor), each its own
            // batch drawn with its pack's own picture; Batch above is then the first of them.
            public readonly List<(InstancedBatch batch, Matrix4x4 local)> More = new List<(InstancedBatch, Matrix4x4)>();
            // Big pieces (an arch, a tree) stand on the ground under buildings: they are never hidden by a building placed later.
            public bool Big;
        }
        readonly List<Kind> kinds = new List<Kind>();
        public int Drawn { get; private set; }
        public static int SkippedAtEdges;
        public static int DecorPinesSkipped, DecorPinesDrawn;   // checks: decorative pines the map lists and the game leaves out (drawn: always 0)   // checks: props left out for standing at a cliff's edge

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
                if (name.StartsWith("decor_")) { kinds.Add(Decor(name.Substring(6))); continue; }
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
                if (k >= 0 && k < map.PropKinds.Count && map.PropKinds[k] == "decor_saint") yaw = 180f;   // the saint faces the camera's usual side
                if (k < 0 || k >= kinds.Count || kinds[k].Batch == null) continue;
                // 19 Nov (Yassine: "all the sapin you've had as decoration can go"): no decorative pine, fir or conifer is drawn, whatever
                // the map still lists; the trees he cuts are wood nodes, drawn elsewhere, and stay.
                string kn = map.PropKinds[k];
                if (kn.Contains("pine") || kn.Contains("fir") || kn.Contains("conifer")) { DecorPinesSkipped++; continue; }
                // 19 Nov (Yassine: grass hovering over the cliff): no tuft, flower or stone within a cell of a change of floor.
                float hHere = Ground.At(x, y);
                bool nearEdge = false;
                for (int e = 0; e < 8 && !nearEdge; e++) { float a = e * Mathf.PI / 4f; nearEdge = Mathf.Abs(Ground.At(x + Mathf.Cos(a) * 1.1f, y + Mathf.Sin(a) * 1.1f) - hHere) > 0.3f; }
                if (nearEdge) { SkippedAtEdges++; continue; }
                var m = Matrix4x4.TRS(WorldKit.ToWorld(x, y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
                kinds[k].Items.Add((new Vector2(x, y), kinds[k].More.Count > 0 ? m : m * kinds[k].Local));
            }
            originX = -map.Width / 2f; originY = -map.Height / 2f;
            gw = Mathf.CeilToInt(map.Width); gh = Mathf.CeilToInt(map.Height);
            covered = new bool[gw * gh];
            coverAt = -9f;
        }

        // A decoration model from Resources/Decor (KayKit packs, CC0): every mesh in it, each with its own place in the file and its own
        // pack picture (the halloween atlas, the dungeon atlas), drawn with our toon over it in one instanced batch per mesh.
        // 16 Nov, design after the first abbey pictures: the rim pines were far too big and baked orange. A "decor_tree_pine_*" kind is
        // now the clearing's own pine (Hex/tree_single_A or B, the hexagon atlas) at the clearing pines' heights (3.6, 2.8, 2.0 m),
        // and its leaves follow the season like theirs: its material is in LeafMaterials, which WorldGame tints with the season
        // (white in summer, the autumn tint in autumn), one value for every tree.
        public static readonly List<Material> LeafMaterials = new List<Material>();
        static readonly Dictionary<string, (string model, float height)> Pines = new Dictionary<string, (string, float)>
        {
            ["tree_pine_orange_large"] = ("tree_single_A", 3.6f), ["tree_pine_orange_medium"] = ("tree_single_B", 2.8f), ["tree_pine_orange_small"] = ("tree_single_A", 2.0f),
            ["tree_pine_large"] = ("tree_single_A", 3.6f), ["tree_pine_medium"] = ("tree_single_B", 2.8f), ["tree_pine_small"] = ("tree_single_A", 2.0f),
        };
        static Texture hexTexture;

        // The bone turrets' glow: one material of its own (not the shared boss glow), its emission breathed gently by Pulse.
        static Material turretGlow;
        static Material TurretGlow() => turretGlow ??= new Material(WorldKit.SharedToon(new Color(0.45f, 0.8f, 1f), null, 0f, new Color(0.4f, 0.75f, 1.4f))) { name = "bone turret glow", enableInstancing = true };
        /// <summary>Once a frame from the world: the turret glow breathes between 70 and 130 percent, about every 2.5 s.</summary>
        public static void Pulse()
        {
            if (turretGlow == null) return;
            float k = 1f + 0.3f * Mathf.Sin(Time.time * 2.5f);
            turretGlow.SetColor("_EmissionColor", new Color(0.4f, 0.75f, 1.4f) * k);
        }

        // 16 Nov, the abbey sketch's "colossal stone saint": the robed skeleton mage (Characters/Skeleton_Mage, the KayKit pack),
        // its hood reading as a robe from above, baked once into a still mesh at map build and drawn in stone grey, 9 m tall.
        static Kind Saint()
        {
            var k = new Kind { Big = true };
            var prefab = Resources.Load<GameObject>("Characters/Skeleton_Mage");
            if (prefab == null) { Debug.LogWarning("props: no Skeleton_Mage for the saint"); return k; }
            var inst = Object.Instantiate(prefab, new Vector3(0f, -2000f, 0f), Quaternion.identity);
            var stone = WorldKit.SharedToon(new Color(0.62f, 0.62f, 0.6f), null, 3f);
            var parts = new List<(Mesh mesh, Matrix4x4 local)>();
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh { name = "saint " + smr.name };
                var local = inst.transform.worldToLocalMatrix * EnemyPresence.BakeDrawn(smr, mesh);
                parts.Add((mesh, local));
                var b = mesh.bounds;
                top = Mathf.Max(top, local.MultiplyPoint3x4(b.max).y); bottom = Mathf.Min(bottom, local.MultiplyPoint3x4(b.min).y);
            }
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.GetComponent<Renderer>() != null && mf.GetComponent<Renderer>().enabled)
                {
                    var local = inst.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    parts.Add((mf.sharedMesh, local));
                }
            Object.Destroy(inst);
            float fit = top > bottom ? 9f / (top - bottom) : 1f;
            // design, after the first pictures (from above it read as a pale boulder): the figure stands on a stone plinth 2 m high,
            // holds a tall staff at its right, and faces the camera's usual side (south, Build turns every saint item to it).
            const float Plinth = 2f;
            foreach (var (mesh, local) in parts)
                k.More.Add((new InstancedBatch(mesh, stone, true), Matrix4x4.Translate(Vector3.up * Plinth) * Matrix4x4.Scale(Vector3.one * fit) * Matrix4x4.Translate(Vector3.down * bottom) * local));
            var darker = WorldKit.SharedToon(new Color(0.48f, 0.47f, 0.46f), null, 3f);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            if (cube != null)
            {
                k.More.Add((new InstancedBatch(cube, darker, true), Matrix4x4.TRS(new Vector3(0f, Plinth * 0.5f, 0f), Quaternion.identity, new Vector3(4.2f, Plinth, 4.2f))));
                k.More.Add((new InstancedBatch(cube, darker, true), Matrix4x4.TRS(new Vector3(0f, 0.2f, 0f), Quaternion.identity, new Vector3(5f, 0.4f, 5f))));
            }
            if (cyl != null) k.More.Add((new InstancedBatch(cyl, darker, true), Matrix4x4.TRS(new Vector3(1.9f, Plinth + 4.6f, 0.2f), Quaternion.identity, new Vector3(0.28f, 4.6f, 0.28f))));
            if (k.More.Count > 0) k.Batch = k.More[0].batch;
            return k;
        }

        static Kind Decor(string file)
        {
            if (file == "saint") return Saint();
            var k = new Kind { Big = true };
            bool pine = Pines.TryGetValue(file, out var pn);
            var prefab = pine ? (ArtTable.Model(pn.model) ?? Resources.Load<GameObject>("Hex/" + pn.model)) : Resources.Load<GameObject>("Decor/" + file);
            if (prefab == null) { Debug.LogWarning("props: no decoration model " + file); return k; }
            if (pine && hexTexture == null) hexTexture = ArtTable.Texture("hexagons_medieval") ?? Resources.Load<Texture>("Hex/hexagons_medieval");
            // A pine is scaled so its whole model stands at its class's height.
            float fit = 1f;
            if (pine)
            {
                float top = float.MinValue, bottom = float.MaxValue;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) { var b = mf.sharedMesh.bounds; var m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix; top = Mathf.Max(top, m.MultiplyPoint3x4(b.max).y); bottom = Mathf.Min(bottom, m.MultiplyPoint3x4(b.min).y); }
                if (top > bottom) fit = pn.height / (top - bottom);
            }
            Material leaf = null;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var r = mf.GetComponent<Renderer>();
                Texture tex = null;
                if (pine) tex = hexTexture;
                else if (r != null && r.sharedMaterial != null) tex = r.sharedMaterial.HasProperty("baseColorTexture") ? r.sharedMaterial.GetTexture("baseColorTexture") : r.sharedMaterial.mainTexture;
                if (tex != null) tex.filterMode = FilterMode.Point;
                Material mat;
                if (pine) { leaf ??= new Material(WorldKit.SharedToon(Color.white, tex, 3f)) { name = "rim pine (season)", enableInstancing = true }; mat = leaf; }
                // 16 Nov, shift-feel's bone turrets (the enemy's towers at the rifts, art only): the bosses' pale bone, and their
                // blue glow on every "_glow" part (BossLook's glow colours).
                else if (file.StartsWith("bone_")) mat = mf.name.EndsWith("_glow") ? TurretGlow() : WorldKit.SharedToon(new Color(0.93f, 0.89f, 0.8f), null, 3f);
                else mat = WorldKit.SharedToon(Color.white, tex, 3f);
                var batch = new InstancedBatch(mf.sharedMesh, mat, true);
                k.More.Add((batch, Matrix4x4.Scale(Vector3.one * fit) * prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix));
            }
            if (leaf != null && !LeafMaterials.Contains(leaf)) LeafMaterials.Add(leaf);
            if (k.More.Count > 0) k.Batch = k.More[0].batch;
            return k;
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
                if (k.More.Count > 0)
                {
                    foreach (var (b, local) in k.More)
                    {
                        b.Clear();
                        foreach (var (at, m) in k.Items) if (view.Contains(at) && !WorldKit.BlocksView(cam, at.x, at.y, 1f, 4f)) b.Add(m * local);   // FTT-339: a proof picture's clear view leaves out the whole prop, every part (a trunk was left standing without its crown)
                        b.Draw();
                    }
                    foreach (var (at, _) in k.Items) if (view.Contains(at) && !WorldKit.BlocksView(cam, at.x, at.y, 1f, 4f)) drawn++;
                    continue;
                }
                k.Batch.Clear();
                foreach (var (at, m) in k.Items)
                {
                    if (!view.Contains(at) || Covered(at.x, at.y) || WorldKit.BlocksView(cam, at.x, at.y, 1f, 4f)) continue;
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
            for (int i = 0; i < s.BuildingCount; i++) Mark(s.BuildingX[i], s.BuildingY[i], Mathf.Max(WorldKit.FootHalf(s, i).x, WorldKit.FootHalf(s, i).y) + 0.3f);
            for (int i = 0; i < s.BeltCount; i++) Line(s.BeltFromX[i], s.BeltFromY[i], s.BeltToX[i], s.BeltToY[i], 0.6f);
            for (int i = 0; i < s.WallCount; i++) Line(s.WallFromX[i], s.WallFromY[i], s.WallToX[i], s.WallToY[i], 0.7f);
        }
    }
}
