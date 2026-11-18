using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The ember tree page, behind the top strip's Tech button (18 Nov, docs/tech-tree.md): four branches side by side, Hero green,
    // Towers blue, Economy yellow, Fortress red, each drawn as a tree from its root down through its forks to the finisher at the
    // bottom. Learnt nodes are gold, buyable ones lit, the rest grey; the other sides of a bought fork say "locked by your choice".
    // A node's full line is its tooltip. A click on a lit node sends Research. Everything comes from content (TechTreePlan).
    public class TechPage
    {
        const float BranchW = 300f, BranchGap = 16f, NodeW = 92f, NodeH = 58f, StepX = 100f, StepY = 80f, Top = -96f;
        static readonly Color[] BranchColor =
        {
            new Color(0.4f, 0.8f, 0.4f), new Color(0.35f, 0.65f, 0.95f), new Color(0.95f, 0.8f, 0.3f), new Color(0.9f, 0.35f, 0.3f),
        };
        static readonly Color GoldFill = new Color(0.45f, 0.34f, 0.14f), Grey = new Color(0.45f, 0.42f, 0.38f);

        class Node
        {
            public TechRow row;
            public Button button;
            public Image frame, inner, disc, icon;
            public Text name, status;
            public string tip;
        }

        class Link { public Image line; public string from; }

        readonly RectTransform root, panel;
        readonly Text embersLine;
        readonly List<Node> nodes = new List<Node>();
        readonly List<Link> links = new List<Link>();
        readonly List<GameObject> drawn = new List<GameObject>();
        readonly UiCatalog catalog;
        List<TechRow> built;
        int builtCount = -1;

        public bool Open => root.gameObject.activeSelf;
        public System.Action<TechRow> OnBuy;

        public TechPage(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var shade = UiKit.Image("TechPage", parent, new Color(0.02f, 0.02f, 0.05f, 0.62f));
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            var p = UiKit.Framed("panel", root, UiKit.Panel);
            panel = p.rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(4 * BranchW + 5 * BranchGap, 640));
            var title = UiKit.Label("title", panel, "Ember tree", 30, UiKit.Gold, TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(0, 36));
            embersLine = UiKit.Label("embers", panel, "", 15, UiKit.Text, TextAnchor.UpperCenter);
            embersLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -48), new Vector2(0, 22));
            var close = UiKit.Button("tech close", panel, "Close", 15, Hide);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(80, 32));
            root.gameObject.SetActive(false);
        }

        // Lays the trees out again when content's list changed.
        void Build()
        {
            if (built == catalog.techs && builtCount == catalog.techs.Count) return;
            built = catalog.techs; builtCount = built.Count;
            foreach (var g in drawn) Object.Destroy(g);
            drawn.Clear(); nodes.Clear(); links.Clear();
            for (int b = 0; b < TechTreePlan.Branches.Length; b++)
            {
                float left = BranchGap + b * (BranchW + BranchGap), mid = left + BranchW / 2f;
                var head = UiKit.Label("branch " + b, panel, TechTreePlan.Titles[b], 20, BranchColor[b], TextAnchor.MiddleCenter, true);
                head.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(mid, -74), new Vector2(BranchW, 24));
                drawn.Add(head.gameObject);
                var spots = TechTreePlan.Layout(built, TechTreePlan.Branches[b]);
                var at = new Dictionary<string, Vector2>();
                foreach (var sp in spots) at[sp.row.id] = new Vector2(mid + sp.x * StepX, Top - sp.depth * StepY - NodeH / 2f);
                // The lines first, so the nodes sit on top of them.
                foreach (var sp in spots)
                    foreach (var r in sp.row.requires)
                        if (at.TryGetValue(r, out var from)) links.Add(new Link { line = Line(from, at[sp.row.id]), from = r });
                foreach (var sp in spots) nodes.Add(MakeNode(sp.row, b, at[sp.row.id]));
            }
        }

        Image Line(Vector2 a, Vector2 b)
        {
            var img = UiKit.Image("link", panel, Grey);
            img.raycastTarget = false;
            var d = b - a;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) / 2f;
            rt.sizeDelta = new Vector2(d.magnitude, 3f);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            drawn.Add(img.gameObject);
            return img;
        }

        Node MakeNode(TechRow row, int branch, Vector2 centre)
        {
            var n = new Node { row = row };
            n.button = UiKit.Button("tech " + row.id, panel, null, 12, () => OnBuy?.Invoke(row));
            drawn.Add(n.button.gameObject);
            n.button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), centre, new Vector2(NodeW, NodeH));
            n.frame = n.button.GetComponent<Image>();
            n.inner = n.button.transform.childCount > 0 ? n.button.transform.GetChild(0).GetComponent<Image>() : null;
            n.disc = UiKit.Image("disc", n.button.transform, BranchColor[branch], UiKit.Circle);
            n.disc.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(5, -5), new Vector2(18, 18));
            n.disc.raycastTarget = false;
            var pic = UiIcons.Get(UiIcons.Group.Tech, row.id);
            if (pic != null)
            {
                n.icon = UiKit.Image("icon", n.disc.transform, Color.white, pic);
                n.icon.preserveAspect = true; n.icon.raycastTarget = false;
                n.icon.rectTransform.Fill(1f);
            }
            n.name = UiKit.Label("name", n.button.transform, row.name, 12, UiKit.Text, TextAnchor.UpperLeft, true);
            n.name.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -4), new Vector2(-30, 30));
            n.status = UiKit.Label("status", n.button.transform, "", 10, UiKit.Gold, TextAnchor.LowerCenter, true);
            n.status.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(-6, 14));
            UiKit.AddTip(n.button.gameObject, () => n.tip);
            return n;
        }

        public void Show() { Build(); root.SetAsLastSibling(); root.gameObject.SetActive(true); }
        public void Hide() => root.gameObject.SetActive(false);
        public void Toggle() { if (Open) Hide(); else Show(); }

        public void Refresh(UiState s)
        {
            if (!Open) return;
            Build();
            embersLine.text = TechPlan.EmberWords(s.embers) + ". A boost costs 1 ember, a finisher 2. Picking a side of a fork locks the other sides for this game.";
            foreach (var n in nodes)
            {
                var look = TechTreePlan.Look(n.row, built, s.researched, s.embers);
                bool lit = look == TreeLook.Buyable, gold = look == TreeLook.Bought, locked = look == TreeLook.LockedByChoice;
                n.button.interactable = lit;
                n.frame.color = gold || lit ? UiKit.Gold : Grey;
                if (n.inner != null) n.inner.color = gold ? GoldFill : lit ? UiKit.PanelLight : new Color(0.16f, 0.14f, 0.12f);
                n.name.color = gold || lit ? Color.white : locked ? new Color(0.45f, 0.43f, 0.4f) : new Color(0.62f, 0.6f, 0.56f);
                var dc = n.disc.color; dc.a = gold || lit ? 1f : locked ? 0.2f : 0.45f; n.disc.color = dc;
                if (n.icon != null) n.icon.color = new Color(1f, 1f, 1f, gold || lit ? 1f : 0.35f);
                string status = TechTreePlan.Status(look, n.row.cost);
                n.status.text = status;
                n.status.color = gold ? UiKit.Gold : lit ? UiKit.Good : new Color(0.62f, 0.6f, 0.56f);
                n.tip = n.row.name + ": " + n.row.line + " (" + status + ")";
            }
            foreach (var l in links) l.line.color = s.researched.Contains(l.from) ? UiKit.Gold : new Color(0.35f, 0.33f, 0.3f);
        }
    }
}
