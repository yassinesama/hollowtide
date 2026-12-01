using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The next level's price, always on screen under "Level N" at the strip's right end (16 Nov, design: the level price is
    // the main goal of each chapter). One line per material, stacked (17 Nov, Yassine: "have the material separated. Like
    // wood 150/300 and the progress bar for it and same for the other. Just have them in column, each material one line and
    // have the number within the hp bar of it"): its picture, then a bar like the health bars with "150 / 300" inside, red
    // while short, green once full. With every bar full the block says "Ready to level up" and pulses. A click opens the
    // fire's card, where Level up is.
    public class LevelGoal
    {
        const int MaxItems = 4;
        const float W = 240f, LineH = 24f, Top = 6f, ReadyH = 20f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text ready;
        readonly List<(Image icon, RectTransform track, Image fill, Text words)> lines = new List<(Image, RectTransform, Image, Text)>();
        readonly List<(string item, int need)> bill = new List<(string, int)>();
        public System.Action OnClick;
        public RectTransform Rect => root;
        public bool Showing => root.gameObject.activeSelf;
        public float Height => Showing ? root.sizeDelta.y : 0f;

        public LevelGoal(Transform canvas, UiCatalog catalog, float top)
        {
            this.catalog = catalog;
            var b = UiKit.Button("LevelGoal", canvas, null, 12, () => OnClick?.Invoke());
            root = b.GetComponent<RectTransform>();
            root.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -top - 4), new Vector2(W, 44));
            ready = UiKit.Label("ready", root, "Ready to level up", 13, UiKit.Good, TextAnchor.MiddleCenter, true);
            ready.raycastTarget = false;
            ready.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -Top + 2), new Vector2(-16, ReadyH));
            for (int i = 0; i < MaxItems; i++)
            {
                var icon = UiKit.Image("icon", root, Color.white);
                icon.raycastTarget = false;
                var track = UiKit.Image("track", root, new Color(0.12f, 0.1f, 0.08f, 1f));
                track.raycastTarget = false;
                track.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
                var fill = UiKit.Image("fill", track.transform, UiKit.Bad);
                fill.raycastTarget = false;
                fill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                var words = UiKit.Label("words", track.transform, "", 13, Color.white, TextAnchor.MiddleCenter, true);
                words.raycastTarget = false;
                words.rectTransform.Fill();
                words.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
                lines.Add((icon, track.rectTransform, fill, words));
            }
            UiKit.AddTip(b.gameObject, () => "The next level of the main base: what it costs, from your pile. Click to open the main base");
            root.gameObject.SetActive(false);
        }

        // Every frame: hidden at the top level, with the fire out, or with no price known.
        public void Hide() => root.gameObject.SetActive(false);

        public void Refresh(UiState s)
        {
            var hf = s.hearthfire;
            bool show = hf.lit && hf.bill.Count > 0;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            bill.Clear();
            foreach (var l in hf.bill) if (l.count > 0) bill.Add((l.item, l.count));
            var asDict = new Dictionary<string, int>();
            foreach (var (item, need) in bill) asDict[item] = need;
            bool canPay = WoodPay.CanPay(WoodPay.Of(asDict), s.Pile);
            ready.enabled = canPay;
            float y = Top + (canPay ? ReadyH : 0f);
            for (int i = 0; i < lines.Count; i++)
            {
                bool on = i < bill.Count;
                var (icon, track, fill, words) = lines[i];
                icon.enabled = on; track.gameObject.SetActive(on);
                if (!on) continue;
                var (item, need) = bill[i];
                int have = s.Pile(item);
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -y), new Vector2(20, 20));
                track.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(34, -y - 1), new Vector2(-42, 18));
                UiIcons.Apply(icon, UiIcons.Group.Items, item, catalog.ItemColor(item));
                bool full = have >= need;
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(need > 0 ? have / (float)need : 1f), 1);
                fill.rectTransform.sizeDelta = Vector2.zero;
                fill.color = full ? UiKit.Good : UiKit.Bad;
                words.text = LevelGoalPlan.Words(have, need);
                y += LineH;
            }
            root.sizeDelta = new Vector2(W, y + 4f);
            if (canPay)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
                root.GetComponent<Image>().color = Color.Lerp(UiKit.Gold, UiKit.Good, pulse - 0.5f);
            }
            else root.GetComponent<Image>().color = UiKit.Gold;
        }
    }
}
