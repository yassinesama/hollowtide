using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Lightning (VFX brief 2d): a jagged chain from the tower top through each enemy it jumped to,
    // 8 bends per hop with 0.3 m of sideways jitter, a white core 0.08 m wide over a pale yellow glow
    // 0.25 m wide, the bends picked again 3 times in 0.15 s, then gone. A few bolts at once at most,
    // so plain line renderers from a small pool.
    public sealed class BoltRenderer : MonoBehaviour
    {
        const int Pool = 12, Bends = 8;
        const float Life = 0.15f;
        sealed class Bolt { public LineRenderer Core, Glow; public List<Vector3> Points = new List<Vector3>(); public float Born, Next; }
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly List<Vector3> path = new List<Vector3>();

        public void Fire(IReadOnlyList<Vector3> chain)
        {
            if (chain.Count < 2) return;
            Bolt b = null;
            foreach (var x in bolts) if (!x.Core.enabled) { b = x; break; }
            if (b == null)
            {
                if (bolts.Count >= Pool) b = bolts[0];
                else { b = new Bolt { Glow = Line("glow", 0.25f, new Color(1f, 0.95f, 0.55f, 0.55f)), Core = Line("core", 0.08f, Color.white) }; bolts.Add(b); }
            }
            b.Points.Clear(); b.Points.AddRange(chain);
            b.Born = Time.time; b.Next = 0f;
            b.Core.enabled = b.Glow.enabled = true;
        }

        LineRenderer Line(string name, float width, Color c)
        {
            var go = new GameObject("bolt " + name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = WorldKit.Flat(c);
            l.widthMultiplier = width;
            l.numCapVertices = 2;
            l.alignment = LineAlignment.View;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.enabled = false;
            return l;
        }

        void LateUpdate()
        {
            float t = Time.time;
            foreach (var b in bolts)
            {
                if (!b.Core.enabled) continue;
                if (t - b.Born > Life) { b.Core.enabled = b.Glow.enabled = false; continue; }
                if (t < b.Next) continue;
                b.Next = t + Life / 3f;
                // New bends each time: the bolt crackles.
                path.Clear();
                for (int h = 0; h + 1 < b.Points.Count; h++)
                {
                    Vector3 a = b.Points[h], z = b.Points[h + 1];
                    var side = Vector3.Cross((z - a).normalized, Vector3.up);
                    if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                    for (int i = 0; i < Bends; i++)
                    {
                        float f = (float)i / Bends;
                        var p = Vector3.Lerp(a, z, f);
                        if (i > 0) p += side * Random.Range(-0.3f, 0.3f) + Vector3.up * Random.Range(-0.15f, 0.15f);
                        path.Add(p);
                    }
                }
                path.Add(b.Points[b.Points.Count - 1]);
                b.Core.positionCount = b.Glow.positionCount = path.Count;
                for (int i = 0; i < path.Count; i++) { b.Core.SetPosition(i, path[i]); b.Glow.SetPosition(i, path[i]); }
            }
        }
    }
}
