using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Walls from the snapshot: each wall is a line from one point to another, drawn as one piece model
    // repeated along it (a table from the game layer maps a wall kind name to its piece and the piece
    // length). Rebuilt only when the wall list changes.
    public sealed class WallRenderer : MonoBehaviour
    {
        public sealed class Look { public Func<Transform, GameObject> Piece; public float PieceLength = 1f; }
        public readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>();
        public IReadOnlyList<string> KindNames;
        int version = -1;
        Transform root;

        public void Show(RenderSnapshot s)
        {
            if (s.WallVersion == version) return;
            version = s.WallVersion;
            if (root != null) Destroy(root.gameObject);
            root = new GameObject("walls").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < s.WallCount; i++)
            {
                string kind = KindNames != null && s.WallKind[i] >= 0 && s.WallKind[i] < KindNames.Count ? KindNames[s.WallKind[i]] : null;
                if (kind == null || !Looks.TryGetValue(kind, out var look)) continue;
                var a = WorldKit.ToWorld(s.WallFromX[i], s.WallFromY[i]);
                var b = WorldKit.ToWorld(s.WallToX[i], s.WallToY[i]);
                float len = Vector3.Distance(a, b);
                var dir = len > 0.001f ? (b - a) / len : Vector3.right;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / look.PieceLength));
                for (int k = 0; k < n; k++)
                {
                    var spot = new GameObject("piece").transform;
                    spot.SetParent(root, false);
                    spot.position = a + dir * (len * (k + 0.5f) / n);
                    spot.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 90, 0);
                    look.Piece(spot);
                }
            }
        }
    }
}
