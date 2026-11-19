using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Buildings from the snapshot. A table (filled by the game layer) maps a building kind name to a
    // function that builds its model; this renderer keeps one model per building id, adds new ones,
    // removes gone ones, swaps a building to its wreck model when the snapshot says it was destroyed,
    // and shakes a building for a moment when it takes damage.
    public sealed class BuildingRenderer : MonoBehaviour
    {
        public readonly Dictionary<string, Func<Transform, GameObject>> Makers = new Dictionary<string, Func<Transform, GameObject>>();
        public Func<Transform, GameObject> Fallback;

        // Looks that win over Makers, by kind. They last across runs, so fill this once.
        public static readonly Dictionary<string, Func<Transform, GameObject>> LooksFirst = new Dictionary<string, Func<Transform, GameObject>>();

        // A building's look: LooksFirst, then Makers. Null if neither has it.
        // Whether a kind has a model of its own, without making one (making some, the Hearthfire, rebinds a live look; parade, 13 Nov).
        public bool HasModel(string kind) => kind != null && (LooksFirst.ContainsKey(kind) || Makers.ContainsKey(kind));

        public GameObject Make(string kind, Transform root, bool stone = false, int level = 0, string tierModel = null)
        {
            if (kind == null) return null;
            if (!LooksFirst.TryGetValue(kind, out var make) && !Makers.TryGetValue(kind, out make)) return null;
            MakingStone = stone; MakingLevel = level > 0 ? level : stone ? 2 : 1; MakingTierModel = tierModel;
            try { var go = make(root); LightSnow(go); return go; } finally { MakingStone = false; MakingLevel = 1; MakingTierModel = null; }
        }
        // 19 Nov (sim 0996268c, tower tiers from content: wood, plank, stone, iron): the model key of the tier being made, "" or null its own.
        public string MakingTierModel;

        // Winter on a building is patches of snow on its up faces, never a cap or a coat (13 Nov, Yassine: "why during the winter
        // all building have a roof", then "some snow residuals on them to show it's winter"): WorldKit.SnowPatches.
        static void LightSnow(GameObject go) => WorldKit.SnowPatches(go);

        public Func<Transform, GameObject> Wreck;
        readonly HashSet<string> boxed = new HashSet<string>();
        public IReadOnlyCollection<string> Boxed => boxed;   // kinds drawn as the stand-in box this run (the stand-in gate)
        public IReadOnlyList<string> KindNames;

        sealed class Entry { public Transform Root, Model; public bool Wrecked, Stone; public int Level, Tier; public string TierModel; public Vector3 Home; public float Shake; public GameObject Frame; public float FrameTop; public bool OnSite; public int SiteStamp; public bool Measured; public float Top; public Vector3 Mid; }
        // Set while a maker runs: the building being made is stone (level 2), not the wooden level 1.
        public bool MakingStone;
        // 18 Nov (feel cf2dc17c): the level being made, 1 wood, 2 stone, 3 iron (RenderSnapshot.BuildingLevel).
        public int MakingLevel = 1;
        // The footprint's width in world units (tiles times the tile size) of the building whose model is
        // being made, for the wreck and the plain block; one tile when unknown.
        public float MakingWidth = RenderSnapshot.TileSize;
        // Called when a standing building turns from wood to stone (the upgrade): where it stands.
        public System.Action<Vector3> Upgraded;
        readonly Dictionary<int, Entry> byId = new Dictionary<int, Entry>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        int version = -1;
        // The buildings drawn in batches (14 Nov, batching step 2: about 14 parts a building, each its own draw call). What the feel and
        // game layers add to a building later (moving parts, racks, lamps) is taken at the next look round, every RescanEvery frames.
        readonly RendererBatcher batcher = new RendererBatcher();
        const int RescanEvery = 30;
        int rescan;
        public int BatchedRenderers => batcher.Taken;
        public int BatchGroups => batcher.GroupsDrawn;

        // Draws the batched buildings, after every layer moved this frame's parts.
        public void DrawBatched()
        {
            if (++rescan >= RescanEvery) { rescan = 0; batcher.Take(transform); }
            batcher.Draw();
        }

        // The model root of a building id, or null. The game layer uses it for effects on top.
        public Transform Find(int id) => byId.TryGetValue(id, out var e) ? e.Root : null;

        // How high the scaffold round this building reaches, or 0 when it has none.
        public float FrameTop(int id) => byId.TryGetValue(id, out var e) && e.Frame != null ? e.FrameTop : 0f;

        // Where a standing building's roof is, for its lantern: the middle and top of its solid parts,
        // measured the first time it is asked once the building stands, so smoke and sparks do not lift
        // it. False for a ruin, a frame, a building coming down or an unknown id.
        public bool Roof(int id, out Vector3 mid, out float top, out Quaternion turn)
        {
            mid = default; top = 0f; turn = Quaternion.identity;
            if (!byId.TryGetValue(id, out var e) || e.Wrecked || e.OnSite || e.Root == null) return false;
            if (!e.Measured)
            {
                var rs = e.Root.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) return false;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                e.Mid = b.center; e.Top = b.max.y; e.Measured = true;
            }
            mid = e.Mid; top = e.Top; turn = e.Root.rotation;
            return true;
        }

        // 17 Nov (Yassine: "why doesn't it automatically use the size of the building?"): how wide a building is drawn on the ground,
        // the larger side of its solid parts' box, in metres; measured from the model itself, so every building and every level of the
        // main base has its own with no number kept anywhere. Measured on every ask (only the marked buildings are asked, and the main
        // base changes its parts inside the same model when it levels up); 0 for an unknown id or a ruin. Centre is the box's middle on
        // the ground (a model need not sit on its pos).
        public float Footprint(int id, out Vector3 centre)
        {
            centre = default;
            if (!byId.TryGetValue(id, out var e) || e.Wrecked || e.Root == null) return 0f;
            var rs = (e.Model != null ? e.Model : e.Root).GetComponentsInChildren<MeshRenderer>(true);
            if (rs.Length == 0) return 0f;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            centre = new Vector3(b.center.x, 0f, b.center.z);
            return Mathf.Max(b.size.x, b.size.z);
        }

        // A short shake, for a hit.
        public void Shake(int id) { if (byId.TryGetValue(id, out var e) && !e.Wrecked) e.Shake = 0.35f; }

        public void Show(RenderSnapshot s)
        {
            if (s.BuildingVersion != version)
            {
                version = s.BuildingVersion;
                seen.Clear();
                for (int i = 0; i < s.BuildingCount; i++)
                {
                    int id = s.BuildingId[i];
                    bool wrecked = s.BuildingWrecked[i];
                    seen.Add(id);
                    if (byId.TryGetValue(id, out var have))
                    {
                        // Same state and same place: keep it. Fell, or moved (the sim's MoveBuilding):
                        // made again where the snapshot says, so nothing about it is remembered by id.
                        var at = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                        bool moved = (new Vector2(have.Root.position.x, have.Root.position.z) - new Vector2(at.x, at.z)).sqrMagnitude > 0.0001f
                            || Mathf.Abs(Mathf.DeltaAngle(have.Root.eulerAngles.y, s.BuildingRotation[i])) > 0.5f;
                        bool stoneNow = s.BuildingStone[i];
                        int levelNow = Mathf.Max(1, s.BuildingLevel[i]);
                        int tierNow = s.BuildingTier[i]; string tierModelNow = s.BuildingTierModel[i] ?? "";
                        if (have.Wrecked == wrecked && !moved && have.Stone == stoneNow && have.Level == levelNow && have.Tier == tierNow && have.TierModel == tierModelNow) continue;
                        if (!have.Wrecked && !wrecked && ((levelNow > have.Level && have.Level > 0) || tierNow > have.Tier)) Upgraded?.Invoke(at);   // the build puff, the model swapped in place
                        batcher.Drop(have.Root);
                        Destroy(have.Root.gameObject);
                        byId.Remove(id);
                    }
                    var root = new GameObject("building " + id).transform;
                    root.SetParent(transform, false);
                    float halfNow = s.BuildingHalf[i] > 0f ? s.BuildingHalf[i] : RenderSnapshot.TileSize / 2f;
                    root.position = new Vector3(s.BuildingX[i], Ground.Footprint(s.BuildingX[i], s.BuildingY[i], halfNow), s.BuildingY[i]);   // the highest ground under it (19 Nov)
                    root.rotation = Quaternion.Euler(0, s.BuildingRotation[i], 0);   // sim: 90 turns north to east, clockwise from above, as in Unity
                    string kind = KindNames != null && s.BuildingKind[i] >= 0 && s.BuildingKind[i] < KindNames.Count ? KindNames[s.BuildingKind[i]] : null;
                    GameObject model;
                    MakingWidth = s.BuildingHalf[i] > 0f ? s.BuildingHalf[i] * 2f : RenderSnapshot.TileSize;
                    if (wrecked && Wreck != null) model = Wreck(root);
                    else
                    {
                        model = Make(kind, root, s.BuildingStone[i], s.BuildingLevel[i], s.BuildingTierModel[i]);
                        // No model for this kind: a plain box, said once in the log so the smoke and the parade see it (sweep, 12 Nov).
                        if (model == null) { model = Fallback?.Invoke(root); if (boxed.Add(kind ?? "?")) Debug.LogError($"building drawn as a box: {kind ?? "unknown kind " + s.BuildingKind[i]} has no model"); }
                    }
                    batcher.Take(root);
                    byId[id] = new Entry { Root = root, Model = model != null ? model.transform : root, Wrecked = wrecked, Stone = s.BuildingStone[i], Level = Mathf.Max(1, s.BuildingLevel[i]), Tier = s.BuildingTier[i], TierModel = s.BuildingTierModel[i] ?? "", Home = model != null ? model.transform.localPosition : Vector3.zero };
                }
                gone.Clear();
                foreach (var id in byId.Keys) if (!seen.Contains(id)) gone.Add(id);
                foreach (var id in gone) { batcher.Drop(byId[id].Root); Destroy(byId[id].Root.gameObject); byId.Remove(id); }
            }

            ShowSites(s);
            float dt = Time.deltaTime;
            foreach (var e in byId.Values)
            {
                if (e.Shake <= 0f) continue;
                e.Shake = Mathf.Max(0f, e.Shake - dt);
                float k = e.Shake / 0.35f;
                e.Model.localPosition = e.Home + new Vector3(Mathf.Sin(Time.time * 70f) * 0.12f * k, 0, Mathf.Cos(Time.time * 55f) * 0.08f * k);
                if (e.Shake == 0f) e.Model.localPosition = e.Home;
            }
        }

        // On the clock: the whole building, its roof parts and signs too, stands as high as the progress
        // says inside a grey scaffold; coming down runs the same backwards. Nothing is remade for it.
        readonly List<Entry> onSite = new List<Entry>();
        int siteStamp;
        Material frameMat, frameFloorMat;

        void ShowSites(RenderSnapshot s)
        {
            siteStamp++;
            for (int i = 0; i < s.SiteCount; i++)
            {
                if (!byId.TryGetValue(s.SiteId[i], out var e)) continue;
                if (e.Frame == null) MakeFrame(e);
                e.SiteStamp = siteStamp;
                if (!e.OnSite) { e.OnSite = true; onSite.Add(e); }
                float high = s.SiteDown[i] ? 1f - s.SiteProgress[i] : s.SiteProgress[i];
                e.Root.localScale = new Vector3(1f, Mathf.Max(0.03f, high), 1f);
            }
            for (int i = onSite.Count - 1; i >= 0; i--)
            {
                var e = onSite[i];
                if (e.SiteStamp == siteStamp) continue;
                if (e.Frame != null) { batcher.Drop(e.Frame.transform); Destroy(e.Frame); }
                e.Frame = null; e.OnSite = false;
                if (e.Root != null) e.Root.localScale = Vector3.one;
                onSite.RemoveAt(i);
            }
        }

        // Measured from the model at full height: four poles, two rings of rails and a grey floor, beside
        // the building's root and not in it, so it does not shrink with the building.
        void MakeFrame(Entry e)
        {
            frameMat ??= WorldKit.Toon(new Color(0.58f, 0.58f, 0.6f), null, 0f);
            frameFloorMat ??= WorldKit.Toon(new Color(0.42f, 0.42f, 0.44f), null, 0f);
            var bb = WorldKit.Bounds(e.Root);
            float halfX = Mathf.Max(bb.size.x, 0.8f) / 2f + 0.1f, halfZ = Mathf.Max(bb.size.z, 0.8f) / 2f + 0.1f;
            float high = Mathf.Clamp(bb.size.y, 1.2f, 6f) + 0.2f, ground = e.Root.position.y;
            var mid = new Vector3(bb.center.x, ground, bb.center.z);
            var root = new GameObject("frame").transform;
            root.SetParent(transform, false);
            void Bar(Vector3 at, Vector3 size, Material m) => WorldKit.Box(root, mid + at, Quaternion.identity, size, m);
            Bar(Vector3.up * 0.04f, new Vector3(halfX * 2f, 0.08f, halfZ * 2f), frameFloorMat);
            foreach (float x in new[] { -halfX, halfX })
                foreach (float z in new[] { -halfZ, halfZ })
                    Bar(new Vector3(x, high / 2f, z), new Vector3(0.14f, high, 0.14f), frameMat);
            foreach (float y in new[] { high * 0.5f, high })
            {
                foreach (float z in new[] { -halfZ, halfZ }) Bar(new Vector3(0f, y, z), new Vector3(halfX * 2f, 0.1f, 0.1f), frameMat);
                foreach (float x in new[] { -halfX, halfX }) Bar(new Vector3(x, y, 0f), new Vector3(0.1f, 0.1f, halfZ * 2f), frameMat);
            }
            e.Frame = root.gameObject;
            e.FrameTop = ground + high;
        }
    }
}
