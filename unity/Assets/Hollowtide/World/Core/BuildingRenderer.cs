using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Buildings from the snapshot. A table (filled by the game layer) maps a building kind name to a
    // function that builds its model; this renderer keeps one model per building id, adds new ones
    // and removes gone ones when the building list changes.
    public sealed class BuildingRenderer : MonoBehaviour
    {
        public readonly Dictionary<string, Func<Transform, GameObject>> Makers = new Dictionary<string, Func<Transform, GameObject>>();
        public Func<Transform, GameObject> Fallback;
        public IReadOnlyList<string> KindNames;

        readonly Dictionary<int, Transform> byId = new Dictionary<int, Transform>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        int version = -1;

        // The model of a building id, or null. The game layer uses it for effects on top (a flame, a glow).
        public Transform Find(int id) => byId.TryGetValue(id, out var t) ? t : null;

        public void Show(RenderSnapshot s)
        {
            if (s.BuildingVersion == version) return;
            version = s.BuildingVersion;
            seen.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int id = s.BuildingId[i];
                seen.Add(id);
                if (byId.ContainsKey(id)) continue;
                var root = new GameObject("building " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                root.rotation = Quaternion.Euler(0, -s.BuildingRotation[i], 0);
                string kind = KindNames != null && s.BuildingKind[i] >= 0 && s.BuildingKind[i] < KindNames.Count ? KindNames[s.BuildingKind[i]] : null;
                if (kind != null && Makers.TryGetValue(kind, out var make)) make(root);
                else Fallback?.Invoke(root);
                byId[id] = root;
            }
            gone.Clear();
            foreach (var id in byId.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { Destroy(byId[id].gameObject); byId.Remove(id); }
        }
    }
}
