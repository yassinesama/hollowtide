using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 19 Nov (audit E6, target B5a): the ONE typed catalog of the content, for every reader outside the rules (the bridge, the drawing
    /// code). Nobody outside this file and Content.cs parses a content file.
    ///
    /// The rule: every content key is read in exactly one place.
    ///   - A key the rules read (hp, cost, recipes, feeds, tiles, level...) is NOT parsed here: Catalog.From builds the rules' own tables
    ///     once (ContentSet.FromJson, GameContent.Build, every ring) and a row hands out the typed kind's value.
    ///   - A key the rules do not read (words and presentation: displayName, what, special, group, key, shape, barOrder, the bar's groups,
    ///     advice lines, counters labels, a plateau's drawn height, a node's tree) is parsed here, once, into a field of its row class.
    ///   - Known doubles, because Content.cs keeps no value under the row's own name: a trap's and a belt row's "ring", "kind", and a belt
    ///     row's level and price (the belt rows have no typed kind of their own); whether a feed writes "shotsPerSecond"; a row's "placement" word (the rules keep only whether it is "shore"); the order a
    ///     tower's feeds are written in. Everything else the rules read comes from their tables (ring, the kind word, whether a feed writes
    ///     shotsPerItem and damage: GameKinds.cs since core 150cede4).
    ///
    /// A row is found by its string id (never the per run number). An unknown id gives null, never a default row. No raw JSON leaves this
    /// file: a reader that needs one more key adds a field to the row class.
    /// </summary>
    public sealed partial class Catalog
    {
        /// <summary>The rules' own tables, built for every ring (nothing dropped, no ring patch): the typed home of every rule value.</summary>
        public GameContent Rules;
        public GameTables Tables => Rules.Tables;

        /// <summary>items.json, enemies.json and units.json, in file order.</summary>
        public readonly List<ItemRow> Items = new List<ItemRow>();
        public readonly List<EnemyRow> Enemies = new List<EnemyRow>();
        public readonly List<UnitRow> Units = new List<UnitRow>();
        /// <summary>buildings.json: every row in file order, then the wall kinds of its "walls" section.</summary>
        public readonly List<BuildingRow> Buildings = new List<BuildingRow>();
        /// <summary>bar.json "groups", in file order.</summary>
        public readonly List<BarGroupRow> BarGroups = new List<BarGroupRow>();
        /// <summary>advice.json's rows by id.</summary>
        public readonly Dictionary<string, AdviceRow> Advice = new Dictionary<string, AdviceRow>();
        /// <summary>tech.json: the rules' own typed rows (GameContent.Techs), in file order.</summary>
        public List<TechKind> Techs => Rules.Techs;
        /// <summary>words.json heroAura.what, or null.</summary>
        public string HeroAuraWhat;

        readonly Dictionary<string, ItemRow> itemById = new Dictionary<string, ItemRow>();
        readonly Dictionary<string, EnemyRow> enemyById = new Dictionary<string, EnemyRow>();
        readonly Dictionary<string, BuildingRow> buildingById = new Dictionary<string, BuildingRow>();
        readonly Dictionary<string, MapRow> maps = new Dictionary<string, MapRow>();
        IReadOnlyDictionary<string, string> files;

        public ItemRow Item(string id) => id != null && itemById.TryGetValue(id, out var r) ? r : null;
        public EnemyRow Enemy(string id) => id != null && enemyById.TryGetValue(id, out var r) ? r : null;
        /// <summary>A building or wall kind's row; null when buildings.json has none of that name.</summary>
        public BuildingRow Building(string id) => id != null && buildingById.TryGetValue(id, out var r) ? r : null;

        /// <summary>Every map the content holds, as its id (the file name, "abbey" for maps/abbey), in the order the files came.</summary>
        public IEnumerable<string> MapIds
        {
            // A folder inside maps/ (designs/) holds design sheets and copies, never maps (FTT-266): its files are not listed.
            get { foreach (var kv in files) if (kv.Key.StartsWith(MapPrefix, StringComparison.Ordinal) && kv.Key.IndexOf('/', MapPrefix.Length) < 0) yield return kv.Key.Substring(MapPrefix.Length); }
        }
        public static readonly string MapPrefix = "maps/";

        /// <summary>
        /// The belt's own word: the row of buildings.json the rules load the belt from (it has no kind number, the belt is one shared
        /// BeltSpec), and the word the rules use for a belt piece (PieceLink.OtherKind). Readers outside the rules ask it here.
        /// </summary>
        public static readonly string BeltId = PieceLink.BeltKind;

        /// <summary>One map, read once through the rules' own MapData; null when the content has no such map. Takes "abbey" or "maps/abbey".</summary>
        public MapRow Map(string id)
        {
            if (id == null) return null;
            if (id.StartsWith(MapPrefix, StringComparison.Ordinal)) id = id.Substring(MapPrefix.Length);
            if (maps.TryGetValue(id, out var known)) return known;
            MapRow row = null;
            if (files.TryGetValue(MapPrefix + id, out var text))
            {
                try { row = MapRow.Of(MapData.FromJson(text, MapPrefix + id)); }
                catch (Exception) { row = new MapRow(); }   // a map the rules refuse: it is in the content, with no facts
                row.Id = id;
            }
            maps[id] = row;
            return row;
        }

        /// <summary>From file name (without .json, maps as maps/&lt;name&gt;) to its text: what the game's content source loads. Throws ContentException when the rules refuse the content.</summary>
        public static Catalog From(IReadOnlyDictionary<string, string> files)
        {
            var own = new Dictionary<string, string>();
            foreach (var name in ContentSet.FileNames) if (files.TryGetValue(name, out var text)) own[name] = text;
            var set = ContentSet.FromJson(own);
            var c = new Catalog { files = files, Rules = GameContent.Build(set, int.MaxValue) };
            var t = c.Tables;

            foreach (var p in set.Items.Properties())
                if (p.Value is JObject row)
                {
                    var item = new ItemRow { Id = p.Name, Ring = t.ItemRing[t.Items.Find(p.Name)], Retired = t.RetiredItem >= 0 && t.RetiredItem == t.Items.Find(p.Name), Color = J.S(row, "color"), Name = J.S(row, "name"), Plural = J.S(row, "plural") };
                    c.Items.Add(item);
                    c.itemById[item.Id] = item;
                }

            var counters = Section(files, "counters", "enemies");
            foreach (var p in set.Enemies.Properties())
            {
                if (!(p.Value is JObject row)) continue;
                int k = t.FindEnemy(p.Name);
                var e = new EnemyRow { Id = p.Name, Kind = k >= 0 ? t.Enemies[k] : null, Ring = k >= 0 ? t.Enemy(k).Ring : 0, Class = k >= 0 && t.Enemies[k].Class >= 0 ? t.EnemyClasses[t.Enemies[k].Class] : null, DisplayName = J.S(row, "displayName"), What = J.S(row, "what"), Special = J.S(row, "special"),
                    Plural = J.S(row, "plural"), Colour = J.S(row, "colour"), CounterLine = J.S(row, "counter"), Beats = J.S(row, "beats"), SpecialName = J.S(row, "specialName") };
                if (counters?[p.Name] is JObject co)
                    e.Counter = new CounterRow { Flies = (bool?)co["flies"], Boss = (bool?)co["boss"], BestTowerLabel = co["bestTower"] is JObject best ? J.S(best, "label") : null };
                c.Enemies.Add(e);
                c.enemyById[e.Id] = e;
            }

            foreach (var p in set.Units.Properties())
                if (p.Value is JObject) { int u = t.FindUnit(p.Name); c.Units.Add(new UnitRow { Id = p.Name, Ring = u >= 0 ? t.UnitRing[u] : 0 }); }

            foreach (var p in set.Buildings.Properties())
            {
                if (!(p.Value is JObject row)) continue;
                if (p.Name == WallsSection) { foreach (var w in row.Properties()) if (w.Value is JObject wall) c.Add(BuildingRow.Of(c, w.Name, wall, true)); }
                else c.Add(BuildingRow.Of(c, p.Name, row, false));
            }

            if (files.TryGetValue("bar", out var barText) && JObject.Parse(barText)["groups"] is JArray groups)
                foreach (var g in groups)
                    if (g is JObject go) c.BarGroups.Add(new BarGroupRow { Id = J.S(go, "id"), Label = J.S(go, "label"), Icon = J.S(go, "icon"), BestFirst = J.B(go, "bestFirst", false) });

            if (set.Advice["advice"] is JArray advice)
                foreach (var a in advice)
                    if (a is JObject ao && J.S(ao, "id") is string id) c.Advice[id] = new AdviceRow { Id = id, Line = J.S(ao, "line"), Icon = J.S(ao, "icon"), Warning = J.B(ao, "warning", false) };

            c.HeroAuraWhat = Section(files, "words", "heroAura") is JObject aura ? J.S(aura, "what") : null;
            c.ReadWords(files); c.ReadLive(files);   // FTT-353: the live file's address (Catalog.Live.cs)
            return c;
        }

        /// <summary>words.json: every top level section that is an object, as key to line, its string values only (game, pictures, checklist, alerts...). A section or key not written is absent.</summary>
        public readonly Dictionary<string, Dictionary<string, string>> Words = new Dictionary<string, Dictionary<string, string>>();
        /// <summary>The names of the sections of Words, in file order (the rules book shows them in that order).</summary>
        public readonly List<string> WordSections = new List<string>();

        /// <summary>One line of words.json (section, key); null when it is not written.</summary>
        public string Word(string section, string key) => section != null && key != null && Words.TryGetValue(section, out var s) && s.TryGetValue(key, out var line) ? line : null;

        void ReadWords(IReadOnlyDictionary<string, string> files)
        {
            if (!files.TryGetValue("words", out var text)) return;
            JObject words;
            try { words = JObject.Parse(text); } catch (Exception) { return; }
            foreach (var section in words.Properties())
            {
                if (!(section.Value is JObject so)) continue;
                var lines = new Dictionary<string, string>();
                foreach (var p in so.Properties()) if (p.Value.Type == JTokenType.String) lines[p.Name] = (string)p.Value;
                Words[section.Name] = lines;
                WordSections.Add(section.Name);
            }
        }

        /// <summary>The section of buildings.json that holds the wall kinds (the rules' loader reads it under the same name).</summary>
        const string WallsSection = "walls";

        void Add(BuildingRow r) { Buildings.Add(r); buildingById[r.Id] = r; }

        /// <summary>One top level object of a file the rules do not load (words, counters); null when the file is missing or does not parse.</summary>
        static JObject Section(IReadOnlyDictionary<string, string> files, string file, string key)
        {
            if (!files.TryGetValue(file, out var text)) return null;
            try { return JObject.Parse(text)[key] as JObject; } catch (Exception) { return null; }
        }

        /// <summary>A price as item name to count, in the order the price lists them. Empty for a free one.</summary>
        internal Dictionary<string, float> Price(Cost cost)
        {
            var d = new Dictionary<string, float>();
            if (cost != null) for (int i = 0; i < cost.Items.Length; i++) d[Tables.Items[cost.Items[i]]] = cost.Counts[i];
            return d;
        }

        /// <summary>The same for a row the rules keep no typed kind for (see the header: the belt rows).</summary>
        internal static Dictionary<string, float> PriceWritten(JToken token)
        {
            var d = new Dictionary<string, float>();
            if (token is JObject o) foreach (var p in o.Properties()) d[p.Name] = (float)p.Value;
            return d;
        }

        /// <summary>A rules "vs" table (a multiplier per Tables.EnemyClasses index) as class name to factor, every class listed; null for none.</summary>
        internal Dictionary<string, float> VsByClass(float[] vs)
        {
            if (vs == null) return null;
            var d = new Dictionary<string, float>();
            for (int i = 0; i < vs.Length && i < Tables.EnemyClasses.Count; i++) d[Tables.EnemyClasses[i]] = vs[i];
            return d;
        }

        /// <summary>The item a node kind gives (woods: wood), from the rules' own table; null for a node kind the rules do not know.</summary>
        public string NodeItem(string nodeKind) => nodeKind != null && Rules.NodeItem.TryGetValue(nodeKind, out int item) ? Tables.Items[item] : null;
    }

    public sealed class ItemRow
    {
        public string Id; public int Ring; public bool Retired;
        /// <summary>Its colour as written ("color", a hex word), or null: the drawing code turns it into a colour.</summary>
        public string Color;
        /// <summary>Words: its shown name ("name", "iron ore") and its plural ("plural", "planks"); null when the row does not write them.</summary>
        public string Name, Plural;
    }

    public sealed class UnitRow { public string Id; public int Ring; }

    /// <summary>counters.json "enemies": what the book says of a monster when it differs from its row.</summary>
    public sealed class CounterRow { public bool? Flies, Boss; public string BestTowerLabel; }

    public sealed class EnemyRow
    {
        public string Id;
        /// <summary>The rules' typed kind: every rule value of the monster.</summary>
        public EnemyKind Kind;
        public float Hp => Kind.Hp;
        public float Speed => Kind.Speed;
        public float Damage => Kind.Damage;
        public float AttacksPerSecond => Kind.AttacksPerSecond;
        public bool Flies => Kind.Flies;
        public bool Boss => ((GameEnemyKind)Kind).Boss;
        public int Ring;
        /// <summary>Its class name ("swarm", "giant"...), from the rules' table; null when it has none.</summary>
        public string Class;
        /// <summary>Words: its name, what it is, what is special about it (null when content has not written them).</summary>
        public string DisplayName, What, Special;
        /// <summary>More words for the screens, null when not written: its plural ("plural"), its colour as a hex word ("colour"), the sentence on what beats it ("counter"), what it beats ("beats"), the name of its special ("specialName").</summary>
        public string Plural, Colour, CounterLine, Beats, SpecialName;
        public CounterRow Counter;
    }

    public sealed class BarGroupRow { public string Id, Label, Icon; public bool BestFirst; }

    public sealed class AdviceRow { public string Id, Line, Icon; public bool Warning; }

    public sealed class RecipeRow
    {
        /// <summary>The unit a barracks recipe makes, or null.</summary>
        public string Unit;
        public readonly List<(string item, int count)> In = new List<(string, int)>(), Out = new List<(string, int)>();
    }

    /// <summary>One ammo of a tower, in the order the row writes its feeds.</summary>
    public sealed class FeedRow
    {
        public string Item;
        /// <summary>Shots one item gives and the damage of a shot, from the rules' typed shot; null when the row does not write the number (the card then says nothing).</summary>
        public int? ShotsPerItem;
        public float? Damage;
        /// <summary>Shots a second with this ammo, from the rules' typed shot; null when the row does not write it.</summary>
        public float? ShotsPerSecond;
        /// <summary>Words after the item on the card ("note"), or null.</summary>
        public string Note;
        /// <summary>Its damage factor by monster class, from the rules' typed shot (its own "vs", else the tower's), every class listed (1 where not written); null when neither writes one.</summary>
        public Dictionary<string, float> Vs;
    }

    /// <summary>One step of a building's upgrade ladder: the rules' typed tier, with its price as item names.</summary>
    public sealed class StepRow
    {
        public TowerTier Tier;
        public string Name => Tier.Name;
        /// <summary>The model the drawing shows it with from this step on, or null.</summary>
        public string Model => Tier.Model;
        /// <summary>What it is made of from this step on (Materials.Stone, Materials.Iron); 0: as before the step.</summary>
        public byte Material => Tier.Material;
        /// <summary>The base level the step needs.</summary>
        public int UnlockLevel => Tier.UnlockLevel;
        public Dictionary<string, float> Price;
    }

    /// <summary>One building, several buttons ("barEntries"): each its own words and what it makes.</summary>
    public sealed class BarEntryRow { public string DisplayName, What; public List<string> Makes; }

    public sealed partial class BuildingRow
    {
        public string Id;
        /// <summary>A wall kind (a row of the "walls" section).</summary>
        public bool IsWall;
        /// <summary>The rules' typed kind, whichever table holds this row: a building, a wall or gate, a trap. All null for a row the rules keep no kind for (the belt rows).</summary>
        public BuildingKind Kind;
        public WallKind Wall;
        public TrapKind Trap;

        // Words and presentation (the rules do not read them).
        public string DisplayName, What, Group, Shape, Key;
        /// <summary>The sentence on what it is good against ("counter"); null when not written.</summary>
        public string CounterLine;
        /// <summary>Its card's passive lines ("passives": icon and line), in order, an entry with no line skipped; empty when none.</summary>
        public readonly List<(string icon, string line)> Passives = new List<(string, string)>();
        /// <summary>Where it may be laid ("placement": "water", "shore"), as written, for every row; null when not written.</summary>
        public string Placement;
        /// <summary>The row's own damage factor by monster class (a tower's or a trap's "vs"), from the rules' typed kind, every class listed (1 where not written); null when the row writes none.</summary>
        public Dictionary<string, float> Vs;
        /// <summary>The row's "kind" word (tower, refiner, storehouse...), as written.</summary>
        public string ContentKind;
        /// <summary>Its place inside its group ("barOrder"); NaN when not written.</summary>
        public float BarOrder = float.NaN;
        public int Ring;
        public List<BarEntryRow> BarEntries;

        // Rule values, from the typed kind.
        public int Level = 1;
        public bool Retired;
        /// <summary>Its price ("cost"), item to count; empty when it has none.</summary>
        public Dictionary<string, float> Price = new Dictionary<string, float>();
        /// <summary>Its price for each tile of a line (a belt, a wall); null for a thing not sold by the tile.</summary>
        public Dictionary<string, float> PricePerTile;
        /// <summary>Its width in tiles, and (26 Nov, refiner-footprint-2x1) its depth front to back at rotation 0: Tiles for a square. R turns it.</summary>
        public float Tiles = 1; public float DepthTiles = 1;
        /// <summary>A gate's length in tile edges; 0 for anything else.</summary>
        public int GateTiles;
        /// <summary>Every item that arrives joins the pile (a store row without storeMax, the fire).</summary>
        public bool TakesAnything;
        /// <summary>A storehouse that keeps its own stock: the first kind that arrives, until it is empty, up to StoreMax (rules 123, FTT-077).</summary>
        public bool HoldsOneKind;
        /// <summary>The most a storehouse that holds one kind keeps, as built (its steps write their own); 0 for anything else.</summary>
        public int StoreMax;
        public readonly List<RecipeRow> Recipes = new List<RecipeRow>();
        public readonly List<FeedRow> Feeds = new List<FeedRow>();
        /// <summary>A tower's ammo, the one it shoots first at the head.</summary>
        public readonly List<string> FeedPriority = new List<string>();
        /// <summary>The steps of its upgrade ladder above the building as built, in order (the rules' own BuildingKind.Tiers); empty when it has none.</summary>
        public readonly List<StepRow> Steps = new List<StepRow>();
        /// <summary>The first step that makes it of this material (Materials.Stone, Materials.Iron), or null.</summary>
        public StepRow StepTo(byte material) { foreach (var step in Steps) if (step.Material == material) return step; return null; }
        /// <summary>What the step to stone costs; empty when the ladder has none.</summary>
        public Dictionary<string, float> StoneUpgradePrice => StepTo(Materials.Stone)?.Price ?? NoPrice;
        static readonly Dictionary<string, float> NoPrice = new Dictionary<string, float>();
        /// <summary>An extractor: the items of the node kinds it works, each once.</summary>
        public readonly List<string> Makes = new List<string>();

        internal static BuildingRow Of(Catalog c, string id, JObject row, bool wall)
        {
            var t = c.Tables;
            var r = new BuildingRow
            {
                Id = id, IsWall = wall,
                DisplayName = J.S(row, "displayName"), What = J.S(row, "what"), Group = J.S(row, "group"), Shape = J.S(row, "shape"), Key = J.S(row, "key"), Placement = J.S(row, "placement"), CounterLine = J.S(row, "counter"),
                BarOrder = J.F(row, "barOrder", float.NaN),
            };
            if (row["passives"] is JArray passives)
                foreach (var p in passives)
                    if (p is JObject po && J.S(po, "line") is string line && line.Length > 0) r.Passives.Add((J.S(po, "icon"), line));
            int k;
            if (wall && (k = t.FindWall(id)) >= 0) r.FromWall(c, t.Walls[k]);
            else if (!wall && (k = t.FindBuilding(id)) >= 0) r.FromBuilding(c, t.Buildings[k], k, row);
            else if (!wall && (k = t.FindTrap(id)) >= 0) { r.Trap = t.Traps[k]; r.Vs = c.VsByClass(r.Trap.Shot?.Vs); r.Level = r.Trap.Level; r.Price = c.Price(r.Trap.Cost); r.RingAndKindAsWritten(row); }
            else r.AsWritten(row);
            if (!wall && id == Catalog.BeltId) r.AddSteps(c, t.Belt.Tiers);   // FTT-251: the belt's ladder lives in the shared BeltSpec (Catalog.Steps.cs)
            r.BarEntries = EntriesOf(c, row);
            return r;
        }

        void FromWall(Catalog c, WallKind w)
        {
            Wall = w;
            Ring = ((GameWallKind)w).Ring;
            Level = w.Level; Retired = w.Retired; Price = c.Price(w.FixedCost); GateTiles = (int)w.FixedLength;
            if (!w.CostPerTile.IsFree) PricePerTile = c.Price(w.CostPerTile);
        }

        void FromBuilding(Catalog c, BuildingKind b, int index, JObject row)
        {
            var t = c.Tables;
            Kind = b;
            Ring = ((GameBuildingKind)b).Ring; ContentKind = ((GameBuildingKind)b).ContentKind; Vs = c.VsByClass(((GameBuildingKind)b).Vs);
            Level = b.Level; Retired = b.Retired; Price = c.Price(b.Cost); Tiles = b.Size / GameContent.TileSize; DepthTiles = (b.Depth > 0 ? b.Depth : b.Size) / GameContent.TileSize;
            // 26 Nov (FTT-080 review): a storehouse with its own stock takes one kind, the first that arrives, until it is empty; only a store row without storeMax takes anything.
            bool store = b.Role == BuildingRole.Storehouse && index != c.Rules.OutpostKind;
            HoldsOneKind = store && b.StoreMax > 0;
            StoreMax = HoldsOneKind ? b.StoreMax : 0;
            TakesAnything = store && !HoldsOneKind;
            AddSteps(c, b.Tiers);
            foreach (var rec in b.Recipes)
            {
                var rr = new RecipeRow { Unit = rec.UnitKind >= 0 ? t.Units[rec.UnitKind].Name : null };
                for (int i = 0; i < rec.In.Length; i++) rr.In.Add((t.Items[rec.In[i]], rec.InCount[i]));
                for (int i = 0; i < rec.Out.Length; i++) rr.Out.Add((t.Items[rec.Out[i]], rec.OutCount[i]));
                Recipes.Add(rr);
            }
            foreach (int item in b.FeedPriority) FeedPriority.Add(t.Items[item]);
            if (b.FeedByItem != null) FeedsOf(c, b, row["feeds"] as JObject);
            if (b.NodeKinds != null)
                foreach (int nk in b.NodeKinds) { var item = c.NodeItem(t.NodeKinds[nk]); if (item != null && !Makes.Contains(item)) Makes.Add(item); }
        }

        /// <summary>A tower's ammo in the order the row writes it. The numbers are the rules'; whether the row writes them decides only if the card shows them.</summary>
        void FeedsOf(Catalog c, BuildingKind b, JObject feeds)
        {
            if (feeds == null) return;
            var t = c.Tables;
            foreach (var f in feeds.Properties())
            {
                int item = t.Items.Find(f.Name);
                var shot = item >= 0 && item < b.FeedByItem.Length ? b.FeedByItem[item] as GameShotKind : null;
                if (shot == null || !(f.Value is JObject fo)) continue;
                Feeds.Add(new FeedRow { Item = f.Name, ShotsPerItem = shot.WritesShotsPerItem ? shot.ShotsPerItem : (int?)null, Damage = shot.WritesDamage ? shot.Damage : (float?)null, ShotsPerSecond = fo["shotsPerSecond"] != null ? shot.ShotsPerSecond : (float?)null, Note = J.S(fo, "note"), Vs = c.VsByClass(shot.Vs) });
            }
        }

        /// <summary>No typed kind of its own in the rules (the belt rows live in one shared BeltSpec): its level and price as written.</summary>
        void AsWritten(JObject row)
        {
            RingAndKindAsWritten(row);
            Level = J.I(row, "level", 1); Retired = J.B(row, "retired", false); Price = Catalog.PriceWritten(row["cost"]);
            if (row["costPerTile"] is JObject perTile) PricePerTile = Catalog.PriceWritten(perTile);
        }

        /// <summary>A trap or a belt row: the rules keep no ring and no kind word under its name.</summary>
        void RingAndKindAsWritten(JObject row) { Ring = J.I(row, "ring", 0); ContentKind = J.S(row, "kind"); }

        static List<BarEntryRow> EntriesOf(Catalog c, JObject row)
        {
            if (!(row["barEntries"] is JArray entries)) return null;
            var list = new List<BarEntryRow>();
            foreach (var e in entries)
            {
                if (!(e is JObject eo)) continue;
                var be = new BarEntryRow { DisplayName = J.S(eo, "displayName"), What = J.S(eo, "what"), Makes = new List<string>() };
                if (eo["makes"] is JArray makes) foreach (var x in makes) be.Makes.Add((string)x);
                else if (eo["nodes"] is JArray nodes) foreach (var x in nodes) { var item = c.NodeItem((string)x); if (item != null && !be.Makes.Contains(item)) be.Makes.Add(item); }
                list.Add(be);
            }
            return list;
        }
    }

    /// <summary>One map: the rules' own MapData, plus the two things only the drawing reads (a plateau's drawn height, a node's tree).</summary>
    public sealed class MapRow
    {
        public string Id;
        /// <summary>The rules' typed map; null for a map the rules refuse.</summary>
        public MapData Data;
        /// <summary>Its own name ("The abbey"), or null when the map writes none.</summary>
        public string Name;
        /// <summary>The ring the map loads ("maxRing"), or -1 when the map does not set one.</summary>
        public int MaxRing = -1;
        /// <summary>Each plateau's drawn height in metres, in the order of Data.Plateaus ("height", 6 when not written). The rules have floors, not metres.</summary>
        public readonly List<float> PlateauHeights = new List<float>();
        /// <summary>Node id to its tree kind ("tree": pine...), for the nodes that say one; null when no node of the map does.</summary>
        public Dictionary<string, string> NodeTree;
        /// <summary>26 Nov, FTT-266: the start menu lists every map file the rules accept, from the map's own words: its one line ("menuLine"), whether it shows ("menu": false hides it) and where in the row ("menuOrder", lower first; 100 when not written).</summary>
        public string MenuLine;
        public bool InMenu = true;
        public float MenuOrder = 100f;
        /// <summary>One bay of a review gallery map: the building kind standing there, the player's name for it (the label to draw over it) and its middle in map metres.</summary>
        public readonly struct GalleryBay
        {
            public readonly string Kind, Label; public readonly float X, Y;
            public GalleryBay(string kind, string label, float x, float y) { Kind = kind; Label = label; X = x; Y = y; }
        }
        /// <summary>FTT-424: the bays a review map lists under "gallery", for the screens to label; empty on every other map.</summary>
        public readonly List<GalleryBay> Gallery = new List<GalleryBay>();

        public static readonly float DefaultPlateauHeight = Hollowtide.Core.Grid.DefaultLevelHeight;   // one number: the rules grid's
        static readonly string NoName = new MapData().Name;

        /// <summary>The row of a map the rules already loaded (a running game's own MapData).</summary>
        public static MapRow Of(MapData m)
        {
            var r = new MapRow { Data = m, Id = m.Key.StartsWith(Catalog.MapPrefix, StringComparison.Ordinal) ? m.Key.Substring(Catalog.MapPrefix.Length) : m.Key, Name = m.Name == NoName ? null : m.Name, MaxRing = m.MaxRing };
            if (m.Raw?["plateaus"] is JArray plateaus)
                foreach (var p in plateaus) r.PlateauHeights.Add(p is JObject po ? J.F(po, "height", DefaultPlateauHeight) : DefaultPlateauHeight);
            foreach (var n in m.Nodes) if (n.Tree != null && n.Name != null) (r.NodeTree ??= new Dictionary<string, string>())[n.Name] = n.Tree;   // 23 Nov: read once, by MapData
            if (m.Raw?["gallery"] is JArray bays)
                foreach (var bay in bays)
                    if (bay is JObject bo && bo["pos"] is JArray at && at.Count >= 2) r.Gallery.Add(new GalleryBay(J.S(bo, "kind") ?? "", J.S(bo, "label") ?? J.S(bo, "kind") ?? "", (float)at[0], (float)at[1]));
            if (m.Raw is JObject raw) { r.MenuLine = J.S(raw, "menuLine"); r.InMenu = J.B(raw, "menu", true); r.MenuOrder = J.F(raw, "menuOrder", 100f); }
            return r;
        }
    }

    /// <summary>
    /// A map file's waves as text, for the commands that take a night's row as JSON (SetNightWave, RetryNight, GotoNight): the wave page
    /// saves the map file, the game hands the saved rows to the rules, which read them. Each throws when the text does not parse.
    /// </summary>
    public static class MapWaves
    {
        /// <summary>One night's row (waves.nights, the entry whose "night" is n) as JSON; null when the map has none.</summary>
        public static string NightRow(string mapText, int n)
        {
            if (!(Nights(JObject.Parse(mapText)) is JArray nights)) return null;
            foreach (var row in nights) if ((int?)row["night"] == n) return row.ToString(Newtonsoft.Json.Formatting.None);
            return null;
        }

        /// <summary>The whole waves.nights list as JSON; null when the map has none.</summary>
        public static string AllNights(string mapText) => Nights(JObject.Parse(mapText))?.ToString(Newtonsoft.Json.Formatting.None);

        /// <summary>The "saved" stamp of a waves design file (maps/&lt;map&gt;-waves-design.json), or null.</summary>
        public static string DesignSaved(string designText) => (string)JObject.Parse(designText)["saved"];

        static JArray Nights(JObject map) => map["waves"] is JObject waves ? waves["nights"] as JArray : null;
    }

    /// <summary>The two things the game's content source does to a content file's text before the rules load it.</summary>
    public static class ContentText
    {
        /// <summary>Throws when the text is not whole JSON (a half saved file): the source then keeps the copy it had.</summary>
        public static void MustParse(string text) => JToken.Parse(text);

        /// <summary>limits.json with the desktop enemy cap set to cap (a stress run's launch flag); null when the file has no desktop block.</summary>
        public static string WithEnemyCap(string limitsText, int cap)
        {
            var j = JObject.Parse(limitsText);
            if (!(j["desktop"] is JObject desktop)) return null;
            desktop["maxEnemies"] = cap;
            return j.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
