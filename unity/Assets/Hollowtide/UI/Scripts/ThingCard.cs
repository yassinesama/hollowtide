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
    public partial class ThingCard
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
        string wideAction = "upgrade";   // the wide button above the bottom row: the one Upgrade, or the base's Level up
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
        public const float Foot = 8f;   // its foot over the screen's bottom edge in the game (a film lifts it over the play bar)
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
        // The hero (19 Nov): a press of one of his buttons (bow, sword, call, letgo), sent through HeroControls.
        public System.Action<string> OnHero;
        RectTransform heroBox;
        readonly (UiLook.Tile tile, Text words)[] carry = new (UiLook.Tile, Text)[2];
        readonly Dictionary<string, UiLook.Tile> heroTiles = new Dictionary<string, UiLook.Tile>();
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
            root.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(8, Foot), new Vector2(W, 400));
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
            // 20 Nov, his review: the next step's picture on the button (its own model's, else the building's), and on hover each
            // number now, the gain in green and the result ("Damage a shot 25 +3 = 28").
            upgradePic = UiKit.Image("next picture", upgrade.transform, Color.white);
            upgradePic.raycastTarget = false; upgradePic.preserveAspect = true;
            upgradePic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(26, 26));
            UiKit.AddTip(upgrade.gameObject, () => upgradeTip);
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
            UiKit.OnHover(gateButton.gameObject, () => gateHover = true, () => gateHover = false);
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

        Image upgradePic; string upgradeTip;
        public string UpgradeTip => upgradeTip;   // shots: the hover words of the Upgrade button
        public Vector2? UpgradeOnScreen => upgrade.gameObject.activeInHierarchy ? Spotlight.ScreenRect((RectTransform)upgrade.transform).center : (Vector2?)null;

        // The next step's picture and the hover words, from the ladder's one reader (the bar row's steps) and the tower's numbers.
        void UpgradeLook(UiBuilding b, BarRow row, bool known)
        {
            int lvl = TowerLevelPlan.Level(b.level, b.stone);
            var next = row.NextStep(lvl, b.tier);
            upgradeTip = null;
            upgradePic.enabled = false;
            if (next == null) return;
            var pic = UiIcons.Get(UiIcons.Group.Buildings, LadderPlan.PictureOf(b.kind, next), false) ?? UiIcons.Get(UiIcons.Group.Buildings, b.kind);   // a step with no model of its own: the building's
            upgradePic.enabled = pic != null;
            if (pic != null) upgradePic.sprite = pic;
            var cur = row.CurrentStep(lvl, b.tier);
            // An unfed tower (20 Nov uiscreens: the game says 0 damage with no ammo, so the hover had only Health): its first ammo's
            // damage from content's feed, times the step it stands on.
            float dmg = known ? stats.damagePerShot : 0f;
            if (dmg <= 0f) foreach (var item in row.eats) if (row.damage.TryGetValue(item, out var d) && d > 0f) { dmg = d * (cur?.damageScale ?? 1f); break; }
            var gains = LadderPlan.Gains(cur, next, dmg, known ? stats.maxShotsPerMinute : 0f, known && stats.range > 0 ? stats.range : row.range, b.maxHp); if (known) gains.AddRange(LadderPlan.RateGains(stats.rates.ConvertAll(r => (catalog.ItemName(r.item), r.ratedMadePerMinute, r.nextRatedMadePerMinute))));   // FTT-488: top output now and after
            var lines = new List<string> { LadderPlan.Label(next) };
            foreach (var g in gains) lines.Add(LadderPlan.Line(g, GainColour));
            upgradeTip = string.Join("\n", lines);
        }
        const string GainColour = "#7fd36b";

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
            UpgradeLook(b, row, known);
            bool producer = (row.recipes.Count > 0 || row.workRadius > 0f) && !tower;
            Layout(producer, b.paused || b.stall == "paused", shown.height, false);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        // A wall or gate piece (18 Nov evening, sim rules 40 and 41): its health, its level of four, how to mend it, the next level's
        // step price as pictures with have and need, Upgrade, Repair (R) and Take down.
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
            note.text = PileList.StockNote(words, catalog.pileOrder, pile, catalog.ItemName);   // FTT-511: the whole stock, under the note
            note.rectTransform.sizeDelta = new Vector2(-44, 74 + 20f * PileList.StockLines(catalog.pileOrder.FindAll(k => pile != null && pile(k) > 0).Count));
            Layout(false, false, note.rectTransform.sizeDelta.y + 6f, false, "grow");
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

        // A belt tile (26 Nov, FTT-251, his ask: the belt card in the same design as the building cards): its step of the belt row's
        // ladder, what that step gives, then Upgrade (the whole selected run, all or nothing, FTT-290) and Take down, with their prices as the other cards show
        // them. The buttons' states and prices come from the selection panel, which keeps working behind the card.
        public void ShowBelt(UiBelt t, BarRow row)
        {
            Plain(t.id, "belt " + t.id);
            var cur = BeltCardPlan.Current(row?.steps, t.tier);
            int stepsInLadder = row != null ? row.steps.Count : 0;
            title.text = BeltCardPlan.Title(row != null ? row.label : "Belt", cur).ToUpperInvariant();
            healthBack.SetActive(false);
            healthText.text = "";
            levelText.text = stepsInLadder > 0 ? "Step " + t.tier + " of " + stepsInLadder : "";
            if (t.elevator)   // FTT-385: its life, what it carries and which way, from the numbers the bridge sent
            {
                title.text = ElevatorCardPlan.Title(ElevatorCardPlan.PlainLabel, cur).ToUpperInvariant();
                note.text = ElevatorCardPlan.Life(t.hp, t.maxHp) + ". " + ElevatorCardPlan.Rate(t.itemsPerSecond) + ".\n" + ElevatorCardPlan.Way(t.elevatorUp) + ".";
                note.rectTransform.sizeDelta = new Vector2(-44, 50);
                Layout(false, false, 56f, false);
                return;
            }
            note.text = BeltCardPlan.Life(cur) + ". " + BeltCardPlan.SpeedLine(catalog.beltTop, t.tier, cur) + ".\n" + BeltCardPlan.Burn(cur) + BeltCardPlan.NextTail(catalog.beltTop, t.tier) + ".";   // FTT-488
            note.rectTransform.sizeDelta = new Vector2(-44, 50);
            Layout(false, false, 56f, false);
        }

        // A laid trap row: its uses left,the way its stakes point (its gold arrow shows on the map while selected), Take down.
        public void ShowTrap(UiTrap t, BarRow row)
        {
            Plain(t.id, "trap " + t.id);
            title.text = (row != null ? row.label : t.kind).ToUpperInvariant();
            // Its uses left as the health bar, green to red as it wears.
            healthBack.SetActive(t.maxCharges > 0);
            if (t.maxCharges > 0) { SetHealth(t.charges, t.maxCharges); healthText.text = t.charges + " / " + t.maxCharges + " uses"; } else healthText.text = "";
            levelText.text = "";
            string way = t.facing >= 0 ? "The stakes point " + CompassPlan.SideWord(t.facing) + "." : "";
            note.text = ((row != null ? AboutPlan.Summary(row.hint) : "") + (way.Length > 0 ? "\n" + way : "")).Trim();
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
            attack.gameObject.SetActive(canAttack && CardPlan.Shows("attack", Film));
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
        // one in hand lit, Tab swaps), Call (C), Let go (V). About half the old card, and narrower.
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
            gateButton.gameObject.SetActive(CardPlan.Shows("gate", Film));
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
            turnButton.gameObject.SetActive(CardPlan.Shows("turn", Film));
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
            upgradeTip = null; upgradePic.enabled = false;   // a wall, a ruin or the base: no step picture, no gains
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
            bool infoSays = !Maker(row) && !tower && !Gatherer(b, row) || Barracks(row);
            if (infoSays) { var inf = new InfoSection(this, d.rect, row); Add(inf, inf.rect); }
            { var ab = new AboutSection(d.rect, row, !infoSays); if (ab.height > 0f) Add(ab, ab.rect); }   // 1 Dec: the description, its facts as icons
            if (tower)
            {
                var a = new AmmoSection(this, d.rect, b, row); Add(a, a.rect);
                var n = new TowerNumbers(this, d.rect); Add(n, n.rect);
                if (RangeOn) { var rc = new RangeSection(this, d.rect); Add(rc, rc.rect); }
                if (row.hasTargetRule) { var fs = new FocusSection(this, d.rect); Add(fs, fs.rect); }
                if (catalog.TowerVs(b.kind) != null) { var cs = new CounterSection(this, d.rect, b.kind); Add(cs, cs.rect); }
            }
            var passives = ContentData.Passives(b.kind);
            if (passives.Count > 0) { var ps = new PassiveSection(d.rect); ps.Set(passives); Add(ps, ps.rect); }
            d.height = y;
            d.rect.sizeDelta = new Vector2(0, y);
            return d;
        }

        // Body, then the price and the upgrade, then the bottom row; the card grows upward from its docked foot.
        // The next step's price above Upgrade; for a ruin Restore's price, Restore itself staying in the bottom row with its R.
        void Layout(bool producer, bool paused, float bodyH, bool ruin, string main = "upgrade")
        {
            float y = HeadH + bodyH + 6f;
            wideAction = main;
            var up = ruin ? ActionState?.Invoke("rebuild") ?? (null, false, false) : ActionState?.Invoke(main) ?? (null, false, false);
            var info = ruin ? (Restore != null ? Restore() : (null, null, null, false)) : (Upgrade != null ? Upgrade() : (null, null, null, false));
            bool showUp = up.active && !string.IsNullOrEmpty(up.text) && CardPlan.Shows(main, Film);
            bool priced = showUp && info.price != null && info.price.Count > 0;
            // A hurt building's Repair (sim RepairBuilding): its price as pictures above, its button in the bottom row with R.
            var rep = ActionState?.Invoke("rebuild") ?? (null, false, false);
            var rinfo = Restore != null ? Restore() : (null, null, null, false);
            bool repPriced = !ruin && rep.active && rinfo.price != null && rinfo.price.Count > 0 && CardPlan.Shows("rebuild", Film);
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
            pause.gameObject.SetActive(producer && CardPlan.Shows("pause", Film));
            if (pause.gameObject.activeSelf)
            {
                shownPaused = paused;
                pauseText.text = shownPaused ? "Resume" : "Pause";
                row1.Add(pause.GetComponent<RectTransform>());
            }
            foreach (var a in actions)
            {
                var st = ActionState != null ? ActionState(a.id) : (null, false, false);
                bool on = st.active && !string.IsNullOrEmpty(st.text) && CardPlan.Shows(a.id, Film);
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
            {
                row1[i].Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18 + i * (bw + 8f), -y), new Vector2(bw, 30));
                // 26 Nov (his shot): a long word such as "Take down: too far: walk closer" ran out of its button over the next one. It shrinks and wraps inside.
                var words = row1[i].GetComponentInChildren<Text>();
                if (words != null) { words.resizeTextForBestFit = true; words.resizeTextMinSize = 8; words.resizeTextMaxSize = 13; words.horizontalOverflow = HorizontalWrapMode.Wrap; words.verticalOverflow = VerticalWrapMode.Truncate; }
            }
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

    }
}
