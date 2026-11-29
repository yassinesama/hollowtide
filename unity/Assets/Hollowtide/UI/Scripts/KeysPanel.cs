using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Card FTT-485 (his ask 28 Nov): the pause menu's Keys entry opens this card over the menu, every shortcut the game has in two columns
    // of sections, the key on the left in gold and what it does beside it. The rows are KeyList's (built from the one key table); this
    // file only lays them out. Close or Escape returns to the menu.
    public class KeysPanel
    {
        const float W = 900f, H = 660f, RowH = 19f, HeadH = 30f, KeyW = 118f;
        const int Font = 14;
        readonly RectTransform root;
        readonly RectTransform[] columns = new RectTransform[2];
        readonly List<GameObject> built = new List<GameObject>();
        public bool Shown => root.gameObject.activeSelf;
        public string Words { get; private set; } = "";   // proof scenes: every row as text

        // The column each section stands in: the bar's long list alone on the right.
        static int ColumnOf(string section) => section == KeyList.Build ? 1 : 0;

        public KeysPanel(Transform parent)
        {
            var card = UiLook.Card("keys", parent);
            root = card.rectTransform;
            root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            card.raycastTarget = true;
            var title = UiKit.Label("title", root, "Keys", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(0, 40));
            for (int c = 0; c < 2; c++)
            {
                var col = new GameObject("column " + c, typeof(RectTransform)).GetComponent<RectTransform>();
                col.SetParent(root, false);
                col.Place(new Vector2(c * 0.5f, 1), new Vector2(c * 0.5f + 0.5f, 1), new Vector2(0, 1), new Vector2(28, -62), new Vector2(-40, H - 120));
                columns[c] = col;
            }
            var close = UiKit.Button("keys close", root, "Close", 20, Hide);
            close.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(180, 44));
            UiLook.Fonts(root);
            root.gameObject.SetActive(false);
        }

        // Builds the rows from the key table as it stands now (content's letters and groups are loaded by then).
        public void Show(System.Func<string, string> kindLabel)
        {
            foreach (var g in built) Object.Destroy(g);
            built.Clear();
            var y = new float[2];
            var words = new List<string>();
            string section = null;
            foreach (var r in KeyList.Rows(kindLabel))
            {
                int c = ColumnOf(r.section);
                var col = columns[c];
                if (r.section != section)
                {
                    section = r.section;
                    if (y[c] < 0f) y[c] -= 8f;
                    var head = UiKit.Label("section", col, section, 17, UiKit.Gold, TextAnchor.LowerLeft, true);
                    head.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, y[c]), new Vector2(0, HeadH - 6));
                    built.Add(head.gameObject);
                    y[c] -= HeadH;
                    words.Add(section);
                }
                var key = UiKit.Label("key", col, r.key, Font, UiKit.Gold, TextAnchor.MiddleLeft, true);
                key.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, y[c]), new Vector2(KeyW, RowH));
                var what = UiKit.Label("what", col, r.what, Font, UiKit.Text, TextAnchor.MiddleLeft, true);
                what.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(KeyW + 6f, y[c]), new Vector2(-(KeyW + 6f), RowH));
                what.horizontalOverflow = HorizontalWrapMode.Overflow;
                built.Add(key.gameObject); built.Add(what.gameObject);
                y[c] -= RowH;
                words.Add(r.key + ": " + r.what);
            }
            Words = string.Join("\n", words);
            UiLook.Fonts(root);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        public void Hide() => root.gameObject.SetActive(false);
    }
}
