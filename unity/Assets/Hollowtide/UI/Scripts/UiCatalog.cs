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
        Stamp,      // drag a box to copy what is built, then stamp it elsewhere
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
        // A lumber camp works trees; a mine works rocks.
        public static bool WorksTrees(BarRow r) => r.kind == "lumber_camp";

        public string kind;          // the sim name: arrow_tower, belt, palisade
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
        // A lumber camp or mine works the trees or rocks inside this circle (metres); 0 for the rest.
        public float workRadius;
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
        // What upgrading it to stone costs (empty: it cannot be upgraded), and short notes after an
        // item it eats, like "1 = 10 arrows".
        public Dictionary<string, int> upgradeCost = new Dictionary<string, int>();
        public Dictionary<string, string> feedNote = new Dictionary<string, string>();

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
            r.upgradeCost = new Dictionary<string, int>(upgradeCost);
            r.feedNote = new Dictionary<string, string>(feedNote);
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
        public List<TechRow> techs = TechPlan.Defaults();
        // Rows with a higher ring than this do not appear on the bar (the sim's MaxRing, set by the bridge).
        public int maxRing = int.MaxValue;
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
        public List<BarRow> Members(string group) => rows.FindAll(r => r.group == group && InRun(r) && (stepBar == null ? BarKeyMap.InList(r.level, coreLevel) : Shows(r)));
        public List<string> MemberKinds(string group) => Members(group).ConvertAll(r => r.kind);
        // Every member of the group in this run, locked or not, in the catalog's order: the second number's list (16 Nov).
        public List<string> ChordKinds(string group) => rows.FindAll(r => r.group == group && InRun(r)).ConvertAll(r => r.kind);
        // "1 then 2" for a row, null when it has none.
        public string ChordOf(string kind) { var r = Row(kind); return r == null ? null : BarGroups.Chord(r.group, ChordKinds(r.group), kind); }

        // The unlocked member the group's button shows; null when nothing in it is open.
        public BarRow ShownRow(string group)
        {
            var kind = BarGroups.Current(group, MemberKinds(group), Unlocked, groupPick.TryGetValue(group, out var last) ? last : null);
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
        public bool InRun(BarRow r) => r.ring <= maxRing && (loaded.Count == 0 || r.mode != PlaceMode.Point || loaded.Contains(r.kind));
        public List<string> groups = new List<string>();
        public List<string> pileOrder = new List<string>();
        public Dictionary<string, Color> itemColors = new Dictionary<string, Color>();
        public Dictionary<string, string> itemNames = new Dictionary<string, string>();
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
        public List<string> unitKinds = new List<string>();
        // The maps the admin panel can restart on: (id the bridge understands, button label).
        public List<(string id, string label)> maps = new List<(string, string)>();
        // Boss enemies (content "boss": true): drawn first, bigger, with the word BOSS.
        public HashSet<string> bosses = new HashSet<string>();
        public bool IsBoss(string kind) => kind != null && bosses.Contains(kind);
        // One line under an enemy in the dusk preview, for the ones that need a warning.
        public Dictionary<string, string> enemyNotes = new Dictionary<string, string>();
        // A whole sentence the dusk banner shows as it is on the night this enemy comes, in place of its note (15 Nov, the ember drake).
        public Dictionary<string, string> duskWarnings = new Dictionary<string, string>();
        public int Ring(string kind) => kind != null && rings.TryGetValue(kind, out var r) ? r : 0;
        public bool Open(string kind) => Ring(kind) <= maxRing;
        public bool UnitOpen(string kind) => RunRing.HasUnit(Ring(kind), maxRing, rows.FindAll(r => loaded.Contains(r.kind)).ConvertAll(r => r.ring));

        public BarRow Row(string kind)
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].kind == kind) return rows[i];
            return null;
        }

        public Color ItemColor(string item) => item != null && itemColors.TryGetValue(item, out var c) ? c : new Color(0.6f, 0.6f, 0.6f);
        public string ItemName(string item) => item != null && itemNames.TryGetValue(item, out var n) ? n : (item ?? "").Replace('_', ' ');
        public Color EnemyColor(string kind) => kind != null && enemyColors.TryGetValue(kind, out var c) ? c : new Color(0.8f, 0.2f, 0.2f);
        public string EnemyName(string kind) => kind != null && enemyNames.TryGetValue(kind, out var n) ? n : (kind ?? "").Replace('_', ' ');

        // Turns a sim reason like not_enough_wood into words a player reads.
        public string ReasonText(string reason) => Words.Text(reason);

        // The same for a refusal about this thing: "busy" says which way it is going.
        public string ReasonText(string reason, UiState s, int id) => reason == "busy" ? ReasonWords.Busy(ComingDown(s, id)) : Words.Text(reason);
        public static bool ComingDown(UiState s, int id) => s.sites.Exists(x => x.id == id && x.down);
    }

    // This game's bar contents and colours. Placeholder costs, shift-content owns the real ones.
    public static class HollowtideCatalog
    {
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        public static UiCatalog Create()
        {
            var c = new UiCatalog();
            void Item(string id, string name, string col, bool inPile = true) { c.itemColors[id] = Hex(col); c.itemNames[id] = name; if (inPile) c.pileOrder.Add(id); }
            Item("wood", "wood", "#a0682f");
            Item("stone", "stone", "#9ca3af");
            Item("block", "blocks", "#aeb4bb");
            Item("iron_ore", "iron ore", "#8b4a2b");
            Item("iron", "iron", "#5b6b7d");
            Item("coal", "coal", "#2a2a2e");
            Item("copper", "copper", "#d9792b");
            Item("lapis", "lapis", "#2f5fd0");
            Item("silver", "silver", "#e5e7eb");
            Item("arrow", "arrows", "#c9a25a");
            Item("stone_arrow", "stone arrows", "#a3a8ad");   // content items.json, made by the mason line (9 Nov)
            Item("iron_arrow", "iron arrows", "#7f8fa3");
            Item("fire_arrow", "fire arrows", "#ef5a2a");
            Item("frost_crystal", "frost crystal", "#7fd8ff");
            Item("fire_pot", "fire pots", "#c2410c");
            Item("ice_pot", "ice pots", "#93c5fd");

            void Enemy(string id, string name, string col) { c.enemyColors[id] = Hex(col); c.enemyNames[id] = name; c.enemyOrder.Add(id); }
            Enemy("runner", "runners", "#e5e0d0");
            Enemy("bat", "bats", "#6b4f8a");
            Enemy("fire_elemental", "fire elementals", "#f97316");
            Enemy("ice_elemental", "ice elementals", "#60a5fa");
            Enemy("husk", "armoured husks", "#78716c");
            Enemy("ghost", "ghosts", "#c4b5fd");
            Enemy("golem", "golems", "#57534e");
            Enemy("rift_mother", "the rift mother", "#be185d");
            Enemy("ember_drake", "ember drakes", "#e8552b");   // the abbey's small fire breather (content 9af9d7d)

            c.unitKinds.AddRange(new[] { "archer", "knight", "pyromancer" });
            c.bosses.Add("rift_mother");
            c.maps.Add(("first", "First light (the game)"));
            c.maps.Add(("equilibrium", "Equilibrium world"));
            c.maps.Add(("abbey", "The abbey"));   // the bridge names every map from its "name" in content
            c.enemyNotes["rift_mother"] = "drops runners as she walks";
            // Words from content/NOTES.md "Lines for the UI tooltips", so they match the itch page.
            c.enemyNotes["ghost"] = "only fire and light hurt it";
            c.enemyNotes["husk"] = "only iron arrows hurt it";
            c.duskWarnings["ember_drake"] = "Something that breathes fire is coming. Wooden walls will burn, stone will hold";
            // Placeholder rings for the admin panel, the bridge overwrites them from content.
            foreach (var k in new[] { "copper", "silver", "frost_crystal", "fire_pot", "ice_pot", "iron_arrow", "fire_arrow", "iron_ore", "iron", "coal", "lapis" }) c.rings[k] = 1;
            foreach (var k in new[] { "bat", "fire_elemental", "ice_elemental", "husk", "ghost", "golem", "rift_mother" }) c.rings[k] = 1;
            foreach (var k in new[] { "archer", "knight" }) c.rings[k] = 2;
            c.rings["pyromancer"] = 3;

            c.ammoPer[("arrow_tower", "wood")] = ("arrows", 10);
            c.ammoPer[("arrow_tower", "stone")] = ("stone tips", 10);

            c.groups.AddRange(new[] { "Belts", "Gather", "Refine", "Store", "Towers", "Walls", "Tools" });

            BarRow R(string group, string kind, string label, string hint, string iconItem, params (string item, int n)[] cost)
            {
                var r = new BarRow { group = group, kind = kind, label = label, hint = hint, icon = c.ItemColor(iconItem) };
                foreach (var (item, n) in cost) r.cost[item] = n;
                c.rows.Add(r);
                return r;
            }

            var belt = R("Belts", "belt", "Belt", "Carries things. Drag to draw, R swaps the corner.", "wood", ("wood", 1));
            belt.mode = PlaceMode.Belt; belt.costIsPerMetre = true; belt.perMetre["wood"] = 0.5f;
            var junction = R("Belts", "belt_junction", "Junction", "Belts in on any side, belts out on any side, fair share.", "wood", ("wood", 1));
            junction.mode = PlaceMode.Junction; junction.height = 1f;
            // A junction with a front (8 Nov): the gold arrow, R turns it.
            var overflow = R("Belts", "belt_overflow", "Overflow junction", "Everything goes out the front, the rest only when the front is full. R turns the front.", "wood", ("wood", 1));
            overflow.mode = PlaceMode.Junction; overflow.height = 1f;
            // A belt that lays only over water (8 Nov): the same drag, blue where the game says yes.
            var water = R("Belts", "belt_water", "Water belt", "Lays only over water. Two wood, half a block and an iron a tile.", "wood", ("wood", 2), ("block", 1), ("iron", 1));
            water.mode = PlaceMode.Belt; water.costIsPerMetre = true; water.level = 3; water.perMetre["block"] = 0.5f;   // ring 1 (not in the first set below), level 3

            R("Gather", "lumber_camp", "Lumber camp", "Put it on trees. Makes wood.", "iron_ore", ("wood", 10), ("stone", 5));
            R("Gather", "mine", "Mine", "Put it on rocks. Makes stone, iron, coal, copper, lapis or silver.", "iron_ore", ("wood", 10), ("stone", 5));

            // Level 1, first in Refine (17 Nov: planks are back; without a row here it went to Tools and Refine read "Level 2").
            R("Refine", "sawmill", "Sawmill", "Two wood in, one plank out.", "plank", ("wood", 30));
            R("Refine", "mason", "Mason", "Two stone in, one block out. Blocks build the strong things.", "block", ("wood", 20));
            var comb = R("Refine", "combiner", "Combiner", "Two things in, one new thing out.", "arrow", ("wood", 15));
            R("Refine", "forge", "Iron forge", "Iron ore in, iron out.", "iron", ("stone", 15));
            R("Refine", "kiln", "Crystal kiln", "Lapis and coal in, frost crystal out.", "frost_crystal", ("stone", 15), ("coal", 5));
            R("Refine", "pot_maker", "Pot maker", "Stone and coal make fire pots, stone and lapis ice pots.", "fire_pot", ("stone", 20), ("wood", 5));

            var store = R("Store", "storehouse", "Storehouse", "Everything that arrives is yours to build with. It never comes back out on a belt.", "wood", ("wood", 20));
            store.showsPile = true;
            R("Store", "unloader", "Unloader", "Next to a storehouse. Pick one thing from your pile, it puts it on the belt.", "wood", ("wood", 12));
            var barracks = R("Store", "barracks", "Barracks", "Feed it by belt and it makes units. Right click sets the rally flag.", "iron", ("wood", 30), ("stone", 20));
            barracks.showsHopper = true; barracks.hasRally = true;

            void Tower(string kind, string label, string hint, string iconItem, params (string, int)[] cost)
            {
                var t = R("Towers", kind, label, hint, iconItem, cost);
                t.isTower = true; t.showsHopper = true; t.hasTargetRule = true; t.height = 4f;
            }
            Tower("arrow_tower", "Arrow tower", "Shoots arrows. Feed it wood: 1 wood makes 10 arrows. A runner dies to 2.", "wood", ("wood", 10));
            c.Row("arrow_tower").ringHints.Add((1, "Iron arrows hurt husks, fire arrows hurt ghosts."));
            // 17 Nov, Yassine on the abbey: "Still only one type of tower level 1": these had no row and went to Tools.
            Tower("ballista_mast", "Ballista", "Shoots heavy bolts far. Feed it wood.", "wood", ("wood", 40));
            Tower("flame_tower", "Flame tower", "Burns everything close to it. Feed it coal.", "coal", ("stone", 15), ("iron", 5));
            Tower("frost_tower", "Frost tower", "Slows and freezes. Feed it lapis, or frost crystal to freeze.", "lapis", ("stone", 15), ("iron", 5));
            c.Row("frost_tower").ringHints.Add((1, "Best against fire elementals and the boss's runners."));
            Tower("tesla_tower", "Lightning tower", "Lightning that jumps between enemies. Feed it copper.", "copper", ("stone", 20), ("iron", 10));
            Tower("holy_tower", "Light tower", "Hurts ghosts and mends walls near it. Feed it silver.", "silver", ("stone", 25), ("iron", 10));
            Tower("catapult", "Catapult", "Throws big rocks far. Feed it stone, or pots of fire or ice.", "stone", ("wood", 25), ("iron", 10));
            Tower("harpoon_pier", "Harpoon pier", "Shoots harpoons from the water's edge.", "wood", ("wood", 30));

            var pal = R("Walls", "palisade", "Wooden wall", "Cheap. Burns. Monsters must break it or walk round. Mend it with wood.", "wood", ("wood", 2));
            pal.mode = PlaceMode.Wall; pal.costIsPerMetre = true;
            var stone = R("Walls", "stone", "Stone wall", "Strong. Monsters must break it or walk round. Mend it with blocks.", "stone", ("stone", 3));
            stone.mode = PlaceMode.Wall; stone.costIsPerMetre = true;
            var gate = R("Walls", "gate", "Gate", "Your people pass, monsters do not. Mend it with wood.", "wood", ("wood", 10));
            gate.mode = PlaceMode.Gate; gate.height = 2f;
            // A stone line's own gate: the gate tool becomes it in that wall (sim, 8 Nov). Never on
            // the bar (no group), here so a selected one has its name; the bridge fills the rest from content.
            R("", "gate_stone", "Stone gate", "Your people pass, monsters do not. Mend it with blocks.", "stone", ("block", 5)).mode = PlaceMode.Gate;

            var dis = R("Tools", "dismantle", "Take down", "Removes a building, a belt, a wall or a tree. You get everything a building cost back, a tree gives nothing. Hold and sweep to take down a line.", "wood");
            dis.mode = PlaceMode.Dismantle; dis.icon = Hex("#b91c1c");
            var mend = R("Tools", "repair", "Repair", "Mends a damaged wall whole, paid from your pile. Hold and sweep to mend a whole line.", "wood");
            mend.mode = PlaceMode.Repair; mend.icon = Hex("#2f8f4e");
            var copy = R("Tools", "stamp", "Copy", "Drag a box over what you built, then stamp it somewhere else. Saved stamps stay for your next game.", "wood");
            copy.mode = PlaceMode.Stamp; copy.icon = Hex("#2f5fd0");

            // Placeholder card facts, as content had them on 4 Nov (the bridge reads the real ones).
            UiRecipe Rc() => new UiRecipe();
            foreach (var row in c.rows)
            {
                // Makers: in at the back (north at rotation 0), out at the front (south), as content
                // has it; the bridge fills the real sides.
                if (row.group == "Refine") { row.inSides = 1; row.outSides = 4; }
                switch (row.kind)
                {
                    case "lumber_camp": case "mine":
                        row.workRadius = 6f;   // placeholder; the bridge reads content "workRadius"
                        if (BarRow.WorksTrees(row)) row.makes.Add("wood");
                        else row.makes.AddRange(new[] { "stone", "iron_ore", "coal", "copper", "lapis", "silver" });
                        break;
                    case "mason": row.recipes.Add(Rc().In("stone", 2).Out("block", 1)); break;
                    case "forge": row.recipes.Add(Rc().In("iron_ore", 1).Out("iron", 1)); break;
                    case "kiln": row.recipes.Add(Rc().In("lapis", 1).In("coal", 1).Out("frost_crystal", 1)); break;
                    case "pot_maker": row.recipes.Add(Rc().In("stone", 1).In("coal", 1).Out("fire_pot", 1)); row.recipes.Add(Rc().In("stone", 1).In("lapis", 1).Out("ice_pot", 1)); break;
                    case "combiner":
                        row.recipes.Add(Rc().In("wood", 1).In("iron", 1).Out("iron_arrow", 2));
                        row.recipes.Add(Rc().In("wood", 1).In("coal", 1).Out("fire_arrow", 1));
                        row.recipes.Add(Rc().In("stone", 1).In("lapis", 1).Out("ice_pot", 1));
                        break;
                    case "barracks": row.recipes.Add(new UiRecipe { unit = "archer" }.In("wood", 5).In("iron", 5)); break;
                    case "storehouse": row.takesAnything = true; break;
                    case "outpost": row.sight = 14f; break;
                    case "arrow_tower":
                        row.eats.AddRange(new[] { "wood", "stone" }); row.shotsPerItem["wood"] = 10; row.shotsPerItem["stone"] = 10;
                        // No typed feed notes (12 Nov sweep): the card says "1 = N shots" from shotsPerItem, which
                        // the bridge reads from content; a typed "1 = 10 arrows" stayed when content changed.
                        row.upgradeCost["stone"] = 12;
                        break;
                    case "flame_tower": row.eats.AddRange(new[] { "coal", "fire_pot" }); break;
                    case "frost_tower": row.eats.AddRange(new[] { "lapis", "frost_crystal" }); break;
                    case "tesla_tower": row.eats.AddRange(new[] { "copper", "silver" }); break;
                    case "holy_tower": row.eats.Add("silver"); break;
                    case "catapult": row.eats.AddRange(new[] { "stone", "fire_pot", "ice_pot" }); break;
                }
            }

            // Placeholder ranges, from content on 4 Nov (the bridge reads "range", "minRange", "revealRadius").
            foreach (var (k, rg, mn) in new[] { ("arrow_tower", 18f, 0f), ("flame_tower", 10f, 0f), ("frost_tower", 14f, 0f), ("tesla_tower", 16f, 0f), ("holy_tower", 12f, 0f), ("catapult", 32f, 5f) })
            {
                var tr = c.Row(k);
                if (tr != null) { tr.range = rg; tr.minRange = mn; }
            }

            // Placeholder rings: the first playable is ring 0, everything else waits. The bridge
            // overwrites these from content.
            var first = new HashSet<string> { "belt", "belt_junction", "lumber_camp", "mine", "mason", "combiner", "storehouse", "unloader", "arrow_tower", "palisade", "dismantle", "repair", "stamp" };
            foreach (var row in c.rows) row.ring = first.Contains(row.kind) ? 0 : 1;
            return c;
        }
    }
}
