using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The one card (18 Nov, Yassine: "the card wasn't only for the sawmill but to become the general card"): whatever he clicks shows
    // on the same docked frame, its name on the title plate, a health and level line, then the sections that fit what it is (a maker
    // its Recipes, Input, Output and progress; a tower its Ammo, Numbers and Focus first), the full price of its next level as item
    // pictures with have and need, and the actions in one row at the bottom with their letters. The sections come from what content
    // and the sim say the thing has, never from its name. One body of sections per layout, built once and shown again (the leak rule).
    public class ThingCard
    {
        public const float W = 372f;
        const float HeadH = 112f, PriceTileS = 40f;
        readonly UiCatalog catalog;
        readonly RectTransform root, bodies, priceBox;
        readonly Text title, levelText, healthText, priceHead;
        readonly Image healthFill;
        readonly UiBuildingStats stats = new UiBuildingStats();
        readonly Dictionary<string, Body> built = new Dictionary<string, Body>();
        readonly List<(UiLook.Tile tile, Text words)> priceTiles = new List<(UiLook.Tile, Text)>();
        PriceRow repairRow;
        public const string EndBeside = "Draw the belt's end into me to feed me";   // sim 07c32a9d: an open end runs along it
        readonly Button upgrade, pause;
        readonly Text upgradeText, pauseText;
        readonly (string id, Button button, Text text)[] actions = new (string, Button, Text)[5];
        readonly Text note;
        string wideAction = "upgrade";   // the wide button above the bottom row: Reinforce, or the base's Level up
        readonly GameObject healthBack;
        Body shown;
        string shownKey;
        int shownId;
        bool shownPaused;
        System.Func<string, int> pile;
        readonly System.Text.StringBuilder priceWords = new System.Text.StringBuilder();
        public string PriceWords => priceWords.ToString();   // shots: the last price row, "wood 300 / 300, planks 100 / 150"
        UiState shownState;

        public System.Action<int, bool> OnPause;
        public System.Action<int, UiTargetRule> OnRule;
        public System.Action<int, string> OnFocus;
        // The selection card's actions (it stays hidden): their words and state, and a press through its button so the walk and
        // the checks stay in one place. Upgrade: the next level's price, the game's reason, the action's words and whether it can.
        public System.Func<string, (string text, bool active, bool interactable)> ActionState;
        public System.Action<string> Press;
        public System.Func<(Dictionary<string, int> price, string reason, string label, bool ok)> Upgrade;
        // A wall ruin's Restore: its price, the game's reason and whether it can (sim rules 40).
        public System.Func<(Dictionary<string, int> price, string reason, string label, bool ok)> Restore;
        public bool Open => root.gameObject.activeSelf;
        // The selection card's own words about the thing (a gate's state, a watcher's, a filter's, the hint): the info section.
        public System.Func<string> Info;
        // The unloader's and the filter's item picker (G).
        public System.Action<int, Vector2> OnPick;
        public int ShownId => shownId;
        public RectTransform Root => root;
        // Shots: the pictures of the Focus first section on show (a tower's or a unit's), to compare with the row's.
        public string FocusPictures
        {
            get
            {
                if (actorFocus != null && actorFocus.rect.gameObject.activeInHierarchy) return actorFocus.PictureKeys;
                if (shown != null) foreach (var sec in shown.sections) if (sec is FocusSection f && f.rect.gameObject.activeInHierarchy) return f.PictureKeys;
                return null;
            }
        }
        // Never over the top strip (19 Nov shots: the ballista with Against and Passive reached past it at 1600x900): a card taller
        // than the room shrinks as a whole, its foot staying docked. room: the height between its foot and the strip, canvas units.
        public void Fit(float room)
        {
            float h = root.sizeDelta.y + 8f;
            float k = room > 0f && h > room ? room / h : 1f;
            if (Mathf.Abs(root.localScale.x - k) > 0.001f) root.localScale = new Vector3(k, k, 1f);
        }
        // Make gate on a wall piece, Back to wall on a gate (19 Nov): asked of the game, sent through the UI's Send.
        public System.Func<UiCommand, UiResult?> Check;
        public System.Action<UiCommand, Vector2> Send;
        readonly Button gateButton;
        // A refiner's Turn (19 Nov: one fixed in side, one fixed out side): a quarter clockwise where it stands.
        readonly Button turnButton;
        Text turnText;
        UiCommand turnCmd; Vector2 turnAt; string turnTip = "";
        readonly Text gateText;
        UiCommand gateCmd;
        Vector2 gateAt;
        bool gateHover;
        string gateTip;
        // While the pointer is on Make gate: the pieces the game says would become the gate, for the ground (null otherwise).
        public List<UiWallPiece> GatePreview { get; private set; }
        public void HoverGate(bool on) => gateHover = on;   // shots: as if the pointer were on Make gate
        // The hero (19 Nov): a press of one of his buttons (bow, sword, call, letgo, recall), sent through HeroControls.
        public System.Action<string> OnHero;
        RectTransform heroBox;
        readonly (UiLook.Tile tile, Text words)[] carry = new (UiLook.Tile, Text)[2];
        readonly Dictionary<string, UiLook.Tile> heroTiles = new Dictionary<string, UiLook.Tile>();
        Text recallCount;
        // The bow tile's middle in screen pixels while the hero shows on the card (the tutorial's Tab arrow), else null.
        public Vector2? HeroWeaponOnScreen => heroBox != null && heroBox.gameObject.activeInHierarchy ? Spotlight.ScreenRect(heroTiles["bow"].rect).center : (Vector2?)null;
        // An enemy on the card (19 Nov): the hero goes for it, or the card closes.
        public System.Action<int> OnAttack;
        public System.Action OnClose;
        readonly Button attack, close;
        FocusSection actorFocus;   // a unit's Focus first, the same row as a tower's
        PassiveSection wallPassives;   // a wall's or gate's passives, under its words
        readonly RectTransform[] chipRows = new RectTransform[2];
        readonly Text[] chipHeads = new Text[2];
        readonly List<(UiLook.Tile tile, Text words)>[] chipTiles = { new List<(UiLook.Tile, Text)>(), new List<(UiLook.Tile, Text)>() };
        const int MaxChips = 6;

        // A section: built once into its body, refreshed every frame.
        abstract class Section
        {
            public float height;
            public abstract void Refresh(ThingCard card, UiBuilding b, BarRow row, bool known);
        }
        sealed class Body { public RectTransform rect; public float height; public readonly List<Section> sections = new List<Section>(); }

        public ThingCard(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            root = UiLook.Frame("ThingCard", parent);
            // Docked bottom left, in the selection card's place: the bottom stays put as the card grows.
            root.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(8, 8), new Vector2(W, 400));
            root.GetComponent<Image>().color = new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 1f);
            title = UiLook.TitlePlate(root, "", -16);
            // Health on the left, the level on the right.
            var back = UiLook.Round("health", root, UiLook.InkDeep);
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(22, -88), new Vector2(150, 10));
            healthBack = back.gameObject;
            healthFill = UiLook.Round("fill", back.transform, UiLook.Bar);
            healthFill.rectTransform.anchorMin = Vector2.zero; healthFill.rectTransform.anchorMax = Vector2.one;
            healthFill.rectTransform.offsetMin = healthFill.rectTransform.offsetMax = Vector2.zero;
            healthText = UiLook.Label("hp", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            healthText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(180, -88), new Vector2(80, 20));
            levelText = UiLook.Label("level", root, "", 13, UiLook.Muted, TextAnchor.MiddleRight);
            levelText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-22, -88), new Vector2(150, 20));
            // A wall or a ruin: one line of words where a building's sections go.
            note = UiLook.Label("note", root, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            note.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -HeadH), new Vector2(-44, 44));
            bodies = UiKit.Rect("bodies", root).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -HeadH), new Vector2(0, 10));
            // The next level's price: every item with have and need, always visible.
            priceBox = UiKit.Rect("price", root).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 90));
            priceHead = UiLook.Section(priceBox, "", 0, W - 40, 15);
            repairRow = new PriceRow(this, root);
            upgrade = UiKit.Button("card upgrade", root, "", 13, () => Press?.Invoke(wideAction));
            upgradeText = upgrade.GetComponentInChildren<Text>();
            CardKeys.Bind(upgrade, CardKeyPlan.Upgrade);
            pause = UiKit.Button("card pause", root, "Pause", 13, () => OnPause?.Invoke(shownId, !shownPaused));
            pauseText = pause.GetComponentInChildren<Text>();
            CardKeys.Bind(pause, CardKeyPlan.Pause);
            Action(0, "rebuild", CardKeyPlan.Restore);
            Action(1, "edit", CardKeyPlan.Edit);
            Action(2, "dismantle", CardKeyPlan.TakeDown);
            Action(3, "keep", CardKeyPlan.Keep);
            Action(4, "lever", CardKeyPlan.Gate);   // a belt gate's Open or Close
            gateButton = UiKit.Button("card gate", root, "Make gate", 13, () => { if (gateCmd != null) Send?.Invoke(gateCmd, gateAt); });
            gateText = gateButton.GetComponentInChildren<Text>();
            CardKeys.Bind(gateButton, CardKeyPlan.Gate);
            UiKit.AddTip(gateButton.gameObject, () => gateTip);
            var gt = gateButton.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var ge = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            ge.callback.AddListener(_ => gateHover = true);
            var gx = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            gx.callback.AddListener(_ => gateHover = false);
            gt.triggers.Add(ge); gt.triggers.Add(gx);
            gateButton.gameObject.SetActive(false);
            turnButton = UiKit.Button("card turn", root, "Turn", 13, () => { if (turnCmd != null) Send?.Invoke(turnCmd, turnAt); });
            turnText = turnButton.GetComponentInChildren<Text>();
            UiKit.AddTip(turnButton.gameObject, () => turnTip);
            turnButton.gameObject.SetActive(false);
            attack = UiKit.Button("card attack", root, "Hero attacks it", 13, () => { if (shownId != 0) OnAttack?.Invoke(shownId); });
            CardKeys.Bind(attack, CardKeyPlan.Attack);
            attack.gameObject.SetActive(false);
            close = UiKit.Button("card close", root, "Close", 13, () => OnClose?.Invoke());
            close.gameObject.SetActive(false);
            for (int r = 0; r < 2; r++)
            {
                chipRows[r] = UiKit.Rect("chips " + r, root).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, ChipRowH));
                chipHeads[r] = UiLook.Section(chipRows[r], "", 0, W - 40, 15);
                chipRows[r].gameObject.SetActive(false);
            }
            root.gameObject.SetActive(false);
        }

        void Action(int i, string id, string key)
        {
            var b = UiKit.Button("card " + id, root, id, 13, () => Press?.Invoke(id));
            CardKeys.Bind(b, key);
            actions[i] = (id, b, b.GetComponentInChildren<Text>());
            b.gameObject.SetActive(false);
        }

        public void Hide() { root.gameObject.SetActive(false); shownId = 0; foreach (var d in built.Values) foreach (var s in d.sections) if (s is MakerSection m) m.picked = -1; }

        // Whether the one card shows this building (more kinds move over one by one; the rest still use the old card).
        // Every standing building (a ruin keeps the old card's Rebuild).
        public static bool Takes(UiBuilding b, BarRow row, int baseId) => row != null && !b.wrecked && b.id != baseId;   // the base has its own ShowBase
        static bool Barracks(BarRow row) => row.recipes.Exists(r => r.unit != null);
        static bool Picks(UiBuilding b) => ContentData.Traits(b.kind).PicksItem;   // the unloader gives its pick, the filter turns it aside
        static string PickOf(UiBuilding b) => ContentData.Traits(b.kind).GivesPick ? b.pickedItem : b.filterItem;
        static bool Gatherer(UiBuilding b, BarRow row) => row.workRadius > 0f && row.recipes.Count == 0 && !Tower(b, row);
        static bool Maker(BarRow row) => row.recipes.Count > 0 && !row.isTower && row.recipes.TrueForAll(r => r.unit == null);
        static bool Tower(UiBuilding b, BarRow row) => row.isTower || b.showsAmmo;

        public void Show(UiBuilding b, BarRow row, IUiGame game)
        {
            bool known = game != null && game.TryBuildingStats(b.id, stats);
            var state = game != null ? game.State : null;
            shownState = state;
            pile = state != null ? state.Pile : (System.Func<string, int>)null;
            bool tower = Tower(b, row);
            ClearExtras();
            TurnAction(b, row);
            string ammoKey = tower && row.eats.Count == 0 ? string.Join(",", b.ammo.ConvertAll(a => a.item)) : "";
            string key = b.kind + "|" + tower + "|" + ammoKey;
            note.gameObject.SetActive(false);
            healthBack.SetActive(true);
            if (key != shownKey || b.id != shownId)
            {
                if (shown != null) shown.rect.gameObject.SetActive(false);
                if (!built.TryGetValue(key, out shown)) built[key] = shown = Build(b, row, tower);
                shown.rect.gameObject.SetActive(true);
                shownKey = key; shownId = b.id;
                title.text = (row.label ?? b.kind).ToUpperInvariant();
                foreach (var s in shown.sections) if (s is MakerSection m) m.Rebuild(row);
            }
            // Health and level.
            SetHealth(b.hp, b.maxHp);
            levelText.text = tower ? TowerLevelPlan.Line(b.level, b.stone).Trim().TrimEnd('.') : "";
            foreach (var s in shown.sections) s.Refresh(this, b, row, known);
            bool producer = (row.recipes.Count > 0 || row.workRadius > 0f) && !tower;
            Layout(producer, b.paused || b.stall == "paused", shown.height, false);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        // A wall or gate piece (18 Nov evening, sim rules 40 and 41): its health, its level of four, how to mend it, the next level's
        // step price as pictures with have and need, Reinforce, Repair (R) and Take down.
        public void ShowWall(UiWall w, BarRow row)
        {
            Plain(w.id, "wall " + w.id);
            note.rectTransform.sizeDelta = new Vector2(-44, 44);
            title.text = (row != null ? row.label : w.kind).ToUpperInvariant();
            healthBack.SetActive(true);
            SetHealth(w.hp, w.maxHp);
            levelText.text = w.maxLevel > 0 ? "Level " + w.level + " of " + w.maxLevel : "";
            note.text = SelectionPanel.WallRepairLine(w, catalog);
            GateAction(w, row);
            if (wallPassives == null) wallPassives = new PassiveSection(root);
            wallPassives.Set(ContentData.Passives(w.kind));
            wallPassives.rect.anchoredPosition = new Vector2(0, -(HeadH + 50f));
            Layout(false, false, 50f + wallPassives.height, false);
        }

        // A wall ruin: what it was, that it blocks nothing, Restore (R) with its price, Take away (X).
        public void ShowRuin(UiWallRuin r, BarRow row)
        {
            Plain(r.id, "ruin " + r.id);
            note.rectTransform.sizeDelta = new Vector2(-44, 44);
            title.text = ("Ruined " + (row != null ? row.label : r.kind).ToLowerInvariant()).ToUpperInvariant();
            healthBack.SetActive(false);
            healthText.text = "";
            levelText.text = "";
            note.text = "Blocks nothing now. Restore it or take it away.";
            Layout(false, false, 50f, true);
        }

        // The base (18 Nov, Yassine's list): its health, its level, room and light, the next level and its doors, the bill as pictures
        // with have and need, Level up (U).
        // pile: what the bill's "have" reads (19 Nov bug, "level up numbers of the main seem bugged": the base set no pile of its own, so
        // opened first it read 0 / 300 while the top right bar read 300 / 300).
        public void ShowBase(UiHearthfire hf, string words, System.Func<string, int> pile)
        {
            Plain(hf.id, "base");
            this.pile = pile;
            title.text = "HEARTHFIRE";
            healthBack.SetActive(true);
            SetHealth(hf.hp, hf.maxHp);
            levelText.text = "Level " + hf.level;
            note.text = words ?? "";
            note.rectTransform.sizeDelta = new Vector2(-44, 74);
            Layout(false, false, 80f, false, "grow");
        }

        // A ruined building (19 Nov, the last kind off the old card): what it was, Rebuild (R) with its price as pictures with have
        // and need, and Clear (X) for half the cost back.
        public int BodiesBuilt => built.Count;   // shots: bodies made, the leak rule
        public void ShowBuildingRuin(UiBuilding b, BarRow row)
        {
            Plain(b.id, "building ruin " + b.id);
            note.rectTransform.sizeDelta = new Vector2(-44, 44);
            title.text = ("Ruined " + (row != null ? row.label : b.kind).ToLowerInvariant()).ToUpperInvariant();
            healthBack.SetActive(false);
            healthText.text = "";
            levelText.text = "";
            note.text = "Destroyed. Rebuild it, or clear it away for half the cost back.";
            Layout(false, false, 50f, true);
        }

        // A laid trap row: its uses left, the way its stakes point (its gold arrow shows on the map while selected), Take down.
        public void ShowTrap(UiTrap t, BarRow row)
        {
            Plain(t.id, "trap " + t.id);
            title.text = (row != null ? row.label : t.kind).ToUpperInvariant();
            // Its uses left as the health bar, green to red as it wears.
            healthBack.SetActive(t.maxCharges > 0);
            if (t.maxCharges > 0) { SetHealth(t.charges, t.maxCharges); healthText.text = t.charges + " / " + t.maxCharges + " uses"; } else healthText.text = "";
            levelText.text = "";
            string way = t.facing >= 0 ? "The stakes point " + CompassPlan.SideWord(t.facing) + "." : "";
            note.text = ((row != null ? row.hint ?? "" : "") + (way.Length > 0 ? "\n" + way : "")).Trim();
            note.rectTransform.sizeDelta = new Vector2(-44, 60);
            Layout(false, false, 66f, false);
        }

        // A unit (19 Nov, the one card for everything): its health, its reach, why it waits and how to move it, Focus first
        // like a tower, and Dismiss (X) through the selection's button.
        public void ShowUnit(UiActor u, string name, string words)
        {
            Plain(u.id, "unit " + u.id);
            title.text = (name ?? u.kind ?? "").ToUpperInvariant();
            healthBack.SetActive(true);
            SetHealth(u.hp, u.maxHp);
            levelText.text = u.range > 0 ? "Reach " + Mathf.RoundToInt(u.range) + " m" : "";
            note.text = words ?? "";
            note.rectTransform.sizeDelta = new Vector2(-44, 44);
            if (actorFocus == null) actorFocus = new FocusSection(this, root);
            actorFocus.rect.gameObject.SetActive(true);
            actorFocus.rect.anchoredPosition = new Vector2(0, -(HeadH + 50f));
            actorFocus.Set(u.targetRule, u.focus);
            Layout(false, false, 50f + actorFocus.height, false);
        }

        // An enemy (19 Nov): its health, boss or flyer on the level line, its numbers and special in words, what it resists and
        // what hurts it most as damage pictures with their multiplier, then Hero attacks it (A) and Close.
        public void ShowEnemy(int id, string name, float hp, float maxHp, string tags, string lines,
            List<(string kind, string words)> resists, List<(string kind, string words)> weakTo, bool canAttack)
        {
            Plain(id, "enemy " + id);
            title.text = (name ?? "").ToUpperInvariant();
            healthBack.SetActive(true);
            SetHealth(hp, maxHp);
            levelText.text = tags ?? "";
            note.text = lines ?? "";
            float noteH = Mathf.Max(20f, Mathf.Ceil(note.preferredHeight) + 4f);
            note.rectTransform.sizeDelta = new Vector2(-44, noteH);
            float y = HeadH + noteH + 6f;
            y = ChipRow(0, "Resists", resists, UiKit.Bad, y);
            y = ChipRow(1, "Hurt most by", weakTo, UiKit.Good, y);
            HideButtons();
            attack.gameObject.SetActive(canAttack);
            close.gameObject.SetActive(true);
            float bw = (W - 36f - 8f) / 2f;
            if (canAttack) attack.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -y), new Vector2(bw, 30));
            close.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(canAttack ? 18 + bw + 8f : 18, -y), new Vector2(canAttack ? bw : W - 36f, 30));
            root.sizeDelta = new Vector2(W, y + 38f + 12f);
        }

        const float ChipRowH = 92f, ChipS = 36f;

        float ChipRow(int r, string head, List<(string kind, string words)> list, Color tint, float y)
        {
            bool on = list != null && list.Count > 0;
            chipRows[r].gameObject.SetActive(on);
            if (!on) return y;
            chipRows[r].anchoredPosition = new Vector2(0, -y);
            chipHeads[r].text = head;
            var tiles = chipTiles[r];
            int n = Mathf.Min(MaxChips, list.Count);
            while (tiles.Count < n) tiles.Add((UiLook.MakeTile(chipRows[r], ChipS), UiLook.Label("words", chipRows[r], "", 13, UiKit.Text, TextAnchor.UpperCenter)));
            float step = 56f, x0 = -(n - 1) * step / 2f;
            for (int i = 0; i < tiles.Count; i++)
            {
                bool v = i < n;
                tiles[i].tile.rect.gameObject.SetActive(v); tiles[i].words.gameObject.SetActive(v);
                if (!v) continue;
                var (kind, words) = list[i];
                tiles[i].tile.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -30), new Vector2(ChipS, ChipS));
                UiIcons.Apply(tiles[i].tile.pic, UiIcons.Group.Damage, kind, EnemyCardPanel.DamageColor(kind));
                tiles[i].words.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -70), new Vector2(step, 18));
                tiles[i].words.text = words;
                tiles[i].words.color = tint;
            }
            return y + ChipRowH;
        }

        // The hero, compact (19 Nov, Yassine: "a little too big. Have the name 'hero' way smaller, no need to see what's on his back or
        // at least not that size"): a small name, a thin health bar with his ring, one line of what he does or why he stopped, one thin
        // line of what he carries only while he carries something, then his orders as small tiles with their keys: bow and axe (the
        // one in hand lit, Tab swaps), Call (C), Let go (V), Recall (H, its countdown over it). About half the old card, and narrower.
        const float HeroW = 250f, OrderS = 34f;
        public void ShowHero(UiHero h, string status, Color statusColor, string col0, string col1, float ringRadius)
        {
            Plain(h.id != 0 ? h.id : -1, "hero");
            note.gameObject.SetActive(false);
            if (heroBox == null) BuildHero();
            Head(false);
            heroBox.gameObject.SetActive(true);
            float hp = h.maxHp > 0 ? Mathf.Clamp01(h.hp / h.maxHp) : 0f;
            heroHp.rectTransform.anchorMax = new Vector2(hp, 1);
            int band = CardPlan.HealthBand(h.hp, h.maxHp);
            heroHp.color = band == 0 ? UiLook.Bar : band == 1 ? UiKit.Flame : UiKit.Bad;
            heroHpText.text = CardPlan.HeroHealth(h.hp, h.maxHp);
            heroRing.text = "";   // the ring's words ride on the name's tip: the line was too tight beside the health (19 Nov shot)
            heroStatus.text = status ?? "";
            heroStatus.color = statusColor;
            // What he carries: one thin line of small pictures with counts, nothing at all when empty.
            bool carrying = false;
            float cx = 0f;
            for (int c = 0; c < 2; c++)
            {
                string item = h.ItemAt(c); int n = h.CountAt(c);
                bool on = item != null && n > 0;
                carry[c].tile.rect.gameObject.SetActive(on); carry[c].words.gameObject.SetActive(on);
                if (!on) continue;
                carrying = true;
                UiIcons.Apply(carry[c].tile.pic, UiIcons.Group.Items, item, catalog.ItemColor(item));
                carry[c].tile.rect.anchoredPosition = new Vector2(10 + cx, carry[c].tile.rect.anchoredPosition.y);
                carry[c].words.text = n + "/" + h.stackMax;
                carry[c].words.rectTransform.anchoredPosition = new Vector2(10 + cx + 22, carry[c].words.rectTransform.anchoredPosition.y);
                cx += 22 + carry[c].words.preferredWidth + 12;
                string tip = c == 0 ? col0 : col1;
                carryTips[c] = tip;
            }
            float y = carrying ? 74f : 54f;
            heroOrders.anchoredPosition = new Vector2(0, -y);
            heroTiles["bow"].ring.enabled = h.weapon == UiWeapon.Bow;
            heroTiles["sword"].ring.enabled = h.weapon == UiWeapon.Sword;
            heroTiles["bow"].pic.color = h.weapon == UiWeapon.Bow ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
            heroTiles["sword"].pic.color = h.weapon == UiWeapon.Sword ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
            recallCount.text = h.recallIn > 0f ? Mathf.CeilToInt(h.recallIn).ToString() : "";
            heroTiles["recall"].pic.color = h.recallIn > 0f ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            HideButtons();
            root.sizeDelta = new Vector2(HeroW, y + OrderS + 12f);
        }

        Text heroStatus, heroHpText, heroRing;
        public string HeroHealthWords => heroHpText != null && heroBox != null && heroBox.gameObject.activeInHierarchy ? heroHpText.text : null;   // shots
        Image heroHp;
        RectTransform heroOrders;
        readonly string[] carryTips = new string[2];

        // The big title plate, the health line and the level: off for the compact hero, on for everything else.
        GameObject titlePlate;
        void Head(bool on)
        {
            if (titlePlate == null) titlePlate = title.transform.parent.gameObject;
            if (titlePlate.activeSelf != on) titlePlate.SetActive(on);
            if (healthText.gameObject.activeSelf != on) healthText.gameObject.SetActive(on);
            if (levelText.gameObject.activeSelf != on) levelText.gameObject.SetActive(on);
            if (!on) healthBack.SetActive(false);
        }

        void BuildHero()
        {
            heroBox = UiKit.Rect("hero", root).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 160));
            var name = UiLook.Label("name", heroBox, "Hero", 13, UiKit.Gold, TextAnchor.MiddleLeft, true);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -8), new Vector2(60, 16));
            UiKit.AddTip(name.gameObject, () => catalog.heroAuraWords ?? HeroBoostPlan.HeroLine(catalog.heroBoostRadius, catalog.heroBoostPct));
            name.raycastTarget = true;
            var back = UiLook.Round("hp", heroBox, UiLook.InkDeep);
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(64, -16), new Vector2(90, 8));
            heroHp = UiLook.Round("fill", back.transform, UiLook.Bar);
            heroHp.rectTransform.anchorMin = Vector2.zero; heroHp.rectTransform.anchorMax = Vector2.one;
            heroHp.rectTransform.offsetMin = heroHp.rectTransform.offsetMax = Vector2.zero;
            heroHpText = UiLook.Label("hp", heroBox, "", 11, UiKit.Text, TextAnchor.MiddleLeft);
            heroHpText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(160, -16), new Vector2(50, 14));
            heroRing = UiLook.Label("ring", heroBox, "", 10, UiLook.Muted, TextAnchor.MiddleRight);
            heroRing.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-12, -16), new Vector2(70, 14));
            heroStatus = UiLook.Label("status", heroBox, "", 12, UiKit.Text, TextAnchor.MiddleLeft);
            heroStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            heroStatus.resizeTextForBestFit = true; heroStatus.resizeTextMinSize = 9; heroStatus.resizeTextMaxSize = 12;
            heroStatus.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(14, -28), new Vector2(-28, 22));
            for (int c = 0; c < 2; c++)
            {
                var t = UiLook.MakeTile(heroBox, 18f);
                t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -52), new Vector2(18, 18));
                t.fill.raycastTarget = true;
                int k = c;
                UiKit.AddTip(t.rect.gameObject, () => carryTips[k]);
                var w = UiLook.Label("column " + c, heroBox, "", 11, UiKit.Text, TextAnchor.MiddleLeft);
                w.horizontalOverflow = HorizontalWrapMode.Overflow;
                w.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -52), new Vector2(60, 18));
                carry[c] = (t, w);
            }
            heroOrders = UiKit.Rect("orders", heroBox).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -54), new Vector2(0, OrderS));
            (string id, UiIcons.Group g, string pic, string key, string tip)[] orders =
            {
                ("bow", UiIcons.Group.Tech, "hunters_bow", CardKeyPlan.Weapon, "Bow: shoots by itself from afar. Tab swaps"),
                ("sword", UiIcons.Group.Units, "hero_sword", CardKeyPlan.Weapon, "Axe: hits hard up close. Tab swaps"),
                ("call", UiIcons.Group.Controls, "call", CardKeyPlan.Call, "Call units: the units near the hero follow him (C)"),
                ("letgo", UiIcons.Group.Controls, "letgo", CardKeyPlan.LetGo, "Let go: the units that follow him stay where they are (V)"),
                ("recall", UiIcons.Group.Controls, "recall", CardKeyPlan.Recall, "Recall: the hero walks home to the fire (Shift+H)"),
            };
            float step = OrderS + 10f, x0 = -(orders.Length - 1) * step / 2f;
            for (int i = 0; i < orders.Length; i++)
            {
                var o = orders[i];
                var t = UiLook.MakeTile(heroOrders, OrderS);
                t.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, 0), new Vector2(OrderS, OrderS));
                UiIcons.Apply(t.pic, o.g, o.pic, UiKit.Gold);
                t.ring.enabled = false;
                var btn = t.rect.gameObject.AddComponent<Button>();
                btn.targetGraphic = t.fill;
                t.fill.raycastTarget = true;
                string id = o.id;
                btn.onClick.AddListener(() => OnHero?.Invoke(id));
                CardKeys.Keycap(t.rect, o.key);
                string tip = o.tip + ". Right click the ground to walk, gather, load or unload";
                UiKit.AddTip(t.rect.gameObject, () => tip);
                heroTiles[id] = t;
            }
            recallCount = UiLook.Label("count", heroTiles["recall"].rect, "", 16, UiKit.Text, TextAnchor.MiddleCenter, true);
            recallCount.rectTransform.Fill();
            recallCount.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
        }

        // The selection's buttons belong to a selected thing: none of them on an enemy's or the hero's card.
        void HideButtons()
        {
            upgrade.gameObject.SetActive(false); pause.gameObject.SetActive(false); priceBox.gameObject.SetActive(false);
            repairRow.Show(false, 0, null, null);
            foreach (var a in actions) a.button.gameObject.SetActive(false);
        }

        // Make gate on a wall piece, Back to wall on a gate: the game's answer greys it with its reason, the price shows on the tip as
        // have/need, and while the pointer is on it the pieces that would become the gate are lit on the ground.
        void GateAction(UiWall w, BarRow row)
        {
            bool isGate = row != null && row.mode == PlaceMode.Gate;
            gateCmd = isGate ? (UiCommand)new GateToWall { gateId = w.id } : new MakeGate { wallId = w.id };
            gateAt = (w.from + w.to) / 2f;
            string verb = isGate ? "Back to wall" : "Make gate";
            var ans = Check?.Invoke(gateCmd);
            bool sure = ans.HasValue && ans.Value.reason != "unchecked";
            bool ok = sure && ans.Value.ok;
            gateText.text = !sure ? verb : ok ? verb : verb + ": " + catalog.ReasonText(ans.Value.reason).ToLowerInvariant();
            gateButton.interactable = ok;
            gateText.color = ok ? UiKit.Text : UiKit.TextDim;
            var price = sure ? ans.Value.cost : null;
            if (price != null && price.Count > 0)
            {
                var parts = new List<string>();
                foreach (var r in PricePlan.Rows(price, pile)) parts.Add(catalog.ItemName(r.item) + " " + r.have + "/" + r.need);
                string missing = PricePlan.Missing(price, pile, catalog.ItemName);
                gateTip = verb + ": " + string.Join(", ", parts) + (missing != null ? ". " + missing : "");
            }
            else gateTip = !sure ? "Checking..." : verb;
            GatePreview = gateHover && sure && ans.Value.plan != null && ans.Value.plan.Count > 0 ? ans.Value.plan : null;
            gateButton.gameObject.SetActive(true);
        }

        // Turn for a building with one in side and one out side (a refiner): the same spot, a quarter clockwise, as R does on
        // placing. Greyed with the game's reason when it cannot turn there.
        void TurnAction(UiBuilding b, BarRow row)
        {
            if (row == null || row.contentKind != "refiner" || !GhostArrows.HasAxis(row.inSides, row.outSides)) return;
            turnCmd = new MoveBuilding { id = b.id, pos = b.pos, rotation = (b.rotation + 90) % 360 };
            turnAt = b.pos;
            var ans = Check?.Invoke(turnCmd);
            bool sure = ans.HasValue && ans.Value.reason != "unchecked";
            bool ok = !sure || ans.Value.ok;
            turnText.text = ok ? "Turn" : "Turn: " + catalog.ReasonText(ans.Value.reason).ToLowerInvariant();
            turnButton.interactable = ok;
            turnText.color = ok ? UiKit.Text : UiKit.TextDim;
            turnTip = "Turn it a quarter: its out side is the blue arrow, belts come in at the other three";
            turnButton.gameObject.SetActive(true);
        }

        // What only a unit, an enemy or the hero shows, put away for anything else.
        void ClearExtras()
        {
            Head(true);
            gateButton.gameObject.SetActive(false); GatePreview = null;
            turnButton.gameObject.SetActive(false); turnCmd = null;
            if (wallPassives != null) wallPassives.rect.gameObject.SetActive(false);
            if (heroBox != null) heroBox.gameObject.SetActive(false);
            if (actorFocus != null) actorFocus.rect.gameObject.SetActive(false);
            for (int r = 0; r < 2; r++) chipRows[r].gameObject.SetActive(false);
            attack.gameObject.SetActive(false);
            close.gameObject.SetActive(false);
        }

        void Plain(int id, string key)
        {
            ClearExtras();
            if (shown != null) shown.rect.gameObject.SetActive(false);
            shown = null; shownKey = key; shownId = id;
            note.gameObject.SetActive(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        void SetHealth(float hp, float maxHp)
        {
            float f = maxHp > 0 ? Mathf.Clamp01(hp / maxHp) : 0f;
            healthFill.rectTransform.anchorMax = new Vector2(f, 1);
            int band = CardPlan.HealthBand(hp, maxHp);
            healthFill.color = band == 0 ? UiLook.Bar : band == 1 ? UiKit.Flame : UiKit.Bad;
            healthText.text = Mathf.CeilToInt(hp) + " / " + Mathf.CeilToInt(maxHp);
        }

        Body Build(UiBuilding b, BarRow row, bool tower)
        {
            var d = new Body { rect = UiKit.Rect("body " + built.Count, bodies) };
            d.rect.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 10));
            float y = 0;
            void Add(Section s, RectTransform r) { r.anchoredPosition = new Vector2(0, -y); y += s.height; d.sections.Add(s); }
            if (Maker(row)) { var m = new MakerSection(this, d.rect); Add(m, m.rect); }
            if (Gatherer(b, row)) { var g = new GatherSection(this, d.rect, row); Add(g, g.rect); }
            if (Barracks(row)) { var bk = new BarracksSection(this, d.rect, row); Add(bk, bk.rect); }
            if (Picks(b)) { var pk = new PickSection(this, d.rect, ContentData.Traits(b.kind).GivesPick ? "Gives" : "Turns aside"); Add(pk, pk.rect); }
            if (!Maker(row) && !tower && !Gatherer(b, row) || Barracks(row)) { var inf = new InfoSection(this, d.rect, row); Add(inf, inf.rect); }
            if (tower)
            {
                var a = new AmmoSection(this, d.rect, b, row); Add(a, a.rect);
                var n = new TowerNumbers(this, d.rect); Add(n, n.rect);
                if (b.tierMax > 0) { var tu = new TierSection(this, d.rect, b); Add(tu, tu.rect); }
                if (RangeOn) { var rc = new RangeSection(this, d.rect); Add(rc, rc.rect); }
                if (row.hasTargetRule) { var fs = new FocusSection(this, d.rect); Add(fs, fs.rect); }
                if (MiniJson.Obj(ContentData.Building(b.kind), "vs") != null) { var cs = new CounterSection(this, d.rect, b.kind); Add(cs, cs.rect); }
            }
            var passives = ContentData.Passives(b.kind);
            if (passives.Count > 0) { var ps = new PassiveSection(d.rect); ps.Set(passives); Add(ps, ps.rect); }
            d.height = y;
            d.rect.sizeDelta = new Vector2(0, y);
            return d;
        }

        // Body, then the price and the upgrade, then the bottom row; the card grows upward from its docked foot.
        // The next level's price above Reinforce; for a ruin Restore's price, Restore itself staying in the bottom row with its R.
        void Layout(bool producer, bool paused, float bodyH, bool ruin, string main = "upgrade")
        {
            float y = HeadH + bodyH + 6f;
            wideAction = main;
            var up = ruin ? ActionState?.Invoke("rebuild") ?? (null, false, false) : ActionState?.Invoke(main) ?? (null, false, false);
            var info = ruin ? (Restore != null ? Restore() : (null, null, null, false)) : (Upgrade != null ? Upgrade() : (null, null, null, false));
            bool showUp = up.active && !string.IsNullOrEmpty(up.text);
            bool priced = showUp && info.price != null && info.price.Count > 0;
            // A hurt building's Repair (sim RepairBuilding): its price as pictures above, its button in the bottom row with R.
            var rep = ActionState?.Invoke("rebuild") ?? (null, false, false);
            var rinfo = Restore != null ? Restore() : (null, null, null, false);
            bool repPriced = !ruin && rep.active && rinfo.price != null && rinfo.price.Count > 0;
            repairRow.Show(repPriced, y, rinfo.label ?? "Repair", rinfo.price);
            if (repPriced) y += 92f;
            priceBox.gameObject.SetActive(priced);
            if (priced)
            {
                priceBox.anchoredPosition = new Vector2(0, -y);
                priceHead.text = info.label ?? (ruin ? "Restore" : "Next level");
                RefreshPrice(info.price);
                y += 92f;
            }
            upgrade.gameObject.SetActive(showUp && !ruin);
            if (showUp && !ruin)
            {
                // The button greyed with what is missing spelled once, or the base level it waits for.
                bool ok = up.interactable && (info.price == null || info.ok);
                string missing = PricePlan.Missing(info.price, pile, catalog.ItemName);
                upgradeText.text = priced ? PricePlan.Button(info.label ?? up.text, ok, info.reason, missing, catalog.ReasonText(info.reason)) : up.text;
                upgrade.interactable = ok;
                upgradeText.color = ok ? UiKit.Text : UiKit.TextDim;
                upgrade.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -y), new Vector2(-36, 30));
                y += 38f;
            }
            // The bottom row: Pause for anything that works (recipes or a work circle), then Edit, Take down or Keep it.
            var row1 = new List<RectTransform>();
            pause.gameObject.SetActive(producer);
            if (producer)
            {
                shownPaused = paused;
                pauseText.text = shownPaused ? "Resume" : "Pause";
                row1.Add(pause.GetComponent<RectTransform>());
            }
            foreach (var a in actions)
            {
                var st = ActionState != null ? ActionState(a.id) : (null, false, false);
                bool on = st.active && !string.IsNullOrEmpty(st.text);
                if (a.button.gameObject.activeSelf != on) a.button.gameObject.SetActive(on);
                if (!on) continue;
                a.text.text = st.text;
                a.button.interactable = st.interactable;
                if (a.id == "rebuild" && rinfo.price != null && rinfo.price.Count > 0)
                {
                    // Greyed with what is missing spelled once.
                    bool rok = st.interactable && rinfo.ok;
                    a.text.text = PricePlan.Button(rinfo.label ?? st.text, rok && PricePlan.Missing(rinfo.price, pile, catalog.ItemName) == null, rinfo.reason, PricePlan.Missing(rinfo.price, pile, catalog.ItemName), catalog.ReasonText(rinfo.reason));
                    a.button.interactable = rok && PricePlan.Missing(rinfo.price, pile, catalog.ItemName) == null;
                }
                row1.Add(a.button.GetComponent<RectTransform>());
            }
            if (gateButton.gameObject.activeSelf) row1.Add(gateButton.GetComponent<RectTransform>());   // a wall's Make gate, a gate's Back to wall
            if (turnButton.gameObject.activeSelf) row1.Add(turnButton.GetComponent<RectTransform>());   // a refiner's Turn
            float bw = row1.Count > 0 ? (W - 36f - (row1.Count - 1) * 8f) / row1.Count : 0f;
            for (int i = 0; i < row1.Count; i++)
                row1[i].Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18 + i * (bw + 8f), -y), new Vector2(bw, 30));
            if (row1.Count > 0) y += 38f;
            root.sizeDelta = new Vector2(W, y + 12f);
        }

        // A price row of its own: a section header and every item's picture with have/need (the repair's, beside the next level's).
        sealed class PriceRow
        {
            readonly ThingCard card;
            readonly RectTransform box;
            readonly Text head;
            readonly List<(UiLook.Tile tile, Text words)> tiles = new List<(UiLook.Tile, Text)>();

            public PriceRow(ThingCard card, RectTransform parent)
            {
                this.card = card;
                box = UiKit.Rect("repair price", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 90));
                head = UiLook.Section(box, "", 0, W - 40, 15);
                box.gameObject.SetActive(false);
            }

            public void Show(bool on, float y, string label, Dictionary<string, int> price)
            {
                if (box.gameObject.activeSelf != on) box.gameObject.SetActive(on);
                if (!on) { card.priceWords.Clear(); return; }
                box.anchoredPosition = new Vector2(0, -y);
                head.text = label;
                var rows = PricePlan.Rows(price, card.pile);
                card.priceWords.Clear();
                while (tiles.Count < rows.Count) tiles.Add((UiLook.MakeTile(box, PriceTileS), UiLook.Label("have need", box, "", 13, UiKit.Text, TextAnchor.UpperCenter)));
                float step = 84f, x0 = -(rows.Count - 1) * step / 2f;
                for (int i = 0; i < tiles.Count; i++)
                {
                    bool v = i < rows.Count;
                    tiles[i].tile.rect.gameObject.SetActive(v); tiles[i].words.gameObject.SetActive(v);
                    if (!v) continue;
                    var r = rows[i];
                    tiles[i].tile.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -30), new Vector2(PriceTileS, PriceTileS));
                    UiIcons.Apply(tiles[i].tile.pic, UiIcons.Group.Items, r.item, card.catalog.ItemColor(r.item));
                    tiles[i].words.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -72), new Vector2(80, 18));
                    tiles[i].words.text = LevelGoalPlan.Words(r.have, r.need);   // the top right bar's rule: what counts, up to the need
                    card.priceWords.Append(card.priceWords.Length > 0 ? ", " : "").Append(r.item + " " + tiles[i].words.text);
                    tiles[i].words.color = r.enough ? UiKit.Good : UiKit.Bad;
                }
            }
        }

        void RefreshPrice(Dictionary<string, int> price)
        {
            var rows = PricePlan.Rows(price, pile);
            priceWords.Clear();
            foreach (var r in rows) priceWords.Append(priceWords.Length > 0 ? ", " : "").Append(r.item + " " + LevelGoalPlan.Words(r.have, r.need));
            while (priceTiles.Count < rows.Count)
            {
                var tile = UiLook.MakeTile(priceBox, PriceTileS);
                var words = UiLook.Label("have need", priceBox, "", 13, UiKit.Text, TextAnchor.UpperCenter);
                priceTiles.Add((tile, words));
            }
            float step = 84f, x0 = -(rows.Count - 1) * step / 2f;
            for (int i = 0; i < priceTiles.Count; i++)
            {
                bool on = i < rows.Count;
                priceTiles[i].tile.rect.gameObject.SetActive(on);
                priceTiles[i].words.gameObject.SetActive(on);
                if (!on) continue;
                var r = rows[i];
                priceTiles[i].tile.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -30), new Vector2(PriceTileS, PriceTileS));
                UiIcons.Apply(priceTiles[i].tile.pic, UiIcons.Group.Items, r.item, catalog.ItemColor(r.item));
                priceTiles[i].words.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -72), new Vector2(80, 18));
                priceTiles[i].words.text = LevelGoalPlan.Words(r.have, r.need);   // one rule for every price: what counts, up to the need
                priceTiles[i].words.color = r.enough ? UiKit.Good : UiKit.Bad;
            }
        }

        // ----- a maker: Recipes, the recipe's name, Input and Output, the progress bar or why it is idle -----
        sealed class MakerSection : Section
        {
            const float TileS = 58f, ItemS = 52f;
            public readonly RectTransform rect, recipeRow, inBox, outBox;
            readonly ThingCard card;
            readonly Text recipeName, startText, pctText, endText, idleText;
            readonly Image barFill;
            readonly List<UiLook.Tile> recipeTiles = new List<UiLook.Tile>();
            readonly List<(UiLook.Tile tile, Text amount, Text rate, string item, bool output)> lines = new List<(UiLook.Tile, Text, Text, string, bool)>();
            int shownRecipe = -1;
            public int picked = -1;

            public MakerSection(ThingCard card, RectTransform parent)
            {
                this.card = card;
                height = 372f;
                rect = UiKit.Rect("maker", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Recipes", -14, W - 40);
                recipeRow = UiKit.Rect("recipes", rect).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(W - 40, TileS));
                recipeName = UiLook.Section(rect, "", -116, W - 40, 20, UiKit.Gold);
                var inHead = UiLook.Label("input", rect, "Input", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
                inHead.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(10, -150), new Vector2(-20, 22));
                var outHead = UiLook.Label("output", rect, "Output", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
                outHead.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-10, -150), new Vector2(-20, 22));
                inBox = Box(new Vector2(0, 1), new Vector2(0.5f, 1), 18f);
                outBox = Box(new Vector2(0.5f, 1), new Vector2(1, 1), -18f);
                var arrow = UiLook.Label("arrow", rect, ">", 18, UiLook.Line, TextAnchor.MiddleCenter, true);
                arrow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -236), new Vector2(20, 24));
                var back = UiLook.Round("bar", rect, UiLook.InkDeep);
                back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(-80, 14));
                barFill = UiLook.Round("fill", back.transform, UiLook.Bar);
                barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(0, 1);
                barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
                startText = Small("0 s", new Vector2(0, 1), TextAnchor.UpperLeft, new Vector2(40, -350));
                pctText = Small("", new Vector2(0.5f, 1), TextAnchor.UpperCenter, new Vector2(0, -350));
                endText = Small("", new Vector2(1, 1), TextAnchor.UpperRight, new Vector2(-40, -350));
                idleText = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                idleText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -328), new Vector2(-40, 36));
            }

            RectTransform Box(Vector2 min, Vector2 max, float x)
            {
                var b = UiLook.Round("box", rect, new Color(1f, 1f, 1f, 0.045f));
                b.rectTransform.Place(min, max, new Vector2(0.5f, 1), new Vector2(x * 0.55f, -176), new Vector2(-30, 124));
                return b.rectTransform;
            }

            Text Small(string text, Vector2 anchor, TextAnchor align, Vector2 at)
            {
                var t = UiLook.Label("bar words", rect, text, 13, UiLook.Muted, align);
                t.rectTransform.Place(anchor, anchor, new Vector2(align == TextAnchor.UpperLeft ? 0 : align == TextAnchor.UpperRight ? 1 : 0.5f, 1), at, new Vector2(90, 18));
                return t;
            }

            // A new building: its own recipe tiles (the same layout can be another maker kind's... no: the key holds the kind).
            public void Rebuild(BarRow row)
            {
                picked = -1;
                foreach (var t in recipeTiles) Object.Destroy(t.rect.gameObject);
                recipeTiles.Clear();
                float total = row.recipes.Count * TileS + (row.recipes.Count - 1) * 12f;
                for (int i = 0; i < row.recipes.Count; i++)
                {
                    var tile = UiLook.MakeTile(recipeRow, TileS);
                    tile.rect.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-total / 2f + TileS / 2f + i * (TileS + 12f), 0), new Vector2(TileS, TileS));
                    string item = null; foreach (var kv in row.recipes[i].output) { item = kv.Key; break; }
                    if (item != null) UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    int k = i;
                    var btn = tile.rect.gameObject.AddComponent<Button>();
                    btn.targetGraphic = tile.fill;
                    tile.fill.raycastTarget = true;
                    btn.onClick.AddListener(() => picked = k);
                    if (item != null) UiKit.AddTip(tile.rect.gameObject, () => card.catalog.ItemName(item));
                    recipeTiles.Add(tile);
                }
                shownRecipe = -1;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                var outs = row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output);
                string cooking = known ? stats.cookingItem : null;
                if (known && cooking == null) foreach (var m in stats.making) if (m.running && m.item != null) { cooking = m.item; break; }
                int active = MakerCardPlan.Active(outs, cooking);
                int show = picked >= 0 && picked < row.recipes.Count ? picked : active;
                for (int i = 0; i < recipeTiles.Count; i++) recipeTiles[i].ring.enabled = i == show;
                if (show != shownRecipe) BuildLines(row.recipes[show]);
                shownRecipe = show;
                var rc = row.recipes[show];
                string outItem = null; foreach (var kv in rc.output) { outItem = kv.Key; break; }
                recipeName.text = outItem != null ? c.catalog.ItemName(outItem) : row.label;
                bool running = show == active && cooking != null;
                foreach (var l in lines)
                {
                    // Running: the rate now. Idle: the full speed rate, greyed, as "up to" (18 Nov: "0/min" read as broken).
                    float rate = -1f, full = -1f;
                    if (known) foreach (var r in stats.rates) if (r.item == l.item) { rate = l.output ? r.madePerMinute : r.neededPerMinute; full = l.output ? r.ratedMadePerMinute : r.ratedNeededPerMinute; }
                    bool live = running && rate > 0f;
                    if (!known) continue;   // the stats answer comes a moment after the click: keep what shows until then
                    l.rate.text = live ? MakerCardPlan.Rate(rate) : full > 0f ? "up to " + MakerCardPlan.Rate(full) : "";
                    l.rate.color = live ? UiLook.Muted : new Color(0.5f, 0.48f, 0.45f);
                    int held = -1;
                    foreach (var st in l.output ? stats.stocksOut : stats.stocksIn) if (st.item == l.item) held = st.count;
                    if (held < 0 && !l.output && b.hopper.item == l.item) held = b.hopper.count;
                    UiLook.Badge(l.tile, held >= 0 ? held.ToString() : "");
                }
                float p = b.progress, left = known ? stats.secondsLeft : -1f;
                if (known)
                {
                    p = stats.progress;
                    foreach (var m in stats.making) if (m.item == outItem) { p = m.progress; break; }
                }
                if (!running) p = 0f;
                barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
                barFill.transform.parent.gameObject.SetActive(running);
                startText.gameObject.SetActive(running);
                pctText.text = running ? MakerCardPlan.Percent(p) : "";
                endText.text = running ? MakerCardPlan.Seconds(MakerCardPlan.TotalSeconds(p, left)) : "";
                // The words already start with "Idle:" (18 Nov, it read twice).
                idleText.text = running ? "" : b.endBeside ? EndBeside : (LightWords.IdleLine(b.idle, null) ?? "Idle: waiting").TrimEnd('.');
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
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, kv.Key, card.catalog.ItemColor(kv.Key));
                    var amount = UiLook.Label("amount", line, MakerCardPlan.Amount(kv.Value, card.catalog.ItemName(kv.Key)), 14, UiKit.Text, TextAnchor.LowerLeft);
                    amount.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(ItemS + 18, 0), new Vector2(-ItemS - 22, 18));
                    amount.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var rate = UiLook.Label("rate", line, "", 12, UiLook.Muted, TextAnchor.UpperLeft);
                    rate.horizontalOverflow = HorizontalWrapMode.Overflow;   // a narrow box wrapped "up to 30/min" and the cut line showed nothing (21:47 shot)
                    rate.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(ItemS + 18, -1), new Vector2(-ItemS - 22, 16));
                    lines.Add((tile, amount, rate, kv.Key, output));
                    i++;
                }
            }
        }

        // ----- a gatherer (lumber camp, mine): what it digs, its rate a minute, what it holds, its ring, or why it is idle -----
        sealed class GatherSection : Section
        {
            const float ItemS = 52f;
            public readonly RectTransform rect;
            readonly List<(string item, UiLook.Tile tile, Text rate)> lines = new List<(string, UiLook.Tile, Text)>();
            readonly Text ring, idle;

            public GatherSection(ThingCard card, RectTransform parent, BarRow row)
            {
                var items = new List<string>(row.makes);
                height = 34f + Mathf.Max(1, items.Count) * 60f + 60f;
                rect = UiKit.Rect("gathers", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Gathers", -4, W - 40);
                for (int i = 0; i < items.Count; i++)
                {
                    string item = items[i];
                    float y = -34f - i * 60f;
                    var tile = UiLook.MakeTile(rect, ItemS);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(ItemS, ItemS));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    var name = UiLook.Label("name", rect, card.catalog.ItemName(item), 14, UiKit.Text, TextAnchor.UpperLeft);
                    name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 4), new Vector2(-ItemS - 60, 18));
                    var rate = UiLook.Label("rate", rect, "", 13, UiLook.Muted, TextAnchor.UpperLeft);
                    rate.horizontalOverflow = HorizontalWrapMode.Overflow;
                    rate.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 24), new Vector2(-ItemS - 60, 18));
                    lines.Add((item, tile, rate));
                }
                float below = -34f - Mathf.Max(1, items.Count) * 60f;
                ring = UiLook.Label("ring", rect, row.workRadius > 0 ? "Works " + (row.Traits.worksTrees ? "trees" : "rocks") + " in a " + Mathf.RoundToInt(row.workRadius) + " m ring" : "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                ring.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, below), new Vector2(-40, 20));
                idle = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idle.horizontalOverflow = HorizontalWrapMode.Wrap;
                idle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, below - 22), new Vector2(-40, 34));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                bool idleNow = !string.IsNullOrEmpty(b.idle) && b.idle != "None";
                foreach (var l in lines)
                {
                    if (!known) continue;   // keep what shows until the stats answer comes
                    float live = -1f, full = -1f;
                    foreach (var r in stats.rates) if (r.item == l.item) { live = r.madePerMinute; full = r.ratedMadePerMinute; }
                    l.rate.text = !idleNow && live > 0f ? MakerCardPlan.Rate(live) : full > 0f ? "up to " + MakerCardPlan.Rate(full) : "";
                    int held = -1;
                    foreach (var st in stats.stocksOut) if (st.item == l.item) held = st.count;
                    UiLook.Badge(l.tile, held >= 0 ? held.ToString() : "");
                }
                idle.text = idleNow ? (LightWords.IdleLine(b.idle, null) ?? "Idle").TrimEnd('.') : "";
            }
        }

        // ----- a barracks: Trains, a tile per unit it makes (the one training framed), its price, the progress, the units it has -----
        sealed class BarracksSection : Section
        {
            const float S = 56f;
            public readonly RectTransform rect;
            readonly List<(string unit, UiLook.Tile tile)> tiles = new List<(string, UiLook.Tile)>();
            readonly List<UiRecipe> recipes = new List<UiRecipe>();
            readonly Text name, price, count, idle, pct;
            readonly Image barFill;

            public BarracksSection(ThingCard card, RectTransform parent, BarRow row)
            {
                foreach (var r in row.recipes) if (!string.IsNullOrEmpty(r.unit)) recipes.Add(r);
                height = 34f + S + 128f;
                rect = UiKit.Rect("trains", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Trains", -4, W - 40);
                float step = S + 10f, x0 = -(recipes.Count - 1) * step / 2f;
                for (int i = 0; i < recipes.Count; i++)
                {
                    string u = recipes[i].unit;
                    var t = UiLook.MakeTile(rect, S);
                    t.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -34), new Vector2(S, S));
                    UiIcons.Apply(t.pic, UiIcons.Group.Units, u, UiKit.Gold, UiKit.Circle);
                    t.fill.raycastTarget = true;
                    UiKit.AddTip(t.rect.gameObject, () => char.ToUpperInvariant(u[0]) + u.Substring(1));
                    tiles.Add((u, t));
                }
                float y = -34f - S - 8f;
                name = UiLook.Label("name", rect, "", 16, UiKit.Gold, TextAnchor.MiddleCenter, true);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(-40, 22));
                price = UiLook.Label("price", rect, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                price.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 22), new Vector2(-40, 20));
                var back = UiLook.Round("bar", rect, UiLook.InkDeep);
                back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 50), new Vector2(-80, 14));
                barFill = UiLook.Round("fill", back.transform, UiLook.Bar);
                barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(0, 1);
                barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
                pct = UiLook.Label("pct", rect, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                pct.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 68), new Vector2(-40, 18));
                idle = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 50), new Vector2(-40, 20));
                count = UiLook.Label("count", rect, "", 13, UiKit.Text, TextAnchor.MiddleCenter);
                count.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 92), new Vector2(-40, 20));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                string training = known ? stats.cookingUnit : null;
                int show = 0;
                for (int i = 0; i < tiles.Count; i++) if (tiles[i].unit == training) show = i;
                for (int i = 0; i < tiles.Count; i++) tiles[i].tile.ring.enabled = training != null && i == show;
                if (recipes.Count == 0) return;
                var rc = recipes[show];
                name.text = char.ToUpperInvariant(rc.unit[0]) + rc.unit.Substring(1);
                var parts = new List<string>();
                foreach (var kv in rc.input) parts.Add(MakerCardPlan.Amount(kv.Value, c.catalog.ItemName(kv.Key)));
                price.text = parts.Count > 0 ? "Each costs " + string.Join(", ", parts) : "";
                bool running = training != null;
                float p = known ? stats.progress : 0f;
                barFill.transform.parent.gameObject.SetActive(running);
                barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
                pct.text = running ? MakerCardPlan.Percent(p) : "";
                idle.text = running ? "" : (LightWords.IdleLine(b.idle, null) ?? "Idle: waiting").TrimEnd('.');
                // Its units out in the world, and the room the base gives (the cap is shared by every barracks).
                int mine = 0;
                var st = c.shownState;
                if (st != null) for (int i = 0; i < st.unitCount; i++) if (st.units[i].homeId == b.id) mine++;
                count.text = st != null && st.hearthfire.unitCap > 0 ? mine + " of its units out, room for " + st.hearthfire.unitCap + " in all" : mine + " of its units out";
            }
        }

        // ----- the unloader's item (Gives) or the filter's (Turns aside), with Pick (G) -----
        sealed class PickSection : Section
        {
            public readonly RectTransform rect;
            readonly UiLook.Tile tile;
            readonly Text name;
            UiBuilding shown;

            public PickSection(ThingCard card, RectTransform parent, string head)
            {
                height = 34f + 60f;
                rect = UiKit.Rect("pick", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, head, -4, W - 40);
                tile = UiLook.MakeTile(rect, 52f);
                tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -34), new Vector2(52, 52));
                name = UiLook.Label("name", rect, "", 14, UiKit.Text, TextAnchor.MiddleLeft);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(92, -46), new Vector2(-210, 26));
                var pick = UiKit.Button("card pick", rect, "Pick", 13, () => { if (shown != null) card.OnPick?.Invoke(shown.id, shown.pos); });
                pick.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -44), new Vector2(96, 30));
                CardKeys.Bind(pick, CardKeyPlan.Pick);
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                shown = b;
                string item = PickOf(b);
                tile.pic.enabled = item != null;
                if (item != null) UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, c.catalog.ItemColor(item));
                name.text = item != null ? c.catalog.ItemName(item) : "Nothing picked";
                name.color = item != null ? UiKit.Text : UiLook.Muted;
            }
        }

        // ----- what it is and what it does now, in the selection card's own words (a gate open or closed, a watcher on, a hint) -----
        sealed class InfoSection : Section
        {
            public readonly RectTransform rect;
            readonly Text words;

            public InfoSection(ThingCard card, RectTransform parent, BarRow row)
            {
                height = 64f;
                rect = UiKit.Rect("info", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                words = UiLook.Label("words", rect, "", 13, UiLook.Muted, TextAnchor.UpperLeft);
                words.horizontalOverflow = HorizontalWrapMode.Wrap;
                words.verticalOverflow = VerticalWrapMode.Truncate;
                words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(-44, 56));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                string w = c.Info != null ? c.Info() : null;
                words.text = string.IsNullOrEmpty(w) ? row.hint ?? "" : w;
                if (b.endBeside) words.text = EndBeside + "\n" + words.text;
            }
        }

        // ----- a tower: Ammo, one line per kind it is fed, its picture with the shots held, the shots and one shot's damage -----
        sealed class AmmoSection : Section
        {
            const float ItemS = 48f, RowH = 58f;
            public readonly RectTransform rect;
            readonly List<(string item, UiLook.Tile tile, Text held, Text damage)> lines = new List<(string, UiLook.Tile, Text, Text)>();
            // The ammo it fires now (19 Nov, the Tutorial's ammo step): its damage in gold and bigger, its tile ringed, and a pulse
            // for 2 s when it changes, so the switch from wood to stone arrows is seen.
            string firing; float changedAt = -10f;
            public string Firing => firing;   // shots

            public AmmoSection(ThingCard card, RectTransform parent, UiBuilding b, BarRow row)
            {
                var items = new List<string>();
                foreach (var k in row.eats) if (!items.Contains(k)) items.Add(k);
                if (items.Count == 0) foreach (var a in b.ammo) if (!items.Contains(a.item)) items.Add(a.item);
                height = 34f + Mathf.Max(1, items.Count) * RowH + 6f;
                rect = UiKit.Rect("ammo", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Ammo", -4, W - 40);
                for (int i = 0; i < items.Count; i++)
                {
                    string item = items[i];
                    float y = -34f - i * RowH;
                    var tile = UiLook.MakeTile(rect, ItemS);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(ItemS, ItemS));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    UiKit.AddTip(tile.rect.gameObject, () => EndlessAmmo ? "Fire " + card.catalog.ItemName(item) + " (it never runs dry here)" : card.catalog.ItemName(item));
                    tile.fill.raycastTarget = true;
                    // The Range (19 Nov): a click on an ammo picks what the tower fires; it never runs dry there.
                    var pick = tile.rect.gameObject.AddComponent<Button>();
                    pick.targetGraphic = tile.fill;
                    int towerId = b.id; Vector2 towerAt = b.pos;
                    pick.onClick.AddListener(() => { if (EndlessAmmo) card.Send?.Invoke(new SetTowerAmmo { id = towerId, item = item }, towerAt); });
                    var name = UiLook.Label("name", rect, card.catalog.ItemName(item), 14, UiKit.Text, TextAnchor.UpperLeft);
                    name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 2), new Vector2(-ItemS - 60, 18));
                    var held = UiLook.Label("held", rect, "", 13, UiKit.Text, TextAnchor.UpperLeft);
                    held.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 22), new Vector2(-ItemS - 60, 18));
                    var damage = UiLook.Label("damage", rect, "", 13, UiLook.Muted, TextAnchor.UpperRight);
                    damage.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, y - 22), new Vector2(200, 20));
                    lines.Add((item, tile, held, damage));
                }
                if (items.Count == 0)
                {
                    var none = UiLook.Label("none", rect, "Fed by belts: nothing yet", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                    none.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(-40, 20));
                }
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                string now = null;
                foreach (var a in b.ammo) if (a.shots > 0) { now = a.item; break; }
                if (EndlessAmmo && b.chosenAmmo != null) now = b.chosenAmmo;   // the picked one, marked as firing
                if (now != firing) { if (firing != null || now != null) changedAt = Time.unscaledTime; firing = now; }
                float pulse = Mathf.Clamp01(1f - (Time.unscaledTime - changedAt) / 2f);
                foreach (var l in lines)
                {
                    UiAmmoLine? line = null;
                    foreach (var a in b.ammo) if (a.item == l.item) line = a;
                    int shots = line != null ? line.Value.shots : 0, max = line != null ? line.Value.maxShots : 0;
                    l.held.text = CountPlan.Text(shots, 0, max) + " shots";
                    l.held.color = UiKit.ToneColor(CountPlan.ToneOf(shots, 1, max));
                    UiLook.Badge(l.tile, shots > 0 ? shots.ToString() : "");
                    float dmg = row.damage.TryGetValue(l.item, out var d) ? d : 0f;
                    if (dmg <= 0 && known && b.ammo.Count > 0 && b.ammo[0].item == l.item) dmg = c.stats.damagePerShot;
                    bool cur = l.item == firing;
                    l.damage.text = dmg > 0 ? (cur ? "Firing: " : "") + Mathf.RoundToInt(dmg) + " damage a shot" : "";
                    l.damage.fontSize = cur ? 15 : 13;
                    l.damage.color = cur ? Color.Lerp(UiKit.Gold, Color.white, pulse * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f))) : UiLook.Muted;
                    l.tile.ring.enabled = cur;
                    l.tile.rect.localScale = Vector3.one * (cur ? 1f + 0.12f * pulse : 1f);
                }
            }
        }

        // ----- a tower's numbers: its range, its shots a minute (with the hero's ring), or why it holds fire -----
        sealed class TowerNumbers : Section
        {
            public readonly RectTransform rect;
            readonly Text range, rate, hero;

            public TowerNumbers(ThingCard card, RectTransform parent)
            {
                height = 34f + 3 * 24f + 6f;
                rect = UiKit.Rect("numbers", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Numbers", -4, W - 40);
                range = Line("Range", 0);
                rate = Line("Shots a minute", 1);
                // The hero's line is a sentence of its own across the row (21:47 shot: it printed over its label).
                hero = UiLook.Label("hero", rect, "", 13, UiLook.Muted, TextAnchor.MiddleLeft);
                hero.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34 - 2 * 24), new Vector2(-52, 22));
            }

            Text Line(string what, int i)
            {
                var name = UiLook.Label(what, rect, what, 14, UiLook.Muted, TextAnchor.MiddleLeft);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(26, -34 - i * 24), new Vector2(0, 22));
                var value = UiLook.Label(what + " value", rect, "", 14, UiKit.Text, TextAnchor.MiddleRight);
                value.rectTransform.Place(new Vector2(0.3f, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -34 - i * 24), new Vector2(-26, 22));
                return value;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                float r = known && stats.range > 0 ? stats.range : row.range;
                range.text = r > 0 ? Mathf.RoundToInt(r) + " m" : "...";
                bool rangeUp = known && stats.plainRange > 0 && stats.range > stats.plainRange + 0.01f;
                range.color = rangeUp ? UiKit.Gold : UiKit.Text;
                rate.text = known ? Mathf.RoundToInt(stats.shotsPerMinute) + " of " + Mathf.RoundToInt(stats.maxShotsPerMinute) : "...";
                rate.color = UiKit.Text;
                hero.text = b.heroBoosted ? HeroBoostPlan.TowerLine(c.catalog.heroBoostPct) : HeroBoostPlan.NotNear;
                hero.color = b.heroBoosted ? UiKit.Gold : UiLook.Muted;
                if (b.heroBoosted && known) { rate.text = HeroBoostPlan.Rate(stats.maxShotsPerMinute, c.catalog.heroBoostPct); rate.color = UiKit.Gold; }
                var hold = LightWords.IdleLine(b.idle, b.holdFire);
                if (hold != null) { rate.text = hold; rate.color = UiKit.Flame; }
            }
        }

        // ----- A tower's Upgrade (19 Nov, Yassine: the arrow tower upgraded with planks from its card): its tier, the numbers that
        // change (now, then after), the price as pictures with have and need, and the button (Y), greyed with the game's reason -----
        public static string TierWord => MiniJson.Str(MiniJson.Obj(ContentData.Words, "tower_upgrade"), "displayName") ?? "Upgrade";
        public string TierShown { get; private set; } = "";   // shots
        sealed class TierSection : Section
        {
            const float TileS = 40f;
            public readonly RectTransform rect;
            readonly Text tierLine, rateLine, damageLine, hpLine;
            readonly List<(UiLook.Tile tile, Text words)> tiles = new List<(UiLook.Tile, Text)>();
            readonly Button button;
            Text buttonText;
            readonly string[] tipItems = new string[3];
            int id; Vector2 at;

            public TierSection(ThingCard card, RectTransform parent, UiBuilding b)
            {
                height = 34f + 4 * 22f + TileS + 26f + 40f;
                rect = UiKit.Rect("tier", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, TierWord, -4, W - 40);
                Text L(string n, int i, Color c)
                {
                    var t = UiLook.Label(n, rect, "", 14, c, TextAnchor.MiddleLeft);
                    t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34 - i * 22), new Vector2(-52, 20));
                    return t;
                }
                tierLine = L("tier", 0, UiKit.Gold);
                rateLine = L("rate", 1, UiKit.Text);
                damageLine = L("damage", 2, UiKit.Text);
                hpLine = L("hp", 3, UiKit.Text);
                for (int i = 0; i < 3; i++)
                {
                    var t = UiLook.MakeTile(rect, TileS);
                    t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + i * (TileS + 64f), -34 - 4 * 22 - 4), new Vector2(TileS, TileS));
                    t.fill.raycastTarget = true;
                    int slot = i;
                    UiKit.AddTip(t.rect.gameObject, () => tipItems[slot] != null ? card.catalog.ItemName(tipItems[slot]) : "");
                    var w = UiLook.Label("have", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    w.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + i * (TileS + 64f) + TileS + 6f, -34 - 4 * 22 - 4 - 10), new Vector2(60, 20));
                    tiles.Add((t, w));
                }
                button = UiKit.Button("card tier up", rect, TierWord, 13, () => { if (id != 0) card.Send?.Invoke(new UpgradeTower { id = id }, at); });
                button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -height + 36f), new Vector2(-36, 30));
                CardKeys.Bind(button, CardKeyPlan.TierUp);
            }

            static string N(float v) => v >= 10f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                id = b.id; at = b.pos;
                bool top = b.tierMax <= 0 || b.tier >= b.tierMax;
                tierLine.text = TierWord + ": tier " + (b.tier + 1) + " of " + (b.tierMax + 1) + (top ? ", the top" : "");
                var stats = c.stats;
                float rate = known ? stats.maxShotsPerMinute : 0f, dmg = known ? stats.damagePerShot : 0f;
                rateLine.text = rate > 0 ? "Shots a minute " + N(rate) + (top ? "" : "  >  " + N(rate * b.nextRateScale)) : "";
                damageLine.text = dmg > 0 ? "Damage a shot " + N(dmg) + (top ? "" : "  >  " + N(dmg * b.nextDamageScale)) : "";
                hpLine.text = !top && b.nextHp > 0f ? "Health " + N(b.maxHp) + "  >  " + N(b.nextHp) : "";
                foreach (var l in new[] { rateLine, damageLine, hpLine }) l.color = top ? UiLook.Muted : UiKit.Text;
                var r = top ? null : c.Check?.Invoke(new UpgradeTower { id = b.id });
                var price = r != null && r.Value.cost != null ? r.Value.cost : null;
                int k = 0;
                if (price != null)
                    foreach (var p in PricePlan.Rows(price, c.pile))
                    {
                        if (k >= tiles.Count) break;
                        var (t, w) = tiles[k++];
                        t.rect.gameObject.SetActive(true); w.gameObject.SetActive(true);
                        UiIcons.Apply(t.pic, UiIcons.Group.Items, p.item, c.catalog.ItemColor(p.item));
                        tipItems[k - 1] = p.item;
                        w.text = LevelGoalPlan.Words(p.have, p.need);
                        w.color = p.enough ? UiKit.Good : UiKit.Bad;
                    }
                for (; k < tiles.Count; k++) { tiles[k].tile.rect.gameObject.SetActive(false); tiles[k].words.gameObject.SetActive(false); }
                bool ok = !top && r != null && r.Value.ok;
                button.gameObject.SetActive(!top);
                button.interactable = ok;
                buttonText ??= button.GetComponentInChildren<Text>();
                buttonText.text = ok || r == null ? TierWord : c.catalog.ReasonText(r.Value.reason);
                buttonText.color = ok ? UiKit.Text : UiKit.TextDim;
                c.TierShown = tierLine.text + " | " + rateLine.text + " | " + damageLine.text + " | " + buttonText.text;
            }
        }

        // ----- The Range's readout (19 Nov): this tower's damage and kills by enemy kind, the last 20 s and since built or reset,
        // each kind as its picture; Reset sets this tower's counts back to 0 -----
        public static bool RangeOn, EndlessAmmo;
        public static List<UiTowerCount> Counts;
        public string RangeShown { get; private set; } = "";   // shots
        sealed class RangeSection : Section
        {
            const int Rows = 5; const float RowH = 34f;
            public readonly RectTransform rect;
            readonly Text total;
            readonly List<(UiLook.Tile tile, Text words)> rows = new List<(UiLook.Tile, Text)>();
            readonly string[] kinds = new string[Rows];
            readonly Button reset;
            int id; Vector2 at;

            public RangeSection(ThingCard card, RectTransform parent)
            {
                height = 34f + 22f + Rows * RowH + 40f;
                rect = UiKit.Rect("range", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Range counts", -4, W - 40);
                total = UiLook.Label("total", rect, "", 13, UiKit.Gold, TextAnchor.MiddleLeft);
                total.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34), new Vector2(-52, 20));
                for (int i = 0; i < Rows; i++)
                {
                    var t = UiLook.MakeTile(rect, 28f);
                    t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -58 - i * RowH), new Vector2(28, 28));
                    t.fill.raycastTarget = true;
                    int k = i;
                    UiKit.AddTip(t.rect.gameObject, () => kinds[k] != null ? MiniJson.Str(ContentData.Enemy(kinds[k]), "displayName") ?? kinds[k] : "a shot whose target was gone");
                    var w = UiLook.Label("counts", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    w.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(62, -58 - i * RowH - 4), new Vector2(-88, 20));
                    rows.Add((t, w));
                }
                reset = UiKit.Button("card range reset", rect, "Reset this tower's counts", 13, () => { if (id != 0) card.Send?.Invoke(new ResetTowerCounters { id = id }, at); });
                reset.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -height + 36f), new Vector2(-36, 28));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                id = b.id; at = b.pos;
                float d20 = 0, d = 0; int k20 = 0, k = 0, n = 0;
                if (Counts != null)
                    foreach (var x in Counts)
                    {
                        if (x.tower != b.id) continue;
                        d20 += x.damage20; d += x.damage; k20 += x.kills20; k += x.kills;
                        if (n >= Rows) continue;
                        var (t, w) = rows[n];
                        kinds[n] = x.kind;
                        t.rect.gameObject.SetActive(true); w.gameObject.SetActive(true);
                        UiIcons.Apply(t.pic, UiIcons.Group.Enemies, x.kind ?? "unknown", Color.white);
                        w.text = Mathf.RoundToInt(x.damage20) + " damage, " + x.kills20 + " killed in 20 s   (" + Mathf.RoundToInt(x.damage) + ", " + x.kills + " in all)";
                        n++;
                    }
                for (int i = n; i < Rows; i++) { rows[i].tile.rect.gameObject.SetActive(false); rows[i].words.gameObject.SetActive(false); kinds[i] = null; }
                total.text = "Last 20 s: " + Mathf.RoundToInt(d20) + " damage, " + k20 + " killed.  In all: " + Mathf.RoundToInt(d) + ", " + k + " killed";
                c.RangeShown = total.text;
            }
        }

        // ----- Passives (19 Nov): what a building or wall does by itself, from content's "passives", a picture and a line each -----
        sealed class PassiveSection : Section
        {
            const float S = 26f, RowH = 30f;
            public readonly RectTransform rect;
            readonly List<(UiLook.Tile tile, Text words)> rows = new List<(UiLook.Tile, Text)>();

            public PassiveSection(RectTransform parent)
            {
                rect = UiKit.Rect("passives", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
                UiLook.Section(rect, "Passive", -4, W - 40);
            }

            // Fills the rows; the height is 0 when there is none, so the card does not grow for nothing.
            public void Set(List<(string icon, string line)> list)
            {
                while (rows.Count < list.Count)
                {
                    var tile = UiLook.MakeTile(rect, S);
                    var words = UiLook.Label("passive", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    words.horizontalOverflow = HorizontalWrapMode.Wrap;
                    words.resizeTextForBestFit = true; words.resizeTextMinSize = 10; words.resizeTextMaxSize = 13;
                    rows.Add((tile, words));
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    bool on = i < list.Count;
                    rows[i].tile.rect.gameObject.SetActive(on); rows[i].words.gameObject.SetActive(on);
                    if (!on) continue;
                    float y = -32f - i * RowH;
                    rows[i].tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(S, S));
                    var (icon, line) = list[i];
                    int slash = icon != null ? icon.IndexOf('/') : -1;
                    var group = UiIcons.Group.Controls; string kind = icon;
                    if (slash > 0 && System.Enum.TryParse<UiIcons.Group>(icon.Substring(0, slash), out var g)) { group = g; kind = icon.Substring(slash + 1); }
                    UiIcons.Apply(rows[i].tile.pic, group, kind, UiKit.Gold);
                    rows[i].words.text = line;
                    rows[i].words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + S + 10, y), new Vector2(-(26 + S + 10) - 26, S + 2));
                }
                height = list.Count == 0 ? 0f : 32f + list.Count * RowH + 4f;
                rect.sizeDelta = new Vector2(0, height);
                rect.gameObject.SetActive(list.Count > 0);
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) { }
        }

        // ----- Against (19 Nov, Yassine: from content only): the monsters it hits hard and the ones it barely scratches, as pictures,
        // from content's "vs" (strong 1.5 or more, weak 0.5 or less), then content's counter line and, from its feeds, what an ammo changes.
        sealed class CounterSection : Section
        {
            const float S = 26f, LabelW = 70f;
            string feedTip;   // what an ammo with its own "vs" changes, on the Strong label's tip
            public readonly RectTransform rect;

            public CounterSection(ThingCard card, RectTransform parent, string kind)
            {
                var row = ContentData.Building(kind);
                var vs = MiniJson.Obj(row, "vs");
                rect = UiKit.Rect("against", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 10));
                UiLook.Section(rect, "Against", -4, W - 40);
                var feedLines = new List<string>();
                var feeds = MiniJson.Obj(row, "feeds");
                if (feeds != null)
                    foreach (var f in feeds)
                    {
                        var up = CounterPlan.Strong(MiniJson.Obj(f.Value as Dictionary<string, object>, "vs"));
                        if (up.Count > 0) feedLines.Add("With " + card.catalog.ItemName(f.Key) + ": strong against " + string.Join(", ", CounterPlan.MonstersOf(ContentData.Enemies, up).ConvertAll(card.catalog.EnemyName)));
                    }
                feedTip = feedLines.Count > 0 ? string.Join("\n", feedLines) : null;
                float y = 32f;
                y = Row(card, "Strong", CounterPlan.MonstersOf(ContentData.Enemies, CounterPlan.Strong(vs)), UiKit.Good, y);
                y = Row(card, "Weak", CounterPlan.MonstersOf(ContentData.Enemies, CounterPlan.Weak(vs)), UiKit.Bad, y);
                var lines = new List<string>();
                string counter = MiniJson.Str(row, "counter");
                bool dome = CounterPlan.WeakUnderDome(row);
                if (!string.IsNullOrEmpty(counter) || dome) lines.Add(((counter ?? "") + (dome ? " Weak under a dome." : "")).Trim());
                if (lines.Count > 0)
                {
                    var t = UiLook.Label("counter", rect, string.Join("\n", lines), 13, UiLook.Muted, TextAnchor.UpperLeft);
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -y), new Vector2(-52, 10));
                    float h = 4f;   // about 46 letters a line at this size and width
                    foreach (var ln in lines) h += 17f * Mathf.Max(1, Mathf.CeilToInt(ln.Length / 46f));
                    t.rectTransform.sizeDelta = new Vector2(-52, h);
                    y += h + 4f;
                }
                height = y + 6f;
                rect.sizeDelta = new Vector2(0, height);
            }

            float Row(ThingCard card, string word, List<string> kinds, Color tint, float y)
            {
                if (kinds.Count == 0) return y;
                var l = UiLook.Label(word, rect, word, 14, tint, TextAnchor.MiddleLeft, true);
                l.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -y), new Vector2(LabelW, S));
                if (word == "Strong" && feedTip != null) { l.raycastTarget = true; string tip = feedTip; UiKit.AddTip(l.gameObject, () => tip); l.text = word + " *"; }
                int fit = Mathf.FloorToInt((W - 52 - LabelW) / (S + 4f));
                for (int i = 0; i < kinds.Count && i < fit; i++)
                {
                    string k = kinds[i];
                    var tile = UiLook.MakeTile(rect, S);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + LabelW + i * (S + 4f), -y), new Vector2(S, S));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Enemies, k, card.catalog.EnemyColor(k));
                    tile.fill.raycastTarget = true;
                    UiKit.AddTip(tile.rect.gameObject, () => card.catalog.EnemyName(k));
                }
                return y + S + 4f;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) { }
        }

        // ----- Focus first: the tower's target rules and focus words as picture buttons, the lit one framed -----
        sealed class FocusSection : Section
        {
            const float S = 40f;
            public readonly RectTransform rect;
            readonly UiLook.Tile[] tiles = new UiLook.Tile[FocusPlan.TowerRow.Length];
            string shownFocus;

            public string PictureKeys { get { var sb = new System.Text.StringBuilder(); foreach (var t in tiles) sb.Append(FocusSlots.PictureKey(t.rect)).Append('|'); return sb.ToString(); } }   // shots
            public FocusSection(ThingCard card, RectTransform parent)
            {
                height = 34f + S + 12f;
                rect = UiKit.Rect("focus", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Focus first", -4, W - 40);
                int n = FocusPlan.TowerRow.Length;
                float step = S + 6f, x0 = -(n - 1) * step / 2f;
                for (int i = 0; i < n; i++)
                {
                    var (ri, word) = FocusPlan.TowerRow[i];
                    var tile = UiLook.MakeTile(rect, S);
                    tile.rect.name = FocusSlots.Name(i);   // the shots press them by name
                    tile.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -34), new Vector2(S, S));
                    tile.pic.gameObject.SetActive(false);
                    var btn = tile.rect.gameObject.AddComponent<Button>();
                    btn.targetGraphic = tile.fill;
                    tile.fill.raycastTarget = true;
                    if (ri >= 0)
                    {
                        var rule = (UiTargetRule)ri;
                        // A rule clears a focus the tower had, so one slot is lit at a time.
                        btn.onClick.AddListener(() => { if (!string.IsNullOrEmpty(shownFocus)) card.OnFocus?.Invoke(card.shownId, null); card.OnRule?.Invoke(card.shownId, rule); });
                        FocusSlots.Picture(tile.rect, i);
                        int slot = i;
                        UiKit.AddTip(tile.rect.gameObject, () => FocusSlots.Tip(slot));
                    }
                    else
                    {
                        btn.onClick.AddListener(() => card.OnFocus?.Invoke(card.shownId, FocusPlan.Click(shownFocus, word)));
                        FocusSlots.Picture(tile.rect, i);
                        int slot = i;
                        UiKit.AddTip(tile.rect.gameObject, () => FocusSlots.Tip(slot) + ". Click again to clear");
                    }
                    tiles[i] = tile;
                }
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) => Set(b.targetRule, b.focus);

            // A tower's or a unit's rule and focus word: the one lit.
            public void Set(UiTargetRule rule, string focus)
            {
                shownFocus = focus;
                int lit = FocusPlan.TowerLit((int)rule, focus);
                for (int i = 0; i < tiles.Length; i++) tiles[i].ring.enabled = i == lit;
            }
        }
    }
}
