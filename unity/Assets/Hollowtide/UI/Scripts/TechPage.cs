using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The ember tree page, behind the top strip's Tech button. Three columns (Towers, Hero, Works),
    // each opening top to bottom; one node a technology: a disc with its step number, its name, one
    // line, and a small word on what it needs. Learnt nodes are gold, buyable ones lit, the rest
    // grey. A click on a lit node sends Research. The world keeps running behind it; Escape closes.
    public class TechPage
    {
        const float NodeW = 270f, NodeH = 86f, Gap = 18f;
        static readonly Color GoldFill = new Color(0.45f, 0.34f, 0.14f);
        static readonly Color[] ColumnColor = { new Color(0.85f, 0.45f, 0.25f), new Color(0.35f, 0.65f, 0.95f), new Color(0.4f, 0.8f, 0.4f) };

        class Node
        {
            public TechRow row;
            public Button button;
            public Image frame, inner, disc, icon;
            public Text name, line, status, step;
            public Image linkAbove;
        }

        readonly RectTransform root;
        readonly Text embersLine;
        readonly List<Node> nodes = new List<Node>();
        readonly UiCatalog catalog;
        List<TechRow> built;

        public bool Open => root.gameObject.activeSelf;
        public System.Action<TechRow> OnBuy;

        public TechPage(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var shade = UiKit.Image("TechPage", parent, new Color(0.02f, 0.02f, 0.05f, 0.62f));
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            var panel = UiKit.Framed("panel", root, UiKit.Panel);
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(3 * NodeW + 4 * 26f, 600));
            var t = panel.transform;
            var title = UiKit.Label("title", t, "Ember tree", 30, UiKit.Gold, TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(0, 36));
            embersLine = UiKit.Label("embers", t, "", 16, UiKit.Text, TextAnchor.UpperCenter);
            embersLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(0, 22));
            var close = UiKit.Button("tech close", t, "Close", 15, Hide);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(80, 32));
            root.gameObject.SetActive(false);
        }

        // Lays the nodes out again when the catalog's list changed (content arrived).
        void Build()
        {
            if (built == catalog.techs) return;
            built = catalog.techs;
            foreach (var n in nodes) Object.Destroy(n.button.gameObject);
            nodes.Clear();
            var panel = root.GetChild(0);
            for (int c = 0; c < TechPlan.Columns.Length; c++)
            {
                float x = 26f + c * (NodeW + 26f);
                var head = UiKit.Label("column " + c, panel, TechPlan.Columns[c], 20, ColumnColor[c], TextAnchor.MiddleLeft, true);
                head.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -86), new Vector2(NodeW, 26));
                var col = TechPlan.Column(built, TechPlan.Columns[c]);
                for (int i = 0; i < col.Count; i++)
                {
                    float y = -120f - i * (NodeH + Gap);
                    nodes.Add(MakeNode(panel, col[i], c, x, y, i > 0));
                }
            }
        }

        Node MakeNode(Transform panel, TechRow row, int column, float x, float y, bool hasAbove)
        {
            var n = new Node { row = row };
            n.button = UiKit.Button("tech " + row.id, panel, null, 14, () => OnBuy?.Invoke(row));
            var rt = n.button.GetComponent<RectTransform>();
            rt.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(NodeW, NodeH));
            n.frame = n.button.GetComponent<Image>();
            n.inner = n.button.transform.childCount > 0 ? n.button.transform.GetChild(0).GetComponent<Image>() : null;
            n.disc = UiKit.Image("disc", n.button.transform, ColumnColor[column], UiKit.Circle);
            n.disc.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10), new Vector2(34, 34));
            n.disc.raycastTarget = false;
            n.step = UiKit.Label("step", n.disc.transform, row.tier.ToString(), 16, Color.black, TextAnchor.MiddleCenter, true);
            n.step.rectTransform.Fill();
            // Content's picture (Icons/Tech/<id>) on the disc when there is one; the step number
            // then sits small in its corner.
            var pic = UiIcons.Get(UiIcons.Group.Tech, row.id);
            if (pic != null)
            {
                n.disc.rectTransform.sizeDelta = new Vector2(40, 40);
                var icon = UiKit.Image("icon", n.disc.transform, Color.white, pic);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.rectTransform.Fill(3f);
                n.icon = icon;
                n.step.fontSize = 11;
                n.step.alignment = TextAnchor.LowerRight;
                n.step.transform.SetAsLastSibling();
                n.step.rectTransform.offsetMin = new Vector2(0, -6); n.step.rectTransform.offsetMax = new Vector2(6, 0);
            }
            n.name = UiKit.Label("name", n.button.transform, row.name, 16, UiKit.Text, TextAnchor.UpperLeft, true);
            n.name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(52, -10), new Vector2(-60, 20));
            n.line = UiKit.Label("line", n.button.transform, row.line, 13, UiKit.TextDim, TextAnchor.UpperLeft);
            n.line.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.line.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(52, -32), new Vector2(-60, 34));
            n.status = UiKit.Label("status", n.button.transform, "", 12, UiKit.Gold, TextAnchor.LowerRight, true);
            n.status.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-10, 6), new Vector2(-20, 16));
            if (hasAbove)
            {
                // The short line up to the node above: the column opens top to bottom.
                n.linkAbove = UiKit.Image("link", n.button.transform, UiKit.TextDim);
                n.linkAbove.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(4, Gap));
                n.linkAbove.raycastTarget = false;
            }
            return n;
        }

        public void Show() { Build(); root.SetAsLastSibling(); root.gameObject.SetActive(true); }
        public void Hide() => root.gameObject.SetActive(false);
        public void Toggle() { if (Open) Hide(); else Show(); }

        public void Refresh(UiState s)
        {
            if (!Open) return;
            Build();
            embersLine.text = TechPlan.EmberWords(s.embers) + ". Growing the Hearthfire gives embers. Each column opens top to bottom.";   // no typed level: content says when
            foreach (var n in nodes)
            {
                var look = TechPlan.Look(n.row, built, s.researched, s.embers);
                bool lit = look == TechLook.Buyable, gold = look == TechLook.Bought;
                n.button.interactable = lit;
                n.frame.color = gold || lit ? UiKit.Gold : new Color(0.45f, 0.42f, 0.38f);
                if (n.inner != null) n.inner.color = gold ? GoldFill : lit ? UiKit.PanelLight : new Color(0.16f, 0.14f, 0.12f);
                n.name.color = gold || lit ? Color.white : new Color(0.62f, 0.6f, 0.56f);
                n.line.color = gold || lit ? UiKit.Text : new Color(0.5f, 0.48f, 0.45f);
                var dc = n.disc.color; dc.a = gold || lit ? 1f : 0.35f; n.disc.color = dc;
                if (n.icon != null) n.icon.color = gold || lit ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                n.status.text = TechPlan.Status(look, TechPlan.Above(built, n.row));
                n.status.color = gold ? UiKit.Gold : lit ? UiKit.Good : new Color(0.62f, 0.6f, 0.56f);
                if (n.linkAbove != null)
                {
                    var above = TechPlan.Above(built, n.row);
                    n.linkAbove.color = above != null && s.researched.Contains(above.id) ? UiKit.Gold : new Color(0.35f, 0.33f, 0.3f);
                }
            }
        }
    }
}
