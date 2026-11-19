using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The necromancer holds the night (10 Nov): while he lives the night does not end (UiState.nightHeld)
    // and he calls a boss every minute. A bar under the top strip says so, counts down to the next
    // boss and names it; a click on it, or Home, jumps the camera to him.
    public partial class HollowtideUI
    {
        HolderBar holderBar;

        void HolderFrame(UiState s)
        {
            if (holderBar == null)
            {
                holderBar = new HolderBar(safeRoot, Catalog);
                holderBar.OnClick = () => { var h = Game.State.holder; if (h != null) OnMinimapGo?.Invoke(h.pos); };
            }
            bool show = s.holder != null && !s.rangeMap && s.result == UiRunResult.Playing && !(menu != null && menu.Open);
            // Under whatever the strip covers now and under the banner while it shows (12 Nov: it sat on the resource row).
            float top = Mathf.Max(Mathf.Max(stripHeight, 48f) + 24f, CoverUnits() + 6f);
            if (banners.Showing) top = Mathf.Max(top, banners.Bottom + 6f);
            holderBar.Refresh(show ? s.holder : null, top);
        }

        // For the screenshot log.
        public string HolderWords => holderBar != null ? holderBar.Words : "";
    }

    public class HolderBar
    {
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, line;
        readonly Image hpFill;
        public System.Action OnClick;
        public string Words { get; private set; } = "";

        public HolderBar(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var b = UiKit.Button("night holder", parent, "", 14, () => OnClick?.Invoke());
            b.GetComponent<Image>().color = new Color(0.22f, 0.06f, 0.24f, 0.95f);
            Object.Destroy(b.GetComponentInChildren<Text>().gameObject);
            root = b.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1);
            root.sizeDelta = new Vector2(440, 62);
            title = UiKit.Label("title", root, "", 16, new Color(0.95f, 0.75f, 1f), TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -5), new Vector2(-16, 22));
            var back = UiKit.Image("hp", root, new Color(0, 0, 0, 0.6f));
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(-24, 8));
            back.raycastTarget = false;
            hpFill = UiKit.Image("fill", back.transform, UiKit.Bad);
            hpFill.rectTransform.anchorMin = Vector2.zero; hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = hpFill.rectTransform.offsetMax = Vector2.zero;
            hpFill.raycastTarget = false;
            line = UiKit.Label("line", root, "", 13, UiKit.Text, TextAnchor.UpperCenter);
            line.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(-16, 20));
            root.gameObject.SetActive(false);
        }

        // Under the top strip, and under the dusk or night banner while it shows.
        public void Refresh(UiNightHolder h, float top)
        {
            bool on = h != null;
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
            if (!on) { Words = ""; return; }
            string name = catalog.EnemyName(h.kind);
            title.text = HolderLine.Title(name);
            line.text = HolderLine.Next(h.nextSummonIn, h.nextSummonKind != null ? catalog.EnemyName(h.nextSummonKind) : null) + "   (Home)";
            float f = h.maxHp > 0 ? Mathf.Clamp01(h.hp / h.maxHp) : 0f;
            hpFill.rectTransform.anchorMax = new Vector2(f, 1);
            hpFill.rectTransform.offsetMax = Vector2.zero;
            root.anchoredPosition = new Vector2(0, -top);
            Words = title.text + " | " + line.text;
        }
    }
}
