using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The next level's price, always on screen under "Level N" at the strip's right end (16 Nov, design: the level price is
    // the main goal of each chapter, he must see it all the time). Each item's picture with "180 / 300", one thin bar for
    // the whole price: red while short, green and gently pulsing when the pile can pay. A click opens the fire's card.
    public class LevelGoal
    {
        const int MaxItems = 4;
        const float W = 300f, ItemW = 96f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Image barFill;
        readonly List<(Image icon, Text words)> items = new List<(Image, Text)>();
        readonly List<(string item, int need)> bill = new List<(string, int)>();
        public System.Action OnClick;
        public RectTransform Rect => root;
        public bool Showing => root.gameObject.activeSelf;

        public LevelGoal(Transform canvas, UiCatalog catalog, float top)
        {
            this.catalog = catalog;
            var b = UiKit.Button("LevelGoal", canvas, null, 12, () => OnClick?.Invoke());
            root = b.GetComponent<RectTransform>();
            root.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -top - 4), new Vector2(W, 44));
            for (int i = 0; i < MaxItems; i++)
            {
                var icon = UiKit.Image("icon", root, Color.white);
                icon.raycastTarget = false;
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + i * ItemW, -5), new Vector2(22, 22));
                var words = UiKit.Label("words", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
                words.raycastTarget = false;
                words.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + i * ItemW + 25, -5), new Vector2(ItemW - 27, 22));
                items.Add((icon, words));
            }
            var track = UiKit.Image("track", root, new Color(0.2f, 0.16f, 0.12f, 1f));
            track.raycastTarget = false;
            track.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 7), new Vector2(-16, 6));
            barFill = UiKit.Image("fill", track.transform, UiKit.Bad);
            barFill.raycastTarget = false;
            barFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.AddTip(b.gameObject, () => "The next level of the fire: what it costs, from your pile. Click to open the fire");
            root.gameObject.SetActive(false);
        }

        // Every frame: hidden at the top level, with the fire out, or with no price known.
        public void Refresh(UiState s)
        {
            var hf = s.hearthfire;
            bool show = hf.lit && hf.bill.Count > 0;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            bill.Clear();
            foreach (var l in hf.bill) if (l.count > 0) bill.Add((l.item, l.count));
            for (int i = 0; i < items.Count; i++)
            {
                bool on = i < bill.Count;
                items[i].icon.enabled = on; items[i].words.enabled = on;
                if (!on) continue;
                var (item, need) = bill[i];
                UiIcons.Apply(items[i].icon, UiIcons.Group.Items, item, catalog.ItemColor(item));
                items[i].words.text = LevelGoalPlan.Words(s.Pile(item), need);
                items[i].words.color = s.Pile(item) >= need ? UiKit.Good : UiKit.Text;
            }
            var asDict = new Dictionary<string, int>();
            foreach (var (item, need) in bill) asDict[item] = need;
            bool ready = WoodPay.CanPay(WoodPay.Of(asDict), s.Pile);
            float fill = ready ? 1f : LevelGoalPlan.Fill(bill, s.Pile);
            barFill.rectTransform.anchorMax = new Vector2(fill, 1);
            barFill.rectTransform.sizeDelta = Vector2.zero;
            if (ready)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
                barFill.color = new Color(UiKit.Good.r * pulse, UiKit.Good.g * pulse + (1f - pulse) * 0.3f, UiKit.Good.b * pulse, 1f);
                root.GetComponent<Image>().color = Color.Lerp(UiKit.Gold, UiKit.Good, pulse - 0.5f);
            }
            else
            {
                barFill.color = UiKit.Bad;
                root.GetComponent<Image>().color = UiKit.Gold;
            }
        }
    }
}
