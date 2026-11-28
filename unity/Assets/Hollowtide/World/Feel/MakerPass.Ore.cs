using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-401 (his must-have 28 Nov: the mine shows the material of its nearest node): a gatherer whose row says "oreParts" (the part names without their item, "mine_chunk,mine_ore,mine_load,mine_heap")
    // and "oreOf" (a node kind to the item suffix: {"quarry": "stone", "iron": "iron_ore", ...}) has one set of parts for each item, named <part>_<item>. It shows the set of the node it works
    // (FeelHooks.NodeKind of its work node, the rules' own) and hides the others. Nothing here names a kind: the words are the row's.
    public sealed partial class MakerPass
    {
        sealed class OrePart { public Transform Part; public string Item; }

        public static string OreShownLast = "";   // checks: the item the last mine showed

        static void OreParts(Maker m, string kind)
        {
            var row = LookTable.Building(kind);
            string words = LookTable.S(row, "oreParts");
            if (words == null || row["oreOf"] == null) return;
            var list = new List<OrePart>();
            foreach (var t in m.Root.GetComponentsInChildren<Transform>(true))
                foreach (var w in words.Split(','))
                {
                    string prefix = w.Trim() + "_";
                    int at = t.name.IndexOf(prefix);
                    if (at >= 0) list.Add(new OrePart { Part = t, Item = t.name.Substring(at + prefix.Length) });
                }
            if (list.Count > 0) m.Ores = list;
        }

        static void OreShow(Maker m)
        {
            string node = FeelHooks.NodeKind(m.Node);
            if (node == m.OreNode) return;   // the same kind as last frame: nothing to change
            m.OreNode = node;
            string want = node != null ? LookTable.S(LookTable.Building(m.Kind)["oreOf"], node) : null;
            OreShownLast = want ?? "";
            foreach (var o in m.Ores) if (o.Part != null) o.Part.gameObject.SetActive(o.Item == want);
        }
    }
}
