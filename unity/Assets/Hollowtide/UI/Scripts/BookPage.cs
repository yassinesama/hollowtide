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
        enum Tab { Monsters, Buildings, MadeFrom, Rules }
        const float W = 960f, H = 620f, Cell = 46f;

        readonly RectTransform root, panel, grid;
        readonly RawImage portrait;
        readonly Text heading, body;
        readonly Button[] tabs = new Button[4];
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
            panel = UiLook.Card("panel", root).rectTransform;   // the card look (19 Nov)
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(W, H));
            var title = UiKit.Label("title", panel, "Book", 30, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -12), new Vector2(200, 36));
            string[] names = { "Monsters", "Buildings", "Made from", "Rules" };
            for (int i = 0; i < 4; i++)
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
            UiLook.Fonts(panel);
            root.gameObject.SetActive(false);
        }

        public void Show() { root.SetAsLastSibling(); root.gameObject.SetActive(true); Fill(); }
        public void Hide() { root.gameObject.SetActive(false); portrait.texture = null; UiPortrait.End?.Invoke(); }
        public void Toggle() { if (Open) Hide(); else Show(); }
        // Shots: open the book on a monster's page or a building's.
        public void ShowPage(string kind)
        {
            Show();
            var r = catalog.Row(kind);
            if (r != null) { tab = Tab.Buildings; Fill(); ShowBuilding(r); }
            else { tab = Tab.Monsters; Fill(); ShowEnemy(kind); }
        }

        void Fill()
        {
            foreach (var s in strips) if (s != null) s.gameObject.SetActive(false);   // a new tab or page fills its own
            foreach (var c in cells) Object.Destroy(c);
            cells.Clear();
            for (int i = 0; i < 4; i++) tabs[i].GetComponentInChildren<Text>().color = (int)tab == i ? UiKit.Gold : UiKit.Text;
            heading.text = ""; body.text = ""; portrait.texture = null; UiPortrait.End?.Invoke();
            bool wide = tab == Tab.MadeFrom || tab == Tab.Rules;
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
            else if (tab == Tab.Rules) ShowRules();
            else ShowMadeFrom();
        }

        // The game's rules from content's words.json (19 Nov: "Arrows"): each entry with a displayName and a what, in content's
        // order; the Arrows one opens with the three coloured arrows the game draws.
        void ShowRules()
        {
            heading.text = "Rules";
            var lines = new List<string>();
            foreach (var section in ContentData.WordSections)
            {
                string name = ContentData.Word(section, "displayName"), what = ContentData.Word(section, "what");
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(what)) continue;
                string key = section == "arrows" ? PlacementTool.ArrowKey + "\n" : "";
                lines.Add("<b>" + name + "</b>\n" + key + what);
            }
            body.supportRichText = true;
            body.text = lines.Count > 0 ? string.Join("\n\n", lines) : "No rules written yet.";
            RulesWords = body.text;
        }
        public string RulesWords { get; private set; } = "";   // shots

        List<BarRow> Buildings() => catalog.rows.FindAll(r => !string.IsNullOrEmpty(r.group) && r.group != BarPlan.Hidden && r.mode != PlaceMode.Dismantle && r.mode != PlaceMode.Repair);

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
            var c = ContentData.Enemy(kind);
            heading.text = MiniJson.Str(c, "displayName") ?? catalog.EnemyName(kind);
            var l = catalog.bookEnemies.TryGetValue(kind, out var e) ? BookPlan.EnemyLines(e) : new List<string>();
            // Beats and Answer with (19 Nov): content's own sentences, never typed here.
            string beats = MiniJson.Str(c, "beats"), answer = MiniJson.Str(c, "counter");
            if (!string.IsNullOrEmpty(beats)) l.Add("Beats: " + beats);
            if (!string.IsNullOrEmpty(answer)) l.Add("Answer with: " + answer);
            body.text = string.Join("\n\n", l);
            Strip(0, "Answer with", UiIcons.Group.Buildings, CounterPlan.TowersStrongAgainst(catalog.towerVs, catalog.EnemyClass(kind)), UiKit.Good, k => catalog.Row(k)?.label ?? k);
            Strip(1, null, UiIcons.Group.Buildings, null, UiKit.Good, null);
        }

        // Two rows of small pictures under the portrait (19 Nov): what a tower is strong and weak against, or the towers that answer a
        // monster. Built once, filled again on each page.
        readonly RectTransform[] strips = new RectTransform[2];
        readonly Text[] stripHeads = new Text[2];
        readonly List<Image>[] stripPics = { new List<Image>(), new List<Image>() };

        void Strip(int i, string head, UiIcons.Group group, List<string> kinds, Color tint, System.Func<string, string> tip)
        {
            if (strips[i] == null)
            {
                strips[i] = UiKit.Rect("strip " + i, panel).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20 + 6 * Cell + 20, -320 - i * 70), new Vector2(240, 64));
                stripHeads[i] = UiKit.Label("head", strips[i], "", 14, UiKit.Text, TextAnchor.UpperLeft, true);
                stripHeads[i].rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 20));
            }
            bool on = kinds != null && kinds.Count > 0;
            strips[i].gameObject.SetActive(on);
            if (!on) return;
            stripHeads[i].text = head;
            stripHeads[i].color = tint;
            var pics = stripPics[i];
            int n = Mathf.Min(kinds.Count, 6);
            while (pics.Count < n)
            {
                var p = UiKit.Image("pic", strips[i], Color.white);
                p.preserveAspect = true;
                p.raycastTarget = true;
                int slot = pics.Count;
                UiKit.AddTip(p.gameObject, () => stripTips[i] != null && slot < stripTips[i].Count ? stripTips[i][slot] : "");
                pics.Add(p);
            }
            stripTips[i] = new List<string>();
            for (int k = 0; k < pics.Count; k++)
            {
                pics[k].gameObject.SetActive(k < n);
                if (k >= n) continue;
                pics[k].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(k * 40, -22), new Vector2(36, 36));
                UiIcons.Apply(pics[k], group, kinds[k], group == UiIcons.Group.Enemies ? catalog.EnemyColor(kinds[k]) : Color.gray);
                stripTips[i].Add(tip != null ? tip(kinds[k]) : kinds[k]);
            }
        }
        readonly List<string>[] stripTips = new List<string>[2];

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
            var toStone = r.StepTo(ContentWords.MaterialStone);   // the ladder's first step to stone, from the catalog
            if (toStone != null && toStone.price.Count > 0) l.Add("Levels: wood, then stone (" + BookPlan.Bill(toStone.price, catalog.ItemName) + "), then iron where the game allows");
            // Strong and weak against (19 Nov): content's "vs" and counter line, the monsters as pictures under the portrait.
            var row = ContentData.Building(r.kind);   // its words only: the "counter" line
            var vs = catalog.TowerVs(r.kind);           // the rules' multipliers (21 Nov, check B5c)
            var strong = CounterPlan.MonstersOf(catalog.enemyOrder, catalog.EnemyClass, CounterPlan.Strong(vs));
            var weak = CounterPlan.MonstersOf(catalog.enemyOrder, catalog.EnemyClass, CounterPlan.Weak(vs));
            if (strong.Count > 0) l.Add("Strong against: " + string.Join(", ", strong.ConvertAll(catalog.EnemyName)));
            if (weak.Count > 0) l.Add("Weak against: " + string.Join(", ", weak.ConvertAll(catalog.EnemyName)));
            string counter = MiniJson.Str(row, "counter");
            if (!string.IsNullOrEmpty(counter)) l.Add(counter);
            if (CounterPlan.WeakUnderDome(vs != null, catalog.piercesDome.Contains(r.kind))) l.Add("Weak under a dome.");
            body.text = string.Join("\n\n", l);
            Strip(0, "Strong against", UiIcons.Group.Enemies, strong, UiKit.Good, catalog.EnemyName);
            Strip(1, "Weak against", UiIcons.Group.Enemies, weak, UiKit.Bad, catalog.EnemyName);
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
