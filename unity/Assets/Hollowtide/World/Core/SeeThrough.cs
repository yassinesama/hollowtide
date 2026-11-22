using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (design, Yassine: the main base is so tall he cannot see what is behind it). A tall model's upper part turns see through
    // (WorldToon's _CutAbove and _SeeThrough: a sparse dotted ghost of itself) while something that matters stands behind it from the
    // camera; its foot and doors stay solid. Eased over 0.2 s each way. Set through a property block per renderer, so the shared
    // palette material is never changed.
    public sealed class SeeThrough
    {
        static readonly int CutAboveId = Shader.PropertyToID("_CutAbove"), AmountId = Shader.PropertyToID("_SeeThrough");
        readonly Renderer[] rends;
        MaterialPropertyBlock blockMade;
        MaterialPropertyBlock block => blockMade ??= new MaterialPropertyBlock();   // made on first use: Unity refuses one made while a MonoBehaviour is being constructed (health B1k)
        float amount = -1f;
        public float Amount => Mathf.Max(0f, amount);

        public SeeThrough(GameObject go) { rends = go != null ? go.GetComponentsInChildren<Renderer>(true) : new Renderer[0]; }
        public SeeThrough(Renderer[] rends) { this.rends = rends ?? new Renderer[0]; }
        // A whole part faded (cut far below the ground).
        public const float Whole = -10000f;

        // Ease toward see through (want) or solid, cut at world height cutY.
        public void Step(bool want, float cutY)
        {
            float next = Mathf.MoveTowards(Mathf.Max(0f, amount), want ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (Mathf.Approximately(next, amount)) return;
            amount = next;
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (amount <= 0f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(block);
                block.SetFloat(CutAboveId, cutY);
                block.SetFloat(AmountId, amount);
                r.SetPropertyBlock(block);
            }
        }

        // Does the box (centre on the ground, half width, from footY to topY) hide this world point from the camera: the point
        // falls inside the box's screen outline above the foot, and lies farther from the camera than the box's middle.
        public static bool Hides(Camera cam, Vector3 centre, float halfWidth, float footY, float topY, Vector3 point)
        {
            if (cam == null) return false;
            var p = cam.WorldToScreenPoint(point);
            if (p.z <= 0f) return false;
            var mid = cam.WorldToScreenPoint(new Vector3(centre.x, (footY + topY) * 0.5f, centre.z));
            if (p.z <= mid.z) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3(centre.x + ((i & 1) == 0 ? -halfWidth : halfWidth), (i & 2) == 0 ? footY : topY, centre.z + ((i & 4) == 0 ? -halfWidth : halfWidth));
                var s = cam.WorldToScreenPoint(c);
                if (s.z <= 0f) continue;
                x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y);
            }
            return p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1;
        }
    }
}
