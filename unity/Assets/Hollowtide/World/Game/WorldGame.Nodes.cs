using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The trees, rocks and ore of the map: their colours and models, which ones the player knows, and how each is shown. (Moved as they are out of WorldGame.cs, 20 Nov.)
    public sealed partial class WorldGame
    {
        // FTT-367: a tree the camp's hook is pulling to the camp's spot, by node id: where it is drawn now and until when (a hook that never comes, a camp out of view, lets it go).
        public struct Ride { public Vector3 Pos; public float Until; }
        public static readonly Dictionary<int, Ride> TreeRides = new Dictionary<int, Ride>();
        static readonly bool newRunRides = PerRun(w => TreeRides.Clear());
        void OnNodePulled(int node, int building, Vector3 from, Vector3 to)
        {
            if (!nodeIndex.TryGetValue(node, out var at)) return;
            nodeLooks[at].Pos = to; nodeLooks[at].Root.transform.position = to;
            TreeRides[node] = new Ride { Pos = from, Until = Time.time + 4f };   // stays where it stood until the hook takes it
        }
        // FTT-367: what feel asks of the nodes: where one is drawn now, which of the three sizes, and the pull event.
        void HookNodes()
        {
            FeelHooks.nodePos = id => nodeIndex.TryGetValue(id, out var i) ? nodeLooks[i].Pos : Vector3.zero;
            FeelHooks.nodeSize = id => nodeIndex.TryGetValue(id, out var i) ? (nodeLooks[i].Share > 0.75f ? 0 : nodeLooks[i].Share > 0.25f ? 1 : 2) : 0;
            FeelHooks.NodePulled += OnNodePulled;
        }
        void ExpireRides() { if (TreeRides.Count == 0) return; List<int> gone = null; foreach (var kv in TreeRides) if (kv.Value.Until < Time.time) (gone ??= new List<int>()).Add(kv.Key); if (gone != null) foreach (int k in gone) TreeRides.Remove(k); }

        public static Color Hex(string h, Color fallback) => h != null && ColorUtility.TryParseHtmlString(h, out var c) ? c : fallback;

        // A node kind's colour, its trees and its boulder are words on its "nodes" row in Looks.json (21 Nov: they were typed here by kind).
        static Color NodeColor(string kind) => LookTable.NodeColour(kind);

        // A node is a small cluster inside its real radius: three trees or three rocks about 2.5 m
        // across, no disc. It thins as the node is used: 3 pieces above two thirds left, 2 above one
        // third, 1 below, then a stump or gravel when dry. Purity (0.5, 1, 2) makes the cluster a
        // little smaller or bigger.
        ModelStamp[] treeStamps;
        // The trees in a held camp's reach, drawn pulsing (WorkReach); how bright at the top of a blink; how many this frame (parade).
        ModelStamp[] litStamps;
        const float BlinkBright = 1.7f;
        public static int TreesBlinking;
        // For the guided scene's blink check (20 Nov, it read 0 with 13 trees in reach): what the last drawn frame saw.
        public static bool BlinkSeen; public static int BlinkFrame, ReachedTrees, ReachedDead, ReachedSpent, TreesWalked;
        // One boulder stamp per rock kind, made at 1 m and scaled per node: grey for stone, the
        // ore's own colour for the rest.
        readonly Dictionary<string, ModelStamp> boulderStamps = new Dictionary<string, ModelStamp>();
        ModelStamp BoulderStamp(string kind, int size = -1)
        {
            string key = size < 0 ? kind : kind + "#" + size;
            if (boulderStamps.TryGetValue(key, out var st)) return st;
            var tint = LookTable.NodeIs(kind, "untinted") ? Color.white : Color.Lerp(NodeColor(kind), Color.white, 0.25f) * 1.4f;
            if (size >= 0)
            {
                // FTT-367: art's one rock in three sizes (full, middle, small), modelled at game size: drawn at scale 1, its tint the ore's.
                string file = size == 0 ? "rock_node" : size == 1 ? "rock_node_mid" : "rock_node_small";
                var temp = new GameObject("rock size"); var go = Oak.Make(temp.transform, file); float tall = WorldKit.Bounds(go.transform).size.y; Object.Destroy(temp);
                st = new ModelStamp(file, Oak.Picture("oak_palette"), tint, Mathf.Max(0.05f, tall), true);
            }
            else st = new ModelStamp("World/Hex/" + (LookTable.S(LookTable.Node(kind), "rock") ?? "rock_single_E"), hexTex, tint, 1f);
            boulderStamps[key] = st;
            return st;
        }
        sealed class NodeLook { public int SimId; public bool Woods, Boulder, Standing, Dead; public string Kind; public Vector3 Pos; public Quaternion Rot; public float Scale = 1f; public GameObject Root; public GameObject[] Pieces; public GameObject Dry; public int Shown = -1, Row = -1, Round; public float Left = 1f, Share = 1f; }
        readonly List<NodeLook> nodeLooks = new List<NodeLook>();
        readonly Dictionary<int, Transform> nodeRoots = new Dictionary<int, Transform>();
        // A node's sim id to its place in nodeLooks. Its row in the snapshot is look.Row.
        readonly Dictionary<int, int> nodeIndex = new Dictionary<int, int>();
        int nodeSig, nodeRound;

        // The looks follow the sim's live nodes, keyed by id: a look for each new one, none for a gone
        // one, and every row found again (rows shift when a node goes). Runs only when the set changed.
        // It reads the snapshot, not NodeRemoved or NodeSprouted: those can be dropped when the event
        // buffer is full and they do not cover a resume. They are for effects.
        void SyncNodes(RenderSnapshot s)
        {
            if (s.NodeSig == 0 || s.NodeSig == nodeSig) return;
            nodeSig = s.NodeSig;
            nodeRound++;
            for (int i = 0; i < s.NodeCount; i++)
            {
                int id = s.NodeId[i];
                if (!nodeIndex.TryGetValue(id, out var at))
                {
                    terrain.AddNode(new NodeView { SimId = id, Id = "node" + id, Kind = s.NodeKind[i], X = s.NodeX[i], Y = s.NodeY[i], Radius = s.NodeRadius[i], Purity = s.NodePurity[i], Amount = s.NodeAmount[i] });
                    if (!nodeIndex.TryGetValue(id, out at)) continue;
                }
                nodeLooks[at].Row = i;
                nodeLooks[at].Round = nodeRound;
            }
            for (int i = nodeLooks.Count - 1; i >= 0; i--)
            {
                var look = nodeLooks[i];
                if (look.Round == nodeRound) continue;
                if (look.Root != null) Destroy(look.Root);
                nodeRoots.Remove(look.SimId);
                nodeIndex.Remove(look.SimId);
                int last = nodeLooks.Count - 1;
                if (i < last) { nodeLooks[i] = nodeLooks[last]; nodeIndex[nodeLooks[i].SimId] = i; }
                nodeLooks.RemoveAt(last);
            }
        }

        // A blighted filler tree (content's "look": "dead", a98ba55): drawn as a dead tree (prop_dead_tree).
        bool DeadSpot(float x, float y)
        {
            var dead = runner.Sim.Map.DeadNodes;
            for (int i = 0; i < dead.Count; i++) { float dx = dead[i].x - x, dy = dead[i].y - y; if (dx * dx + dy * dy < 0.25f) return true; }
            return false;
        }
        ModelStamp deadTreeStamp;
        ModelStamp feelStump;
        readonly ModelStamp[] feelPines = new ModelStamp[3], feelPinesLit = new ModelStamp[3];   // FTT-367: the pine in its three sizes, plain and lit; a size art has not made is the full pine drawn smaller
        float leafNowP; bool leafNowAutumn, leafNowWinter;
        LeafyStamp leafyLit;
        // A gatherable tree is a pine (feel's conifer) or leafy: the map's "tree" per node when it names any, else
        // one in three from the node id, the same every run.
        public static bool IsPine(int simId) => pineBySim.TryGetValue(simId, out var pine) ? pine : (simId * 2654435761u) % 3 == 0;
        static readonly Dictionary<int, bool> pineBySim = new Dictionary<int, bool>();
        bool MapNamesTrees() { foreach (var nd in runner.Map.Nodes) if (nd.Tree != null) return true; return false; }

        void DecorateNode(NodeView n, Transform root)
        {
            var rng = new System.Random(n.Id.GetHashCode());
            bool woods = LookTable.NodeIs(n.Kind, "trees");
            float scale = n.Purity <= 0.5f ? 0.85f : n.Purity >= 2f ? 1.2f : 1f;
            float spread = Mathf.Min(0.95f * scale, n.Radius * 0.4f);
            if (n.SimId != 0) nodeIndex[n.SimId] = nodeLooks.Count;
            // The map's "tree" word on the node (sim ad819bf4, NodeView.Tree); a map that names any tree has the unnamed ones leafy.
            // 23 Nov: before, the words were matched by map node names the drawing never saw, so no named pine was ever drawn.
            if (woods && n.SimId != 0 && (n.Tree != null || MapNamesTrees())) pineBySim[n.SimId] = n.Tree == "pine";
            // A kind whose row says "model" is one model standing on its spot (a pond, FTT-315: the art's own file, drawn whole), nothing of a boulder.
            string standing = LookTable.S(LookTable.Node(n.Kind), "model");
            if (standing != null && Oak.Has(standing))
            {
                var shown = Oak.Make(root, standing);
                shown.transform.localScale *= LookTable.F(LookTable.Node(n.Kind), "modelScale", 1f);   // wider than the spot when the row says so (the pond: water all round the machine on it, not a sliver)
                if (n.SimId != 0) { nodeIndex[n.SimId] = nodeLooks.Count; nodeRoots[n.SimId] = root; }
                nodeLooks.Add(new NodeLook { SimId = n.SimId, Kind = n.Kind, Standing = true, Root = root.gameObject, Pos = root.position, Rot = Quaternion.identity });
                return;
            }
            if (woods)
            {
                // One big tree per node, drawn instanced in ShowNodes (thousands on the wooded maps):
                // no GameObject per tree.
                nodeLooks.Add(new NodeLook { SimId = n.SimId, Kind = n.Kind, Woods = true, Dead = DeadSpot(n.X, n.Y), Root = root.gameObject, Pos = root.position, Rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Scale = scale });
                if (n.SimId != 0) nodeRoots[n.SimId] = root;
                return;
            }
            // A rock node is one big boulder, tree sized (about the node's radius), drawn instanced in
            // ShowNodes through three sizes by the stone left; no heaps of small rocks (Yassine).
            if (n.SimId != 0) { nodeRoots[n.SimId] = root; }
            nodeLooks.Add(new NodeLook { SimId = n.SimId, Woods = false, Boulder = true, Kind = n.Kind, Root = root.gameObject, Pos = root.position, Rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Scale = Mathf.Clamp(n.Radius, 0.8f, 1.2f) * 2f });   // tree sized: a 2.5 m ore node gets a 2.4 m boulder, not 5 m
            return;
        }

        // One boulder of this frame: scaled by the stone left.
        void StampBoulder(NodeLook look, float left, Rect view)
        {
            if (!view.Contains(new Vector2(look.Pos.x, look.Pos.z))) return;
            if (Oak.Has("rock_node") && Oak.Has("rock_node_mid") && Oak.Has("rock_node_small"))
            {
                // FTT-367 (his words: three sizes, full to 75 %, 75 to 25 %, under 25 %): the rules' share left picks one of art's three rocks; spent is the small one flattened.
                int rockSize = left <= 0f ? 2 : look.Share > 0.75f ? 0 : look.Share > 0.25f ? 1 : 2;
                BoulderStamp(look.Kind, rockSize).Add(Matrix4x4.TRS(look.Pos, look.Rot, left <= 0f ? new Vector3(0.6f, 0.3f, 0.6f) : Vector3.one));
                return;
            }
            var stamp = BoulderStamp(look.Kind);
            // Scaled by the stone left, smoothly (Yassine): full is the whole boulder, it shrinks
            // and flattens as it is mined, and grows back as it regrows; spent: a small stone.
            float lf = Mathf.Clamp01(left);
            var size = lf <= 0f ? new Vector3(0.3f, 0.15f, 0.3f) : new Vector3(0.35f + 0.65f * lf, 0.2f + 0.8f * lf, 0.35f + 0.65f * lf);
            stamp.Add(Matrix4x4.TRS(look.Pos, look.Rot, size * look.Scale));
        }

        // One tree of this frame, into the stamp that fits it: dead, feel's leafy or pine (lit when a held camp would reach it), or the old kit trees.
        void StampTree(NodeLook look, RenderSnapshot s, int want, Rect view, bool feelTrees, bool blink, bool leafyOn, float leafP, bool leafAutumn)
        {
            if (!view.Contains(new Vector2(look.Pos.x, look.Pos.z))) return;
            var pos = TreeRides.TryGetValue(look.SimId, out var ride) ? ride.Pos : look.Pos;   // FTT-367: a tree the hook is pulling is drawn where the hook has it
            if (WorldKit.BlocksView(rig != null ? rig.Cam : null, pos.x, pos.z, 1.5f * look.Scale, 4f * look.Scale)) return;   // a proof picture's clear view
            TreesWalked++;
            if (Hollowtide.Bridge.WorkReach.Reaches(look.Pos.x, look.Pos.z, s.NodeRadius[look.Row])) { ReachedTrees++; if (look.Dead) ReachedDead++; if (want == 0) ReachedSpent++; }
            if (look.Dead && want > 0 && Oak.Has("prop_dead_tree"))
            {
                deadTreeStamp ??= new ModelStamp("prop_dead_tree", Oak.Picture("oak_palette"), Color.white, 3.2f, true);
                deadTreeStamp.Add(Matrix4x4.TRS(pos, look.Rot, Vector3.one * look.Scale));
            }
            else if (feelTrees)
            {
                // 18 Nov (design, Yassine: "I still see old trees only"): every gatherable tree from feel's set. Leafy (three
                // shapes, turning with the seasons) or feel's conifer, by content's "tree" per node when the map carries it, else
                // from the node id, about two leafy for one pine. Smaller as it is cut; a stump when spent.
                bool lit = blink && want > 0 && Hollowtide.Bridge.WorkReach.Reaches(look.Pos.x, look.Pos.z, s.NodeRadius[look.Row]);
                if (lit) TreesBlinking++;
                int size = want == 0 ? 0 : 3 - want;   // 0 full, 1 middle, 2 small
                bool pine = IsPine(look.SimId), made = pine ? feelPines[size] != null : leafy.HasSizes;   // art's own model of this size exists
                var at = Matrix4x4.TRS(pos, look.Rot, Vector3.one * look.Scale * (made || want == 3 || want == 0 ? 1f : want == 2 ? 0.78f : 0.55f));
                if (want == 0) feelStump.Add(at);
                else if (pine) { var set = lit ? feelPinesLit : feelPines; (set[made ? size : 0] ?? feelPines[0]).Add(at); }
                else (lit ? leafyLit : leafy).Add(at, look.SimId, leafP, leafAutumn, s.Winter, made ? size : 0);
            }
            else if (blink && want > 0 && Hollowtide.Bridge.WorkReach.Reaches(look.Pos.x, look.Pos.z, s.NodeRadius[look.Row]))
            {
                litStamps[3 - want].Add(Matrix4x4.TRS(pos, look.Rot, Vector3.one * look.Scale));
                TreesBlinking++;
            }
            else if (leafyOn && want > 0 && (look.SimId * 2654435761u) % 2 == 0)
                leafy.Add(Matrix4x4.TRS(pos, look.Rot, Vector3.one * look.Scale * (want == 3 ? 1f : want == 2 ? 0.78f : 0.55f)), look.SimId, leafP, leafAutumn, s.Winter);
            else treeStamps[want == 0 ? 3 : 3 - want].Add(Matrix4x4.TRS(pos, look.Rot, Vector3.one * look.Scale));
        }

        // The old kit's trees, one stamp per look: big tree, smaller, sapling, stump. Drawn plain, and again lit for the blink.
        ModelStamp[] KitTrees() => new[]
        {
            new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 3.6f, true),
            new ModelStamp("Hex/tree_single_B", hexTex, Color.white, 2.8f, true),
            new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 2.0f, true),
            new ModelStamp("World/Hex/trees_A_cut", hexTex, Color.white, 1.6f),
        };

        void ShowNodes(RenderSnapshot s)
        {
            SyncNodes(s);
            ExpireRides();
            int n = nodeLooks.Count;
            // Trees: drawn instanced, one stamp per look (big tree, smaller, sapling, stump).
            if (treeStamps == null)
                treeStamps = KitTrees();
            if (treeAutumnShown < 0f) foreach (var st in treeStamps) st.Tint(Color.Lerp(Color.white, AutumnTint, autumn));
            foreach (var st in treeStamps) st.Clear();
            // 18 Nov (feel 928bb145): about half the gatherable trees are feel's leafy ones, turning clump by clump with the season.
            if (leafy == null && Oak.Has("tree_leafy")) leafy = new LeafyStamp(3.4f);
            bool leafyOn = leafy != null && leafy.Ready;
            string seasonName = s.SeasonName ?? "";
            bool leafAutumn = seasonName.Equals("autumn", System.StringComparison.OrdinalIgnoreCase) || seasonName.Equals("fall", System.StringComparison.OrdinalIgnoreCase);
            float leafP = Mathf.Clamp01(SeasonProgressShown >= 0f ? SeasonProgressShown : s.SeasonProgress);
            if (leafyOn) leafy.Clear();
            CutTrees.LeafNow ??= () => (leafNowP, leafNowAutumn, leafNowWinter);   // feel 07be6262: a felled leafy top in the same colours
            leafNowP = leafP; leafNowAutumn = leafAutumn; leafNowWinter = s.Winter;
            bool feelTrees = leafyOn && Oak.Has("tree_conifer") && Oak.Has("tree_stump");
            if (feelTrees)
            {
                var pal = Oak.Picture("oak_palette");
                for (int z = 0; z < 3; z++) { feelPines[z] ??= LeafyStamp.PineSized(3.8f, z); feelPinesLit[z] ??= LeafyStamp.PineSized(3.8f, z); }
                feelStump ??= new ModelStamp("tree_stump", pal, Color.white, 0.6f, true);
                leafyLit ??= new LeafyStamp(3.4f);
                for (int z = 0; z < 3; z++) { feelPines[z]?.Clear(); feelPinesLit[z]?.Clear(); }
                feelStump.Clear(); leafyLit.Clear();
                float pulseF = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
                float k = Mathf.Lerp(1f, BlinkBright, pulseF);
                for (int z = 0; z < 3; z++) feelPinesLit[z]?.Tint(Color.white * k);
                leafyLit.Brighten(k);
            }
            // Trees a held lumber camp would reach blink slowly, about once a second (12 Nov, Yassine after guided-wood: the
            // one small gold square was lost among the trees). The same trees drawn by a second set of stamps whose colour
            // pulses brighter; trees out of reach are drawn as always, nothing on them.
            bool blink = Hollowtide.Bridge.WorkReach.Now && Hollowtide.Bridge.WorkReach.Trees;
            if (blink)
            {
                litStamps ??= KitTrees();
                float pulse = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
                var lit = Color.Lerp(Color.white, AutumnTint, autumn) * Mathf.Lerp(1f, BlinkBright, pulse);
                foreach (var st in litStamps) { st.Tint(lit); st.Clear(); }
            }
            TreesBlinking = 0; ReachedTrees = ReachedDead = ReachedSpent = TreesWalked = 0; BlinkSeen = blink; BlinkFrame = Time.frameCount;
            var view = WorldKit.GroundRect(rig != null ? rig.Cam : null, 8f);
            bool feelDraws = FeelHooks.NodesDrawnByFeel.Count > 0;
            for (int i = 0; i < n; i++)
            {
                var look = nodeLooks[i];
                if (look.Row < 0 || look.Row >= s.NodeCount) continue;
                float left = s.NodeLeft[look.Row];
                look.Left = left;
                // FTT-367 (his words: full to 75 %, 75 to 25 %, under 25 %): the three sizes come from the rules' own share left (NodeShare), spent is a stump.
                float share = s.NodeShare[look.Row]; look.Share = share;
                int want = left <= 0f ? 0 : share > 0.75f ? 3 : share > 0.25f ? 2 : 1;
                if (feelDraws && FeelHooks.NodesDrawnByFeel.Contains(look.SimId)) continue;
                if (look.Boulder)
                {
                    StampBoulder(look, left, view);
                    continue;
                }
                if (look.Woods)
                {
                    StampTree(look, s, want, view, feelTrees, blink, leafyOn, leafP, leafAutumn);
                    continue;
                }
                if (look.Standing) continue;
                if (look.Shown == want) continue;
                look.Shown = want;
                // Rock: one piece per third left.
                for (int k = 0; k < 3; k++) look.Pieces[k].SetActive(k < want);
                look.Dry.SetActive(want == 0);
            }
            foreach (var st in treeStamps) st.Draw();
            if (leafyOn) leafy.Draw();
            if (feelTrees) { for (int z = 0; z < 3; z++) { feelPines[z]?.Draw(); feelPinesLit[z]?.Draw(); } feelStump.Draw(); leafyLit.Draw(); }
            if (blink) foreach (var st in litStamps) st.Draw();
            if (deadTreeStamp != null) { deadTreeStamp.Draw(); deadTreeStamp.Clear(); }
            foreach (var st in boulderStamps.Values) { st.Draw(); st.Clear(); }
        }
    }
}
