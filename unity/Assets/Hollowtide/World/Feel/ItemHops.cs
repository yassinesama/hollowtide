using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Small items hopping in a low arc: into a workshop, out of it. Each hop is started by a sim event
    // and only lasts a moment. At most a few fly at once, so they are drawn one by one.
    public sealed class ItemHops
    {
        const float ArcHeight = 0.5f;

        struct Hop { public BeltRenderer.ItemLook Look; public Vector3 From, To; public float Born, Seconds, ScaleFrom, ScaleTo; }
        readonly List<Hop> hops = new List<Hop>();

        public void Add(string item, Vector3 from, Vector3 to, float seconds, float scaleFrom, float scaleTo)
        {
            var look = FeelHooks.Item(item);
            if (look == null || look.Value.Mesh == null) return;
            hops.Add(new Hop { Look = look.Value, From = from, To = to, Born = Time.time, Seconds = seconds, ScaleFrom = scaleFrom, ScaleTo = scaleTo });
        }

        public void Clear() => hops.Clear();

        public void Show()
        {
            for (int i = hops.Count - 1; i >= 0; i--)
            {
                var h = hops[i];
                float t = (Time.time - h.Born) / h.Seconds;
                if (t >= 1f) { hops.RemoveAt(i); continue; }
                var at = Vector3.Lerp(h.From, h.To, t) + Vector3.up * ArcHeight * Mathf.Sin(t * Mathf.PI);
                var size = h.Look.Scale * BeltRenderer.ItemScale * Mathf.Lerp(h.ScaleFrom, h.ScaleTo, t);   // same size as on the belt
                if (SystemInfo.supportsInstancing)
                    Graphics.RenderMesh(new RenderParams(h.Look.Material), h.Look.Mesh, 0, Matrix4x4.TRS(at, h.Look.Turn, size));
            }
        }
    }
}
