using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // How a bar button places its thing.
    public enum PlaceMode
    {
        Point,      // click once: a building
        Belt,       // click, drag, release: a belt line with 90 degree corners
        Wall,       // click, drag, release: a wall line with 90 degree corners
        Junction,   // click once, or drag a row: a junction, free sides, R changes nothing
        Gate,       // click once: a short wall piece of the gate kind
        Dismantle,  // click a thing to take it down, the pile gets the full cost back
        Repair,     // click a damaged wall to mend it whole from the pile
        UpgradeBelts, // press and sweep over belt tiles: each steps one up the belt's ladder, paid per tile (26 Nov, FTT-233)
        Stamp,      // drag a box to copy what is built, then stamp it elsewhere
        Trap,       // press and drag a straight row of up to 4 tiles: one PlaceTrap from the first tile to the last
    }

    // One row of the build bar. A new building is a new row, never a new button by hand.
    public class UiRecipe
    {
        public Dictionary<string, int> input = new Dictionary<string, int>(), output = new Dictionary<string, int>();
        public string unit;   // a barracks recipe makes a unit, not an item
        public UiRecipe In(string item, int n) { input[item] = n; return this; }
        public UiRecipe Out(string item, int n) { output[item] = n; return this; }
    }

    public class BarRow
    {
        // What its content row says about it (KindTraits): the answers the screens ask for, never its name.
        public KindTraits Traits => ContentData.Traits(kind);

        public string kind;          // the sim name: arrow_tower, belt, palisade
        public string contentKind;   // content's "kind": tower, extractor, refiner, outpost... (LoadBar, 17 Nov)
        public string label;         // what the button says
        public string group;         // Belts, Gather, Refine, Store, Towers, Walls, Tools
        public string hint;          // one line on the tooltip
        // Extra tooltip lines that only make sense once a ring is open (the items they name exist).
        public List<(int ring, string line)> ringHints = new List<(int, string)>();
        public Dictionary<string, int> cost = new Dictionary<string, int>();
        public bool costIsPerMetre;  // belts and walls cost so much per tile (the bridge sets this name)
        // Line prices can have decimals (belt 0.5 wood a tile). Filled for belts and walls.
        public Dictionary<string, float> perMetre = new Dictionary<string, float>();

        // What a line of this length costs, rounded up, as the sim charges it.
        public int LineCost(string item, float length) => StampBill.Shown(Rate(item) * length);
        public float Rate(string item) => perMetre.TryGetValue(item, out var r) ? r : (cost.TryGetValue(item, out var c) ? c : 0f);
        // The side of its footprint in tiles: 1, or 2, 3, 4 on the halved grid (DESIGN.md "The grid is halved").
        public int tiles = 1;
        // A gate's length in tile edges: content "width" (the sim's FixedLength), 3 when nothing says, as the sim.
        public int gateTiles;
        public int GateTiles => gateTiles > 0 ? gateTiles : 3;
        // The side of its footprint in world units, for the ghost. A belt or wall has its own width,
        // whatever the bridge sets for the row; the bridge sets the rest as tiles times the tile size.
        public float size
        {
            get => mode == PlaceMode.Belt ? PlacementTool.BeltWidth : mode == PlaceMode.Wall ? 0.5f : mode == PlaceMode.Gate ? GateTiles * PlacementTool.Tile : tiles * PlacementTool.Tile;
            set => tiles = Mathf.Max(1, Mathf.RoundToInt(value / PlacementTool.Tile));
        }
        public PlaceMode mode = PlaceMode.Point;
        // Take down, Repair, Upgrade belts and Copy: the UI's own tools, with no building behind them.
        public bool IsTool => mode == PlaceMode.Dismantle || mode == PlaceMode.Repair || mode == PlaceMode.UpgradeBelts || mode == PlaceMode.Stamp;
        public Color icon = Color.gray;
        public bool isTower;         // shows the empty hopper alarm at night and the fed percent
        public bool showsHopper;     // towers and barracks show their hopper count
        public bool showsPile;       // storehouses show the pile counter
        public bool hasTargetRule;   // towers: the target rule toggle when selected
        public bool hasRally;        // barracks: right click sets the rally flag when selected
        public float height = 2f;    // where the world counters sit above it
        public int level = 1;        // the core level that unlocks it (content "level", the bridge sets it)
        public int ring;             // the build ring it belongs to; rows above the catalog's maxRing are not shown at all
        // For the building card: its recipes (what goes in, what comes out, or a unit), what a
        // tower eats and how many shots one item gives, what an extractor makes, and whether it
        // takes anything (storehouse, Hearthfire). The bridge fills them from content.
        public List<UiRecipe> recipes = new List<UiRecipe>();
        public List<string> eats = new List<string>(), makes = new List<string>();
        public Dictionary<string, int> shotsPerItem = new Dictionary<string, int>();
        // A tower's damage a shot per ammo item (content's feed rows, the bridge fills it): the building card's numbers.
        public Dictionary<string, float> damage = new Dictionary<string, float>();
        public bool takesAnything;
        // A storehouse that keeps its own stock: one kind (the first that arrives, until it is empty), up to storeMax. The bridge fills both from the catalog row (rules 123).
        public bool holdsOneKind;
        public int storeMax;
        // A lumber camp or mine works the trees or rocks inside this circle (metres); 0 for the rest.
        public float workRadius;
        // A garrison barracks sends its soldiers at a monster inside this ring (metres, the row's alertTiles); 0 for the rest (FTT-311, the bridge fills it).
        public float alertRing;
        // How long the hero takes to build it, in seconds; 0 says nothing (the bridge fills it once the sim has it).
        public float buildSeconds;
        // Rings on the ghost: a tower's range (and the catapult's dead zone inside), what it lets
        // you see (revealRadius; shown for the outpost). 0 means no ring.
        public float range, minRange, sight;
        // The sides belts come in at and leave by, at rotation 0, in the sim's side bits (north 1, east 2,
        // south 4, west 8). A maker has one of each, back and front (8 Nov, Yassine); 0 means any side.
        public int inSides, outSides;
        // Its key (BarKeys): the letter, its KeyCode and where it sits in the name.
        public string key;
        public KeyCode keyCode;
        public int keyLetter = -1;
        // Short notes after an item it eats, like "1 = 10 arrows".
        public Dictionary<string, string> feedNote = new Dictionary<string, string>();
        // Its upgrade ladder, every step in order (the catalog's, through the bridge). What the card asks of it is in LadderPlan.
        public List<UiStep> steps = new List<UiStep>();
        public UiStep NextStep(int level, int tier) => LadderPlan.Next(steps, level, tier);
        public UiStep CurrentStep(int level, int tier) => LadderPlan.Current(steps, level, tier);
        public UiStep StepTo(string material) => LadderPlan.To(steps, material);

        // A separate row with the same contents: changing the copy's lists leaves this one alone.
        public BarRow Copy()
        {
            var r = (BarRow)MemberwiseClone();
            r.ringHints = new List<(int ring, string line)>(ringHints);
            r.cost = new Dictionary<string, int>(cost);
            r.perMetre = new Dictionary<string, float>(perMetre);
            r.recipes = new List<UiRecipe>(recipes);
            r.eats = new List<string>(eats);
            r.makes = new List<string>(makes);
            r.shotsPerItem = new Dictionary<string, int>(shotsPerItem);
            r.feedNote = new Dictionary<string, string>(feedNote);
            r.steps = new List<UiStep>(steps);
            return r;
        }
    }

    // Everything the UI needs to know about names and colours. The bridge can fill costs from
    // content/buildings.json; the default below has the contract's example numbers.
    public class UiCatalog
    {
        public List<BarRow> rows = new List<BarRow>();
        // The ember tree's twelve technologies. The defaults are DESIGN.md's; the bridge replaces
        // them from content/tech.json when content has it.
        public List<TechRow> techs = new List<TechRow>();   // content/tech.json, through the bridge
        public string heroAuraWords;   // content words.json heroAura.what: the hero card says it when set (18 Nov)
        public float heroBoostRadius = -1f, heroBoostPct = -1f;   // the hero's ring and how much faster towers in it fire (content, 18 Nov); -1 unknown
        public HashSet<string> liveEffects;   // the tech effects the game applies today (sim, 18 Nov); null: all of them
        // Rows with a higher ring than this do not appear on the bar (the sim's MaxRing, set by the bridge).
        public int maxRing = int.MaxValue;
        // FTT-488: the belt's top speed per step from the rules (World.BeltTopRate): index 0 the plain belt, then each tier; empty until the bridge fills it.
        public readonly List<(float perMinute, float tilesPerSecond)> beltTop = new List<(float perMinute, float tilesPerSecond)>();
        // Every building kind this run loaded (the sim's State.LoadedBuildings, filled by the bridge).
        // A building button whose kind is not here is not shown, so no button can name a kind the
        // game does not have. Empty: the game did not say (the fake test scene), every row shows.
        // Bump loadedVersion when it changes, and the bar is built again.
        public readonly HashSet<string> loaded = new HashSet<string>();
        public int loadedVersion;
        public int coreLevel = 1;   // the core's level now: higher rows wait off the bar
        public List<string> stepBar;   // First Night: what this step shows, null outside it
        public bool Shows(BarRow r) => InRun(r) && BarKeyMap.Shown(r.level, coreLevel) && BarKeyMap.OnStep(r.kind, stepBar);

        // The member each group last really placed (never a move). It outlives the bar, which is rebuilt on a level up.
        public readonly Dictionary<string, string> groupPick = new Dictionary<string, string>();
        public bool Unlocked(string kind) { var r = Row(kind); return r != null && Shows(r); }

        // What a group's list holds: the members unlocked and the next level's, grey. First Night's steps hide the rest.
        // 30 Nov (his words on the tutorial: "show it but only unlock what you want to be built"): a step's group lists its other members
        // too, grey (locked); only the step's own kinds are unlocked. A step that names no bar kind still shows no bar.
        public List<BarRow> Members(string group) => rows.FindAll(r => r.group == group && InRun(r) && BarKeyMap.InList(r.level, coreLevel));
        public List<string> MemberKinds(string group) => Members(group).ConvertAll(r => r.kind);
        // Every member of the group in this run, locked or not, in the catalog's order: the second number's list (16 Nov).
        public List<string> ChordKinds(string group) => rows.FindAll(r => r.group == group && InRun(r) && BarKeyMap.Shown(r.level, coreLevel)).ConvertAll(r => r.kind);   // only what shows (19 Nov)
        // "1 then 2" for a row, null when it has none.
        public string ChordOf(string kind) { var r = Row(kind); return r == null ? null : BarGroups.Chord(r.group, ChordKinds(r.group), kind); }

        // The unlocked member the group's button shows; null when nothing in it is open.
        public BarRow ShownRow(string group)
        {
            var kind = BarGroups.Current(group, MemberKinds(group), Unlocked, groupPick.TryGetValue(group, out var last) ? last : null, k => Row(k)?.level ?? 0);
            return kind != null ? Row(kind) : null;
        }

        // The same, or a grey member of the next level; null when the group has no member to show at all.
        public BarRow ButtonRow(string group)
        {
            var shown = ShownRow(group);
            if (shown != null) return shown;
            var members = Members(group);
            return members.Count > 0 ? members[0] : null;
        }

        // Is this row in this run at all, whatever the core's level?
        // The bar from content (17 Nov): every building and wall row made from content's entries, in bar order, under its
        // group's label ("?" when its group is missing or unknown); the UI's own tools go under the tools group. Hidden walls
        // (the stone gate the gate tool becomes) get a row off the bar so a selected one has its name. The bridge fills costs,
        // sizes and card facts on these rows after, as before.
        public void LoadBar(IList<BarEntry> entries, IList<BarGroup> barGroups)
        {
            var tools = rows.FindAll(r => r.IsTool);
            rows.Clear();
            string toolsLabel = BarPlan.ToolsLabel(barGroups);
            foreach (var e in BarPlan.Ordered(entries, barGroups)) rows.Add(RowFrom(e, BarPlan.GroupLabel(e, barGroups)));
            foreach (var t in tools) { t.group = toolsLabel; rows.Add(t); }
            foreach (var e in entries) if (e != null && e.wall && BarPlan.IsHidden(e)) rows.Add(RowFrom(e, ""));
            groups.Clear();
            groups.AddRange(BarPlan.GroupLabels(entries, barGroups));
            if (!groups.Contains(toolsLabel)) groups.Add(toolsLabel);
            // The number keys follow this order; the letters and the best first groups are content's too.
            var best = new List<string>();
            if (barGroups != null) foreach (var g in barGroups) if (g.bestFirst) best.Add(g.label ?? g.id);
            BarGroups.Load(groups, best);
            var keys = new List<(string, string)>();
            foreach (var e in entries) if (e != null && !string.IsNullOrEmpty(e.key)) keys.Add((e.name, e.key));
            BarKeyMap.LoadKeys(keys);
            BpPiece.JunctionKind = FreeJunction?.kind;   // a saved stamp's fork comes back as the bar's junction
        }

        static BarRow RowFrom(BarEntry e, string group)
        {
            var r = new BarRow { kind = e.name, contentKind = e.contentKind, label = e.label ?? e.name, hint = e.hint ?? "", group = group, level = e.level, ring = e.ring, icon = new Color(0.62f, 0.5f, 0.34f) };
            switch (BarPlan.ShapeOf(e))
            {
                case BarPlan.Shape.Belt: r.mode = PlaceMode.Belt; r.costIsPerMetre = true; break;
                case BarPlan.Shape.Junction: r.mode = PlaceMode.Junction; r.height = 1f; break;
                case BarPlan.Shape.Wall: r.mode = PlaceMode.Wall; r.costIsPerMetre = true; break;
                case BarPlan.Shape.Gate: r.mode = PlaceMode.Gate; r.height = 2f; break;
                case BarPlan.Shape.Trap: r.mode = PlaceMode.Trap; r.height = 0.4f; break;
            }
            // What the card and the tools do with it, from content's kind.
            switch (e.contentKind)
            {
                case "tower": r.isTower = true; r.showsHopper = true; r.hasTargetRule = true; r.height = 4f; break;
                case ContentWords.RoleStore: r.showsPile = true; break;   // what it takes (anything, or one kind up to a max) comes from the catalog row via the bridge
                case ContentWords.RoleBarracks: r.showsHopper = true; r.hasRally = true; break;
                case "refiner": r.inSides = 11; r.outSides = 4; break;   // 19 Nov: one out side, the other three take in   // the bridge fills the real sides
            }
            return r;
        }

        // Is this word the name of a row of the bar? A tutorial step allows a tool by its bare name (the belt).
        public bool IsBarKind(string word) => Row(word) != null;
        // The belt a plain belt command lays, the junction with free sides, the first wall of the bar: found by what their
        // rows say, for the places that need "the belt" or "a junction" without a building in hand.
        public BarRow PlainBelt => rows.Find(r => r.mode == PlaceMode.Belt && r.Traits.placement == null);
        public BarRow FreeJunction => rows.Find(r => r.mode == PlaceMode.Junction && !r.Traits.front);
        public BarRow FirstWall => rows.Find(r => r.mode == PlaceMode.Wall);
        // A building the hero loads from and unloads into: its row keeps the pile.
        public bool IsStore(string kind) => Row(kind)?.showsPile == true;

        // A gate is made from a wall's card, never placed (19 Nov, Yassine, "like in Age of Mythology"): no gate row on the bar.
        public bool InRun(BarRow r) => r.mode != PlaceMode.Gate && r.ring <= maxRing && (loaded.Count == 0 || r.mode != PlaceMode.Point || loaded.Contains(r.kind));
        public List<string> groups = new List<string>();
        public List<string> pileOrder = new List<string>();
        public Dictionary<string, Color> itemColors = new Dictionary<string, Color>();
        public Dictionary<string, string> itemNames = new Dictionary<string, string>();
        // Each item's group in the pickers (raw, refined, ammo, other), from its content row (PileList.GroupFor).
        public Dictionary<string, PileList.Group> itemGroups = new Dictionary<string, PileList.Group>();
        public Dictionary<string, Color> enemyColors = new Dictionary<string, Color>();
        public Dictionary<string, string> enemyNames = new Dictionary<string, string>();
        ReasonWords words;
        public ReasonWords Words => words ??= new ReasonWords(ItemName);
        // What one item makes inside a tower: ("arrow_tower", "wood") -> ("arrows", 10), so the hero
        // panel can say "10 wood = 100 arrows". The bridge may overwrite it from content.
        public Dictionary<(string tower, string item), (string shots, int per)> ammoPer = new Dictionary<(string, string), (string, int)>();
        // The ring of each item, enemy and unit kind, for the admin panel. Missing means ring 0.
        public Dictionary<string, int> rings = new Dictionary<string, int>();
        public List<string> enemyOrder = new List<string>();
        public Dictionary<string, UiBookEnemy> bookEnemies = new Dictionary<string, UiBookEnemy>();   // the book's monster pages, world fills them from content (18 Nov)
        public List<string> unitKinds = new List<string>();
        // The maps the admin panel can restart on: (id the bridge understands, button label).
        public List<(string id, string label)> maps = new List<(string, string)>();
        // Boss enemies (content "boss": true): drawn first, bigger, with the word BOSS.
        public HashSet<string> bosses = new HashSet<string>();
        public bool IsBoss(string kind) => kind != null && bosses.Contains(kind);
        // One line under an enemy in the dusk preview, for the ones that need a warning.
        public Dictionary<string, string> enemyNotes = new Dictionary<string, string>();
        // A whole sentence the dusk banner shows as it is on the night this enemy comes, in place of its note (15 Nov, the ember drake).
        public int Ring(string kind) => kind != null && rings.TryGetValue(kind, out var r) ? r : 0;
        public bool Open(string kind) => Ring(kind) <= maxRing;
        public bool UnitOpen(string kind) => RunRing.HasUnit(Ring(kind), maxRing, rows.FindAll(r => loaded.Contains(r.kind)).ConvertAll(r => r.ring));

        public BarRow Row(string kind)
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].kind == kind) return rows[i];
            return null;
        }

        // One item as the rules read it (21 Nov, check B5c: the bridge hands every item in, in content's order; the screens read no
        // items.json). colorHex null: the grey every unknown item gets. Its picker group: raw, junk, fed to a building, else refined.
        public void AddItem(string id, string name, string colorHex, bool raw, bool junk, bool fed)
        {
            if (id == null) return;
            if (!itemNames.ContainsKey(id)) pileOrder.Add(id);
            itemNames[id] = name ?? id.Replace('_', ' ');
            itemColors[id] = ContentData.Colour(colorHex, new Color(0.6f, 0.6f, 0.6f));
            itemGroups[id] = PileList.GroupFor(raw, junk, fed);
        }
        // One monster (21 Nov, check B5c), handed in by the bridge in the rules' order: its class is the rules' (the strong and weak
        // lines go by it); its plural, colour and counter line are words only the screens use (its KindTraits, which the bridge
        // hands in first).
        public void AddEnemy(string id, string cls)
        {
            if (id == null) return;
            if (!enemyOrder.Contains(id)) enemyOrder.Add(id);
            if (cls != null) enemyClass[id] = cls;
            var e = ContentData.Traits(id);
            enemyNames[id] = e.plural ?? e.displayName ?? id.Replace('_', ' ');
            enemyColors[id] = ContentData.Colour(e.colour, new Color(0.7f, 0.3f, 0.3f));
            string counter = e.counter;
            if (!string.IsNullOrEmpty(counter)) enemyNotes[id] = counter;
        }
        public Dictionary<string, string> enemyClass = new Dictionary<string, string>();
        public string EnemyClass(string kind) => kind != null && enemyClass.TryGetValue(kind, out var c) ? c : null;
        public bool IsEnemy(string kind) => kind != null && enemyNames.ContainsKey(kind);
        // The monster that stands for its family where a screen needs one picture: the rules' first, their first that flies.
        public string FirstEnemy => enemyOrder.Count > 0 ? enemyOrder[0] : null;
        public string FirstFlyer => enemyOrder.Find(k => bookEnemies.TryGetValue(k, out var e) && e.flies);
        // A tower's multiplier per monster class (the rules' "vs", every class listed, 1 where the row writes none); only towers that
        // fight are here. Each ammo's own where it differs from the tower's (null where it is the tower's), in the order the row lists
        // them. Towers that pierce domes. All from the rules (21 Nov, B5c).
        public Dictionary<string, Dictionary<string, double>> towerVs = new Dictionary<string, Dictionary<string, double>>();
        public Dictionary<string, List<(string item, Dictionary<string, double> vs)>> feedVs = new Dictionary<string, List<(string, Dictionary<string, double>)>>();
        public HashSet<string> piercesDome = new HashSet<string>();
        public Dictionary<string, double> TowerVs(string kind) => kind != null && towerVs.TryGetValue(kind, out var v) ? v : null;
        public bool IsItem(string id) => id != null && itemNames.ContainsKey(id);
        public string FirstItem => pileOrder.Count > 0 ? pileOrder[0] : null;

        public Color ItemColor(string item) => item != null && itemColors.TryGetValue(item, out var c) ? c : new Color(0.6f, 0.6f, 0.6f);
        public string ItemName(string item) => item != null && itemNames.TryGetValue(item, out var n) ? n : (item ?? "").Replace('_', ' ');
        public Color EnemyColor(string kind) => kind != null && enemyColors.TryGetValue(kind, out var c) ? c : new Color(0.8f, 0.2f, 0.2f);
        public string EnemyName(string kind) => kind != null && enemyNames.TryGetValue(kind, out var n) ? n : (kind ?? "").Replace('_', ' ');

        // Turns a sim reason like not_enough_wood into words a player reads.
        public string ReasonText(string reason) => Words.Text(reason);

        // The same for a refusal about this thing: "busy" says which way it is going; "at_limit" for a kind with a cap says how
        // many stand ("4 of 4 built, grow the fire for more").
        public string ReasonText(string reason, UiState s, int id, string kind = null) =>
            reason == "busy" ? ReasonWords.Busy(ComingDown(s, id))
            : reason == "at_limit" && kind != null && s.buildCaps.TryGetValue(kind, out var c) && c.cap >= 0 ? ReasonWords.CapFull(c.have, c.cap, c.next)
            : Words.Text(reason);
        public static bool ComingDown(UiState s, int id) => s.sites.Exists(x => x.id == id && x.down);
    }

    // This game's bar contents and colours. Placeholder costs, shift-content owns the real ones.
    public static class HollowtideCatalog
    {
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        public static UiCatalog Create()
        {
            var c = new UiCatalog();
            // Items, monsters, their counter lines and ammo come from content's files (19 Nov, one source rule): nothing typed here.
            // 21 Nov (check B5c): the bridge hands them all in from the rules' one reading of content (AddItem, AddEnemy, ammoPer).
            // 26 Nov (FTT-266): no map is typed here; the bridge lists every map in content/maps (UiGameBridge.Catalog, TestMaps).

            c.groups.Add("Tools");   // the rest from content/bar.json (LoadBar)

            BarRow R(string group, string kind, string label, string hint, string iconItem, params (string item, int n)[] cost)
            {
                var r = new BarRow { group = group, kind = kind, label = label, hint = hint, icon = c.ItemColor(iconItem) };
                foreach (var (item, n) in cost) r.cost[item] = n;
                c.rows.Add(r);
                return r;
            }

            // The buildings on the bar come from content only (17 Nov, Yassine: "No handwritten plz, have a group based
            // logic"): the bridge calls LoadBar with content's buildings and content/bar.json's groups. Only the UI's own
            // tools are here.
            var dis = R("Tools", BarKeyMap.TakeDownTool, "Take down", "Removes a building, a belt, a wall or a tree. You get everything a building cost back, a tree gives nothing. Hold and sweep to take down a line.", "wood");
            dis.mode = PlaceMode.Dismantle; dis.icon = Hex("#b91c1c");
            var mend = R("Tools", "repair", "Repair", "Mends a damaged wall whole, paid from your pile. Hold and sweep to mend a whole line.", "wood");
            mend.mode = PlaceMode.Repair; mend.icon = Hex("#2f8f4e");
            var steps = R("Tools", "upgrade_belts", "Upgrade belts", "Steps belts one level up, paid per tile. Hold and sweep over a line of belts.", "wood");
            steps.mode = PlaceMode.UpgradeBelts; steps.icon = Hex("#b7791f");
            var copy = R("Tools", "stamp", "Copy", "Drag a box over what you built, then stamp it somewhere else. Saved stamps stay for your next game.", "wood");
            copy.mode = PlaceMode.Stamp; copy.icon = Hex("#2f5fd0");

            return c;
        }
    }
}
