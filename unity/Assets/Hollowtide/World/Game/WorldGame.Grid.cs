using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (Yassine's reference pictures; design: drawn by world, only while a placing tool is in hand): a faint build grid on the
    // ground, the tile lines 30 m round the camera's focus, lying on the ground's own height, fading in and out over 0.2 s.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunGrid = PerRun(w => { w.gridMesh = null; w.gridAt = new Vector2Int(int.MinValue, 0); });

        const int GridHalf = 30;
        MeshFilter gridMesh; Material gridMat; HollowtideUI gridHud; Vector2Int gridAt = new Vector2Int(int.MinValue, 0); float gridAlpha;
        public bool GridShown => gridAlpha > 0.01f;

        void BuildGrid()
        {
            if (gridHud == null) gridHud = Object.FindFirstObjectByType<HollowtideUI>();
            bool want = gridHud != null && gridHud.Placement != null && gridHud.Placement.Active;
            gridAlpha = Mathf.MoveTowards(gridAlpha, want ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (gridMesh == null)
            {
                var go = new GameObject("build grid"); go.transform.SetParent(transform, false);
                gridMesh = go.AddComponent<MeshFilter>();
                gridMat = WorldKit.Flat(new Color(1f, 1f, 0.92f, 0.16f));
                go.AddComponent<MeshRenderer>().sharedMaterial = gridMat;
                gridMesh.sharedMesh = new Mesh { name = "build grid" };
                gridMesh.sharedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            gridMesh.gameObject.SetActive(gridAlpha > 0.01f);
            if (gridAlpha <= 0.01f || rig == null || rig.Cam == null) return;
            gridMat.color = new Color(1f, 1f, 0.92f, 0.16f * gridAlpha);
            // The focus: where the camera looks at the ground.
            var ray = new Ray(rig.Cam.transform.position, rig.Cam.transform.forward);
            var hit = WorldKit.PickGround(ray) ?? new Vector2(rig.Cam.transform.position.x, rig.Cam.transform.position.z);
            float tile = RenderSnapshot.TileSize;
            var at = new Vector2Int(Mathf.RoundToInt(hit.x / tile), Mathf.RoundToInt(hit.y / tile));
            if (at == gridAt) return;
            gridAt = at;
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            const float w = 0.025f;
            void Seg(Vector3 a, Vector3 b, Vector3 side)
            {
                int i = v.Count; v.Add(a - side); v.Add(a + side); v.Add(b + side); v.Add(b - side);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            Vector3 P(float x, float z) => new Vector3(x, Ground.At(x, z) + 0.03f, z);
            for (int k = -GridHalf; k <= GridHalf; k++)
            {
                float line = (at.x + k) * tile;
                for (int s = -GridHalf; s < GridHalf; s++) { float z0 = (at.y + s) * tile; Seg(P(line, z0), P(line, z0 + tile), new Vector3(w, 0f, 0f)); }
                line = (at.y + k) * tile;
                for (int s = -GridHalf; s < GridHalf; s++) { float x0 = (at.x + s) * tile; Seg(P(x0, line), P(x0 + tile, line), new Vector3(0f, 0f, w)); }
            }
            var m = gridMesh.sharedMesh; m.Clear(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds();
        }
    }
}
