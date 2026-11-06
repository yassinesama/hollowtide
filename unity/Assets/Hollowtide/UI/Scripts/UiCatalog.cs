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
        Splitter,   // click once: a splitter
        Gate,       // click once: a short wall piece of the gate kind
        Dismantle,  // click a thing to take it down, the pile gets the full cost back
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
        // A lumber camp works trees; a mine (or the old one-kind drill named Mine) works rocks.
        public static bool WorksTrees(BarRow r) => r.kind == "lumber_camp" || (r.kind == "drill" && r.label.StartsWith("Lumber"));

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
        public int LineCost(string item, float length) => Mathf.CeilToInt(Rate(item) * length - 0.0001f);
        public float Rate(string item) => perMetre.TryGetValue(item, out var r) ? r : (cost.TryGetValue(item, out var c) ? c : 0f);
        // The side of its footprint in world units, for the ghost. With tiles every built thing is one
        // tile; a belt or wall has its own width, whatever the bridge sets for the row.
        float sizeSet = 2f;
        public float size
        {
            get => !PlacementTool.OneTile ? sizeSet : mode == PlaceMode.Belt ? 0.6f * PlacementTool.Tile : mode == PlaceMode.Wall ? 0.5f : PlacementTool.Tile;
            set => sizeSet = value;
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
        public bool unbreakable;     // a wall that cannot fall: a small lock on its button
        // Sides where items go in and come out, at rotation 0: "north", "east", "south", "west".
        // Rotating the building turns them. From content's "inputs" and "outputs".
        public List<string> inputs = new List<string>(), outputs = new List<string>();
        // For the building card: its recipes (what goes in, what comes out, or a unit), what a
        // tower eats and how many shots one item gives, what an extractor makes, and whether it
        // takes anything (storehouse, Hearthfire). The bridge fills them from content.
        public List<UiRecipe> recipes = new List<UiRecipe>();
        public List<string> eats = new List<string>(), makes = new List<string>();
        public Dictionary<string, int> shotsPerItem = new Dictionary<string, int>();
        public bool takesAnything;
        // A lumber camp or mine works the trees or rocks inside this circle (metres); 0 for the rest.
        public float workRadius;
        // Rings on the ghost: a tower's range (and the catapult's dead zone inside), what it lets
        // you see (revealRadius; shown for the outpost). 0 means no ring.
        public float range, minRange, sight;
        // Its key (BarKeys): the letter, its KeyCode, where it sits in the name, and a tower's 1 to 6.
        public string key;
        public KeyCode keyCode;
        public int keyLetter = -1, towerDigit;
        // What upgrading it to stone costs (empty: it cannot be upgraded), and short notes after an
        // item it eats, like "1 = 10 arrows".
        public Dictionary<string, int> upgradeCost = new Dictionary<string, int>();
        public Dictionary<string, string> feedNote = new Dictionary<string, string>();

        public static int SideAngle(string side) => side == "east" ? 0 : side == "north" ? 90 : side == "west" ? 180 : 270;
        // A side after the building is turned: rotation goes clockwise seen from above (90 takes
        // north to east), while side angles count counter clockwise from east, so it subtracts.
        public static int Turned(string side, int rotation) => ((SideAngle(side) - rotation) % 360 + 360) % 360;
        public bool Gives => outputs.Count > 0;
        public bool Takes => inputs.Count > 0;
    }

    // Everything the UI needs to know about names and colours. The bridge can fill costs from
    // content/buildings.json; the default below has the contract's example numbers.
    public class UiCatalog
    {
        public List<BarRow> rows = new List<BarRow>();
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
        // Is this row in this run at all, whatever the core's level?
        public bool InRun(BarRow r) => r.ring <= maxRing && (loaded.Count == 0 || r.mode != PlaceMode.Point || loaded.Contains(r.kind));
        public List<string> groups = new List<string>();
        public List<string> pileOrder = new List<string>();
        public Dictionary<string, Color> itemColors = new Dictionary<string, Color>();
        public Dictionary<string, string> itemNames = new Dictionary<string, string>();
        public Dictionary<string, Color> enemyColors = new Dictionary<string, Color>();
        public Dictionary<string, string> enemyNames = new Dictionary<string, string>();
        public Dictionary<string, string> reasons = new Dictionary<string, string>();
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
        // Plain words for the sim's stall reasons.
        public Dictionary<string, string> stalls = new Dictionary<string, string>
        {
            { "node_empty", "the node is empty" }, { "waiting_for_input", "waiting for input" },
            { "output_full", "its output is full" }, { "frozen", "frozen" },
        };
        public string StallText(string stall) => stall == null ? null : stalls.TryGetValue(stall, out var t) ? t : stall.Replace('_', ' ');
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
        public string ReasonText(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            if (reasons.TryGetValue(reason, out var t)) return t;
            if (reason.StartsWith("locked")) return reason.Length > 7 ? "Needs level " + reason.Substring(7) : "Not unlocked yet";   // locked_2
            if (reason.StartsWith("not_enough_")) return "Not enough " + ItemName(reason.Substring("not_enough_".Length));
            var s = reason.Replace('_', ' ');
            return char.ToUpper(s[0]) + s.Substring(1);
        }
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
            Item("plank", "planks", "#c9975a");
            Item("block", "blocks", "#aeb4bb");
            Item("iron_ore", "iron ore", "#8b4a2b");
            Item("iron", "iron", "#5b6b7d");
            Item("coal", "coal", "#2a2a2e");
            Item("copper", "copper", "#d9792b");
            Item("lapis", "lapis", "#2f5fd0");
            Item("silver", "silver", "#e5e7eb");
            Item("arrow", "arrows", "#c9a25a");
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

            c.unitKinds.AddRange(new[] { "archer", "knight", "pyromancer" });
            c.bosses.Add("rift_mother");
            c.maps.Add(("first", "First light (the game)"));
            c.maps.Add(("equilibrium", "Equilibrium world"));
            c.enemyNotes["rift_mother"] = "drops runners as she walks";
            // Words from content/NOTES.md "Lines for the UI tooltips", so they match the itch page.
            c.enemyNotes["ghost"] = "only fire and light hurt it";
            c.enemyNotes["husk"] = "only iron arrows hurt it";
            c.reasons["under_attack"] = "Under attack";
            // Placeholder rings for the admin panel, the bridge overwrites them from content.
            foreach (var k in new[] { "copper", "silver", "frost_crystal", "fire_pot", "ice_pot", "iron_arrow", "fire_arrow", "iron_ore", "iron", "coal", "lapis" }) c.rings[k] = 1;
            foreach (var k in new[] { "bat", "fire_elemental", "ice_elemental", "husk", "ghost", "golem", "rift_mother" }) c.rings[k] = 1;
            foreach (var k in new[] { "archer", "knight" }) c.rings[k] = 2;
            c.rings["pyromancer"] = 3;

            c.reasons["blocked"] = "Something is in the way";
            c.reasons["out_of_fog"] = "You cannot see there yet";
            c.reasons["not_a_node"] = "It must sit on trees or rocks";
            c.reasons["target_full"] = "It is full";
            c.reasons["needs_gate"] = "A wall cannot cross here without a gate";
            c.reasons["night_no_build"] = "No building at night";
            c.reasons["stack_full"] = "The hero's back is full";
            c.reasons["wrong_item"] = "It does not take that";
            c.reasons["too_short"] = "Drag further";
            c.reasons["on_water"] = "Not on water";
            c.reasons["bad_shape"] = "Lines run north, south, east or west only";
            c.reasons["unknown_kind"] = "The game does not know this building";
            c.reasons["not_removable"] = "This cannot be taken down";
            c.reasons["hero_dead"] = "The hero is down, he comes back soon";
            c.reasons["stack_empty"] = "The hero carries nothing";
            c.reasons["not_a_storehouse"] = "Load from a storehouse";
            c.reasons["no_target"] = "Nothing to aim at there";
            c.reasons["not_a_ruin"] = "That is not a ruin";
            c.reasons["needs_gate"] = "A belt crosses here, build the gate first";
            c.reasons["rock"] = "That is solid rock";
            c.reasons["forest"] = "That is a wall of trees";
            c.reasons["occupied"] = "A camp works this one already";
            c.ammoPer[("arrow_tower", "wood")] = ("arrows", 10);
            c.ammoPer[("arrow_tower", "stone")] = ("stone tips", 10);
            c.reasons["no_stone"] = "Not enough stone";
            c.reasons["no_fit"] = "Nothing fits here: turn it (R) or move it";
            c.reasons["belt_crossing"] = "Crosses your belt, use a merge";
            c.reasons["already_stone"] = "Already stone";
            c.reasons["no_node"] = "Nothing to work within reach";
            c.reasons["cliff"] = "A cliff edge, build on a ramp or beside it";

            c.groups.AddRange(new[] { "Belts", "Gather", "Refine", "Store", "Towers", "Walls", "Tools" });

            BarRow R(string group, string kind, string label, string hint, string iconItem, params (string item, int n)[] cost)
            {
                var r = new BarRow { group = group, kind = kind, label = label, hint = hint, icon = c.ItemColor(iconItem) };
                foreach (var (item, n) in cost) r.cost[item] = n;
                c.rows.Add(r);
                return r;
            }

            var belt = R("Belts", "belt", "Belt", "Carries things. Drag to draw, R swaps the corner.", "wood", ("wood", 1));
            belt.mode = PlaceMode.Belt; belt.costIsPerMetre = true; belt.size = 0.6f; belt.perMetre["wood"] = 0.5f;
            var split = R("Belts", "splitter", "Belt fork", "Drop a belt fork on a belt to split it: what comes in goes out by turns to every belt that starts at the fork. Draw a new belt from the fork to add an output (up to four); remove the fork to cut the belt there.", "iron", ("wood", 5), ("iron", 2));
            split.mode = PlaceMode.Splitter; split.size = 1f; split.height = 1f;
            var merge = R("Belts", "belt_merge", "Belt merge", "Three belts in, one out. Each gets a fair share when the out belt is full.", "wood", ("wood", 8));
            merge.size = 1f; merge.height = 1f;

            R("Gather", "lumber_camp", "Lumber camp", "Put it on trees. Makes wood.", "iron_ore", ("wood", 10), ("stone", 5));
            R("Gather", "mine", "Mine", "Put it on rocks. Makes stone, iron, coal, copper, lapis or silver.", "iron_ore", ("wood", 10), ("stone", 5));

            R("Refine", "sawmill", "Sawmill", "Two wood in, one plank out. Planks build the better things.", "plank", ("wood", 20));
            R("Refine", "mason", "Mason", "Two stone in, one block out. Blocks build the strong things.", "block", ("plank", 10));
            var comb = R("Refine", "combiner", "Combiner", "Two things in, one new thing out.", "arrow", ("wood", 15));
            R("Refine", "forge", "Iron forge", "Iron ore in, iron out.", "iron", ("stone", 15));
            R("Refine", "fletcher", "Arrow maker", "Wood in, arrows out. Add iron for iron arrows, coal for fire arrows.", "arrow", ("wood", 15));
            R("Refine", "kiln", "Crystal kiln", "Lapis and coal in, frost crystal out.", "frost_crystal", ("stone", 15), ("coal", 5));
            R("Refine", "pot_maker", "Pot maker", "Stone and coal make fire pots, stone and lapis ice pots.", "fire_pot", ("stone", 20), ("wood", 5));

            var store = R("Store", "storehouse", "Storehouse", "Everything that arrives is yours to build with. It never comes back out on a belt.", "wood", ("wood", 20));
            store.size = 3f; store.showsPile = true;
            var barracks = R("Store", "barracks", "Barracks", "Feed it by belt and it makes units. Right click sets the rally flag.", "iron", ("wood", 30), ("stone", 20));
            barracks.size = 3f; barracks.showsHopper = true; barracks.hasRally = true;

            void Tower(string kind, string label, string hint, string iconItem, params (string, int)[] cost)
            {
                var t = R("Towers", kind, label, hint, iconItem, cost);
                t.isTower = true; t.showsHopper = true; t.hasTargetRule = true; t.height = 4f;
            }
            Tower("arrow_tower", "Arrow tower", "Shoots arrows. Feed it wood: 1 wood makes 10 arrows. A runner dies to 2.", "wood", ("wood", 10));
            c.Row("arrow_tower").ringHints.Add((1, "Iron arrows hurt husks, fire arrows hurt ghosts."));
            Tower("flame_tower", "Flame tower", "Burns everything close to it. Feed it coal.", "coal", ("stone", 15), ("iron", 5));
            Tower("frost_tower", "Frost tower", "Slows and freezes. Feed it lapis, or frost crystal to freeze.", "lapis", ("stone", 15), ("iron", 5));
            c.Row("frost_tower").ringHints.Add((1, "Best against fire elementals and the boss's runners."));
            Tower("tesla_tower", "Lightning tower", "Lightning that jumps between enemies. Feed it copper.", "copper", ("stone", 20), ("iron", 10));
            Tower("holy_tower", "Light tower", "Hurts ghosts and mends walls near it. Feed it silver.", "silver", ("stone", 25), ("iron", 10));
            Tower("catapult", "Catapult", "Throws big rocks far. Feed it stone, or pots of fire or ice.", "stone", ("wood", 25), ("iron", 10));

            var pal = R("Walls", "palisade", "Wooden wall", "Cheap. Burns. Monsters must break it or walk round. Mend it with wood.", "wood", ("wood", 2));
            pal.mode = PlaceMode.Wall; pal.costIsPerMetre = true; pal.size = 0.5f;
            var plank = R("Walls", "plank", "Plank wall", "Twice a wooden wall. Burns. Monsters must break it or walk round. Mend it with planks.", "plank", ("plank", 2));
            plank.mode = PlaceMode.Wall; plank.costIsPerMetre = true; plank.size = 0.5f;
            var stone = R("Walls", "stone", "Stone wall", "Strong. Monsters must break it or walk round. Mend it with stone.", "stone", ("stone", 3));
            stone.mode = PlaceMode.Wall; stone.costIsPerMetre = true; stone.size = 0.6f;
            var gate = R("Walls", "gate", "Gate", "Your people pass, monsters do not. Mend it with wood.", "wood", ("wood", 10));
            gate.mode = PlaceMode.Gate; gate.size = 3f; gate.height = 2f;

            var dis = R("Tools", "dismantle", "Take down", "Removes a building. You get everything it cost back.", "wood");
            dis.mode = PlaceMode.Dismantle; dis.icon = Hex("#b91c1c");
            var copy = R("Tools", "stamp", "Copy", "Drag a box over what you built, then stamp it somewhere else. Saved stamps stay for your next game.", "wood");
            copy.mode = PlaceMode.Stamp; copy.icon = Hex("#2f5fd0");

            // Placeholder sides, the sim's defaults (the bridge sets the real ones from content):
            // refiners take north and south and give east and west, drills give south, towers,
            // storehouses and barracks take all four.
            string[] all = { "north", "east", "south", "west" };
            foreach (var row in c.rows)
            {
                switch (row.kind)
                {
                    case "lumber_camp": case "mine": case "drill": row.outputs.Add("south"); break;
                    case "combiner": row.inputs.Add("north"); row.inputs.Add("south"); row.inputs.Add("west"); row.outputs.Add("east"); break;
                    case "forge": case "fletcher": case "kiln": case "pot_maker": case "sawmill": case "mason":
                        row.inputs.Add("north"); row.inputs.Add("south"); row.outputs.Add("east"); row.outputs.Add("west"); break;
                    case "storehouse": case "barracks": row.inputs.AddRange(all); break;
                    case "belt_merge": row.inputs.Add("north"); row.inputs.Add("east"); row.inputs.Add("west"); row.outputs.Add("south"); break;
                    case "splitter": row.inputs.Add("west"); row.outputs.Add("north"); row.outputs.Add("south"); break;
                    default: if (row.isTower) row.inputs.AddRange(all); break;
                }
            }

            // Placeholder card facts, as content had them on 4 Nov (the bridge reads the real ones).
            UiRecipe Rc() => new UiRecipe();
            foreach (var row in c.rows)
            {
                switch (row.kind)
                {
                    case "lumber_camp": case "mine": case "drill":
                        row.workRadius = 6f;   // placeholder; the bridge reads content "workRadius"
                        if (BarRow.WorksTrees(row)) row.makes.Add("wood");
                        else row.makes.AddRange(new[] { "stone", "iron_ore", "coal", "copper", "lapis", "silver" });
                        break;
                    case "sawmill": row.recipes.Add(Rc().In("wood", 2).Out("plank", 1)); break;
                    case "mason": row.recipes.Add(Rc().In("stone", 2).Out("block", 1)); break;
                    case "forge": row.recipes.Add(Rc().In("iron_ore", 1).Out("iron", 1)); break;
                    case "fletcher": row.recipes.Add(Rc().In("wood", 1).In("iron", 1).Out("iron_arrow", 2)); row.recipes.Add(Rc().In("wood", 1).In("coal", 1).Out("fire_arrow", 1)); break;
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
                        row.feedNote["wood"] = "1 = 10 arrows"; row.feedNote["stone"] = "1 = 10 stone tips, double damage";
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
            var first = new HashSet<string> { "belt", "splitter", "belt_merge", "lumber_camp", "mine", "sawmill", "mason", "combiner", "fletcher", "storehouse", "arrow_tower", "palisade", "plank", "dismantle", "stamp" };
            foreach (var row in c.rows) row.ring = first.Contains(row.kind) ? 0 : 1;
            return c;
        }
    }
}
