using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Fresh cuts on a boulder that is being mined: pale scars on the side the hits come from, one more
    // for each quarter of the rock taken, up to four. The world still draws the boulder and shrinks it;
    // these sit on its face and shrink with it. A rock that grew back whole loses its scars.
    public sealed class RockCuts
    {
        const float BoulderRadius = 1f;
        static readonly float[] Around = { -18f, 22f, -48f, 50f };   // degrees round the rock from the worker
        static readonly float[] Up = { 0.45f, 0.75f, 0.25f, 0.6f };   // height, as a share of the rock's radius

        sealed class Rock { public Vector3 At, Toward; }
        readonly Dictionary<int, Rock> rocks = new Dictionary<int, Rock>();
        readonly List<int> done = new List<int>();
        InstancedBatch scars;

        // How wide the world draws a boulder with this share left (ShowNodes in WorldGame).
        public static float RadiusAt(float left) => BoulderRadius * (0.35f + 0.65f * Mathf.Clamp01(left));

        public void Clear() => rocks.Clear();

        public void Hit(int node, Vector3 from)
        {
            if (rocks.ContainsKey(node)) return;
            string kind = FeelHooks.NodeKind(node);
            if (kind == null || LookTable.NodeTool(kind) == "chop") return;   // chopped, not cut: no rock chips
            var root = FeelHooks.Node(node);
            if (root == null) return;
            var toward = Vector3.ProjectOnPlane(from - root.position, Vector3.up);
            rocks[node] = new Rock { At = root.position, Toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward };
        }

        public void Show(Rect view)
        {
            if (rocks.Count == 0) return;
            scars ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Toon(new Color(0.8f, 0.78f, 0.74f), null, 2f), false);
            scars.Clear();
            done.Clear();
            foreach (var pair in rocks)
            {
                var r = pair.Value;
                if (FeelHooks.Node(pair.Key) == null) { done.Add(pair.Key); continue; }
                float left = FeelHooks.NodeLeft(pair.Key);
                if (left >= 0.999f) { done.Add(pair.Key); continue; }
                if (left <= 0.01f || !view.Contains(new Vector2(r.At.x, r.At.z))) continue;
                float radius = RadiusAt(left);
                int count = Mathf.Clamp(Mathf.CeilToInt((1f - left) * Around.Length), 1, Around.Length);
                for (int k = 0; k < count; k++)
                {
                    var out1 = Quaternion.Euler(0f, Around[k], 0f) * r.Toward;
                    var spot = r.At + out1 * radius * 0.82f + Vector3.up * radius * Up[k];
                    var turn = Quaternion.LookRotation(out1) * Quaternion.Euler(-30f, 0f, 20f * (k % 2 == 0 ? 1f : -1f));
                    scars.Add(Matrix4x4.TRS(spot, turn, new Vector3(0.34f, 0.1f, 0.3f) * Mathf.Max(0.6f, radius)));
                }
            }
            foreach (var id in done) rocks.Remove(id);
            scars.Draw();
        }
    }
}
