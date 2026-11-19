using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A big gold arrow over a building on the map, bobbing, for a guided step that asks to click it (16 Nov: content's
    // "arrowToBuilding" helper; the step's look building, State tutorial lookAt). Hidden once the step is done.
    public class WorldPointer
    {
        readonly RectTransform arrow;
        // A ring of gold dots on the ground where a guided step sends a unit (17 Nov, design: the mage's place at the gate was not
        // marked). The caller projects the ground circle; each dot sits on one of its points.
        public const int MarkDots = 20;
        readonly Image[] mark = new Image[MarkDots];
        public bool Marking => mark[0].gameObject.activeSelf;
        public bool Showing => arrow.gameObject.activeSelf;

        public WorldPointer(Transform parent)
        {
            arrow = UiKit.Rect("WorldPointer", parent);
            arrow.sizeDelta = Vector2.zero;
            void Stroke(float w, float h, float turn)
            {
                var bar = UiKit.Image("stroke", arrow, UiKit.Gold);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(w, h));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var edge = bar.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0, 0, 0, 0.95f); edge.effectDistance = new Vector2(2, -2);
            }
            Stroke(10, 56, 0); Stroke(10, 28, 40); Stroke(10, 28, -40);
            arrow.gameObject.SetActive(false);
            for (int i = 0; i < MarkDots; i++)
            {
                mark[i] = UiKit.Image("place mark", parent, UiKit.Gold, UiKit.Circle);
                mark[i].raycastTarget = false;
                mark[i].rectTransform.sizeDelta = new Vector2(9, 9);
                var edge = mark[i].gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0, 0, 0, 0.8f); edge.effectDistance = new Vector2(1, -1);
                mark[i].gameObject.SetActive(false);
            }
        }

        // Every frame: the ground circle's points in screen pixels (MarkDots of them), or null to hide.
        public void RefreshMark(Vector2[] screen)
        {
            float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = 0; i < MarkDots; i++)
            {
                bool on = screen != null;
                if (mark[i].gameObject.activeSelf != on) mark[i].gameObject.SetActive(on);
                if (!on) continue;
                mark[i].rectTransform.position = screen[i];
                mark[i].rectTransform.localScale = Vector3.one * pulse;
            }
        }

        // Every frame: the building's top in screen pixels, or null to hide.
        public bool Shown => arrow != null && arrow.gameObject.activeSelf;   // shots

        public void Refresh(Vector2? screen)
        {
            arrow.gameObject.SetActive(screen != null);
            if (screen == null) return;
            arrow.SetAsFirstSibling();   // it points into the world: the top panels and the advice line draw over it (22:51 shot: it sat on the advice text)
            arrow.position = screen.Value + Vector2.up * (18f + 8f * Mathf.Sin(Time.unscaledTime * 4f));
        }
    }
}
