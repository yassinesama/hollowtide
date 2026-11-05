using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Phones: a small round window beside the finger, showing the tiles under it, zoomed, with the
    // ghost and its arrows. It is a second little camera at the main camera's angle, drawing into a
    // small picture, and it only exists and draws while a finger is aiming.
    public class Loupe
    {
        public const float Points = 180f, FingerGap = 60f;
        const int Pixels = 256;
        const float Tiles = 3f;

        readonly RectTransform parent, window;
        readonly RawImage view;
        readonly RectTransform captionBack;
        readonly Text captionText;
        float captionY;
        Camera cam;
        RenderTexture picture;

        public Loupe(RectTransform parent)
        {
            this.parent = parent;
            var ring = UiKit.Image("Loupe", parent, new Color(1f, 1f, 1f, 0.9f), UiKit.Circle);
            window = ring.rectTransform;
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(Points + 6f, Points + 6f);

            var hole = UiKit.Image("hole", window, Color.white, UiKit.Circle);
            hole.rectTransform.Fill(3f);
            hole.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var r = UiKit.Rect("view", hole.rectTransform).Fill();
            view = r.gameObject.AddComponent<RawImage>();
            view.raycastTarget = false;

            // A small cross on the exact spot.
            foreach (var size in new[] { new Vector2(20, 2), new Vector2(2, 20) })
            {
                var bar = UiKit.Image("cross", window, new Color(1f, 1f, 1f, 0.9f)).rectTransform;
                bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
                bar.sizeDelta = size;
            }
            // What the tool says (a line's price, why it cannot go), on the side away from the finger.
            captionBack = UiKit.Image("caption", window, new Color(0.08f, 0.06f, 0.05f, 0.88f)).rectTransform;
            captionBack.anchorMin = captionBack.anchorMax = new Vector2(0.5f, 0.5f);
            captionText = UiKit.Label("text", captionBack, "", 15, UiKit.Text, TextAnchor.MiddleCenter, true);
            captionText.rectTransform.Fill();
            captionBack.gameObject.SetActive(false);
            window.gameObject.SetActive(false);
        }

        public void Caption(string words, Color color)
        {
            bool on = !string.IsNullOrEmpty(words);
            captionBack.gameObject.SetActive(on);
            if (!on) return;
            captionText.text = words; captionText.color = color;
            captionBack.sizeDelta = new Vector2(captionText.preferredWidth + 18f, 26f);
            captionBack.anchoredPosition = new Vector2(0f, captionY);
        }

        public void Hide()
        {
            if (window.gameObject.activeSelf) window.gameObject.SetActive(false);
            if (cam != null && cam.gameObject.activeSelf) cam.gameObject.SetActive(false);
        }

        // spot: the ground under the finger. screen: where the window's centre goes. below: the window
        // sits under the finger.
        public void Show(Vector2 spot, Vector2 screen, Camera main, float uiScale, bool below)
        {
            if (main == null) { Hide(); return; }
            captionY = (below ? -1f : 1f) * (Points / 2f + 18f);
            if (cam == null) Make(main);
            if (!cam.gameObject.activeSelf) cam.gameObject.SetActive(true);
            if (!window.gameObject.activeSelf) window.gameObject.SetActive(true);
            window.SetAsLastSibling();

            // Same angle, same distance, centred on the spot, and narrow enough to see three tiles.
            var at = new Vector3(spot.x, 0f, spot.y);
            float distance = Vector3.Distance(main.transform.position, at);
            var turn = main.transform.rotation;
            cam.transform.SetPositionAndRotation(at - turn * Vector3.forward * distance, turn);
            float half = Tiles * PlacementTool.WorldPerTile / 2f;
            cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(half / Mathf.Max(0.1f, distance)) * Mathf.Rad2Deg, 1f, 60f);
            cam.backgroundColor = main.backgroundColor;
            cam.cullingMask = main.cullingMask;

            float keep = (Points / 2f + 8f) * uiScale;
            screen.x = Mathf.Clamp(screen.x, keep, Mathf.Max(keep, Screen.width - keep));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out var local);
            window.localPosition = local;
        }

        void Make(Camera main)
        {
            picture = new RenderTexture(Pixels, Pixels, 16) { name = "Loupe" };
            var go = new GameObject("Loupe camera");
            cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.targetTexture = picture;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.ResetAspect();
            cam.orthographic = false;
            cam.depth = main.depth - 1f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            view.texture = picture;
        }
    }
}
