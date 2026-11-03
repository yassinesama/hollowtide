using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The panel for the selected tower, barracks or unit: name, health, hopper, the target rule
    // toggle with one line per rule, and a Dismantle button.
    public class SelectionPanel
    {
        static readonly (UiTargetRule rule, string name, string line)[] Rules =
        {
            (UiTargetRule.Strongest, "Strongest", "Shoots the enemy with the most health."),
            (UiTargetRule.ClosestToHearthfire, "Closest to fire", "Shoots whoever is nearest the Hearthfire."),
            (UiTargetRule.Weakest, "Weakest", "Finishes off the enemy with the least health."),
        };

        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, info, ruleLine, hint;
        readonly Image[] ruleFrames = new Image[3];
        readonly GameObject rulesBox, dismantle;
        readonly Button grow, rebuild;
        readonly Text rebuildText, dismantleText;
        readonly Text growText, growLine;
        public int SelectedId { get; private set; }
        public bool SelectedIsUnit { get; private set; }

        public SelectionPanel(Transform canvas, UiCatalog catalog, float bottom, System.Action<UiTargetRule> onRule, System.Action onDismantle, System.Action onGrow, System.Action onRebuild)
        {
            this.catalog = catalog;
            var panel = UiKit.Framed("Selection", canvas, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, bottom), new Vector2(330, 168));
            var t = panel.transform;
            title = UiKit.Label("title", t, "", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(-24, 22));
            info = UiKit.Label("info", t, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            info.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -32), new Vector2(-24, 20));

            rulesBox = UiKit.Rect("rules", t).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -58), new Vector2(0, 70)).gameObject;
            var cap = UiKit.Label("caption", rulesBox.transform, "Target", 12, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            cap.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, 0), new Vector2(80, 16));
            for (int i = 0; i < 3; i++)
            {
                var rule = Rules[i].rule;
                var b = UiKit.Button("rule " + i, rulesBox.transform, Rules[i].name, 13, () => onRule(rule));
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12 + i * 104, -18), new Vector2(100, 28));
                ruleFrames[i] = b.GetComponent<Image>();
            }
            ruleLine = UiKit.Label("rule line", rulesBox.transform, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            ruleLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -50), new Vector2(-24, 18));

            hint = UiKit.Label("hint", t, "", 13, UiKit.TextDim, TextAnchor.LowerLeft);
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 12), new Vector2(-130, 30));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            var d = UiKit.Button("dismantle", t, "Dismantle", 13, () => onDismantle());
            d.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
            dismantle = d.gameObject;
            dismantleText = d.GetComponentInChildren<Text>();
            rebuild = UiKit.Button("rebuild", t, "Rebuild", 13, () => onRebuild());
            rebuild.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(180, 28));
            rebuildText = rebuild.GetComponentInChildren<Text>();

            // The Hearthfire: grow it with wood from the pile.
            growLine = UiKit.Label("grow line", t, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            growLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            growLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(-24, 36));
            grow = UiKit.Button("grow", t, "Grow the fire", 14, () => onGrow());
            grow.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(-24, 32));
            growText = grow.GetComponentInChildren<Text>();
            root.gameObject.SetActive(false);
        }

        public void Select(int id, bool isUnit) { SelectedId = id; SelectedIsUnit = isUnit; }
        public void Clear() => SelectedId = 0;

        string CostText(Dictionary<string, int> cost, UiState s, out bool canPay)
        {
            canPay = true;
            var sb = new StringBuilder();
            foreach (var kv in cost)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
                if (s.Pile(kv.Key) < kv.Value) canPay = false;
            }
            return sb.ToString();
        }

        static bool Affordable(Dictionary<string, int> cost, UiState s)
        {
            foreach (var kv in cost) if (s.Pile(kv.Key) < kv.Value) return false;
            return true;
        }

        public static string FedText(UiBuilding b) => b.fedPercent < 0 ? "" : "fed " + Mathf.RoundToInt(b.fedPercent) + " percent";

        public void Refresh(UiState s)
        {
            if (SelectedId == 0) { root.gameObject.SetActive(false); return; }
            UiTargetRule rule = default;
            bool showRules = false;
            bool isFire = !SelectedIsUnit && s.hearthfire.id != 0 && SelectedId == s.hearthfire.id;
            grow.gameObject.SetActive(isFire);
            rebuild.gameObject.SetActive(false);
            dismantleText.text = "Dismantle";
            growLine.gameObject.SetActive(isFire);
            if (isFire)
            {
                var hf = s.hearthfire;
                title.text = "Hearthfire, level " + hf.level;
                info.text = "Room for " + hf.unitCap + " units, light reaches " + Mathf.RoundToInt(hf.lightRadius) + " m";
                hint.text = "";
                dismantle.SetActive(false);
                rulesBox.SetActive(false);
                if (hf.growWood <= 0)
                {
                    growLine.text = "The fire is as big as it gets.";
                    growText.text = "Fully grown";
                    grow.interactable = false;
                }
                else
                {
                    int have = s.Pile("wood");
                    growLine.text = "Growing it gives room for " + (hf.nextUnitCap - hf.unitCap) + " more units and " + Mathf.RoundToInt(hf.nextLightRadius - hf.lightRadius) + " m more light.";
                    growText.text = have >= hf.growWood ? "Grow the fire (" + hf.growWood + " wood)" : "Grow: you have " + have + " wood, need " + hf.growWood;
                    grow.interactable = have >= hf.growWood;
                }
                root.sizeDelta = new Vector2(330, 140);
                root.gameObject.SetActive(true);
                return;
            }
            if (SelectedIsUnit)
            {
                int i = 0;
                while (i < s.unitCount && s.units[i].id != SelectedId) i++;
                if (i == s.unitCount) { SelectedId = 0; root.gameObject.SetActive(false); return; }
                var u = s.units[i];
                title.text = char.ToUpper(u.kind[0]) + u.kind.Substring(1);
                info.text = "Health " + Mathf.CeilToInt(u.hp) + " of " + Mathf.CeilToInt(u.maxHp);
                rule = u.targetRule; showRules = true;
                hint.text = "Units stand where you drop them.";
                dismantle.SetActive(false);
            }
            else
            {
                var b = s.buildings.Find(x => x.id == SelectedId);
                if (b == null) { SelectedId = 0; root.gameObject.SetActive(false); return; }
                var row = catalog.Row(b.kind);
                title.text = row != null ? (row.isTower ? row.label + " tower" : row.label) : b.kind;
                if (row != null && row.kind == "catapult") title.text = "Catapult";
                if (b.wrecked)
                {
                    // A ruin: rebuild it at the normal cost, or clear it and get the full cost back.
                    title.text = "Ruined " + title.text.ToLower();
                    info.text = "Destroyed. Rebuild it, or clear it away.";
                    string cost = row != null ? CostText(row.cost, s, out bool canPay) : "";
                    bool afford = row == null || Affordable(row.cost, s);
                    rebuildText.text = cost.Length > 0 ? "Rebuild (" + cost + ")" : "Rebuild";
                    rebuild.interactable = afford;
                    rebuild.gameObject.SetActive(true);
                    dismantleText.text = cost.Length > 0 ? "Clear, get it back" : "Clear";
                    hint.text = afford ? "" : "Not enough to rebuild yet.";
                    rulesBox.SetActive(false);
                    dismantle.SetActive(true);
                    var dr = dismantle.GetComponent<RectTransform>();
                    dr.sizeDelta = new Vector2(120, 28);
                    root.sizeDelta = new Vector2(330, 104);
                    root.gameObject.SetActive(true);
                    return;
                }
                dismantle.GetComponent<RectTransform>().sizeDelta = new Vector2(100, 28);
                var sb = new StringBuilder();
                sb.Append("Health ").Append(Mathf.CeilToInt(b.hp)).Append(" of ").Append(Mathf.CeilToInt(b.maxHp));
                if (b.hasHopper) sb.Append(",  ").Append(b.hopper.count).Append(" of ").Append(b.hopper.max).Append(' ').Append(b.hopper.item != null ? catalog.ItemName(b.hopper.item) : "inside");
                var fed = FedText(b);
                if (fed.Length > 0) sb.Append(",  ").Append(fed);
                info.text = sb.ToString();
                showRules = row != null && row.hasTargetRule;
                rule = b.targetRule;
                hint.text = row != null && row.hasRally ? "Right click the ground to move the rally flag." : row != null && !row.hasTargetRule ? row.hint : "";
                dismantle.SetActive(true);
            }
            rulesBox.SetActive(showRules);
            for (int i = 0; i < 3; i++)
            {
                bool on = Rules[i].rule == rule;
                ruleFrames[i].color = on ? Color.white : UiKit.Gold;
                ruleFrames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
                if (on) ruleLine.text = Rules[i].line;
            }
            root.sizeDelta = new Vector2(330, showRules ? 168 : 104);
            root.gameObject.SetActive(true);
        }
    }

    // A small box that follows the mouse: the reason a ghost is red, a line's length and cost,
    // or how well the hovered tower is fed.
    public class CursorLabel
    {
        readonly RectTransform root;
        readonly Text text;
        readonly Canvas canvas;

        public CursorLabel(Canvas canvas)
        {
            this.canvas = canvas;
            var back = UiKit.Image("CursorLabel", canvas.transform, new Color(0.08f, 0.06f, 0.05f, 0.88f));
            root = back.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0, 0), Vector2.zero, new Vector2(10, 26));
            text = UiKit.Label("text", back.transform, "", 15, UiKit.Text, TextAnchor.MiddleLeft, true);
            text.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(-16, 0));
            root.gameObject.SetActive(false);
        }

        public void Show(string s, Color color, Vector2 mouse)
        {
            if (string.IsNullOrEmpty(s)) { root.gameObject.SetActive(false); return; }
            text.text = s; text.color = color;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            root.sizeDelta = new Vector2(text.preferredWidth + 18, s.Contains("\n") ? 44 : 26);
            root.anchoredPosition = new Vector2(mouse.x / k + 18, mouse.y / k - 34);
            root.gameObject.SetActive(true);
        }
    }

    // The banner under the top strip: dusk (20 seconds of warning, tonight's wave as icons), the
    // start of night and dawn. Plus the end screens.
    public class Banners
    {
        readonly UiCatalog catalog;
        readonly RectTransform banner;
        readonly Text big, small;
        readonly Image[] icons = new Image[6];
        readonly Text[] counts = new Text[6];
        readonly RectTransform endRoot;
        readonly Text endTitle, endLine, endStats;
        UiPhase lastPhase = (UiPhase)(-1);
        float shownAt = -10f;
        readonly Dictionary<string, int> waveTotal = new Dictionary<string, int>();
        readonly List<string> waveOrder = new List<string>();
        public System.Action OnPlayAgain;
        Text againText;
        Button againButton;
        bool restarting;

        // While a restart is under way the button says so and cannot be pressed twice.
        public void SetRestarting(bool on)
        {
            restarting = on;
            againButton.interactable = !on;
            againText.text = on ? "Restarting..." : "Play again";
        }

        // Back to a fresh run: no banner left over from the old one.
        public void ResetRun() { lastPhase = (UiPhase)(-1); shownAt = -10f; SetRestarting(false); }

        public Banners(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            var b = UiKit.Framed("Banner", canvas, new Color(0.12f, 0.07f, 0.06f, 0.93f));
            banner = b.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(460, 92));
            big = UiKit.Label("big", b.transform, "", 30, UiKit.Flame, TextAnchor.UpperCenter, true);
            big.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(0, 34));
            small = UiKit.Label("small", b.transform, "", 15, UiKit.Text, TextAnchor.UpperCenter);
            small.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(0, 20));
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i] = UiKit.Image("enemy", b.transform, Color.white, UiKit.Circle);
                counts[i] = UiKit.Label("count", b.transform, "", 16, UiKit.Text, TextAnchor.MiddleLeft, true);
            }
            banner.gameObject.SetActive(false);

            var dim = UiKit.Image("EndScreen", canvas, new Color(0, 0, 0, 0.72f));
            dim.raycastTarget = true;
            endRoot = dim.rectTransform.Fill();
            var panel = UiKit.Framed("panel", dim.transform, UiKit.Panel);
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 330));
            endTitle = UiKit.Label("title", panel.transform, "", 40, UiKit.Gold, TextAnchor.UpperCenter, true);
            endTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(0, 46));
            endLine = UiKit.Label("line", panel.transform, "", 17, UiKit.Text, TextAnchor.UpperCenter);
            endLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(0, 24));
            endStats = UiKit.Label("stats", panel.transform, "", 17, UiKit.Text, TextAnchor.UpperLeft);
            endStats.lineSpacing = 1.25f;
            endStats.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(260, 130));
            var again = UiKit.Button("again", panel.transform, "Play again", 18, () => { if (!restarting) OnPlayAgain?.Invoke(); });
            againButton = again;
            againText = again.GetComponentInChildren<Text>();
            again.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(180, 40));
            endRoot.gameObject.SetActive(false);
        }

        public void Refresh(UiState s)
        {
            var c = s.clock;
            // The very first frame is not a change of phase: no banner when the game opens.
            if ((int)lastPhase < 0) lastPhase = c.phase;
            if (c.phase != lastPhase) { lastPhase = c.phase; shownAt = Time.unscaledTime; }
            float age = Time.unscaledTime - shownAt;
            bool show = c.phase == UiPhase.Dusk || age < 3.5f;
            if (s.result != UiRunResult.Playing) show = false;
            banner.gameObject.SetActive(show);
            if (show)
            {
                float punch = 1f + 0.25f * Mathf.Clamp01(1f - age / 0.4f);
                banner.localScale = new Vector3(punch, punch, 1);
                int n = 0;
                if (c.phase == UiPhase.Dusk)
                {
                    big.text = "Dusk";
                    big.color = UiKit.Flame;
                    n = CollectWave(s);
                    small.text = n > 0 ? "Night falls in " + UiKit.Clock(c.secondsLeftInPhase) + ". Coming tonight:" : "Night falls in " + UiKit.Clock(c.secondsLeftInPhase) + ". No outpost sees a rift.";
                }
                else if (c.phase == UiPhase.Night)
                {
                    big.text = "Night " + c.day;
                    big.color = new Color(0.6f, 0.72f, 1f);
                    small.text = "Hold the Hearthfire.";
                }
                else
                {
                    big.text = "Dawn, day " + c.day;
                    big.color = new Color(1f, 0.85f, 0.4f);
                    small.text = "Build while the sun is up.";
                }
                float rowW = n * 62f;
                for (int i = 0; i < icons.Length; i++)
                {
                    bool on = i < n;
                    icons[i].enabled = on; counts[i].enabled = on;
                    if (!on) continue;
                    float x = -rowW / 2f + i * 62f;
                    icons[i].rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x, 8), new Vector2(22, 22));
                    counts[i].rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(x + 26, 8), new Vector2(34, 22));
                    icons[i].color = catalog.EnemyColor(waveOrder[i]);
                    counts[i].text = waveTotal[waveOrder[i]].ToString();
                }
                banner.sizeDelta = new Vector2(460, n > 0 ? 100 : 72);
            }

            bool end = s.result != UiRunResult.Playing;
            endRoot.gameObject.SetActive(end);
            if (!end) return;
            endRoot.SetAsLastSibling();
            int Stat(string k) => s.stats.TryGetValue(k, out var v) ? v : 0;
            if (s.result == UiRunResult.Lost)
            {
                endTitle.text = "The Hearthfire is out";
                endTitle.color = UiKit.Bad;
                endLine.text = "The Hollow reached the fire on night " + c.day + ".";
            }
            else
            {
                endTitle.text = "You held the light";
                endTitle.color = UiKit.Gold;
                endLine.text = s.allRiftsClosed ? "Every rift is closed. The Hollow are gone." : "Dawn after the sixth night. The fire still burns.";
            }
            endStats.text = "Nights survived:  " + (s.result == UiRunResult.Won ? c.day : c.day - 1)
                + "\nEnemies killed:  " + Stat("enemiesKilled")
                + "\nItems produced:  " + Stat("itemsProduced")
                + "\nTowers lost:  " + Stat("towersLost")
                + "\nHearthfire level:  " + s.hearthfire.level;
        }

        // Adds up tonight's wave over every rift an outpost can see.
        int CollectWave(UiState s)
        {
            waveTotal.Clear(); waveOrder.Clear();
            foreach (var r in s.rifts)
            {
                if (!r.open || !r.visible) continue;
                bool seen = false;
                foreach (var o in s.outposts) if ((r.pos - o.pos).magnitude <= o.radius) seen = true;
                if (!seen) continue;
                foreach (var e in r.nextWave)
                {
                    if (!waveTotal.ContainsKey(e.enemyKind)) { waveTotal[e.enemyKind] = 0; waveOrder.Add(e.enemyKind); }
                    waveTotal[e.enemyKind] += e.count;
                }
            }
            return Mathf.Min(waveOrder.Count, icons.Length);
        }
    }
}
