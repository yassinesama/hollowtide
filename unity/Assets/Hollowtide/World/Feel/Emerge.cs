using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Monsters come out of a portal instead of popping into place. The enemy crowd is drawn with
    // EmergeToon, which hides what stands behind a portal's plane and builds a body up over the first
    // metres in front of it. There is no timer here: each body takes shape at the moment its own sim
    // position crosses the plane, so one after another comes from how the sim lays the batch out behind
    // the portal. The crowd changes shader only once a portal exists, so with no portal nothing at all
    // differs from the world's own look.
    public sealed class Emerge
    {
        // Must match EMERGE_MOST_GATES in EmergeToon.shader.
        const int MostGates = 4;
        static readonly int GateCount = Shader.PropertyToID("_EmergeGateCount");
        static readonly int GateAt = Shader.PropertyToID("_EmergeGateAt");
        static readonly int GateOut = Shader.PropertyToID("_EmergeGateOut");

        public struct Gate { public Vector3 At, Out; public float HalfWidth, Depth; }

        readonly Vector4[] at = new Vector4[MostGates], way = new Vector4[MostGates];
        CrowdRenderer crowd;
        Shader shader;
        int dressed;

        public void Clear() { crowd = null; dressed = 0; }

        // The portals of this map. Empty until the world gives them: see the note to shift-world.
        static readonly List<Gate> NoGates = new List<Gate>();
        public static IReadOnlyList<Gate> Gates() => NoGates;

        public void Show()
        {
            var gates = Gates();
            int count = Mathf.Min(gates.Count, MostGates);
            for (int i = 0; i < count; i++)
            {
                var g = gates[i];
                at[i] = new Vector4(g.At.x, 0f, g.At.z, g.HalfWidth);
                way[i] = new Vector4(g.Out.x, 0f, g.Out.z, g.Depth);
            }
            Shader.SetGlobalFloat(GateCount, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(GateAt, at);
            Shader.SetGlobalVectorArray(GateOut, way);
            Dress();
        }

        // Every look of every enemy kind moves to EmergeToon. It keeps all their settings: the two
        // shaders have the same properties. The looks are made once per run, the hit tints on demand.
        void Dress()
        {
            if (crowd == null)
            {
                dressed = 0;
                foreach (var c in Object.FindObjectsByType<CrowdRenderer>(FindObjectsSortMode.None))
                    if (!c.UseUnits) crowd = c;
                if (crowd == null) return;
            }
            if (dressed == crowd.Looks.Count) return;
            if (shader == null) shader = Resources.Load<Shader>("Feel/EmergeToon");
            if (shader == null || !shader.isSupported) { Debug.LogWarning("Emerge: no EmergeToon, monsters keep the plain look"); return; }
            for (int k = 0; k < crowd.Looks.Count; k++)
            {
                var look = crowd.Looks[k];
                if (look.Material == null) continue;
                look.Material.shader = shader;
                for (int t = 1; t < CrowdRenderer.Tints; t++) look.Tinted(t).shader = shader;
            }
            dressed = crowd.Looks.Count;
        }
    }
}
