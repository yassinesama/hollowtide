using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A small menu beside a building: one button per item in the pile, with its icon and count.
    // One tap picks and closes. Whoever opens it says what a pick does, when it stays open, and
    // whether it has a Clear entry at the end.
    public class PileMenu
    {
        const string EmptyWords = "The pile is empty";
        const float Col = 136f;   // room for "stone arrows 125" (9 Nov)

        readonly UiCatalog catalog;
        readonly Canvas canvas;
        readonly RectTransform root, closeRect;
        readonly Text title;
        readonly List<(Button b, Image icon, Text text)> buttons = new List<(Button, Image, Text)>();
        int ownerId;               // the building it is open for, 0 when closed
        Vector2 ownerPos;
        string titleWords;
        System.Action<string> pick;
        System.Action clear;
        System.Func<UiState, bool> stays;
        bool bigButtons;

        public PileMenu(Transform parent, Canvas canvas, UiCatalog catalog)
        {
            this.catalog = catalog; this.canvas = canvas;
            var lm = UiKit.Framed("PileMenu", parent, UiKit.Panel);
            lm.raycastTarget = true;
            root = lm.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(200, 80));
            title = UiKit.Label("title", lm.transform, "", 13, UiKit.Gold, TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(0, 16));
            // A Close button, so a phone (no Escape key) can always leave the menu.
            var close = UiKit.Button("close", lm.transform, "Close", 14, () => Close());
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, -4), new Vector2(64, 24));
            closeRect = close.GetComponent<RectTransform>();
            root.gameObject.SetActive(false);
        }

        public bool Open => ownerId != 0;

        // Phone: the buttons at a thumb's size.
        public void BigButtons() { bigButtons = true; closeRect.sizeDelta = new Vector2(90, 48); }

        public void Close() => ownerId = 0;

        // clear left null means no Clear entry. stays is asked each frame; false closes the menu.
        public void Show(int buildingId, Vector2 pos, string titleWords, System.Action<string> pick, System.Func<UiState, bool> stays, System.Action clear = null)
        {
            ownerId = buildingId; ownerPos = pos;
            this.titleWords = titleWords; this.pick = pick; this.stays = stays; this.clear = clear;
        }

        public void Refresh(UiState s, Camera cam)
        {
            bool open = ownerId != 0 && stays(s);
            if (!open) ownerId = 0;
            root.gameObject.SetActive(open);
            if (!open || cam == null) return;
            var sp = cam.WorldToScreenPoint(Ghost.Ground(ownerPos, 3.5f));
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            root.anchoredPosition = new Vector2(sp.x / k, sp.y / k);
            int n = 0;
            foreach (var item in PileList.Kinds(catalog.pileOrder, s.pile))   // every kind held, arrows included; none at zero (9 Nov)
            {
                int have = s.Pile(item);
                string chosen = item;
                var (icon, text) = Entry(n++, () => { pick(chosen); Close(); });
                icon.enabled = true;
                UiIcons.Apply(icon, UiIcons.Group.Items, item, catalog.ItemColor(item));
                text.text = catalog.ItemName(item) + "  " + have;
            }
            bool anyItem = n > 0;
            if (clear != null)
            {
                var (icon, text) = Entry(n++, () => { clear(); Close(); });
                icon.enabled = false;
                text.text = "Clear";
            }
            for (int i = n; i < buttons.Count; i++) buttons[i].b.gameObject.SetActive(false);
            int rows = Mathf.Max(1, (n + 2) / 3);
            root.sizeDelta = new Vector2(16 + 3 * Col, (bigButtons ? 60f : 36f) + rows * (bigButtons ? 52f : 32f));
            title.text = anyItem ? titleWords : EmptyWords;
        }

        // The n-th button of the grid, shown, placed and set to do this on a tap.
        (Image icon, Text text) Entry(int n, UnityEngine.Events.UnityAction tap)
        {
            if (n == buttons.Count) buttons.Add(MakeButton());
            var (b, icon, text) = buttons[n];
            b.gameObject.SetActive(true);
            float rowH = bigButtons ? 52f : 32f, top = bigButtons ? 56f : 32f;
            b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + (n % 3) * Col, -top - (n / 3) * rowH), new Vector2(Col - 4, rowH - 4));
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(tap);
            return (icon, text);
        }

        (Button, Image, Text) MakeButton()
        {
            var b = UiKit.Button("entry", root, null, 13, null);
            var icon = UiKit.Image("icon", b.transform, Color.white);
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(18, 18));
            var text = UiKit.Label("n", b.transform, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
            text.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(-26, 0));
            return (b, icon, text);
        }
    }
}
