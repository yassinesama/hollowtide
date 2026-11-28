using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/items.json and content/nodes.json: items, node kinds, recipes and costs.
    public sealed partial class GameContent
    {
        public int Wood = -1;
        /// <summary>Which item each node kind gives: woods to wood, quarry to stone and so on.</summary>
        public readonly Dictionary<string, int> NodeItem = new Dictionary<string, int>();
        /// <summary>Per node kind name: wood grown back per second (0 none) and the most it grows back to (0: its starting amount).</summary>
        public readonly Dictionary<string, (float perSecond, float max)> NodeRegrow = new Dictionary<string, (float, float)>();
        /// <summary>Per node kind name: seconds an extractor takes per item there (nodes.json secondsPerItem), overriding the extractor's own.</summary>
        public readonly Dictionary<string, float> NodeSeconds = new Dictionary<string, float>();
        /// <summary>Seconds Take down needs on a node of this kind (a tree); absent or 0: at once.</summary>
        public readonly Dictionary<string, float> NodeCutSeconds = new Dictionary<string, float>();

        public int WoodsNodeKind = -1;

        /// <summary>Per item: true when its ring is inside this build. Items above it exist by name only.</summary>
        public bool[] ItemAllowed;

        /// <summary>The node kinds when nodes.json is missing, and the order they load in. nodes.json may change the item and add kinds.</summary>
        static readonly Dictionary<string, string> NodeKindToItem = new Dictionary<string, string>
        {
            { "woods", "wood" }, { "quarry", "stone" }, { "iron", "iron_ore" }, { "coal", "coal" },
            { "copper", "copper" }, { "lapis", "lapis" }, { "silver", "silver" },
        };

        /// <summary>The items (their level, raw, junk, retired) and the node kinds.</summary>
        static void ReadItemsAndNodes(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Items.Properties()) t.Items.Add(p.Name);
            // Items stay known by name at every ring, but a recipe or a tower feed that uses an item above the ring is dropped.
            var itemAllowed = new bool[t.Items.Count];
            foreach (var p in c.Items.Properties()) itemAllowed[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "ring", 1) <= maxRing;
            g.ItemAllowed = itemAllowed;
            t.ItemRing = new int[t.Items.Count];
            foreach (var p in c.Items.Properties()) t.ItemRing[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "ring", 1);
            t.ItemLevel = new int[t.Items.Count];
            t.ItemRaw = new bool[t.Items.Count];
            foreach (var p in c.Items.Properties())
            {
                t.ItemLevel[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "level", 1);
                t.ItemRaw[t.Items.Find(p.Name)] = J.B((JObject)p.Value, "raw", false);
                if (J.B((JObject)p.Value, "junk", false)) { t.ItemJunk ??= new bool[t.Items.Count]; if (t.ItemJunk.Length < t.Items.Count) System.Array.Resize(ref t.ItemJunk, t.Items.Count); t.ItemJunk[t.Items.Find(p.Name)] = true; }
                if (J.B((JObject)p.Value, "retired", false)) t.RetiredItem = t.Items.Find(p.Name); // 15 Nov: the plank, kept for old saves
            }
            g.Wood = t.Items.Find("wood");
            void AddNodeKind(string name, string defaultItem)
            {
                var nodeRow = c.Nodes?[name] as JObject; // nodes.json may be missing
                int item = t.Items.Find((nodeRow != null ? J.S(nodeRow, "item") : null) ?? defaultItem);
                if (item < 0) return;
                t.NodeKinds.Add(name);
                g.NodeItem[name] = item;
                if (nodeRow != null) g.NodeRegrow[name] = (J.F(nodeRow, "regrowPerSecond", 0), J.F(nodeRow, "maxAmount", 0));
                if (nodeRow != null && nodeRow["secondsPerItem"] != null) g.NodeSeconds[name] = J.F(nodeRow, "secondsPerItem", 0);
                if (nodeRow != null && nodeRow["cutSeconds"] != null) g.NodeCutSeconds[name] = J.F(nodeRow, "cutSeconds", 0); ReadNodeWords(g, name, nodeRow);
            }
            foreach (var kv in NodeKindToItem) AddNodeKind(kv.Key, kv.Value);
            if (c.Nodes != null) foreach (var row in c.Nodes.Properties()) if (!NodeKindToItem.ContainsKey(row.Name)) AddNodeKind(row.Name, null);   // a kind new in nodes.json
            g.WoodsNodeKind = t.NodeKinds.Find("woods");
            if (g.WoodsNodeKind >= 0) t.BlockingNodeKinds = new[] { g.WoodsNodeKind }; // trees block walkers until cut (4 Nov, second batch)
        }

        static Recipe[] Recipes(Tables t, JToken token, string where, bool[] itemAllowed)
        {
            var list = new List<Recipe>();
            if (token is JArray arr)
                foreach (JObject r in arr)
                {
                    var rec = new Recipe { Seconds = J.F(r, "seconds", 1) };
                    ItemsOf(t, r["in"], where, out rec.In, out rec.InCount);
                    ItemsOf(t, r["out"], where, out rec.Out, out rec.OutCount);
                    bool usable = true;
                    foreach (int it in rec.In) usable &= itemAllowed[it];
                    foreach (int it in rec.Out) usable &= itemAllowed[it];
                    if (!usable) continue; // uses an item of a later ring
                    string unit = J.S(r, "unit");
                    if (unit != null)
                    {
                        rec.UnitKind = t.FindUnit(unit);
                        if (rec.UnitKind < 0) continue; // a unit of a later ring
                    }
                    list.Add(rec);
                }
            return list.ToArray();
        }

        static void ItemsOf(Tables t, JToken token, string where, out int[] items, out int[] counts)
        {
            var i = new List<int>(); var c = new List<int>();
            if (token is JObject o)
                foreach (var p in o.Properties())
                {
                    int it = t.Items.Find(p.Name);
                    if (it < 0) throw new ContentException($"{where}: unknown item {p.Name}");
                    i.Add(it); c.Add((int)p.Value);
                }
            items = i.ToArray(); counts = c.ToArray();
        }

        /// <summary>A price, whole numbers or decimals (decimals make sense per metre).</summary>
        static Cost CostOf(Tables t, JToken token)
        {
            if (!(token is JObject o)) return Cost.Free;
            var items = new List<int>(); var counts = new List<float>();
            foreach (var p in o.Properties())
            {
                int it = t.Items.Find(p.Name);
                if (it < 0) throw new ContentException("cost: unknown item " + p.Name);
                items.Add(it); counts.Add((float)p.Value);
            }
            return new Cost(items.ToArray(), counts.ToArray());
        }
    }
}
