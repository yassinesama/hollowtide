using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (Yassine: leaves going yellow then orange as days pass, and falling as winter comes; feel 50e04560's trees): the forest
    // drawn from feel's tree_conifer and tree_leafy, their leaves and the fallen patch on one shared tinted material. Driven by the
    // sim's season and SeasonProgress: summer green; autumn turns yellow (first half) then orange, thins from 60 percent through and
    // drops its leaves at the end, the patch spreading under the trees; winter bare with the patch; spring full green again.
    // A light leaf fall while autumn turns.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunSeasons = PerRun(w => { w.seasonTrees.Clear(); w.leaves.Clear(); w.leafy = null; w.leafBox = null; w.leafMat = null; w.leafStage = -1; w.leafShown = new Color(-1, 0, 0); });

        // 18 Nov (Yassine: not all leaves at once): a leafy tree with clumps (tree_leafy_clump_<n>, feel) turns clump by clump. From a
        // seed off the tree's place: the tree's start in autumn (0.05 to 0.6), each clump's turn (start plus up to 0.35) and fall (turn
        // plus 0.15 to 0.35), and its colour, yellow or orange. The ground patch grows with the fallen share.
        sealed class Clump { public Renderer R; public float Turn, Fall; public Color Colour; public bool Shown = true; public float Mix = -1f; }
        sealed class SeasonTree { public Transform Full, Thin, Ground; public bool Conifer; public List<Clump> Clumps; public Vector3 GroundScale; }
        static MaterialPropertyBlock clumpBlockMade;
        static MaterialPropertyBlock clumpBlock => clumpBlockMade ??= new MaterialPropertyBlock();   // made on first use: Unity refuses one made while a MonoBehaviour is being constructed (health B1k)
        readonly List<SeasonTree> seasonTrees = new List<SeasonTree>();
        Material leafMat; Color leafShown = new Color(-1, 0, 0); int leafStage = -1;
        static readonly Color LeafSummer = new Color(0.30f, 0.68f, 0.20f), LeafTurning = new Color(0.95f, 0.82f, 0.30f), LeafOrange = new Color(0.98f, 0.52f, 0.16f);
        public int SeasonTreesBare { get; private set; }
        public bool LeavesFalling => leaves.Count > 0;
        public static float SeasonProgressShown = -1f;   // the seasons scene's pictures only: a point in the season to draw (-1: the sim's)

        // Plant one of feel's trees under t, sized to fit `size` across; null when feel's trees are not in the art table.
        GameObject FeelTree(Transform t, float size, System.Random rng)
        {
            if (!Oak.Has("tree_conifer")) return null;
            bool conifer = !Oak.Has("tree_leafy");   // 19 Nov (Yassine: "all the sapin you've had as decoration can go"): leafy only
            var go = Oak.Make(t, conifer ? "tree_conifer" : "tree_leafy");
            if (go == null) return null;
            float wide = conifer ? 1.3f : 1.6f;
            go.transform.localScale = Vector3.one * Mathf.Clamp(size / wide, 0.6f, 1.6f);
            string n = conifer ? "tree_conifer" : "tree_leafy";
            var st = new SeasonTree { Conifer = conifer, Full = Oak.Find(go.transform, n + "_leaves_full"), Thin = Oak.Find(go.transform, n + "_leaves_thin") };
            if (Oak.Has("tree_leaves_ground")) { var g = Oak.Make(go.transform, "tree_leaves_ground"); if (g != null) { st.Ground = g.transform; g.SetActive(false); } }
            if (leafMat == null)
            {
                var r0 = st.Full != null ? st.Full.GetComponentInChildren<Renderer>() : null;
                leafMat = r0 != null && r0.sharedMaterial != null ? new Material(r0.sharedMaterial) { name = "season leaves" } : WorldKit.Toon(Color.white, null, 2f);
            }
            foreach (var part in new[] { st.Full, st.Thin, st.Ground })
                if (part != null) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = leafMat;
            if (!conifer)
            {
                var pos = t.position;
                var seed = new System.Random(Mathf.RoundToInt(pos.x * 73.1f) * 7919 + Mathf.RoundToInt(pos.z * 41.7f));
                float start = 0.05f + (float)seed.NextDouble() * 0.55f;
                foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                {
                    if (!tr.name.Contains("_clump_")) continue;
                    var r = tr.GetComponent<Renderer>(); if (r == null) continue;
                    r.sharedMaterial = leafMat;
                    st.Clumps ??= new List<Clump>();
                    float turn = start + (float)seed.NextDouble() * 0.35f;
                    st.Clumps.Add(new Clump { R = r, Turn = turn, Fall = turn + 0.15f + (float)seed.NextDouble() * 0.2f, Colour = seed.NextDouble() < 0.5 ? LeafTurning : LeafOrange });
                }
                if (st.Ground != null) st.GroundScale = st.Ground.localScale;
            }
            seasonTrees.Add(st);
            return go;
        }

        // Every frame: the stage (0 full, 1 thin, 2 bare) and the tint, changed only when they change.
        void SeasonForest(RenderSnapshot s)
        {
            if (seasonTrees.Count == 0 || s == null) return;
            string n = s.SeasonName ?? "";
            bool autumn = n.Equals("autumn", System.StringComparison.OrdinalIgnoreCase) || n.Equals("fall", System.StringComparison.OrdinalIgnoreCase);
            bool winter = s.Winter;
            float p = Mathf.Clamp01(SeasonProgressShown >= 0f ? SeasonProgressShown : s.SeasonProgress);
            Color tint = LeafSummer; int stage = 0; bool patch = false;
            if (autumn) { tint = p < 0.5f ? Color.Lerp(LeafSummer, LeafTurning, p * 2f) : Color.Lerp(LeafTurning, LeafOrange, (p - 0.5f) * 2f); stage = p < 0.6f ? 0 : p < 0.9f ? 1 : 2; patch = p > 0.45f; }
            else if (winter) { tint = LeafOrange * 0.8f; stage = 2; patch = true; }
            if ((tint - leafShown).maxColorComponent > 0.004f || (leafShown - tint).maxColorComponent > 0.004f) { leafShown = tint; leafMat.SetColor("_BaseColor", tint); }
            if (stage != leafStage || patch != (leafStage >= 100))
            {
                leafStage = stage + (patch ? 100 : 0);
                SeasonTreesBare = 0;
                foreach (var t in seasonTrees)
                {
                    if (t.Clumps != null) continue;   // turned and dropped clump by clump below
                    // Conifers keep their needles all year; the leafy ones thin and go bare.
                    int st = t.Conifer ? 0 : stage;
                    if (t.Full != null) t.Full.gameObject.SetActive(st == 0);
                    if (t.Thin != null) t.Thin.gameObject.SetActive(st == 1);
                    if (t.Ground != null) t.Ground.gameObject.SetActive(patch && !t.Conifer);
                    if (st == 2) SeasonTreesBare++;
                }
            }
            // Trees with clumps: each clump its own colour and fall, the patch growing with the fallen share (pines unchanged).
            foreach (var t in seasonTrees)
            {
                if (t.Clumps == null) continue;
                int fallen = 0;
                foreach (var c in t.Clumps)
                {
                    float k = autumn ? Mathf.Clamp01((p - c.Turn) / 0.12f) : winter ? 1f : 0f;
                    bool shown = !(winter || (autumn && p >= c.Fall));
                    if (shown != c.Shown) { c.Shown = shown; c.R.enabled = shown; }
                    if (!shown) { fallen++; continue; }
                    if (Mathf.Abs(k - c.Mix) > 0.01f) { c.Mix = k; clumpBlock.SetColor("_BaseColor", Color.Lerp(LeafSummer, c.Colour, k)); c.R.SetPropertyBlock(clumpBlock); }
                }
                if (t.Ground != null)
                {
                    float share = (float)fallen / t.Clumps.Count;
                    bool on = share > 0.01f;
                    if (t.Ground.gameObject.activeSelf != on) t.Ground.gameObject.SetActive(on);
                    if (on) t.Ground.localScale = t.GroundScale * Mathf.Lerp(0.35f, 1f, share);
                }
            }
            LeafFall(autumn && p > 0.35f && p < 0.98f);
        }

        // A light leaf fall: up to 24 leaves drifting down near the view's leafy trees, swaying as they go.
        sealed class Falling { public Transform T; public float Age, Life, Phase; public Vector3 From; }
        readonly List<Falling> leaves = new List<Falling>();
        Transform leafBox;
        void LeafFall(bool on)
        {
            if (leafBox == null) { leafBox = new GameObject("falling leaves").transform; leafBox.SetParent(transform, false); }
            float dt = WorldKit.GameDt;
            for (int i = leaves.Count - 1; i >= 0; i--)
            {
                var f = leaves[i]; f.Age += dt;
                float k = f.Age / f.Life;
                if (k >= 1f) { f.T.gameObject.SetActive(false); if (!on) { Destroy(f.T.gameObject); leaves.RemoveAt(i); } else Respawn(f); continue; }
                f.T.position = f.From + new Vector3(Mathf.Sin(f.Age * 2.2f + f.Phase) * 0.5f, -k * 2.4f, Mathf.Cos(f.Age * 1.7f + f.Phase) * 0.4f);
                f.T.rotation = Quaternion.Euler(f.Age * 140f + f.Phase * 50f, f.Phase * 90f, Mathf.Sin(f.Age * 3f) * 40f);
            }
            if (!on || leaves.Count >= 24 || !Oak.Has("leaf_fall") || seasonTrees.Count == 0) return;
            var go = Oak.Make(leafBox, "leaf_fall");
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = leafMat;
            var nf = new Falling { T = go.transform }; leaves.Add(nf); Respawn(nf);
        }

        void Respawn(Falling f)
        {
            var cam = rig != null ? rig.Cam : null;
            SeasonTree pick = null;
            for (int tries = 0; tries < 8 && pick == null; tries++)
            {
                var t = seasonTrees[Random.Range(0, seasonTrees.Count)];
                if (t.Conifer || t.Full == null) continue;
                if (cam != null) { var vp = cam.WorldToViewportPoint(t.Full.position); if (vp.z < 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) continue; }
                pick = t;
            }
            var at = pick != null ? pick.Full.position : (cam != null ? cam.transform.position + cam.transform.forward * 30f : Vector3.zero);
            f.From = at + new Vector3(Random.Range(-0.8f, 0.8f), 1.6f + Random.value, Random.Range(-0.8f, 0.8f));
            f.Age = 0f; f.Life = Random.Range(2.5f, 4.5f); f.Phase = Random.value * 6.28f;
            f.T.gameObject.SetActive(pick != null);
        }
    }
}
