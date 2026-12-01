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
            (UiTargetRule.ClosestToHearthfire, "Furthest along", "Shoots the enemy closest to your main base."),
            (UiTargetRule.Weakest, "Weakest", "Finishes off the enemy with the least health."),
        };

        readonly UiCatalog catalog;
        readonly RectTransform root;
        public RectTransform Root => root;
        readonly Text title, info, ruleLine, hint;
        readonly Image[] ruleFrames = new Image[3], rulePics = new Image[3];
        readonly GameObject rulesBox, dismantle;
        readonly Button grow, rebuild;
        readonly Text rebuildText, dismantleText;
        readonly Text growText, growLine;
        ItemLines billLines;   // the core's next level as pictures and "30/50" (11 Nov)
        public int SelectedId { get; private set; }
        // The same item lines as the bar's card, the building's picture, and Edit (pick it up to move it).
        readonly ItemLines facts;
        readonly Image picture;
        readonly GameObject edit;
        public System.Action OnEdit;
        // A barracks: "3 units out" and Find, which pans the camera to its rally flag (9 Nov, 13:27 game).
        readonly GameObject find;
        public System.Action<Vector2> OnFind;
        Vector2 findAt;
        // Upgrade to stone: the button and what happens on click (the bridge sends UpgradeBuilding).
        readonly Button upgrade;
        readonly Text upgradeText;
        public System.Action<int> OnUpgrade;
        public System.Action<List<(UiCommand cmd, Vector2 at)>, Vector2> WalkThenDo;   // a too far button walks the hero there first (9 Nov)

        // A button's errand when distance is all that says no: what to send and where the hero walks.
        class Walk { public UiCommand cmd; public Vector2 at, stop; }
        Walk dismantleWalk, upgradeWalk, rebuildWalk;
        // The belt gate (17 Nov): Open / Close (L), hidden while a watcher drives it.
        readonly Button leverButton;
        readonly Text leverText;
        public System.Action<UiCommand, Vector2> Order;
        UiCommand leverCmd;
        Vector2 leverAt;
        Text gives;
        // R is Restore (18 Nov): on a hurt wall the Rebuild button becomes Repair and sends this.
        UiCommand restoreCmd;
        Vector2 restoreAt;

        // too_far from the game: the button greys and a click says "The hero needs to be closer" (13 Nov, Yassine: the
        // "walk 40 m" on the button changed at every step he took). No distance in the words any more (words stays null).
        // Steady at the edge: once too far, it stays grey until the game has said yes for FarHold seconds.
        public const float FarHold = 1f;
        readonly Dictionary<string, float> farSeen = new Dictionary<string, float>();
        Walk FarWalk(UiCommand cmd, Vector2 at, UiState s, out string words)
        {
            words = null;
            var r = Check?.Invoke(cmd);
            string key = cmd.GetType().Name + "@" + Mathf.RoundToInt(at.x * 2) + "," + Mathf.RoundToInt(at.y * 2);
            float now = Time.unscaledTime;
            bool tooFar = r != null && !r.Value.ok && GroupPlan.IsFar(r.Value.reason);
            if (tooFar) farSeen[key] = now;
            else if (!(farSeen.TryGetValue(key, out float last) && now - last < FarHold && (r == null || r.Value.ok))) return null;
            // 14 Nov, Yassine: the click says so AND the hero walks there and does it. The stop is worked out at the click.
            float reach = s.buildCircles.Count > 0 ? s.buildCircles[0].radius : 0f;
            var w = WalkPlan.Stop(s.hero.pos.x, s.hero.pos.y, new List<(float x, float y)> { (at.x, at.y) }, reach);
            return new Walk { cmd = cmd, at = at, stop = w.far ? new Vector2(w.x, w.y) : s.hero.pos };
        }

        // One step button of the belt card: its words with the game's price, or its reason when the game says no; walking first when too far.
        (bool can, string text, Walk walk) StepButton(UiCommand cmd, string label, Vector2 at, UiState s)
        {
            var answer = Check?.Invoke(cmd);
            bool sure = answer != null && answer.Value.reason != "unchecked";
            bool ok = !sure || answer.Value.ok;
            var price = sure && answer.Value.cost != null && answer.Value.cost.Count > 0 ? answer.Value.cost : null;
            string words = price != null ? CostText(price, s, out _) : "";
            var walk = FarWalk(cmd, at, s, out _);
            if (walk != null) return (true, label, walk);
            return (ok, ok ? label + (words.Length > 0 ? " (" + words + ")" : "") : label + ": " + catalog.ReasonText(answer.Value.reason).ToLower(), null);
        }

        // A too far button: its words in grey (it still takes the click, to say why).
        static void Greyed(Text t, bool far) => t.color = far ? UiKit.TextDim : UiKit.Text;
        public System.Action<Vector2> OnTooFar;   // the click on a greyed button: the message and the line to the hero

        // "Take down (walk 40 m)" needs room: the button grows left and Edit moves with it.
        // Dismiss a unit (11 Nov): the first click arms, a second within 3 s sends it. No dialog.
        public System.Action<int> OnDismiss;
        public System.Action<int> OnKeep;
        GameObject keep;
        int dismissArmedId; float dismissArmedUntil;
        bool DismissArmed => dismissArmedId == SelectedId && Time.unscaledTime < dismissArmedUntil;
        void DismissClick()
        {
            if (DismissArmed) { dismissArmedId = 0; OnDismiss?.Invoke(SelectedId); return; }
            dismissArmedId = SelectedId; dismissArmedUntil = Time.unscaledTime + 3f;
        }

        void WideTakeDown()
        {
            dismantle.GetComponent<RectTransform>().sizeDelta = new Vector2(160, 28);
            edit.GetComponent<RectTransform>().anchoredPosition = new Vector2(-178, 10);
            find.GetComponent<RectTransform>().anchoredPosition = new Vector2(-252, 10);
        }

        // The units this barracks made; every unit when the game does not say which made which.
        public static int UnitsOut(UiState s, int barracksId)
        {
            int mine = 0, all = 0; bool homes = false;
            for (int i = 0; i < s.unitCount; i++)
            {
                all++;
                if (s.units[i].homeId != 0) homes = true;
                if (s.units[i].homeId == barracksId) mine++;
            }
            return homes ? mine : all;
        }

        bool Go(Walk w)
        {
            if (w == null || WalkThenDo == null) return false;
            WalkThenDo(new List<(UiCommand cmd, Vector2 at)> { (w.cmd, w.at) }, w.stop);
            return true;
        }
        public bool SelectedIsUnit { get; private set; }
        // True when the building card (StatsCard) shows the target picture buttons: the panel's own row hides for buildings.
        public bool RulesOnCard;
        // An unloader: what it gives, and Pick, which opens the pile's list beside it.
        readonly RectTransform pickRow;
        readonly GarrisonRows garrisonRows;   // FTT-311: the garrison barracks' rows
        readonly Image pickIcon;
        readonly Text pickText;
        Vector2 pickPos;
        public System.Action<int, Vector2> OnPick;

        // Asks the game (read only) whether a command would work; null result means it cannot tell.
        public System.Func<UiCommand, UiResult?> Check;
        public System.Func<UiBuilding, string> StuckWords;
        // The maker card takes this card's place and buttons (18 Nov): their state, a press, and hiding the frame.
        public (string text, bool active, bool interactable) ActionState(string which)
        {
            switch (which)
            {
                case "upgrade": return (upgradeText.text, upgrade.gameObject.activeSelf, upgrade.interactable);
                case "edit": return ("Edit", edit.activeSelf, edit.GetComponent<Button>().interactable);
                case "dismantle": return (dismantleText.text, dismantle.activeSelf, dismantle.GetComponent<Button>().interactable);
                case "keep": return ("Keep it", keep != null && keep.activeSelf, true);
                case "rebuild": return (rebuildText.text, rebuild.gameObject.activeSelf, rebuild.interactable);
                case "grow": return (growText.text, grow.gameObject.activeSelf, grow.interactable);
                case "lever": return (leverText.text, leverButton.gameObject.activeSelf, leverButton.interactable);
            }
            return (null, false, false);
        }
        // The next level's full price, the game's reason when it says no, the action's words and whether it can (18 Nov: the one
        // card shows every item with have and need).
        Dictionary<string, int> shownUpPrice; string shownUpReason, shownUpLabel; bool shownUpOk;
        public (Dictionary<string, int> price, string reason, string label, bool ok) UpgradeInfo() => (shownUpPrice, shownUpReason, shownUpLabel, shownUpOk);
        Dictionary<string, int> shownRestorePrice; string shownRestoreReason, shownRestoreLabel = "Restore"; bool shownRestoreOk;
        public (Dictionary<string, int> price, string reason, string label, bool ok) RestoreInfo() => (shownRestorePrice, shownRestoreReason, shownRestoreLabel, shownRestoreOk);
        public void Press(string which)
        {
            var g = which == "upgrade" ? upgrade.gameObject : which == "grow" ? grow.gameObject : which == "rebuild" ? rebuild.gameObject : which == "lever" ? leverButton.gameObject : which == "edit" ? edit : which == "dismantle" ? dismantle : keep;
            g?.GetComponent<Button>()?.onClick.Invoke();
        }
        // Its words about the selected thing (the info line, then the hint), for the one card's info section.
        public string BaseNote { get; private set; }
        public string InfoText() => string.IsNullOrEmpty(hint.text) ? info.text : info.text + "\n" + hint.text;
        public void HideFrame() => root.gameObject.SetActive(false);   // a stuck router's full words (HollowtideUI.StuckWords)

        public SelectionPanel(Transform canvas, UiCatalog catalog, float bottom, System.Action<UiTargetRule> onRule, System.Action onDismantle, System.Action onGrow, System.Action onRebuild)
        {
            this.catalog = catalog;
            var panel = UiKit.Framed("Selection", canvas, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, bottom), new Vector2(330, 168));
            var t = panel.transform;
            title = UiKit.Label("title", t, "", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(-70, 22));
            picture = UiKit.Image("picture", t, Color.white);
            picture.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(44, 44));
            picture.preserveAspect = true;
            facts = new ItemLines(t, catalog);
            info = UiKit.Label("info", t, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            info.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -32), new Vector2(-70, 20));
            info.horizontalOverflow = HorizontalWrapMode.Wrap;   // a tower's long line wraps inside the panel

            rulesBox = UiKit.Rect("rules", t).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -58), new Vector2(0, 70)).gameObject;
            var cap = UiKit.Label("caption", rulesBox.transform, "Target", 12, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            cap.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, 0), new Vector2(80, 16));
            for (int i = 0; i < 3; i++)
            {
                var rule = Rules[i].rule;
                var b = UiKit.Button("rule " + i, rulesBox.transform, Rules[i].name, 13, () => onRule(rule));
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12 + i * 46, -18), new Vector2(40, 34));
                ruleFrames[i] = b.GetComponent<Image>();
                // 16 Nov: a picture per rule (a full heart, a flame by the fire, a near empty heart), the chosen one lit; words in the tip.
                rulePics[i] = UiKit.Picture(b, UiIcons.Group.Controls, rule == UiTargetRule.Strongest ? "strongest" : rule == UiTargetRule.Weakest ? "weakest" : "furthest", 3f);
                string tipWords = Rules[i].name + ": " + Rules[i].line;
                UiKit.AddTip(b.gameObject, () => tipWords);
            }
            ruleLine = UiKit.Label("rule line", rulesBox.transform, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            ruleLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -50), new Vector2(-24, 18));

            pickRow = UiKit.Rect("pick", t).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 30));
            gives = UiKit.Label("gives", pickRow, "Gives", 13, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            gives.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -6), new Vector2(44, 18));
            pickIcon = UiKit.Image("icon", pickRow, Color.white);
            pickIcon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -5), new Vector2(20, 20));
            pickText = UiKit.Label("item", pickRow, "", 14, UiKit.Text, TextAnchor.MiddleLeft, true);
            pickText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(80, -6), new Vector2(-170, 18));
            var pickButton = UiKit.Button("pick", pickRow, "Pick", 13, () => OnPick?.Invoke(SelectedId, pickPos));
            CardKeys.Bind(pickButton, CardKeyPlan.Pick);
            pickButton.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -1), new Vector2(76, 28));
            pickRow.gameObject.SetActive(false);

            garrisonRows = new GarrisonRows(t);
            var f = UiKit.Button("find", t, "Find", 13, () => OnFind?.Invoke(findAt));
            f.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-192, 10), new Vector2(64, 28));
            CardKeys.Bind(f, CardKeyPlan.Find);
            find = f.gameObject;
            find.SetActive(false);
            hint = UiKit.Label("hint", t, "", 13, UiKit.TextDim, TextAnchor.LowerLeft);
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 12), new Vector2(-200, 30));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            var d = UiKit.Button("dismantle", t, "Take down", 13, () => { if (SelectedIsUnit) { DismissClick(); return; } if (dismantleWalk != null) { OnTooFar?.Invoke(dismantleWalk.at); Go(dismantleWalk); return; } onDismantle(); });
            d.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
            CardKeys.Bind(d, CardKeyPlan.TakeDown);
            dismantle = d.gameObject;
            var e = UiKit.Button("edit", t, "Edit", 13, () => OnEdit?.Invoke());   // the E is its keycap now
            e.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-118, 10), new Vector2(68, 28));
            CardKeys.Bind(e, CardKeyPlan.Edit);
            edit = e.gameObject;
            // Calls off a take down still under way (12 Nov), beside the greyed "Coming down 40%".
            var k = UiKit.Button("keep", t, "Keep it", 13, () => OnKeep?.Invoke(SelectedId));
            k.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-118, 10), new Vector2(68, 28));
            CardKeys.Bind(k, CardKeyPlan.Keep);
            keep = k.gameObject;
            keep.SetActive(false);
            upgrade =UiKit.Button("upgrade", t, LadderPlan.Word, 13, () => { if (upgradeWalk != null) { OnTooFar?.Invoke(upgradeWalk.at); Go(upgradeWalk); return; } OnUpgrade?.Invoke(SelectedId); });
            upgrade.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(-24, 28));
            upgradeText = upgrade.GetComponentInChildren<Text>();
            CardKeys.Bind(upgrade, CardKeyPlan.Upgrade);
            leverButton = UiKit.Button("gate", t, "Open", 13, () => { if (leverCmd != null) Order?.Invoke(leverCmd, leverAt); });
            leverButton.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(-24, 28));
            leverText = leverButton.GetComponentInChildren<Text>();
            CardKeys.Bind(leverButton, CardKeyPlan.Gate);
            dismantleText = d.GetComponentInChildren<Text>();
            rebuild = UiKit.Button("rebuild", t, "Rebuild", 13, () => { if (rebuildWalk != null) { OnTooFar?.Invoke(rebuildWalk.at); Go(rebuildWalk); return; } if (restoreCmd != null) { Order?.Invoke(restoreCmd, restoreAt); return; } onRebuild(); });
            rebuild.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(180, 28));
            rebuildText = rebuild.GetComponentInChildren<Text>();
            CardKeys.Bind(rebuild, CardKeyPlan.Rebuild);

            // The Hearthfire: what its next level asks of the pile, paid with one button.
            billLines = new ItemLines(t, catalog);
            growLine = UiKit.Label("grow line", t, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            growLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            growLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(-24, 36));
            grow = UiKit.Button("grow", t, "Level up", 14, () => onGrow());
            grow.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(-24, 32));
            growText = grow.GetComponentInChildren<Text>();
            CardKeys.Bind(grow, CardKeyPlan.Upgrade);
            root.gameObject.SetActive(false);
        }

        // "30 wood short": the game's own count, or the bill against the pile until it answers.
        string ShortWords(UiHearthfire hf, UiState s)
        {
            var words = new List<string>();
            var answer = Check?.Invoke(new GrowHearthfire());
            if (answer != null && answer.Value.missing != null)
                foreach (var kv in answer.Value.missing) words.Add(kv.Value + " " + catalog.ItemName(kv.Key) + " short");
            else
                foreach (var l in hf.bill)
                    if (s.Pile(l.item) < l.count) words.Add(l.count - s.Pile(l.item) + " " + catalog.ItemName(l.item) + " short");
            return string.Join(", ", words);
        }

        public void Select(int id, bool isUnit) { SelectedId = id; SelectedIsUnit = isUnit; }
        public void Clear() => SelectedId = 0;

        // "10 wood, 4 stone + 3 blocks": refined stands in for raw at half (WoodPay, 11 Nov).
        string CostText(Dictionary<string, int> cost, UiState s, out bool canPay)
        {
            var d = WoodPay.Of(cost);
            canPay = WoodPay.CanPay(d, s.Pile);
            return WoodPay.Words(d, s.Pile, catalog.ItemName);
        }

        // Half of a cost: rounded up for a price, down for a refund, as a guess until the bridge fills the real numbers.
        static Dictionary<string, int> Half(Dictionary<string, int> cost, bool roundUp)
        {
            var h = new Dictionary<string, int>();
            if (cost == null) return h;
            foreach (var kv in cost) { int v = roundUp ? (kv.Value + 1) / 2 : kv.Value / 2; if (v > 0) h[kv.Key] = v; }
            return h;
        }

        static bool Affordable(Dictionary<string, int> cost, UiState s) => WoodPay.CanPay(WoodPay.Of(cost), s.Pile);

        // "Repair: bring wood, 1 wood mends 10", or that it is whole.
        public static string WallRepairLine(UiWall w, UiCatalog catalog)
        {
            if (w.hp >= w.maxHp) return "Whole. Walls do not mend by themselves.";
            string item = catalog.ItemName(w.repairItem);
            return "Repair: bring " + item + ", 1 " + item + " mends " + Mathf.RoundToInt(w.hpPerItem);
        }

        public static string FedText(UiBuilding b) => b.fedPercent < 0 || b.ammo.Count > 0 ? "" : "fed " + Mathf.RoundToInt(b.fedPercent) + " percent";

        public void Refresh(UiState s)
        {
            if (SelectedId == 0) { root.gameObject.SetActive(false); return; }
            facts.Root.gameObject.SetActive(false);
            picture.enabled = false;
            edit.SetActive(false);
            keep.SetActive(false);
            upgrade.gameObject.SetActive(false);
            leverButton.gameObject.SetActive(false);
            leverCmd = null;
            pickRow.gameObject.SetActive(false);
            dismantleWalk = upgradeWalk = rebuildWalk = null;
            find.SetActive(false);
            garrisonRows.Hide();
            garrisonRows.Order = Order;
            hint.rectTransform.sizeDelta = new Vector2(-200, 30);
            edit.GetComponent<RectTransform>().anchoredPosition = new Vector2(-118, 10);
            find.GetComponent<RectTransform>().anchoredPosition = new Vector2(-192, 10);
            dismantle.GetComponent<Button>().interactable = true;
            float factsH = 0f, upgradeH = 0f, pickH = 0f, garrisonH = 0f;
            info.rectTransform.sizeDelta = new Vector2(-70, 20);
            UiTargetRule rule = default;
            bool showRules = false;
            bool isFire = !SelectedIsUnit && s.hearthfire.id != 0 && SelectedId == s.hearthfire.id;
            grow.gameObject.SetActive(isFire);
            rebuild.gameObject.SetActive(false);
            restoreCmd = null;
            dismantleText.text = "Take down";
            growLine.gameObject.SetActive(isFire);
            billLines.Root.gameObject.SetActive(isFire);
            if (isFire)
            {
                var hf = s.hearthfire;
                shownUpPrice = null; shownUpReason = null; shownUpLabel = null; shownUpOk = false;
                title.text = "Main base, level " + hf.level;
                // A light wider than the map (the valley has no fog, 11 Nov) says so instead of "250 tiles".
                bool allLit = hf.lightRadius >= Mathf.Max(s.map.bounds.width, s.map.bounds.height);
                info.text = "Room for " + hf.unitCap + " units, " + (allLit ? "the whole map is lit" : "light reaches " + Mathf.RoundToInt(hf.lightRadius / PlacementTool.WorldPerTile) + " tiles");
                var fireWhy = LightWords.Text(hf.light, hf.lightReason);
                if (fireWhy != null) info.text += "\n" + fireWhy;
                hint.text = "";
                dismantle.SetActive(false);
                rulesBox.SetActive(false);
                int lines = 1;
                if (hf.bill.Count == 0)
                {
                    growLine.text = "The main base is at its top level.";
                    billLines.Root.gameObject.SetActive(false);
                    growLine.rectTransform.anchoredPosition = new Vector2(12, -56);
                    growText.text = "Top level";
                    grow.interactable = false;
                }
                else
                {
                    // The bill as pictures and "30/50", red short, green there (11 Nov). Read from the pile:
                    // nothing is set aside for the core; refined counts twice for its raw item.
                    var bill = new Dictionary<string, int>();
                    foreach (var l in hf.bill) bill[l.item] = l.count;
                    bool ready = WoodPay.CanPay(WoodPay.Of(bill), s.Pile);
                    billLines.Begin(306f);
                    billLines.Line("Needs");
                    billLines.Bill(bill, s.Pile);
                    float bh = billLines.End();
                    billLines.Root.gameObject.SetActive(true);
                    billLines.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(306f, bh));
                    var opens = catalog.rows.FindAll(r => r.level == hf.level + 1 && catalog.InRun(r));
                    growLine.text = "Next level: " + (opens.Count == 0 ? "more sight" : string.Join(", ", opens.ConvertAll(r => r.label))) + ".";
                    growLine.rectTransform.anchoredPosition = new Vector2(12, -56 - bh - 4);
                    lines = Mathf.CeilToInt((bh + 4f) / 18f) + 1;
                    growText.text = "Level up";
                    grow.interactable = ready;
                    shownUpPrice = bill; shownUpReason = null; shownUpLabel = "Level up"; shownUpOk = ready;
                }
                // The one card's words about the base: room and light, why its lantern says so, the next level, its doors.
                int doorCount = s.doors != null ? s.doors.FindAll(d => d.building == hf.id).Count : 0;
                BaseNote = info.text + "\n" + growLine.text + (doorCount > 0 ? "\nBelts reach it through its " + doorCount + " doors." : "");
                growLine.rectTransform.sizeDelta = new Vector2(-24, 36f);
                root.sizeDelta = new Vector2(330, 116f + lines * 18f);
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
                var unitIdle = LightWords.Idle(u.idle);   // why it stands there (11 Nov night)
                if (unitIdle != null) info.text += ". " + unitIdle;
                rule = u.targetRule; showRules = true;
                hint.text = "Right click the ground to move it. " + BarKeyMap.AttackMoveKey + " then a click: attack-move.";
                dismantle.SetActive(true);
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                dismantleText.text = DismissArmed ? "Click again" : "Dismiss";
                dismantle.GetComponent<Button>().interactable = true;
            }
            else if (s.traps.Exists(x => x.id == SelectedId))
            {
                // A laid trap row (18 Nov): what it is and Take down; the one card shows its uses and the way it points.
                var tr = s.traps.Find(x => x.id == SelectedId);
                var row = catalog.Row(tr.kind);
                title.text = row != null ? row.label : tr.kind;
                info.text = row != null ? AboutPlan.Summary(row.hint) : "";
                hint.text = "";
                rulesBox.SetActive(false);
                dismantle.SetActive(true);
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                var tmid = (tr.from + tr.to) / 2f;
                dismantleWalk = FarWalk(new Remove { id = tr.id }, tmid, s, out string trapWalk);
                dismantleText.text = "Take down"; Greyed(dismantleText, dismantleWalk != null);
                root.sizeDelta = new Vector2(330, 104);
                root.gameObject.SetActive(true);
                return;
            }
            else if (s.wallRuins.Exists(x => x.id == SelectedId))
            {
                // A wall ruin (sim rules 40): blocks nothing; R builds it back as the wall it was, X takes it away.
                var r = s.wallRuins.Find(x => x.id == SelectedId);
                var row = catalog.Row(r.kind);
                title.text = "Ruined " + (row != null ? row.label : r.kind).ToLowerInvariant();
                info.text = "Blocks nothing now. Restore it or take it away.";
                hint.text = "";
                rulesBox.SetActive(false);
                var mid = (r.from + r.to) / 2f;
                restoreCmd = new RestoreWall { ruinId = r.id }; restoreAt = mid;
                var back = Check?.Invoke(restoreCmd);
                bool sure = back != null && back.Value.reason != "unchecked";
                bool can = !sure || back.Value.ok;
                var price = sure && back.Value.cost != null && back.Value.cost.Count > 0 ? back.Value.cost : null;
                rebuildWalk = FarWalk(restoreCmd, mid, s, out string backWalk);
                shownRestorePrice = price; shownRestoreReason = sure ? back.Value.reason : null; shownRestoreOk = can || rebuildWalk != null; shownRestoreLabel = "Restore";
                rebuildText.text = can || rebuildWalk != null ? "Restore" + (price != null ? " (" + CostText(price, s, out _) + ")" : "") : "Restore: " + catalog.ReasonText(back.Value.reason).ToLower();
                Greyed(rebuildText, rebuildWalk != null);
                rebuild.interactable = can || rebuildWalk != null;
                rebuild.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(190, 28));
                rebuild.gameObject.SetActive(true);
                dismantle.SetActive(true);
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                dismantleWalk = FarWalk(new Remove { id = r.id }, mid, s, out string clearWalk);
                dismantleText.text = "Take away"; Greyed(dismantleText, dismantleWalk != null);
                root.sizeDelta = new Vector2(330, 104);
                root.gameObject.SetActive(true);
                return;
            }
            else if (s.belts.Exists(x => x.id == SelectedId))
            {
                // A belt tile (26 Nov, rules 131, FTT-221): what step it stands on and what the next gives, Upgrade (U) for the
                // whole run it belongs to (FTT-290), Take down. The words come from the belt row's ladder, the prices and reasons from the game.
                var bt = s.belts.Find(x => x.id == SelectedId);
                var row = catalog.PlainBelt;
                var cur = BeltCardPlan.Current(row?.steps, bt.tier);
                var next = BeltCardPlan.Next(row?.steps, bt.tier);
                title.text = BeltCardPlan.Title(row != null ? row.label : "Belt", cur);
                info.text = BeltCardPlan.Life(cur) + ". " + BeltCardPlan.SpeedLine(catalog.beltTop, bt.tier, cur);   // FTT-488: the rules' top figures when known
                hint.text = BeltCardPlan.Burn(cur) + BeltCardPlan.NextTail(catalog.beltTop, bt.tier);
                rulesBox.SetActive(false);
                dismantle.SetActive(true);
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                var beltMid = (bt.from + bt.to) / 2f;
                dismantleWalk = FarWalk(new Remove { id = bt.id }, beltMid, s, out string beltWalk);
                dismantleText.text = "Take down"; Greyed(dismantleText, dismantleWalk != null);
                float stepH = 0f;
                // What the one card reads: the price, the reason and the label of each step button (none when there is no next step).
                shownUpPrice = null; shownUpReason = null; shownUpLabel = null; shownUpOk = false;
                shownRestorePrice = null; shownRestoreReason = null; shownRestoreLabel = "Restore"; shownRestoreOk = false;
                if (next != null && !bt.bridge)
                {
                    // FTT-290 (his words: all or nothing): the one Upgrade steps the whole selected run, at the total price the game says; short of
                    // any of it, nothing steps and the button says what is missing. The one-tile button and Whole run are gone.
                    var run = new UpgradeBeltRun { id = bt.id };
                    string label = BeltCardPlan.StepButtons(next)[0];
                    var runBtn = StepButton(run, label, beltMid, s);
                    var runAnswer = Check?.Invoke(run);
                    bool runSure = runAnswer != null && runAnswer.Value.reason != "unchecked";
                    shownUpPrice = runSure && runAnswer.Value.cost != null && runAnswer.Value.cost.Count > 0 ? runAnswer.Value.cost : null;
                    shownUpReason = runSure ? runAnswer.Value.reason : null; shownUpLabel = label; shownUpOk = runBtn.can;
                    upgradeText.text = runBtn.text; upgradeWalk = runBtn.walk; Greyed(upgradeText, runBtn.walk != null);
                    upgrade.interactable = runBtn.can; upgrade.gameObject.SetActive(true);
                    stepH = BeltCardPlan.StepRowH;
                }
                // FTT-251 (his shot): this branch returns before the end of Refresh, which is where the hint is placed, so "Burns" stayed
                // wherever the last selection left it and printed over the title. It sits on its own row above the buttons, under the info.
                hint.rectTransform.sizeDelta = new Vector2(-24, BeltCardPlan.HintH);
                hint.rectTransform.anchoredPosition = new Vector2(12, BeltCardPlan.HintY(stepH > 0f));
                root.sizeDelta = new Vector2(330, BeltCardPlan.Height(stepH > 0f));
                root.gameObject.SetActive(true);
                return;
            }
            else if (s.walls.Exists(x => x.id == SelectedId))
            {
                // A wall piece: its health and how to mend it by hand.
                var w = s.walls.Find(x => x.id == SelectedId);
                var row = catalog.Row(w.kind);
                title.text = row != null ? row.label : w.kind;
                info.text = "Health " + Mathf.CeilToInt(w.hp) + " of " + Mathf.CeilToInt(w.maxHp);
                hint.text = WallRepairLine(w, catalog);
                rulesBox.SetActive(false);
                dismantle.SetActive(true);
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                var wallMid = (w.from + w.to) / 2f;
                dismantleWalk = FarWalk(new Remove { id = w.id }, wallMid, s, out string wallWalk);
                dismantleText.text = "Take down"; Greyed(dismantleText, dismantleWalk != null);
                // R is Restore (18 Nov): a hurt wall's Repair button mends it whole from the pile.
                if (w.hp < w.maxHp)
                {
                    restoreCmd = new RepairWall { id = w.id }; restoreAt = wallMid;
                    var fix = Check?.Invoke(restoreCmd);
                    bool canFix = fix == null || fix.Value.ok;
                    rebuildText.text = canFix ? "Repair" : "Repair: " + catalog.ReasonText(fix.Value.reason).ToLower();
                    Greyed(rebuildText, false);
                    rebuild.interactable = canFix;
                    rebuild.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(180, 28));
                    rebuild.gameObject.SetActive(true);
                }

                // A wall or gate piece steps up its own chain (sim rules 40: palisade, plank, stone, reinforced; gates the same) at the
                // game's price, with its reason when it says no; nothing at the top.
                float gateH = 0f;
                var gateUp = new UpgradeBuilding { id = w.id };
                var answer = Check?.Invoke(gateUp);
                if (!(answer != null && answer.Value.reason == "top_level"))
                {
                    bool sure = answer != null && answer.Value.reason != "unchecked";
                    bool canUp = !sure || answer.Value.ok;
                    var price = sure && answer.Value.cost != null && answer.Value.cost.Count > 0 ? answer.Value.cost : null;
                    string words = price != null ? CostText(price, s, out _) : "";
                    upgradeText.text = canUp ? LadderPlan.Word + (words.Length > 0 ? " (" + words + ")" : "") : LadderPlan.Word + ": " + catalog.ReasonText(answer.Value.reason).ToLower();
                    shownUpPrice = price; shownUpReason = sure ? answer.Value.reason : null; shownUpLabel = LadderPlan.Word; shownUpOk = canUp;
                    upgradeWalk = FarWalk(gateUp, wallMid, s, out string gateWalk);
                    if (upgradeWalk != null) { upgradeText.text = LadderPlan.Word; canUp = true; }
                    Greyed(upgradeText, upgradeWalk != null);
                    upgrade.interactable = canUp;
                    upgrade.gameObject.SetActive(true);
                    gateH = 34f;
                }
                root.sizeDelta = new Vector2(330, 104 + gateH);
                root.gameObject.SetActive(true);
                return;
            }
            else
            {
                var b = s.buildings.Find(x => x.id == SelectedId);
                if (b == null) { SelectedId = 0; root.gameObject.SetActive(false); return; }
                var row = catalog.Row(b.kind);
                var bt = ContentData.Traits(b.kind);   // what its content row says it is
                title.text = row != null ? row.label : b.kind;
                if (b.wrecked)
                {
                    // A ruin: rebuild it at the normal cost, or clear it and get the full cost back.
                    title.text = "Ruined " + title.text.ToLower();
                    info.text = "Destroyed. Rebuild it, or clear it away.";
                    var price = b.rebuildCost.Count > 0 ? b.rebuildCost : Half(row != null ? row.cost : null, true);
                    var back = b.clearRefund.Count > 0 ? b.clearRefund : Half(row != null ? row.cost : null, false);
                    string cost = CostText(price, s, out bool canPay);
                    bool afford = Affordable(price, s);
                    // The amounts as pictures and "have/need" above the buttons (11 Nov); the buttons keep the verb.
                    facts.Root.gameObject.SetActive(true);
                    facts.Begin(306f);
                    facts.Line("Rebuild");
                    facts.Bill(price, s.Pile);
                    if (back.Count > 0) { facts.Line("Clear"); foreach (var kv in back) facts.Item(kv.Key, "+" + kv.Value, UiKit.Good); }
                    float ruinH = facts.End();
                    facts.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(306, ruinH));
                    rebuildText.text = "Rebuild";
                    rebuildWalk = FarWalk(new Rebuild { id = b.id }, b.pos, s, out string ruinWalk);
                    if (!afford) rebuildWalk = null;
                    Greyed(rebuildText, rebuildWalk != null);
                    rebuild.interactable = afford;
                    rebuild.gameObject.SetActive(true);
                    // The one card shows this price as pictures with have and need above Rebuild (19 Nov).
                    shownRestorePrice = price != null && price.Count > 0 ? price : null; shownRestoreReason = null; shownRestoreOk = afford; shownRestoreLabel = "Rebuild";
                    string refund = WoodPay.Words(WoodPay.Of(back), null, catalog.ItemName);   // a refund comes back as itself: no blocks standing in
                    dismantleText.text = "Clear";
                    dismantleWalk = FarWalk(new Remove { id = b.id }, b.pos, s, out string clearWalk);
                    Greyed(dismantleText, dismantleWalk != null);
                    info.text = "Destroyed. Rebuild or clear: half the cost.";
                    hint.text = "";   // the red counts say it
                    rulesBox.SetActive(false);
                    dismantle.SetActive(true);
                    // Two full width buttons, one above the other, so the costs always fit.
                    dismantle.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(-24, 28));
                    rebuild.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(-24, 28));
                    root.sizeDelta = new Vector2(330, 130 + ruinH);
                    root.gameObject.SetActive(true);
                    return;
                }
                dismantle.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 10), new Vector2(100, 28));
                // The card's lines: what it needs and makes, eats or takes; and its picture.
                var pic = row != null ? UiIcons.Get(UiIcons.Group.Buildings, row.kind) : null;
                picture.enabled = pic != null; if (pic != null) picture.sprite = pic;
                facts.Root.gameObject.SetActive(true);
                facts.Begin(306f);
                facts.Describe(row, false);
                factsH = facts.End();
                if (factsH > 0) factsH += 6f;
                edit.SetActive(true);
                // A hurt building mends whole at once (sim RepairBuilding, 18 Nov evening: he could not repair buildings): R, at the
                // game's price in its own build items, greyed with what is missing.
                shownRestorePrice = null; shownRestoreReason = null; shownRestoreOk = false; shownRestoreLabel = "Repair";
                // 20 Nov, his review: Repair is always on the card, greyed at full life (nothing to mend, nothing to pay).
                if (b.maxHp > 0 && b.hp >= b.maxHp - 0.5f)
                {
                    rebuildText.text = "Repair"; Greyed(rebuildText, true);
                    rebuild.interactable = false;
                    rebuild.gameObject.SetActive(true);
                }
                else if (b.maxHp > 0)
                {
                    restoreCmd = new RepairBuilding { id = b.id }; restoreAt = b.pos;
                    var fixB = Check?.Invoke(restoreCmd);
                    bool sureB = fixB != null && fixB.Value.reason != "unchecked";
                    bool canB = !sureB || fixB.Value.ok;
                    rebuildWalk = FarWalk(restoreCmd, b.pos, s, out string fixWalk);
                    shownRestorePrice = sureB && fixB.Value.cost != null && fixB.Value.cost.Count > 0 ? fixB.Value.cost : null;
                    shownRestoreReason = sureB ? fixB.Value.reason : null;
                    shownRestoreOk = canB || rebuildWalk != null;
                    rebuildText.text = canB || rebuildWalk != null ? "Repair" : "Repair: " + catalog.ReasonText(fixB.Value.reason).ToLower();
                    Greyed(rebuildText, rebuildWalk != null);
                    rebuild.interactable = canB || rebuildWalk != null;
                    rebuild.gameObject.SetActive(true);
                }
                var sb = new StringBuilder();
                sb.Append("Health ").Append(Mathf.CeilToInt(b.hp)).Append(" of ").Append(Mathf.CeilToInt(b.maxHp));
                sb.Insert(0, TowerLevelPlan.Line(b.level, b.stone));
                if (b.showsAmmo)
                {
                    if (b.ammo.Count == 0 && (row == null || row.isTower)) sb.Append(",  nothing to fire");   // tower words, never on a maker (13 Nov kiln shot)
                    foreach (var a in b.ammo) sb.Append('\n').Append(catalog.ItemName(a.item)).Append(' ').Append(a.shots).Append(" of ").Append(a.maxShots).Append(" shots");
                }
                else if (b.hasHopper) sb.Append(",  ").Append(b.hopper.count).Append(" of ").Append(b.hopper.max).Append(' ').Append(b.hopper.item != null ? catalog.ItemName(b.hopper.item) : "inside");
                if (!b.showsAmmo && b.hasHopper && row != null && row.isTower && b.hopper.item != null)
                    sb.Append(" (").Append(b.hopper.count * (row.shotsPerItem.TryGetValue(b.hopper.item, out int per) ? per : 1)).Append(" shots)");
                if (!b.showsAmmo) foreach (var h in b.moreHoppers) sb.Append(" and ").Append(h.count).Append(" of ").Append(h.max).Append(' ').Append(h.item != null ? catalog.ItemName(h.item) : "inside");
                var fed = FedText(b);
                if (fed.Length > 0) sb.Append(",  ").Append(fed);
                if (bt.digsDeposits) sb.Append('\n').Append(NodePlan.MinesShare);   // 13 Nov, deposits and mines
                info.text = sb.ToString();
                showRules = row != null && row.hasTargetRule && !RulesOnCard;   // the building card carries them as pictures
                rule = b.targetRule;
                hint.text = row != null && row.hasRally ? "Right click the ground to move the rally flag." : row != null && !row.hasTargetRule ? AboutPlan.Summary(row.hint) : "";
                if (b.garrison) hint.text = "";   // FTT-311: a garrison has no rally flag and no Find; its rows come under the info
                else if (row != null && row.hasRally)
                {
                    int outNow = UnitsOut(s, b.id);
                    // The rally words ride on this line: the bottom row is full with Find, Edit and Take down.
                    // "5 of 8 units, 3 from here" (10 Nov); at the cap it says why it waits instead.
                    int cap = s.hearthfire.unitCap;
                    var paused = UnitCap.Paused(b.stall, s.unitCount, cap, s.hearthfire.nextUnitCap);
                    info.text += "\n" + UnitCap.Line(s.unitCount, cap, outNow) + (paused != null ? ". " + paused : ". Right click the ground moves the rally flag");
                    findAt = b.hasRally ? b.rally : b.pos;
                    find.SetActive(true);
                    hint.text = "";
                }
                dismantle.SetActive(true);
                // Greyed with the sim's reason while it refuses (for example under attack).
                var check = Check?.Invoke(new Remove { id = b.id });
                bool canTake = check == null || check.Value.ok;
                dismantleText.text = canTake ? "Take down" : catalog.ReasonText(check.Value.reason);
                dismantleWalk = FarWalk(new Remove { id = b.id }, b.pos, s, out string takeWalk);
                if (dismantleWalk != null) { canTake = true; dismantleText.text = "Take down"; }
                Greyed(dismantleText, dismantleWalk != null);
                dismantle.GetComponent<Button>().interactable = canTake;
                // Already coming down (12 Nov): the button says so and takes no second click.
                float downAt = b.takeDownProgress;
                bool goingDown = downAt > 0f;
                foreach (var site in s.sites) if (site.id == b.id && site.down) { goingDown = true; downAt = Mathf.Max(downAt, site.progress); }
                if (goingDown)
                {
                    dismantleText.text = ReasonWords.ComingDown(downAt);
                    dismantle.GetComponent<Button>().interactable = false;
                    dismantleWalk = null;
                    edit.SetActive(false);   // Keep it takes Edit's place while it comes down
                    keep.SetActive(true);
                }
                // The one Upgrade button (20 Nov): the next step of the ladder, whatever it is (stone, iron, a tier), one order
                // (UpgradeBuilding), named after the step, with the game's price for it and its reason when it says no.
                shownUpPrice = null; shownUpReason = null; shownUpLabel = null; shownUpOk = false;
                int lvl = TowerLevelPlan.Level(b.level, b.stone);
                var nextStep = row?.NextStep(lvl, b.tier);   // from the ladder on its bar row (the catalog's steps); null at the top
                // The game's price for the step when it answers, else the step's own price from the catalog.
                var upNext = nextStep != null ? Check?.Invoke(new UpgradeBuilding { id = b.id }) : null;
                var upPrice = upNext != null && upNext.Value.cost != null && upNext.Value.cost.Count > 0 ? upNext.Value.cost : nextStep?.price;
                if (nextStep != null && !(upNext != null && upNext.Value.reason == "top_level") && upPrice != null && upPrice.Count > 0)
                {
                    var up = upNext;
                    string upLabel = LadderPlan.Label(nextStep);
                    bool canUp = up == null || up.Value.ok;
                    upgradeText.text = canUp ? upLabel + " (" + CostText(upPrice, s, out _) + ")" : upLabel + ": " + catalog.ReasonText(up.Value.reason).ToLower();
                    upgradeWalk = FarWalk(new UpgradeBuilding { id = b.id }, b.pos, s, out string upWalk);
                    if (upgradeWalk != null) { canUp = true; upgradeText.text = upLabel + " (" + CostText(upPrice, s, out _) + ")"; }
                    Greyed(upgradeText, upgradeWalk != null);
                    upgrade.interactable = canUp;
                    upgrade.gameObject.SetActive(true);
                    upgradeH = 34f;   // the button sits above the bottom row
                    shownUpPrice = upPrice; shownUpReason = up != null ? up.Value.reason : null; shownUpLabel = upLabel; shownUpOk = canUp;
                }
                // The belt blocks (17 Nov): a gate opens and closes from its card unless a watcher touches it; a watcher says on or off;
                // a filter names the item it turns aside (its picker is the Gives row below).
                if (bt.gate)
                {
                    bool watched = false;
                    foreach (var o in s.buildings)
                        if (ContentData.Traits(o.kind).watcher && !o.wrecked && Mathf.Abs(o.pos.x - b.pos.x) + Mathf.Abs(o.pos.y - b.pos.y) <= PlacementTool.Tile * 1.05f) watched = true;
                    info.text += "\n" + BeltBlockPlan.GateLine(b.gateOpen, watched, b.outLinked);
                    if (!watched)
                    {
                        leverAt = b.pos;
                        leverCmd = new FlipGate { id = b.id };
                        leverText.text = BeltBlockPlan.GateButton(b.gateOpen);
                        leverButton.interactable = true;
                        leverButton.gameObject.SetActive(true);
                        upgradeH = 34f;
                    }
                }
                else if (bt.watcher) info.text += "\n" + BeltBlockPlan.WatcherLine(b.signalOn, b.watchesBelt);
                else if (bt.filter) info.text += "\n" + BeltBlockPlan.FilterLine(b.filterItem != null ? catalog.ItemName(b.filterItem) : null);
                // One line on why: the idle reason when it does nothing (11 Nov night), else the light's words.
                var why = StuckWords?.Invoke(b) ?? LightWords.IdleLine(b.idle, b.holdFire) ?? LightWords.Text(b.light, b.lightReason, b.kind);
                if (why != null) info.text += "\n" + why;
                // The lines sit under the info, however many lines it has; the long description
                // stays on the bar's card, so the bottom line is free for the rally hint only.
                float infoH = Mathf.Max(20f, info.preferredHeight + 2f);
                info.rectTransform.sizeDelta = new Vector2(-70, infoH);
                if (factsH > 0)
                {
                    facts.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -34 - infoH), new Vector2(306, factsH - 6f));
                    factsH += infoH - 20f;
                    if (row == null || !row.hasRally) hint.text = "";
                }
                if (b.garrison)
                {
                    garrisonH = garrisonRows.Show(b, catalog, s.hearthfire.level, -(factsH > 0 ? 54f + factsH : 36f + infoH));
                    hint.text = "";
                }
                if (bt.PicksItem)
                {
                    // The Gives row under the info and any card lines; the card already said what it is. The filter's row picks the item it turns aside.
                    hint.text = "";
                    string pickItem = bt.GivesPick ? b.pickedItem : b.filterItem;
                    gives.text = bt.GivesPick ? "Gives" : "Aside";
                    bool picked = pickItem != null;
                    pickIcon.enabled = picked;
                    if (picked) UiIcons.Apply(pickIcon, UiIcons.Group.Items, pickItem, catalog.ItemColor(pickItem));
                    pickText.text = picked ? catalog.ItemName(pickItem) : "Nothing picked";
                    pickText.rectTransform.anchoredPosition = new Vector2(picked ? 80 : 56, -6);
                    pickRow.anchoredPosition = new Vector2(0, -(factsH > 0 ? 54f + factsH : 36f + infoH));
                    pickH = 34f + (factsH > 0 ? 0f : infoH - 20f);
                    pickPos = b.pos;
                    pickRow.gameObject.SetActive(true);
                }
            }
            // The panel grows with its text (12 Nov rule: no button on a line, no line on a line). A wrapped info
            // pushes the rules down; a wrapped hint makes the bottom taller instead of climbing over the rules.
            if (factsH <= 0f)
            {
                float ih = Mathf.Max(20f, info.preferredHeight + 2f);
                info.rectTransform.sizeDelta = new Vector2(-70, ih);
                factsH = ih - 20f;
            }
            // The card's words get their own full rows above the buttons (17 Nov, the sawmill's "Two wood in, one" ran under
            // Upgrade, Edit and Take down): above the bottom row, and above Upgrade when it shows.
            hint.rectTransform.sizeDelta = new Vector2(-24, 30f);
            float hintH = hint.text.Length > 0 ? hint.preferredHeight + 2f : 0f;
            hint.rectTransform.sizeDelta = new Vector2(-24, Mathf.Max(16f, hintH));
            hint.rectTransform.anchoredPosition = new Vector2(12, 44f + upgradeH);
            float bottomH = (showRules ? 40f : 46f) + (hintH > 0f ? hintH + 4f : 0f);
            rulesBox.SetActive(showRules);
            ((RectTransform)rulesBox.transform).anchoredPosition = new Vector2(0, -58 - factsH);
            for (int i = 0; i < 3; i++)
            {
                bool on = Rules[i].rule == rule;
                ruleFrames[i].color = on ? new Color(1f, 0.85f, 0.35f, 1f) : UiKit.TextDim;
                ruleFrames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.Panel;
                rulePics[i].color = on ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
                if (on) ruleLine.text = Rules[i].line;
            }
            root.sizeDelta = new Vector2(330, 58f + (showRules ? 70f : 0f) + bottomH + factsH + upgradeH + pickH + garrisonH);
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
            // The card's ink with its thin parchment line (19 Nov: the old brown plate went), no heavy frame: it follows the pointer.
            var back = UiKit.Image("CursorLabel", canvas.transform, new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 0.96f));
            back.gameObject.AddComponent<Outline>().effectColor = UiLook.Line;
            root = back.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0, 0), Vector2.zero, new Vector2(10, 26));
            text = UiLook.Label("text", back.transform, "", 15, UiKit.Text, TextAnchor.MiddleLeft);
            text.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(-16, 0));
            root.gameObject.SetActive(false);
        }

        public void Show(string s, Color color, Vector2 mouse) => Show(s, color, mouse, null, null);

        // With a bill: the price under the words as pictures and "have/need" in colour (11 Nov).
        ItemLines bill;
        // above: centred over the point (the ghost's top on screen), its foot just above it, instead of beside the pointer.
        public void Show(string s, Color color, Vector2 mouse, IDictionary<string, int> cost, System.Func<string, int> pile, bool above = false)
        {
            bool withBill = cost != null && cost.Count > 0 && pile != null && catalogForBill != null;
            if (string.IsNullOrEmpty(s) && !withBill) { root.gameObject.SetActive(false); return; }
            text.text = s ?? ""; text.color = color;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            float textH = string.IsNullOrEmpty(s) ? 0f : (s.Contains("\n") ? 44 : 26);
            float w = text.preferredWidth + 18, h = textH;
            // A long line wraps (14 Nov, shots 08o: "Stops here: 3 of 9 tiles. The mine is..." ran off the screen).
            if (w > MaxWide)
            {
                w = MaxWide;
                var gen = text.GetGenerationSettings(new Vector2(MaxWide - 18f, 0f));
                gen.horizontalOverflow = HorizontalWrapMode.Wrap;
                textH = Mathf.Max(textH, text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, gen) / (text.pixelsPerUnit > 0 ? text.pixelsPerUnit : 1f) + 8f);
                h = textH;
            }
            if (withBill)
            {
                bill ??= new ItemLines(root, catalogForBill);
                bill.Root.gameObject.SetActive(true);
                bill.Begin(240f);
                bill.Line("Costs");
                bill.Bill(cost, pile);
                float bh = bill.End();
                bill.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -textH - 2), new Vector2(240f, bh));
                h = textH + bh + 6f;
                w = Mathf.Max(w, 256f);
            }
            else if (bill != null) bill.Root.gameObject.SetActive(false);
            text.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(8, 0), new Vector2(-16, textH));
            root.sizeDelta = new Vector2(w, Mathf.Max(h, 26f));
            // Kept on the screen: to the left of the cursor when the right side has no room, never below the bottom.
            float screenW = Screen.width / k, x = mouse.x / k + 18, y = mouse.y / k - 34 - (h - 26f);
            if (above) { x = Mathf.Clamp(mouse.x / k - w / 2f, 6f, screenW - 6f - w); y = mouse.y / k + 8f; }
            else if (x + w > screenW - 6f) x = Mathf.Max(6f, mouse.x / k - 18 - w);
            if (y < 6f) y = 6f;
            root.anchoredPosition = new Vector2(x, y);
            root.gameObject.SetActive(true);
        }

        public const float MaxWide = 520f;   // wider words wrap
        public float Right => root.anchoredPosition.x + root.sizeDelta.x;   // shots: the box's right edge, canvas units
        public (float midX, float top) TopMiddle => (root.anchoredPosition.x + root.sizeDelta.x / 2f, root.anchoredPosition.y + root.sizeDelta.y);   // FTT-529: the rotate badge sits on it

        // The catalog the bill needs for its pictures; set once by the UI.
        public UiCatalog catalogForBill;
    }

    // The banner under the top strip: dusk (20 seconds of warning, tonight's wave as icons), the
    // start of night and dawn. Plus the end screens.
    public class Banners
    {
        readonly UiCatalog catalog;
        readonly RectTransform banner;
        readonly Text big, small;
        readonly Image[] icons = new Image[6], rings = new Image[6];
        readonly Text[] counts = new Text[6], tags = new Text[6];
        string bossName, bossFrom;
        string tonightLine;     // "Tonight: 4 runners from the west and 4 from the east"
        bool unseenRift;        // an open rift whose wave nobody can see yet
        readonly Text notes;
        readonly RectTransform endRoot;
        readonly Text endTitle, endLine, endStats;
        UiPhase lastPhase = (UiPhase)(-1);
        float shownAt = -10f;
        readonly Dictionary<string, int> waveTotal = new Dictionary<string, int>();
        readonly List<string> waveOrder = new List<string>();
        public System.Action OnPlayAgain;
        // True while the end of night panel covers a defeat: the game over screen stays away (16 Nov).
        public bool HideEnd;
        // True while the end of night panel shows: no phase banner over it.
        public bool HideAll;
        // Sim point to screen pixels for the dusk arrows (null behind the camera); unset: compass arrows.
        public System.Func<Vector2, Vector2?> ToScreen;
        readonly Image[] wakeArrows = new Image[2];
        // The banner is on screen (the necromancer bar steps under it).
        public bool Showing => banner.gameObject.activeSelf;
        // The phase news for the wave panel's one line (dusk's countdown and waking rift, dawn, nightfall), null when none.
        public string PhaseLine { get; private set; }
        // Seconds since the banner came up (it stays all through dusk; only its arrival holds a mission).
        public float ShownFor => Time.unscaledTime - shownAt;
        // For the screenshot log: the words of the last dusk banner's waking line, null when none.
        public string WakesWords { get; private set; }
        // The end screen's second button: leave the game (Quit), or the start menu on the web (Main menu).
        public System.Action OnQuit;
        public string QuitWords = "Quit";
        Text quitText;
        // Under a taller top strip (the phone's two rows).
        public void BelowStrip(float stripHeight) => banner.anchoredPosition = new Vector2(0, -stripHeight - 12f);
        // Every frame: under whatever the strip covers now, its resource band and lines included (12 Nov:
        // the Dusk banner hid the resource row once it took its own line). Never higher than its old spot.
        public void Under(float cover)
        {
            float y = -Mathf.Max(56f, cover + 8f);
            if (Mathf.Abs(banner.anchoredPosition.y - y) > 0.5f) banner.anchoredPosition = new Vector2(0, y);
        }
        Text againText;
        Button againButton;
        bool restarting;

        // While a restart is under way the button says so and cannot be pressed twice.
        public void SetRestarting(bool on)
        {
            restarting = on;
            againButton.interactable = !on;
            againText.text = on ? "Restarting..." : "Restart";
        }

        // How far down from the top the banner reaches while it shows, 0 when hidden (the toast goes under it).
        public float Bottom => banner.gameObject.activeInHierarchy ? -banner.anchoredPosition.y + banner.sizeDelta.y : 0f;

        // Its box in screen pixels while it shows, null otherwise: building tags under it are hidden (14 Nov shots 20s:
        // "Endless: about 40 a minute" peeked out under the Dusk box).
        static readonly Vector3[] screenCorners = new Vector3[4];
        public Rect? ScreenRect
        {
            get
            {
                if (!banner.gameObject.activeInHierarchy) return null;
                banner.GetWorldCorners(screenCorners);
                return new Rect(screenCorners[0].x, screenCorners[0].y, screenCorners[2].x - screenCorners[0].x, screenCorners[2].y - screenCorners[0].y);
            }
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
            small.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(0, 38));
            for (int i = 0; i < icons.Length; i++)
            {
                UiKit.MakeWaveIcon(b.transform, out icons[i], out rings[i], out counts[i], out tags[i]);
                icons[i].rectTransform.anchorMin = icons[i].rectTransform.anchorMax = new Vector2(0.5f, 0);
                rings[i].rectTransform.anchorMin = rings[i].rectTransform.anchorMax = new Vector2(0.5f, 0);
                counts[i].rectTransform.anchorMin = counts[i].rectTransform.anchorMax = new Vector2(0.5f, 0);
                tags[i].rectTransform.anchorMin = tags[i].rectTransform.anchorMax = new Vector2(0.5f, 0);
            }
            // Under the banner at dusk: an arrow toward each rift that wakes tonight (10 Nov).
            var arrowSprite = ArrowSprite();
            for (int i = 0; i < wakeArrows.Length; i++)
            {
                var a = UiKit.Image("wake arrow " + i, b.transform, UiKit.Flame, arrowSprite);
                a.raycastTarget = false;
                var o = a.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(1.5f, -1.5f);
                a.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(40, 40));
                a.enabled = false;
                wakeArrows[i] = a;
            }
            notes = UiKit.Label("notes", b.transform, "", 13, new Color(1f, 0.75f, 0.6f), TextAnchor.LowerCenter);
            notes.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(0, 40));
            banner.gameObject.SetActive(false);

            var dim = UiKit.Image("EndScreen", canvas, new Color(0, 0, 0, 0.72f));
            dim.raycastTarget = true;
            endRoot = dim.rectTransform.Fill();
            var panel = UiLook.Card("panel", dim.transform);   // the card look (19 Nov)
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 414));
            endTitle = UiKit.Label("title", panel.transform, "", 40, UiKit.Gold, TextAnchor.UpperCenter, true);
            endTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(0, 46));
            endLine = UiKit.Label("line", panel.transform, "", 17, UiKit.Text, TextAnchor.UpperCenter);
            endLine.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(0, 24));
            endStats = UiKit.Label("stats", panel.transform, "", 17, UiKit.Text, TextAnchor.UpperLeft);
            endStats.lineSpacing = 1.25f;
            endStats.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(260, 214));
            var again = UiKit.Button("again", panel.transform, "Restart", 18, () => { if (!restarting) OnPlayAgain?.Invoke(); });
            againButton = again;
            againText = again.GetComponentInChildren<Text>();
            again.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-100, 22), new Vector2(180, 40));
            var quit = UiKit.Button("quit", panel.transform, "Quit", 18, () => { if (!restarting) OnQuit?.Invoke(); });
            quitText = quit.GetComponentInChildren<Text>();
            quit.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(100, 22), new Vector2(180, 40));
            UiLook.Fonts(panel.transform);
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
            if (s.result != UiRunResult.Playing || HideAll) show = false;
            // 18 Nov evening (Yassine: two big things told the same wave): the old banner never shows; its news goes into the wave
            // panel as one short line (PhaseLine). Its words are still worked out here.
            banner.gameObject.SetActive(false);
            PhaseLine = null;
            if (!show) WakesWords = null;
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
                    if (s.endlessPerMinute > 0) n = 0;   // endless: a rate, not a list
                    small.text = "Night falls in " + UiKit.Clock(c.secondsLeftInPhase) + ". You can still build at night." + (unseenRift && catalog.maxRing >= 1 && s.endlessPerMinute <= 0 ? " No outpost sees a rift." : "");
                    if (s.endlessPerMinute > 0) tonightLine = "Endless: about " + Mathf.RoundToInt(s.endlessPerMinute) + " a minute";
                    if (tonightLine != null) small.text += "\n" + tonightLine;
                    if (bossName != null)
                    {
                        big.text = "Dusk. " + char.ToUpper(bossName[0]) + bossName.Substring(1) + " comes from the " + bossFrom;
                        big.color = new Color(1f, 0.4f, 0.3f);
                    }
                    // Only the side that wakes attacks tonight: it takes the big line, or leads the
                    // small one on a boss night, with an arrow toward each waking rift.
                    WakesWords = Wakes(s);
                    if (WakesWords != null && bossName == null) big.text = WakesWords;
                    else if (WakesWords != null) small.text = WakesWords + ".\n" + small.text;
                    PhaseLine = "Dusk: night falls in " + UiKit.Clock(c.secondsLeftInPhase) + (WakesWords != null ? ". " + WakesWords : "") + (bossName != null ? ". " + char.ToUpper(bossName[0]) + bossName.Substring(1) + " comes from the " + bossFrom : "");
                }
                else if (c.phase == UiPhase.Night)
                {
                    HideArrows();
                    big.text = SeasonWords.NightName(c.day);
                    big.color = new Color(0.6f, 0.72f, 1f);
                    small.text = "Hold the main base.";
                    PhaseLine = "Night falls: hold the main base";
                }
                else
                {
                    HideArrows();
                    big.text = "Dawn, day " + c.day;
                    big.color = new Color(1f, 0.85f, 0.4f);
                    small.text = "Build while the sun is up.";
                    PhaseLine = "Dawn, day " + c.day + ": build while the sun is up";
                }
                // Lay the row out once to know its width, then again centred.
                float rowW = 0f;
                for (int pass = 0; pass < 2; pass++)
                {
                    float x = pass == 0 ? 0f : -rowW / 2f;
                    for (int i = 0; i < icons.Length; i++)
                    {
                        bool on = i < n;
                        icons[i].enabled = on; counts[i].enabled = on;
                        if (!on) { rings[i].enabled = false; tags[i].enabled = false; continue; }
                        var k = waveOrder[i];
                        x += UiKit.WaveIcon(icons[i], rings[i], counts[i], tags[i], catalog.EnemyColor(k), waveTotal[k], catalog.IsBoss(k), x, 8f, k);
                    }
                    if (pass == 0) rowW = x;
                }
                bool boss = n > 0 && catalog.IsBoss(waveOrder[0]);
                // One line per enemy that needs a warning, under the icons.
                var notesText = new System.Text.StringBuilder();
                if (c.phase == UiPhase.Dusk)
                    for (int i = 0; i < n; i++)
                        if (catalog.enemyNotes.TryGetValue(waveOrder[i], out var note))
                        {
                            if (notesText.Length > 0) notesText.Append("\n");
                            var nm = catalog.EnemyName(waveOrder[i]);
                            notesText.Append(char.ToUpper(nm[0]) + nm.Substring(1)).Append(": ").Append(note);
                        }
                notes.text = notesText.ToString();
                int noteLines = notesText.Length == 0 ? 0 : notesText.ToString().Split('\n').Length;
                notes.rectTransform.anchoredPosition = new Vector2(0, 6);
                float iconsUp = noteLines * 17f;
                for (int i = 0; i < n; i++)
                {
                    icons[i].rectTransform.anchoredPosition += new Vector2(0, iconsUp);
                    rings[i].rectTransform.anchoredPosition += new Vector2(0, iconsUp);
                    counts[i].rectTransform.anchoredPosition += new Vector2(0, iconsUp);
                    tags[i].rectTransform.anchoredPosition += new Vector2(0, iconsUp);
                }
                float extraLine = c.phase == UiPhase.Dusk && tonightLine != null ? 18f : 0f;
                if (c.phase == UiPhase.Dusk && WakesWords != null && bossName != null) extraLine += 18f;
                float width = Mathf.Max(bossName != null ? 720 : 520, small.preferredWidth + 40f);
                banner.sizeDelta = new Vector2(width, (n > 0 ? (boss ? 116 : 100) : 72) + iconsUp + extraLine);
            }

            bool end = s.result != UiRunResult.Playing && !HideEnd;
            endRoot.gameObject.SetActive(end);
            if (!end) return;
            endRoot.SetAsLastSibling();
            quitText.text = QuitWords;
            int Stat(string k) => s.stats.TryGetValue(k, out var v) ? v : 0;
            if (s.result == UiRunResult.Lost)
            {
                endTitle.text = "The main base is destroyed";
                endTitle.color = UiKit.Bad;
                endLine.text = "The Hollow reached the main base on night " + c.day + ".";
            }
            else
            {
                endTitle.text = "You held the light";
                endTitle.color = UiKit.Gold;
                endLine.text = s.allRiftsClosed ? "Every rift is closed. The Hollow are gone." : "Dawn after the sixth night. The main base still stands.";
            }
            int nights = s.score != null ? s.score.nightsSurvived : s.stats.ContainsKey("nightsSurvived") ? Stat("nightsSurvived") : (s.result == UiRunResult.Won ? c.day : c.day - 1);
            // A run with no last night (the abbey without end, 16 Nov): the score is the nights held, said big.
            if (s.score != null && c.nightCount <= 0 && s.result == UiRunResult.Lost)
                endLine.text = "You held " + nights + (nights == 1 ? " night" : " nights") + ". The last one lasted " + NightResultPlan.Clock(s.score.secondsInLastNight) + ".";
            endStats.text = "Night reached:  " + c.day
                + "\nBuildings lost:  " + (s.stats.ContainsKey("buildingsLost") ? Stat("buildingsLost") : Stat("towersLost"))
                + "\nNights survived:  " + nights
                + "\nEnemies killed:  " + Stat("enemiesKilled")
                + "\nShots fired:  " + Stat("shotsFired")
                + "\nItems produced:  " + Stat("itemsProduced")
                + "\nRuins rebuilt:  " + Stat("wreckedRebuilt")
                + "\nCore level:  " + s.hearthfire.level
                + (s.playSeconds >= 0f ? "\nTime played:  " + NightResultPlan.PlayTime(s.playSeconds) : "");
        }

        void HideArrows() { foreach (var a in wakeArrows) a.enabled = false; }

        // The waking rifts' line, and an arrow under the banner toward each of them.
        string Wakes(UiState s)
        {
            HideArrows();
            var sides = new List<string>();
            int shown = 0;
            foreach (var id in s.wakingRifts)
            {
                var r = s.rifts.Find(x => x.id == id);
                if (r == null) continue;
                var d = r.pos - s.hearthfire.pos;
                var side = CompassPlan.SideWord(r.side) ?? RiftWords.Side(d.x, d.y);   // the side it attacks (sim RiftSide), as the wave panel says
                sides.Add(side);
                if (shown >= wakeArrows.Length) continue;
                // Toward the rift as the camera sees it; the compass when it cannot tell.
                float angle = side == "west" ? 180f : side == "north" ? 90f : side == "south" ? -90f : 0f;
                var core = ToScreen?.Invoke(s.hearthfire.pos);
                var to = ToScreen?.Invoke(r.pos);
                if (core != null && to != null && (to.Value - core.Value).sqrMagnitude > 1f)
                    angle = Mathf.Atan2(to.Value.y - core.Value.y, to.Value.x - core.Value.x) * Mathf.Rad2Deg;
                shown++;
                var a = wakeArrows[shown - 1];
                a.enabled = true;
                a.rectTransform.localEulerAngles = new Vector3(0, 0, angle);
            }
            // Two arrows sit side by side.
            for (int i = 0; i < shown; i++)
                wakeArrows[i].rectTransform.anchoredPosition = new Vector2(shown == 1 ? 0 : (i == 0 ? -28 : 28), -26);
            return RiftWords.Wakes(sides);
        }

        // A plain arrow pointing right, drawn in code: a shaft and a head.
        static Sprite ArrowSprite()
        {
            const int P = 32;
            var tex = new Texture2D(P, P, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[P * P];
            for (int y = 0; y < P; y++)
                for (int x = 0; x < P; x++)
                {
                    bool shaft = x >= 3 && x <= 18 && y >= 13 && y <= 18;
                    int half = 30 - x;   // the head narrows to the tip at x 30
                    bool head = x >= 16 && x <= 30 && System.Math.Abs(y - 15.5f) <= half * 0.9f;
                    px[y * P + x] = shaft || head ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, P, P), new Vector2(0.5f, 0.5f), 100f);
        }

        static string Singular(string plural)
        {
            if (plural.StartsWith("the ")) plural = plural.Substring(4);
            return plural.EndsWith("s") ? plural.Substring(0, plural.Length - 1) : plural;
        }

        // Adds up tonight's wave over every rift whose wave is known.
        int CollectWave(UiState s)
        {
            waveTotal.Clear(); waveOrder.Clear();
            bossName = null; bossFrom = null; tonightLine = null; unseenRift = false;
            var parts = new List<string>();
            foreach (var r in s.rifts)
            {
                if (!r.open) continue;
                // The sim fills nextWave only when the player may know it: an outpost sees the
                // rift, or the map shows every wave (ring 0). So a filled wave is a known wave.
                if (!r.visible || r.nextWave.Count == 0) { unseenRift = true; continue; }
                var d0 = r.pos - s.hearthfire.pos;
                string from = CompassPlan.SideWord(r.side) ?? (Mathf.Abs(d0.x) >= Mathf.Abs(d0.y) ? (d0.x < 0 ? "west" : "east") : (d0.y < 0 ? "south" : "north"));   // sim RiftSide first
                var what = new List<string>();
                foreach (var e in r.nextWave) what.Add(e.count + " " + (e.count == 1 ? Singular(catalog.EnemyName(e.enemyKind)) : catalog.EnemyName(e.enemyKind)));
                parts.Add(string.Join(", ", what) + " from the " + from);
                foreach (var e in r.nextWave)
                {
                    if (!waveTotal.ContainsKey(e.enemyKind)) { waveTotal[e.enemyKind] = 0; waveOrder.Add(e.enemyKind); }
                    waveTotal[e.enemyKind] += e.count;
                    if (catalog.IsBoss(e.enemyKind) && bossName == null)
                    {
                        bossName = catalog.EnemyName(e.enemyKind);
                        var d = r.pos - s.hearthfire.pos;
                        bossFrom = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x < 0 ? "west" : "east") : (d.y < 0 ? "south" : "north");
                    }
                }
            }
            if (parts.Count > 0) tonightLine = "Tonight: " + string.Join(" and ", parts);
            // The boss goes first in the row.
            var bossesFirst = waveOrder.FindAll(k => catalog.IsBoss(k));
            bossesFirst.AddRange(waveOrder.FindAll(k => !catalog.IsBoss(k)));
            waveOrder.Clear(); waveOrder.AddRange(bossesFirst);
            return Mathf.Min(waveOrder.Count, icons.Length);
        }
    }
}
