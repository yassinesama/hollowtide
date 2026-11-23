using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // A small bar over each building on the clock and each tree coming down: gold fills as a frame
    // rises, green fills as a night repair mends (rules 101), red empties as a thing comes down. Belt tiles and walls are too many and too small for
    // one each; their height or grey says it. The bars are kept and reused.
    public sealed class SiteBars : MonoBehaviour
    {
        const float Width = 1.6f, Height = 0.28f, Lift = 0.5f, TreeTop = 3.5f;

        sealed class Bar { public Transform Root, Fill; public Renderer FillLook; }
        readonly List<Bar> bars = new List<Bar>();
        Material backMat, riseMat, downMat, mendMat;

        public void Show(RenderSnapshot s, BuildingRenderer buildings)
        {
            var cam = Camera.main;
            var facing = cam != null ? Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f) : Quaternion.identity;
            int n = 0;
            for (int i = 0; i < s.SiteCount; i++)
            {
                float top = s.SiteTree[i] ? TreeTop : buildings.FrameTop(s.SiteId[i]);
                if (top <= 0f) continue;
                if (n == bars.Count) bars.Add(Make());
                var bar = bars[n++];
                bool down = s.SiteDown[i];
                float left = down ? 1f - s.SiteProgress[i] : s.SiteProgress[i];
                bar.Root.gameObject.SetActive(true);
                bar.Root.SetPositionAndRotation(WorldKit.ToWorld(s.SiteX[i], s.SiteY[i], top + Lift), facing);
                bar.Fill.localScale = new Vector3(Width * left, Height * 0.7f, 0.12f);
                bar.Fill.localPosition = new Vector3(Width * (left - 1f) / 2f, 0f, 0f);
                bar.FillLook.sharedMaterial = down ? downMat : s.SiteMend[i] ? mendMat : riseMat;
            }
            for (int i = n; i < bars.Count; i++) bars[i].Root.gameObject.SetActive(false);
        }

        Bar Make()
        {
            backMat ??= WorldKit.Toon(new Color(0.12f, 0.12f, 0.14f), null, 0f);
            riseMat ??= WorldKit.Toon(new Color(0.95f, 0.72f, 0.2f), null, 0f);
            downMat ??= WorldKit.Toon(new Color(0.85f, 0.25f, 0.2f), null, 0f);
            mendMat ??= WorldKit.Toon(new Color(0.35f, 0.8f, 0.3f), null, 0f);
            var root = new GameObject("bar").transform;
            root.SetParent(transform, false);
            var back = WorldKit.Box(root, Vector3.zero, Quaternion.identity, new Vector3(Width + 0.08f, Height, 0.08f), backMat);
            back.transform.localPosition = Vector3.zero;
            var fill = WorldKit.Box(root, Vector3.zero, Quaternion.identity, Vector3.one, riseMat);
            return new Bar { Root = root, Fill = fill.transform, FillLook = fill.GetComponent<Renderer>() };
        }
    }
}
