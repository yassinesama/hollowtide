using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The ember tree page, behind the top strip's Tech button (18 Nov, docs/tech-tree.md): four branches side by side, Hero green,
    // Towers blue, Economy yellow, Fortress red, each drawn as a tree from its root down through its forks to the finisher at the
    // bottom, joined by thick lines in the branch colour. Each node: its name on whole-word lines, what it does, and its state in a
    // strip of its own. Bought nodes are filled with the branch colour, buyable ones bright, "needs the one above" dim, the other
    // sides of a bought fork grey with "locked by your choice", effects the game does not apply yet "coming soon".
    // A click on a bright node sends Research. Everything comes from content (TechTreePlan).
    public class TechPage
    {
        const float NodeW = 138f, NodeH = 92f, StepX = 148f, StepY = 102f, BranchGap = 22f, Top = -108f, PanelH = 830f;
        static readonly Color[] BranchColor =
        {
            new Color(0.4f, 0.8f, 0.4f), new Color(0.35f, 0.65f, 0.95f), new Color(0.95f, 0.8f, 0.3f), new Color(0.9f, 0.35f, 0.3f),
        };
        static readonly Color Grey = new Color(0.42f, 0.4f, 0.37f), DarkInner = new Color(0.14f, 0.12f, 0.1f);

        class Node
        {
            public TechRow row;
            public int branch;
            public Button button;
            public Image frame, inner, disc, icon, strip;
            public Text name, line, status;
            public string tip;
        }

        class Link { public Image line; public string from; public int branch; }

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
            var p = UiLook.Card("panel", root);   // the card look (19 Nov)
            panel = p.rectTransform;
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(1280, PanelH));
            var title = UiKit.Label("title", panel, "Ember tree", 30, UiKit.Gold, TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(0, 36));
            embersLine = UiKit.Label("embers", panel, "", 15, UiKit.Text, TextAnchor.UpperCenter);
            embersLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(0, 22));
            var close = UiKit.Button("tech close", panel, "Close", 15, Hide);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(80, 32));
            UiLook.Fonts(panel);
            root.gameObject.SetActive(false);
        }

        // Lays the trees out again when content's list changed. A branch is as wide as its widest fork.
        void Build()
        {
            if (built == catalog.techs && builtCount == catalog.techs.Count) return;
            built = catalog.techs; builtCount = built.Count;
            foreach (var g in drawn) Object.Destroy(g);
            drawn.Clear(); nodes.Clear(); links.Clear();
            var all = new List<TreeSpot>[TechTreePlan.Branches.Length];
            float total = BranchGap;
            var width = new float[all.Length];
            for (int b = 0; b < all.Length; b++)
            {
                all[b] = TechTreePlan.Layout(built, TechTreePlan.Branches[b]);
                float span = 0f;
                foreach (var sp in all[b]) span = Mathf.Max(span, Mathf.Abs(sp.x));
                width[b] = Mathf.Max(2f, span * 2f + 1f) * StepX;
                total += width[b] + BranchGap;
            }
            panel.sizeDelta = new Vector2(Mathf.Max(1100f, total), PanelH);
            float left = BranchGap;
            for (int b = 0; b < all.Length; b++)
            {
                float mid = left + width[b] / 2f;
                left += width[b] + BranchGap;
                var head = UiKit.Label("branch " + b, panel, TechTreePlan.Titles[b], 22, BranchColor[b], TextAnchor.MiddleCenter, true);
                head.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(mid, -74), new Vector2(width[b], 28));
                drawn.Add(head.gameObject);
                var at = new Dictionary<string, Vector2>();
                foreach (var sp in all[b]) at[sp.row.id] = new Vector2(mid + sp.x * StepX, Top - sp.depth * StepY - NodeH / 2f);
                // The lines first, so the nodes sit on top of them: from each node needed to the node below.
                foreach (var sp in all[b])
                {
                    var from = new List<string>(sp.row.requires);
                    if (!string.IsNullOrEmpty(sp.row.requiresSideOf))
                        foreach (var o in all[b]) if (o.row.fork == sp.row.requiresSideOf && !HasChildInFork(all[b], o.row)) from.Add(o.row.id);
                    foreach (var r in from)
                        if (at.TryGetValue(r, out var a)) links.Add(new Link { line = Line(a, at[sp.row.id]), from = r, branch = b });
                }
                foreach (var sp in all[b]) nodes.Add(MakeNode(sp.row, b, at[sp.row.id]));
            }
        }

        // The last boost of its side: nothing else in the same fork needs it.
        static bool HasChildInFork(List<TreeSpot> spots, TechRow t)
        {
            foreach (var o in spots) if (o.row.fork == t.fork && o.row.requires.Contains(t.id)) return true;
            return false;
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
            rt.sizeDelta = new Vector2(d.magnitude, 5f);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            drawn.Add(img.gameObject);
            return img;
        }

        Node MakeNode(TechRow row, int branch, Vector2 centre)
        {
            var n = new Node { row = row, branch = branch };
            n.button = UiKit.Button("tech " + row.id, panel, null, 12, () => OnBuy?.Invoke(row));
            drawn.Add(n.button.gameObject);
            n.button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), centre, new Vector2(NodeW, NodeH));
            n.frame = n.button.GetComponent<Image>();
            n.inner = n.button.transform.childCount > 0 ? n.button.transform.GetChild(0).GetComponent<Image>() : null;
            n.disc = UiKit.Image("disc", n.button.transform, BranchColor[branch], UiKit.Circle);
            n.disc.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -6), new Vector2(20, 20));
            n.disc.raycastTarget = false;
            var pic = UiIcons.Get(UiIcons.Group.Tech, row.id);
            if (pic != null)
            {
                n.icon = UiKit.Image("icon", n.disc.transform, Color.white, pic);
                n.icon.preserveAspect = true; n.icon.raycastTarget = false;
                n.icon.rectTransform.Fill(1f);
            }
            n.name = UiKit.Label("name", n.button.transform, row.name, 14, UiKit.Text, TextAnchor.UpperLeft, true);
            n.name.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -5), new Vector2(-34, 34));
            n.line = UiKit.Label("line", n.button.transform, row.line, 11, UiKit.TextDim, TextAnchor.UpperLeft);
            n.line.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.line.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(6, -40), new Vector2(-12, 32));
            n.strip = UiKit.Image("state", n.button.transform, new Color(0, 0, 0, 0.45f));
            n.strip.raycastTarget = false;
            n.strip.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(-6, 17));
            n.status = UiKit.Label("status", n.strip.transform, "", 11, UiKit.Gold, TextAnchor.MiddleCenter, true);
            n.status.rectTransform.Fill();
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
                var look = TechTreePlan.Look(n.row, built, s.researched, s.embers, catalog.liveEffects);
                var bc = BranchColor[n.branch];
                bool lit = look == TreeLook.Buyable, gold = look == TreeLook.Bought;
                bool grey = look == TreeLook.LockedByChoice || look == TreeLook.ComingSoon;
                bool dim = look == TreeLook.NeedsFirst || look == TreeLook.NoEmber;
                n.button.interactable = lit;
                n.frame.color = gold ? UiKit.Gold : lit ? bc : grey ? new Color(0.3f, 0.29f, 0.27f) : Color.Lerp(bc, Grey, 0.6f);
                if (n.inner != null) n.inner.color = gold ? Color.Lerp(bc, Color.black, 0.45f) : lit ? UiKit.PanelLight : DarkInner;
                n.name.color = gold || lit ? Color.white : grey ? new Color(0.48f, 0.46f, 0.43f) : new Color(0.72f, 0.7f, 0.66f);
                n.line.color = gold || lit ? UiKit.Text : grey ? new Color(0.42f, 0.4f, 0.38f) : new Color(0.6f, 0.58f, 0.55f);
                var dc = bc; dc.a = gold || lit ? 1f : grey ? 0.2f : 0.5f; n.disc.color = dc;
                if (n.icon != null) n.icon.color = new Color(1f, 1f, 1f, gold || lit ? 1f : 0.35f);
                string status = TechTreePlan.Status(look, n.row.cost);
                n.status.text = status;
                n.status.color = gold ? UiKit.Gold : lit ? UiKit.Good : dim ? new Color(0.72f, 0.7f, 0.66f) : new Color(0.5f, 0.48f, 0.45f);
                n.tip = n.row.name + ": " + n.row.line + " (" + status + ")";
            }
            foreach (var l in links)
            {
                var bc = BranchColor[l.branch];
                l.line.color = s.researched.Contains(l.from) ? bc : new Color(bc.r * 0.45f, bc.g * 0.45f, bc.b * 0.45f, 0.9f);
            }
        }
    }
}
