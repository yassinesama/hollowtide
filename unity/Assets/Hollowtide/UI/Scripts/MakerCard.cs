using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The maker's card in the polished look (18 Nov, Yassine's reference): the name on a title plate; Recipes, a row of picture
    // tiles with the running one framed (a click shows another); the recipe's name; Input and Output boxes, each item with its
    // picture, "4 Wood", its rate a minute and what is held now in a badge; the progress bar with 0 s, the percent and the
    // recipe's length. All from content's recipes and the sim's stats (IUiGame.TryBuildingStats).
    public class MakerCard
    {
        const float W = 372f, H = 500f, TileS = 58f, ItemS = 44f;
        readonly UiCatalog catalog;
        readonly RectTransform root, recipeRow, inBox, outBox;
        readonly Text title, recipeName, startText, pctText, endText, pauseText;
        readonly Image barFill;
        readonly Button pause;
        readonly UiBuildingStats stats = new UiBuildingStats();
        readonly List<UiLook.Tile> recipeTiles = new List<UiLook.Tile>();
        readonly List<(UiLook.Tile tile, Text amount, Text rate, string item, bool output)> lines = new List<(UiLook.Tile, Text, Text, string, bool)>();
        int shownId, shownRecipe = -1, picked = -1;
        string shownKind;
        bool shownPaused;
        public System.Action<int, bool> OnPause;
        public bool Open => root.gameObject.activeSelf;

        public MakerCard(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            root = UiLook.Frame("MakerCard", parent);
            root.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 20), new Vector2(W, H));
            title = UiLook.TitlePlate(root, "", -16);
            UiLook.Section(root, "Recipes", -84, W - 40);
            recipeRow = UiKit.Rect("recipes", root).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -114), new Vector2(W - 40, TileS));
            recipeName = UiLook.Section(root, "", -186, W - 40, 20, UiKit.Gold);
            var inHead = UiLook.Label("input", root, "Input", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
            inHead.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(10, -220), new Vector2(-20, 22));
            var outHead = UiLook.Label("output", root, "Output", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
            outHead.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-10, -220), new Vector2(-20, 22));
            inBox = Box(new Vector2(0, 1), new Vector2(0.5f, 1), 18f);
            outBox = Box(new Vector2(0.5f, 1), new Vector2(1, 1), -18f);
            var arrow = UiLook.Label("arrow", root, ">", 18, UiLook.Line, TextAnchor.MiddleCenter, true);
            arrow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -306), new Vector2(20, 24));
            // The progress bar, its two ends and the percent.
            var back = UiLook.Round("bar", root, UiLook.InkDeep);
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -400), new Vector2(-80, 14));
            barFill = UiLook.Round("fill", back.transform, UiLook.Bar);
            barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(0, 1);
            barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
            startText = Small("0 s", new Vector2(0, 1), TextAnchor.UpperLeft, new Vector2(40, -420));
            pctText = Small("", new Vector2(0.5f, 1), TextAnchor.UpperCenter, new Vector2(0, -420));
            endText = Small("", new Vector2(1, 1), TextAnchor.UpperRight, new Vector2(-40, -420));
            pause = UiKit.Button("maker pause", root, "Pause", 13, () => OnPause?.Invoke(shownId, !shownPaused));
            pause.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(110, 28));
            pauseText = pause.GetComponentInChildren<Text>();
            CardKeys.Bind(pause, CardKeyPlan.Pause);
            root.gameObject.SetActive(false);
        }

        RectTransform Box(Vector2 min, Vector2 max, float x)
        {
            var b = UiLook.Round("box", root, new Color(1f, 1f, 1f, 0.045f));
            b.rectTransform.Place(min, max, new Vector2(0.5f, 1), new Vector2(x * 0.55f, -246), new Vector2(-30, 124));
            return b.rectTransform;
        }

        Text Small(string text, Vector2 anchor, TextAnchor align, Vector2 at)
        {
            var t = UiLook.Label("bar words", root, text, 13, UiLook.Muted, align);
            t.rectTransform.Place(anchor, anchor, new Vector2(align == TextAnchor.UpperLeft ? 0 : align == TextAnchor.UpperRight ? 1 : 0.5f, 1), at, new Vector2(90, 18));
            return t;
        }

        public void Hide() { root.gameObject.SetActive(false); shownId = 0; picked = -1; }

        public void Show(UiBuilding b, BarRow row, IUiGame game)
        {
            bool known = game != null && game.TryBuildingStats(b.id, stats);
            var outs = row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output);
            string cooking = known ? stats.cookingItem : null;
            if (known && cooking == null) foreach (var m in stats.making) if (m.running && m.item != null) { cooking = m.item; break; }
            int active = MakerCardPlan.Active(outs, cooking);
            if (b.id != shownId || b.kind != shownKind) { picked = -1; BuildRecipes(row); shownId = b.id; shownKind = b.kind; title.text = (row.label ?? b.kind).ToUpperInvariant(); }
            int show = picked >= 0 && picked < row.recipes.Count ? picked : active;
            for (int i = 0; i < recipeTiles.Count; i++) recipeTiles[i].ring.enabled = i == show;
            if (show != shownRecipe) BuildLines(row.recipes[show]);
            shownRecipe = show;
            var rc = row.recipes[show];
            string outItem = null; foreach (var kv in rc.output) { outItem = kv.Key; break; }
            recipeName.text = outItem != null ? catalog.ItemName(outItem) : row.label;
            foreach (var l in lines)
            {
                float rate = -1f;
                if (known) foreach (var r in stats.rates) if (r.item == l.item) rate = l.output ? r.madePerMinute : r.neededPerMinute;
                l.rate.text = MakerCardPlan.Rate(rate);
                int held = -1;
                if (known) foreach (var st in l.output ? stats.stocksOut : stats.stocksIn) if (st.item == l.item) held = st.count;
                if (held < 0 && !l.output && b.hopper.item == l.item) held = b.hopper.count;
                UiLook.Badge(l.tile, held >= 0 ? held.ToString() : "");
            }
            // How far: the running slot of this recipe's output, else the building's own progress.
            float p = b.progress, left = known ? stats.secondsLeft : -1f;
            if (known)
            {
                p = stats.progress;
                foreach (var m in stats.making) if (m.item == outItem) { p = m.progress; break; }
            }
            bool running = show == active && (cooking != null || p > 0f);
            if (!running) p = 0f;
            barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
            pctText.text = MakerCardPlan.Percent(p);
            endText.text = MakerCardPlan.Seconds(MakerCardPlan.TotalSeconds(p, left));
            shownPaused = b.paused || b.stall == "paused";
            pauseText.text = shownPaused ? "Resume" : "Pause";
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        void BuildRecipes(BarRow row)
        {
            foreach (var t in recipeTiles) Object.Destroy(t.rect.gameObject);
            recipeTiles.Clear();
            float total = row.recipes.Count * TileS + (row.recipes.Count - 1) * 12f;
            for (int i = 0; i < row.recipes.Count; i++)
            {
                var tile = UiLook.MakeTile(recipeRow, TileS);
                tile.rect.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-total / 2f + TileS / 2f + i * (TileS + 12f), 0), new Vector2(TileS, TileS));
                string item = null; foreach (var kv in row.recipes[i].output) { item = kv.Key; break; }
                if (item != null) UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, catalog.ItemColor(item));
                int k = i;
                var btn = tile.rect.gameObject.AddComponent<Button>();
                btn.targetGraphic = tile.fill;
                tile.fill.raycastTarget = true;
                btn.onClick.AddListener(() => picked = k);
                if (item != null) UiKit.AddTip(tile.rect.gameObject, () => catalog.ItemName(item));
                recipeTiles.Add(tile);
            }
            shownRecipe = -1;
        }

        void BuildLines(UiRecipe rc)
        {
            foreach (var l in lines) Object.Destroy(l.tile.rect.parent.gameObject);
            lines.Clear();
            Fill(inBox, rc.input, false);
            Fill(outBox, rc.output, true);
        }

        void Fill(RectTransform box, Dictionary<string, int> items, bool output)
        {
            int i = 0, n = items.Count;
            float rowH = 54f, top = (124f - n * rowH) / 2f;
            foreach (var kv in items)
            {
                var line = UiKit.Rect("line " + kv.Key, box).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -top - i * rowH), new Vector2(0, rowH));
                var tile = UiLook.MakeTile(line, ItemS);
                tile.rect.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 2), new Vector2(ItemS, ItemS));
                UiIcons.Apply(tile.pic, UiIcons.Group.Items, kv.Key, catalog.ItemColor(kv.Key));
                var amount = UiLook.Label("amount", line, MakerCardPlan.Amount(kv.Value, catalog.ItemName(kv.Key)), 14, UiKit.Text, TextAnchor.LowerLeft);
                amount.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(ItemS + 18, 0), new Vector2(-ItemS - 22, 18));
                amount.horizontalOverflow = HorizontalWrapMode.Overflow;
                var rate = UiLook.Label("rate", line, "", 12, UiLook.Muted, TextAnchor.UpperLeft);
                rate.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(ItemS + 18, -1), new Vector2(-ItemS - 22, 16));
                lines.Add((tile, amount, rate, kv.Key, output));
                i++;
            }
        }
    }
}
