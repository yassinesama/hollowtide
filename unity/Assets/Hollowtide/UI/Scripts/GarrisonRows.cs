using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The garrison part of the barracks card (FTT-311): the fish line, one row per kind the fire level allows (its icon, a minus and a plus
    // round the wanted number, how many are here), and what is still to come. All words and presses come from BarracksCardPlan; every number
    // from the bridge. Rows is the most the snapshot lists (RenderSnapshot.MaxGarrison).
    public class GarrisonRows
    {
        const int Rows = 4;
        const float RowH = 28f, LineH = 20f;
        readonly RectTransform root;
        readonly Text fish, toCome;
        readonly Image[] icon = new Image[Rows];
        readonly Text[] value = new Text[Rows], here = new Text[Rows];
        readonly Button[] minus = new Button[Rows], plus = new Button[Rows];
        readonly UiGarrisonLine[] shown = new UiGarrisonLine[Rows];
        readonly BarracksCardPlan.PressTracker presses = new BarracksCardPlan.PressTracker();   // quick presses add up until the picture catches up
        int barracksId;
        Vector2 at;
        public System.Action<UiCommand, Vector2> Order;

        public GarrisonRows(Transform parent)
        {
            root = UiKit.Rect("garrison", parent);
            root.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 40));
            fish = UiKit.Label("fish", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            fish.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, 0), new Vector2(-24, LineH));
            for (int i = 0; i < Rows; i++)
            {
                int n = i;
                float y = -LineH - 4f - i * RowH;
                icon[i] = UiKit.Image("icon", root, Color.white);
                icon[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, y), new Vector2(24, 24));
                minus[i] = UiKit.Button("minus", root, "-", 14, () => Press(n, -1));
                minus[i].GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(46, y), new Vector2(26, 24));
                value[i] = UiKit.Label("wanted", root, "", 14, UiKit.Text, TextAnchor.MiddleCenter, true);
                value[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(74, y), new Vector2(36, 24));
                plus[i] = UiKit.Button("plus", root, "+", 14, () => Press(n, 1));
                plus[i].GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, y), new Vector2(26, 24));
                here[i] = UiKit.Label("here", root, "", 13, UiKit.TextDim, TextAnchor.MiddleLeft);
                here[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(148, y), new Vector2(150, 24));
            }
            toCome = UiKit.Label("to come", root, "", 13, UiKit.TextDim, TextAnchor.MiddleLeft);
            root.gameObject.SetActive(false);
        }

        void Press(int row, int delta)
        {
            var l = shown[row];
            var go = l == null ? null : presses.Press(row, barracksId, l, delta);
            if (go != null) Order?.Invoke(new SetGarrisonWanted { id = go.id, unit = go.unit, count = go.count }, at);
        }

        public void Hide() => root.gameObject.SetActive(false);

        // Fills the rows for this barracks and puts the block at y (from the card's top); returns its height.
        public float Show(UiBuilding b, UiCatalog catalog, int fireLevel, float y)
        {
            barracksId = b.id; at = b.pos;
            var f = BarracksCardPlan.Fish(b.fishLastMinute, b.fishFeeds, b.garrisonAlive);
            fish.text = f.text;
            fish.color = f.warn ? UiKit.Bad : UiKit.Text;
            var lines = BarracksCardPlan.Shown(b.garrisonLines, fireLevel);
            for (int i = 0; i < Rows; i++)
            {
                var l = i < lines.Count ? lines[i] : null;
                shown[i] = l;
                bool on = l != null;
                icon[i].gameObject.SetActive(on); minus[i].gameObject.SetActive(on); plus[i].gameObject.SetActive(on); value[i].gameObject.SetActive(on); here[i].gameObject.SetActive(on);
                if (!on) continue;
                UiIcons.Apply(icon[i], UiIcons.Group.Units, l.unit, Color.white);
                presses.Settle(i, l);
                int wantedNow = presses.Wanted(i, l);
                value[i].text = wantedNow.ToString();
                here[i].text = l.here + " here";
                minus[i].interactable = wantedNow > 0;
                plus[i].interactable = wantedNow < l.max;
            }
            int n = Mathf.Min(lines.Count, Rows);
            toCome.text = BarracksCardPlan.ToCome(b.garrisonToCome, catalog.ItemName);
            toCome.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -LineH - 4f - n * RowH), new Vector2(-24, LineH));
            float h = LineH + 4f + n * RowH + LineH + 4f;
            root.anchoredPosition = new Vector2(0, y);
            root.sizeDelta = new Vector2(0, h);
            root.gameObject.SetActive(true);
            return h;
        }
    }
}
