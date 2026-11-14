using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // One hooded figure working for one lumber camp or mine. He walks to the tree or rock the building
    // is working and swings at a human pace, one swing a game second, whatever the building's own
    // rate (Yassine, 6 Nov): faster with the game's 2x and 3x, held mid swing when it is paused, and
    // his walk follows the same speed. The item still comes when the sim makes it, so a swing and an
    // item need not line up. He stops when the building stops. He carries nothing and never walks
    // home. A woodcutter has an axe; a miner wears duller clothes and has a pick.
    public sealed class Worker
    {
        const string Chop = Clips.Chop1H, Walk = Clips.WalkA, Rest = Clips.Idle, Sit = Clips.SitFloor;
        const float SwingSeconds = 1f, StampHeight = 0.07f, StampSpeed = 9f;
        const float BodyHeight = 1.9f, WalkSpeed = 2.6f, TreeStandOff = 0.72f, RockGap = 0.35f;
        // Further than this from his spot, he walks (a rock shrinks, so a miner steps in now and then).
        const float Arrived = 0.12f;
        static readonly Color MinerTint = new Color(0.72f, 0.66f, 0.6f);

        static Material axeLook, pickWood, pickIron;

        readonly Transform root;
        readonly Animation anim;
        readonly bool miner;
        string playing = "";
        Vector3 pos;
        bool placed;

        public Worker(Transform parent, bool miner)
        {
            this.miner = miner;
            root = new GameObject(miner ? "miner" : "woodcutter").transform;
            root.SetParent(parent, false);
            var body = WorldKit.Model(root, "Characters/RogueHooded", Resources.Load<Texture2D>("Characters/rogue_texture"), miner ? MinerTint : Color.white, BodyHeight, true);
            anim = body.GetComponentInChildren<Animation>();
            Transform hand = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Knife") || t.name.Contains("Crossbow") || t.name.Contains("Throwable")) t.gameObject.SetActive(false);
                if (t.name == "handslot.r") hand = t;
            }
            if (hand != null) { if (miner) GivePick(hand); else GiveAxe(hand); }
            Share(body.transform, miner);
            if (anim == null) return;
            foreach (var n in new[] { Walk, Rest, Sit, Chop }) if (anim[n] != null) anim[n].wrapMode = WrapMode.Loop;
        }

        // The Barbarian's hand axe: the two models share one skeleton, so its place in the hand fits.
        static void GiveAxe(Transform hand)
        {
            var source = Resources.Load<GameObject>("Characters/Barbarian");
            if (source == null) return;
            foreach (var t in source.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "1H_Axe" || t.GetComponent<MeshFilter>() == null) continue;
                var axe = Object.Instantiate(t.gameObject, hand, false);
                axe.name = "axe";
                axe.SetActive(true);
                axeLook ??= WorldKit.Toon(Color.white, Resources.Load<Texture2D>("Characters/barbarian_texture"), 3f);
                foreach (var r in axe.GetComponentsInChildren<Renderer>()) r.sharedMaterial = axeLook;
                return;
            }
        }

        // 14 Nov, design's perf breakdown (15 miners on screen, 135 renderers, one material each): the body's parts
        // become one skinned mesh, built once from the first figure and shared by all (every figure is the same
        // RogueHooded, only the material's tint differs), with one material per kind. 7 draws a figure become 1.
        static Material woodcutterLook, minerLook;
        static Mesh merged;
        static string[] boneNames;
        static string rootName;

        void Share(Transform body, bool miner)
        {
            var parts = body.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            if (parts.Length == 0) return;
            // WorldKit.Model made this figure its own material: keep the first one of each kind, drop the rest.
            var own = parts[0].sharedMaterial;
            ref Material shared = ref (miner ? ref minerLook : ref woodcutterLook);
            if (shared == null) shared = own;
            else if (own != shared) Object.Destroy(own);
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial != own) continue;   // the axe and the pick keep theirs
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = shared;
                r.sharedMaterials = mats;
            }
            if (parts.Length < 2) return;
            if (merged == null && !Build(parts, body)) return;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var bones = new Transform[boneNames.Length];
            for (int i = 0; i < bones.Length; i++) if (!byName.TryGetValue(boneNames[i], out bones[i])) return;   // not the same skeleton: keep the parts
            var go = new GameObject("body");
            go.transform.SetParent(body, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = merged;
            smr.bones = bones;
            smr.rootBone = rootName != null && byName.TryGetValue(rootName, out var root) ? root : parts[0].rootBone;
            smr.sharedMaterial = shared;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 8f);   // generous, in the root bone's space, so a swing is never culled
            foreach (var p in parts) Object.Destroy(p);
        }

        // One mesh in the body's own space from every part, the bones joined by name, each bind pose moved into that space.
        static bool Build(SkinnedMeshRenderer[] parts, Transform body)
        {
            var names = new List<string>();
            var binds = new List<Matrix4x4>();
            var index = new Dictionary<string, int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var tris = new List<int>(); var weights = new List<BoneWeight>();
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var puv = new List<Vector2>();
            foreach (var p in parts)
            {
                var mesh = p.sharedMesh;
                if (mesh == null || !mesh.isReadable) return false;
                var pb = p.bones; var pbind = mesh.bindposes; var pw = mesh.boneWeights;
                if (pb == null || pb.Length != pbind.Length || pw.Length != mesh.vertexCount) return false;
                var toBody = body.worldToLocalMatrix * p.transform.localToWorldMatrix;
                var back = toBody.inverse;
                var remap = new int[pb.Length];
                for (int b = 0; b < pb.Length; b++)
                {
                    if (pb[b] == null) return false;
                    if (!index.TryGetValue(pb[b].name, out remap[b]))
                    {
                        remap[b] = names.Count; index[pb[b].name] = names.Count;
                        names.Add(pb[b].name); binds.Add(pbind[b] * back);
                    }
                }
                int start = v.Count;
                mesh.GetVertices(pv); mesh.GetNormals(pn); mesh.GetUVs(0, puv);
                for (int i = 0; i < pv.Count; i++)
                {
                    v.Add(toBody.MultiplyPoint3x4(pv[i]));
                    n.Add(i < pn.Count ? toBody.MultiplyVector(pn[i]).normalized : Vector3.up);
                    uv.Add(i < puv.Count ? puv[i] : Vector2.zero);
                    var w = pw[i];
                    w.boneIndex0 = remap[w.boneIndex0]; w.boneIndex1 = remap[w.boneIndex1];
                    w.boneIndex2 = remap[w.boneIndex2]; w.boneIndex3 = remap[w.boneIndex3];
                    weights.Add(w);
                }
                for (int s = 0; s < mesh.subMeshCount; s++)
                    foreach (var t in mesh.GetTriangles(s)) tris.Add(start + t);
            }
            var m = new Mesh { name = "worker body (merged)" };
            if (v.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.boneWeights = weights.ToArray();
            m.bindposes = binds.ToArray();
            m.RecalculateBounds();
            merged = m; boneNames = names.ToArray();
            rootName = parts[0].rootBone != null ? parts[0].rootBone.name : null;
            return true;
        }

        // No pick in the models: a handle and a bar, the same way the hero's is made. Sizes are in
        // metres, so the hand's own scale is undone first.
        static void GivePick(Transform hand)
        {
            pickWood ??= WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f), null, 2f);
            pickIron ??= WorldKit.Toon(new Color(0.58f, 0.6f, 0.64f), null, 2f);
            var pick = new GameObject("pick").transform;
            pick.SetParent(hand, false);
            var s = hand.lossyScale;
            pick.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            WorldKit.Box(pick, hand.position + hand.up * 0.2f, hand.rotation, new Vector3(0.06f, 0.7f, 0.06f), pickWood);
            WorldKit.Box(pick, hand.position + hand.up * 0.55f, hand.rotation, new Vector3(0.5f, 0.07f, 0.09f), pickIron);
        }

        public void Tick(in FeelHooks.Worksite site, Rect view)
        {
            var building = FeelHooks.Building(site.BuildingId);
            if (building == null) { Hide(); return; }
            if (!placed) { pos = building.position; placed = true; }
            var tree = site.Node != 0 ? FeelHooks.Node(site.Node) : null;

            Vector3 target = pos, look = Vector3.zero;
            if (tree != null)
            {
                var toCamp = Vector3.ProjectOnPlane(building.position - tree.position, Vector3.up);
                toCamp = toCamp.sqrMagnitude > 0.01f ? toCamp.normalized : Vector3.forward;
                float standOff = miner ? RockCuts.RadiusAt(FeelHooks.NodeLeft(site.Node)) + RockGap : TreeStandOff;
                target = tree.position + toCamp * standOff;
                look = -toCamp;
            }
            var flat = Vector3.ProjectOnPlane(target - pos, Vector3.up);
            bool walking = flat.magnitude > Arrived;
            if (walking)
            {
                look = flat.normalized;
                var next = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), WalkSpeed * FeelHooks.GameSpeed * Time.deltaTime);
                pos = WorldKit.ToWorld(next.x, next.z);
            }

            else if (site.Stall == "output_full") look = -look;   // he turns to the camp and waits for it

            bool visible = building.gameObject.activeInHierarchy && view.Contains(new Vector2(pos.x, pos.z));
            if (!visible) { Hide(); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.position = pos;
            if (look.sqrMagnitude > 0.01f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(look), walking ? 0.2f : 0.3f);
            if (anim == null) return;

            if (walking)
            {
                Loop(Walk);
                if (anim[Walk] != null) anim[Walk].speed = FeelHooks.GameSpeed;
                return;
            }
            if (tree == null || site.Stall != "" || anim[Chop] == null) { Stalled(tree == null ? "node_empty" : site.Stall); return; }
            Loop(Chop);
            anim[Chop].speed = anim[Chop].length / SwingSeconds * FeelHooks.GameSpeed;
        }

        // He stops and shows why: nothing left to cut, he sits on the ground; the output is full, he
        // stands facing his camp (Tick turns him); frozen, he stamps his feet in the cold.
        void Stalled(string why)
        {
            Loop(why == "node_empty" && anim[Sit] != null ? Sit : Rest);
            if (why == "frozen") root.position = pos + Vector3.up * StampHeight * Mathf.Abs(Mathf.Sin(Time.time * StampSpeed));
        }

        void Loop(string clip)
        {
            if (playing == clip || anim[clip] == null) return;
            playing = clip;
            anim[clip].speed = 1f;
            anim.CrossFade(clip, 0.2f);
        }

        void Hide()
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            playing = "";
        }

        public void Remove() => Object.Destroy(root.gameObject);
    }
}
