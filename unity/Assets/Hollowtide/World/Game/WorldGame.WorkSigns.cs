using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-508 (his ask 29 Nov: he could not tell what a mine was mining): a building whose look row says "showsNode" carries the square icon of the item
    // its work node gives, on a small board above it that faces the camera. The node is the rules' (BuildingWorkNode), its kind the node's own, the item
    // the rules' content (NodeItem); when the building moves on to another node kind the icon follows. Nothing here names a kind.
    public sealed partial class WorldGame
    {
        static readonly bool newRunWorkSigns = PerRun(w => { foreach (var b in w.workSigns.Values) if (b != null) Destroy(b.gameObject); w.workSigns.Clear(); w.workSignItems.Clear(); });

        readonly Dictionary<int, Transform> workSigns = new Dictionary<int, Transform>();   // a building's board
        readonly Dictionary<int, string> workSignItems = new Dictionary<int, string>();   // the item its board shows
        readonly HashSet<int> workSignSeen = new HashSet<int>();
        public string WorkSignItem(int building) => workSigns.TryGetValue(building, out var b) && b != null && b.gameObject.activeSelf && workSignItems.TryGetValue(building, out var item) ? item : null;   // checks: the item a building's sign shows

        // The item a map node gives, from the rules' content: the live sim's, or in a film the sim made on the film's own content.
        string NodeGives(int node)
        {
            string kind = FeelHooks.NodeKind(node);
            var sim = runner.Sim is RealSim rs ? rs.Sim : runner.Sim is FilmSource fs ? fs.ContentSim : null;
            if (kind == null || sim == null || !sim.Content.NodeItem.TryGetValue(kind, out int item)) return null;
            var items = sim.Content.Tables.Items;
            return item >= 0 && item < items.Count ? items[item] : null;
        }

        void WorkSigns(RenderSnapshot cur)
        {
            if (cur == null) return;
            workSignSeen.Clear();
            var names = runner.Sim.BuildingNames;
            var cam = Camera.main;
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                int node = cur.BuildingWorkNode[i];
                if (node <= 0) continue;
                string kind = names[cur.BuildingKind[i]];
                if (!LookTable.BuildingIs(kind, "showsNode")) continue;
                int id = cur.BuildingId[i];
                workSignSeen.Add(id);
                if (!workSigns.TryGetValue(id, out var board))
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "work sign " + kind;
                    q.transform.localScale = Vector3.one * LookTable.F(LookTable.Building(kind), "signSize", 1.1f);
                    workSigns[id] = board = q.transform; workSignItems[id] = "?";
                }
                string item = NodeGives(node);
                if (item != workSignItems[id])
                {
                    workSignItems[id] = item;
                    var mat = ItemPicture(item);
                    board.gameObject.SetActive(mat != null);
                    if (mat != null) board.GetComponent<Renderer>().sharedMaterial = mat;
                }
                if (!board.gameObject.activeSelf) continue;
                float x = cur.BuildingX[i], y = cur.BuildingY[i];
                board.position = new Vector3(x, Ground.At(x, y) + LookTable.F(LookTable.Building(kind), "signLift", 3.6f), y);
                if (cam != null) board.rotation = Quaternion.LookRotation(board.position - cam.transform.position);
            }
            if (workSigns.Count > workSignSeen.Count)
            {
                var gone = new List<int>();
                foreach (var kv in workSigns) if (!workSignSeen.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (int id in gone) { if (workSigns[id] != null) Destroy(workSigns[id].gameObject); workSigns.Remove(id); workSignItems.Remove(id); }
            }
        }
    }
}
