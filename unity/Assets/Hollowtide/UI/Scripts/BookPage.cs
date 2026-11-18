using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The book (18 Nov, Yassine: an encyclopedia on the top bar): every monster with its moving picture, numbers, power and what
    // beats it; every building with what it needs, makes, its rates and levels; and what is made from what. All from content
    // (the catalog's rows and world's bookEnemies), the moving picture from world (UiPortrait). The world keeps running behind it.
    public class BookPage
    {
        enum Tab { Monsters, Buildings, MadeFrom }
        const float W = 960f, H = 620f, Cell = 46f;

        readonly RectTransform root, panel, grid;
        readonly RawImage portrait;
        readonly Text heading, body;
        readonly Button[] tabs = new Button[3];
        readonly UiCatalog catalog;
        readonly List<GameObject> cells = new List<GameObject>();
        Tab tab = Tab.Monsters;

        public bool Open => root.gameObject.activeSelf;

        public BookPage(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var shade = UiKit.Image("BookPage", parent, new Color(0.02f, 0.02f, 0.05f, 0.62f));
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            panel = UiKit.Framed("panel", root, UiKit.Panel).rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(W, H));
            var title = UiKit.Label("title", panel, "Book", 30, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(200, 36));
            string[] names = { "Monsters", "Buildings", "Made from" };
            for (int i = 0; i < 3; i++)
            {
                var t = (Tab)i;
                tabs[i] = UiKit.Button("book " + names[i].ToLowerInvariant(), panel, names[i], 15, () => { tab = t; Fill(); });
                tabs[i].GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(140 + i * 120, -14), new Vector2(110, 32));
            }
            var close = UiKit.Button("book close", panel, "Close", 15, Hide);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(80, 32));
            grid = UiKit.Rect("grid", panel).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -64), new Vector2(6 * Cell, H - 84));
            portrait = new GameObject("portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(panel, false);
            portrait.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20 + 6 * Cell + 20, -64), new Vector2(240, 240));
            portrait.color = new Color(0.16f, 0.13f, 0.1f);
            portrait.raycastTarget = false;
            heading = UiKit.Label("heading", panel, "", 22, UiKit.Gold, TextAnchor.UpperLeft, true);
            heading.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20 + 6 * Cell + 280, -64), new Vector2(-(6 * Cell + 320), 30));
            body = UiKit.Label("body", panel, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20 + 6 * Cell + 280, -100), new Vector2(-(6 * Cell + 320), H - 120));
            root.gameObject.SetActive(false);
        }

        public void Show() { root.SetAsLastSibling(); root.gameObject.SetActive(true); Fill(); }
        public void Hide() { root.gameObject.SetActive(false); portrait.texture = null; UiPortrait.End?.Invoke(); }
        public void Toggle() { if (Open) Hide(); else Show(); }

        void Fill()
        {
            foreach (var c in cells) Object.Destroy(c);
            cells.Clear();
            for (int i = 0; i < 3; i++) tabs[i].GetComponentInChildren<Text>().color = (int)tab == i ? UiKit.Gold : UiKit.Text;
            heading.text = ""; body.text = ""; portrait.texture = null; UiPortrait.End?.Invoke();
            bool wide = tab == Tab.MadeFrom;
            portrait.gameObject.SetActive(!wide);
            float left = wide ? 20f : 20 + 6 * Cell + 280;
            heading.rectTransform.offsetMin = new Vector2(left, heading.rectTransform.offsetMin.y);
            body.rectTransform.offsetMin = new Vector2(left, body.rectTransform.offsetMin.y);
            if (tab == Tab.Monsters)
            {
                foreach (var kind in catalog.enemyOrder) AddCell(UiIcons.Group.Enemies, kind, catalog.EnemyColor(kind), () => ShowEnemy(kind));
                if (catalog.enemyOrder.Count > 0) ShowEnemy(catalog.enemyOrder[0]);
            }
            else if (tab == Tab.Buildings)
            {
                var rows = Buildings();
                foreach (var r in rows) { var row = r; AddCell(UiIcons.Group.Buildings, row.kind, Color.white, () => ShowBuilding(row)); }
                if (rows.Count > 0) ShowBuilding(rows[0]);
            }
            else ShowMadeFrom();
        }

        List<BarRow> Buildings() => catalog.rows.FindAll(r => !string.IsNullOrEmpty(r.group) && r.group != "hidden" && r.kind != "dismantle" && r.kind != "repair");

        void AddCell(UiIcons.Group group, string kind, Color tint, System.Action onClick)
        {
            int i = cells.Count;
            var b = UiKit.Button("book " + kind, grid, null, 12, onClick);
            b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2((i % 6) * Cell, -(i / 6) * Cell), new Vector2(Cell - 4, Cell - 4));
            var pic = UiKit.Image("pic", b.transform, Color.white);
            pic.rectTransform.Fill(4f);
            pic.raycastTarget = false;
            UiIcons.Apply(pic, group, kind, tint);
            cells.Add(b.gameObject);
        }

        // A RawImage's colour multiplies its picture: white with a picture, the dark stage colour for the empty frame (18 Nov).
        void Portrait(string kind)
        {
            portrait.texture = UiPortrait.Of?.Invoke(kind);
            portrait.color = portrait.texture != null ? Color.white : new Color(0.16f, 0.13f, 0.1f);
        }

        void ShowEnemy(string kind)
        {
            Portrait(kind);
            heading.text = catalog.EnemyName(kind);
            body.text = catalog.bookEnemies.TryGetValue(kind, out var e) ? string.Join("\n\n", BookPlan.EnemyLines(e)) : "";
        }

        void ShowBuilding(BarRow r)
        {
            Portrait(r.kind);
            heading.text = r.label;
            var l = new List<string>();
            if (!string.IsNullOrEmpty(r.hint)) l.Add(r.hint);
            l.Add("Costs " + BookPlan.Bill(r.cost, catalog.ItemName));
            if (r.eats.Count > 0) l.Add("Takes " + string.Join(", ", r.eats.ConvertAll(catalog.ItemName)).ToLowerInvariant());
            if (r.makes.Count > 0) l.Add("Makes " + string.Join(", ", r.makes.ConvertAll(catalog.ItemName)).ToLowerInvariant());
            foreach (var rc in r.recipes) l.Add(BookPlan.RecipeLine(r.label, rc.input, rc.output, catalog.ItemName));
            foreach (var kv in r.damage) l.Add(catalog.ItemName(kv.Key) + ": " + Mathf.RoundToInt(kv.Value) + " a hit");
            if (r.upgradeCost.Count > 0) l.Add("Levels: wood, then stone (" + BookPlan.Bill(r.upgradeCost, catalog.ItemName) + "), then iron where the game allows");
            body.text = string.Join("\n\n", l);
        }

        void ShowMadeFrom()
        {
            heading.text = "What is made from what";
            var lines = new List<string>();
            foreach (var r in Buildings())
                foreach (var rc in r.recipes) lines.Add(BookPlan.RecipeLine(r.label, rc.input, rc.output, catalog.ItemName));
            body.text = lines.Count > 0 ? string.Join("\n", lines) : "Nothing is made yet.";
        }
    }
}
