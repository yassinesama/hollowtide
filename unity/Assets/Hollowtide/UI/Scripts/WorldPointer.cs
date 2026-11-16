using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A big gold arrow over a building on the map, bobbing, for a guided step that asks to click it (16 Nov: content's
    // "arrowToBuilding" helper; the step's look building, State tutorial lookAt). Hidden once the step is done.
    public class WorldPointer
    {
        readonly RectTransform arrow;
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
        }

        // Every frame: the building's top in screen pixels, or null to hide.
        public void Refresh(Vector2? screen)
        {
            arrow.gameObject.SetActive(screen != null);
            if (screen == null) return;
            arrow.SetAsLastSibling();
            arrow.position = screen.Value + Vector2.up * (18f + 8f * Mathf.Sin(Time.unscaledTime * 4f));
        }
    }
}
