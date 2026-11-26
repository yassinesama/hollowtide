using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // What a building needs, makes, eats or takes, in lines of item pictures and counts:
    //   Costs   [wood] 10  [stone] 5
    //   Needs   [wood] 1 + [iron] 1  makes [iron arrow] 2
    //   Eats    [wood]  [arrow]  [iron arrow]
    // Used by the bar's hover card and the selected building's panel. The pictures are the
    // rendered item icons (the bar's), a coloured square when an item has none yet.
    public class ItemLines
    {
        const float LineH = 20f, Icon = 16f, LabelW = 54f, Gap = 4f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly List<Text> texts = new List<Text>();
        readonly List<Image> icons = new List<Image>();
        int usedTexts, usedIcons;
        float x, y, width;

        public RectTransform Root => root;

        public ItemLines(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            root = UiKit.Rect("item lines", parent);
        }

        Text NextText()
        {
            if (usedTexts == texts.Count) { var t = UiKit.Label("t", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft); t.horizontalOverflow = HorizontalWrapMode.Overflow; texts.Add(t); }
            var r = texts[usedTexts++]; r.horizontalOverflow = HorizontalWrapMode.Overflow; r.gameObject.SetActive(true); return r;
        }

        Image NextIcon()
        {
            if (usedIcons == icons.Count) icons.Add(UiKit.Image("i", root, Color.white));
            var r = icons[usedIcons++]; r.gameObject.SetActive(true); return r;
        }

        // Starts a new set of lines, as wide as the box they sit in.
        public void Begin(float boxWidth) { usedTexts = usedIcons = 0; x = 0; y = 0; width = boxWidth; }

        // Hides what was not used and gives back the height the lines take.
        public float End()
        {
            for (int i = usedTexts; i < texts.Count; i++) texts[i].gameObject.SetActive(false);
            for (int i = usedIcons; i < icons.Count; i++) icons[i].gameObject.SetActive(false);
            float h = usedTexts + usedIcons == 0 ? 0f : -y + LineH;
            root.sizeDelta = new Vector2(width, h);
            return h;
        }

        // A new line with its caption in the left column ("Needs", "Makes"; empty to carry on a list).
        public void Line(string caption, Color? color = null)
        {
            if (usedTexts + usedIcons > 0) y -= LineH;
            x = LabelW;
            if (!string.IsNullOrEmpty(caption))
            {
                var t = NextText(); t.text = caption; t.color = UiKit.TextDim; t.fontStyle = FontStyle.Bold;
                t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(LabelW, LineH));
            }
        }

        // Words on the current line ("+", "=", "anything"); wraps to a new line when full.
        public void Words(string words, Color? color = null)
        {
            var t = NextText(); t.text = words; t.color = color ?? UiKit.Text; t.fontStyle = FontStyle.Normal;
            float w = t.preferredWidth + 2f;
            if (x + w > width && x > LabelW) { y -= LineH; x = LabelW; }
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, LineH));
            x += w + Gap;
        }

        // One item: its picture, then the count or words after it ("10", "0.5 a tile"; null: its name).
        public void Item(string item, string after = null, Color? color = null)
        {
            string words = after ?? catalog.ItemName(item);
            var probe = NextText(); probe.text = words; probe.fontStyle = FontStyle.Normal; probe.color = color ?? UiKit.Text;
            float w = Icon + 3f + probe.preferredWidth + 2f;
            if (x + w > width && x > LabelW) { y -= LineH; x = LabelW; }
            var img = NextIcon();
            img.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y - (LineH - Icon) / 2f), new Vector2(Icon, Icon));
            img.preserveAspect = true;
            UiIcons.Apply(img, UiIcons.Group.Items, item, catalog.ItemColor(item));
            float room = width - x - Icon - 3f;
            if (probe.preferredWidth + 2f > room)
            {
                // Longer than the box: two lines beside the picture, and the next thing starts below.
                probe.horizontalOverflow = HorizontalWrapMode.Wrap;
                probe.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + Icon + 3f, y), new Vector2(room, LineH * 2f));
                y -= LineH; x = width;
                return;
            }
            probe.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + Icon + 3f, y), new Vector2(probe.preferredWidth + 2f, LineH));
            x += w + Gap;
        }

        // One amount at a glance (11 Nov): the item's picture and "3/10", coloured by CountPlan (red
        // short, green enough for one batch, amber full). batch is what one batch, unit or bill needs.
        public void Count(string item, int have, int need, int cap = 0, int batch = -1, bool unit = false)
        {
            if (batch < 0) batch = need;
            Item(item, CountPlan.Text(have, need, cap), UiKit.ToneColor(CountPlan.ToneOf(have, batch, cap)));
            if (unit) UiIcons.Apply(icons[usedIcons - 1], UiIcons.Group.Units, item, UiKit.Gold, UiKit.Circle);
        }

        // A price against the pile: each item "have/need", raw counting its refined at two each (WoodPay).
        public void Bill(System.Collections.Generic.IDictionary<string, int> cost, System.Func<string, int> pile)
        {
            foreach (var kv in cost) Owed(kv.Key, kv.Value, pile);
        }

        // One item of a price against the pile: "24/10" in green or "3/10" in red (refined counts twice, 11 Nov).
        void Owed(string item, int need, System.Func<string, int> pile)
        {
            int have = pile(item);
            if (WoodPay.RefinedFor.TryGetValue(item, out var refined)) have += pile(refined) * WoodPay.PerRefined;
            Count(item, have, need);
        }

        // Every fact the catalog knows about a building row. withCost adds the Needs line.
        public void Describe(BarRow row, bool withCost, System.Func<string, int> pile = null)
        {
            if (row == null) return;
            if (withCost && row.cost.Count > 0)
            {
                Line("Costs");
                foreach (var kv in row.cost)
                {
                    if (row.costIsPerMetre) { Item(kv.Key, row.Rate(kv.Key).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " a tile"); continue; }
                    if (pile != null) Owed(kv.Key, kv.Value, pile);   // with the pile known
                    else Item(kv.Key, kv.Value + " " + catalog.ItemName(kv.Key));
                }
            }
            var toStone = row.StepTo(ContentWords.MaterialStone);   // the ladder's first step to stone, from the catalog
            if (withCost && toStone != null && toStone.price.Count > 0)
            {
                Line(LadderPlan.Label(toStone));
                foreach (var kv in toStone.price) Item(kv.Key, kv.Value + " " + catalog.ItemName(kv.Key));
            }
            if (row.makes.Count > 0)
            {
                Line("Makes");
                foreach (var m in row.makes) Item(m);
            }
            for (int i = 0; i < row.recipes.Count; i++)
            {
                var r = row.recipes[i];
                // "Needs [wood] 1 wood + [iron] 1 iron, makes [iron arrow] 2 iron arrows": one line a recipe.
                Line(i == 0 ? "Needs" : "or");
                int n = 0;
                foreach (var kv in r.input) { if (n++ > 0) Words("+"); Item(kv.Key, kv.Value + " " + catalog.ItemName(kv.Key)); }
                Words("makes", UiKit.TextDim);
                if (!string.IsNullOrEmpty(r.unit)) Words("1 " + r.unit, UiKit.Gold);
                foreach (var kv in r.output) Item(kv.Key, kv.Value + " " + catalog.ItemName(kv.Key), UiKit.Gold);
            }
            if (row.eats.Count > 0)
            {
                Line("Eats");
                foreach (var e in row.eats)
                    Item(e, row.feedNote.TryGetValue(e, out var note) ? catalog.ItemName(e) + " (" + note + ")"
                        : row.shotsPerItem.TryGetValue(e, out int shots) && shots > 1 ? catalog.ItemName(e) + " (1 = " + shots + " shots)" : null);
            }
            if (row.holdsOneKind) { Line("Holds"); Words("one kind at a time, up to " + row.storeMax); }
            else if (row.takesAnything) { Line("Takes"); Words("anything, into your pile"); }
        }
    }
}
