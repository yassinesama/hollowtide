using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// The raw content files, read but not yet turned into tables. Load from a folder (dotnet, desktop) or from
    /// strings (Unity on the web, where files come as TextAssets). Then Sim.Create turns them into Core tables.
    /// </summary>
    public sealed class ContentSet
    {
        public static readonly string[] FileNames = { "items", "buildings", "enemies", "units", "waves", "seasons", "hero", "limits", "rings", "nodes", "tutorial", "tech", "advice" };

        public JObject Items, Buildings, Enemies, Units, Waves, Seasons, Hero, Limits;
        /// <summary>nodes.json: per node kind, its item, regrowPerSecond and maxAmount. Empty when the file is missing.</summary>
        public JObject Nodes = new JObject();
        /// <summary>rings.json: per ring number, a patch per file. Empty when the file is missing.</summary>
        public JObject Rings = new JObject();
        /// <summary>tutorial.json: its steps and pieces. Empty when the file is missing.</summary>
        public JObject Tutorial = new JObject();
        /// <summary>tech.json, the ember tree (8 Nov evening). Empty when the file is missing: no technologies.</summary>
        public JObject Tech = new JObject();
        /// <summary>19 Nov: advice.json, the advice lines and when each fires (the sim reads "id", "when" and "enemy"). Empty when missing.</summary>
        public JObject Advice = new JObject();

        /// <summary>
        /// The content one ring build sees: the normal files with rings.json[ring] laid on top. Two objects merge key by key
        /// (the patch wins on deeper keys), anything else (a number, a string, a list) is replaced whole. Same rule as content/ring_view.py.
        /// A ring with no entry gets the files unchanged. The original set is not changed.
        /// </summary>
        public ContentSet ForRing(int ring)
        {
            var patch = Rings[ring.ToString(System.Globalization.CultureInfo.InvariantCulture)] as JObject;
            if (patch == null) return this;
            JObject P(JObject baseFile, string name) => patch[name] is JObject p ? (JObject)Merge(baseFile, p) : baseFile;
            return new ContentSet
            {
                Items = P(Items, "items"), Buildings = P(Buildings, "buildings"), Enemies = P(Enemies, "enemies"), Units = P(Units, "units"),
                Waves = P(Waves, "waves"), Seasons = P(Seasons, "seasons"), Hero = P(Hero, "hero"), Limits = P(Limits, "limits"), Rings = Rings, Tutorial = Tutorial, Tech = Tech, Advice = Advice,
                Nodes = P(Nodes, "nodes"),
            };
        }

        internal static JToken Merge(JToken baseToken, JToken patch)
        {
            if (baseToken is JObject b && patch is JObject p)
            {
                var o = (JObject)b.DeepClone();
                foreach (var prop in p.Properties())
                    o[prop.Name] = o[prop.Name] != null ? Merge(o[prop.Name], prop.Value) : prop.Value.DeepClone();
                return o;
            }
            return patch.DeepClone();
        }

        /// <summary>Reads content/*.json from a folder.</summary>
        public static ContentSet FromDirectory(string dir)
        {
            var files = new Dictionary<string, string>();
            foreach (var name in FileNames)
            {
                string path = Path.Combine(dir, name + ".json");
                if (File.Exists(path)) files[name] = File.ReadAllText(path);
            }
            return FromJson(files);
        }

        /// <summary>From file name (without .json) to its text. units and limits may be missing.</summary>
        public static ContentSet FromJson(IDictionary<string, string> files)
        {
            JObject Get(string n, bool required)
            {
                if (files.TryGetValue(n, out var text)) return JObject.Parse(text);
                if (required) throw new ContentException(n + ".json is missing");
                return new JObject();
            }
            return new ContentSet
            {
                Items = Get("items", true), Buildings = Get("buildings", true), Enemies = Get("enemies", true),
                Units = Get("units", false), Waves = Get("waves", true), Seasons = Get("seasons", true),
                Hero = Get("hero", true), Limits = Get("limits", false), Rings = Get("rings", false), Nodes = Get("nodes", false), Tutorial = Get("tutorial", false), Tech = Get("tech", false), Advice = Get("advice", false),
            };
        }
    }

    public sealed class ContentException : Exception
    {
        public ContentException(string message) : base(message) { }
    }

    public sealed class MapNode { public string Name; public string Kind; public Vec2 Pos; public float Radius; public float Amount; public float Purity = 1; }
    /// <summary>A lake or a river (Kind "river": its tiles are river, swimmers take it; Fords are tiles walked and swum).</summary>
    public sealed class MapWater { public string Name; public Vec2[] Polygon; public bool Freezes; public bool River; public List<Vec2> Fords = new List<Vec2>(); }
    /// <summary>Solid rock: walked round by everyone on the ground, flown over by flyers, never built on.</summary>
    public sealed class MapMountain { public string Name; public Vec2[] Polygon; }
    /// <summary>A raised plateau: its top is ground, its edge a cliff walkable only on the ramps (segments on the edge).</summary>
    public sealed class MapPlateau { public string Name; public Vec2[] Polygon; public List<(Vec2 a, Vec2 b)> Ramps = new List<(Vec2, Vec2)>(); /** <summary>16 Nov: the slope's length, foot to top, in metres (the plateau's "slope": {"foot", "top"}); 0: Grid.RampRunMetres.</summary> */ [SaveAdded(8)] public float SlopeRun; /** <summary>How high its top stands above the low ground, in metres (the plateau's "height"; 6 when not written). The rules move things by floors; this is what the ground height at a point is made of (MapView.HeightAt).</summary> */ public float Height { get; internal set; } = MapRow.DefaultPlateauHeight; }
    public sealed class MapMarker { public string Name; public Vec2 Pos; public Dictionary<string, int> Reward = new Dictionary<string, int>(); /** <summary>15 Nov: a rift's portal width in tiles (rifts[].widthTiles), 0: the limits' portalWidthTiles.</summary> */ [SaveAdded(2)] public float WidthTiles; /** <summary>16 Nov, the abbey: a rift's first night (rifts[].opensNight); it sends nothing before. 0: from the start.</summary> */ [SaveAdded(4)] public int OpensNight; /** <summary>18 Nov: the side of the base its monsters come in by (rifts[].side: north, east, south, west), null: worked out (Sim.RiftSide).</summary> */ [SaveAdded(19)] public string Side; }

    /// <summary>Things standing on the map from tick 0, for free (an equilibrium or showcase map).</summary>
    public sealed class Prebuilt
    {
        public readonly List<(string kind, Vec2 pos, int rotation)> Buildings = new List<(string, Vec2, int)>();
        public readonly List<(Vec2 pos, int rotation)> Splitters = new List<(Vec2, int)>();
        public readonly List<List<Vec2>> Belts = new List<List<Vec2>>();
        /// <summary>hp above 0: that wall's full health, in place of its kind's.</summary>
        public readonly List<(Vec2 from, Vec2 to, string kind, float hp)> Walls = new List<(Vec2, Vec2, string, float)>();
        /// <summary>By index in Buildings: the share of its ammo store a tower starts with.</summary>
        public readonly Dictionary<int, float> Fill = new Dictionary<int, float>();
        /// <summary>By index in Buildings: where a barracks sends what it makes ("rally", content 7589e24); none: its own spot.</summary>
        public readonly Dictionary<int, Vec2> Rally = new Dictionary<int, Vec2>();
        /// <summary>By index in Buildings: the item an unloader starts unloading ("item", 9 Nov); none: nothing picked.</summary>
        public readonly Dictionary<int, string> Item = new Dictionary<int, string>();
        /// <summary>16 Nov, the abbey: units standing on the map at the start ("units": [{"kind", "pos"}], one mage). Null: none.</summary>
        [SaveAdded(4)] public List<(string kind, Vec2 pos)> Units;
        /// <summary>
        /// 19 Nov night (design: "you'll make it the new start, just how I set the buildings"): by index in Buildings, what the player chose:
        /// "level" (1 wood, 2 stone, 3 iron), "focus" (a focus word), "rule" (a target rule), "filter" (a filter's item), "paused", "ammo" (the
        /// item its "fill" is of; none: as FillTower chooses). Null when the map gives none.
        /// </summary>
        [SaveAdded(26)] public Dictionary<int, int> Level;
        [SaveAdded(26)] public Dictionary<int, string> Focus, Rule, Filter, Ammo;
        [SaveAdded(26)] public Dictionary<int, bool> Paused;
    }

    /// <summary>Monsters that never stop, replacing the nightly waves: so many a minute, drawn from a weighted mix.</summary>
    public sealed class EndlessWaves
    {
        public float PerMinute = 30;
        /// <summary>The swarm starts after this many minutes (9 Nov, the sandbox: its industry runs first). 0: at once.</summary>
        public float FromMinute;
        public readonly List<(string enemy, float weight)> Mix = new List<(string, float)>();
        /// <summary>Share of spawns drawn from the breaker kinds of the mix (by their weights); the rest come from the walkers.</summary>
        public float BreakerShare;
    }

    /// <summary>A map file. Positions are metres with the Hearthfire at the map centre (0, 0).</summary>
    /// <summary>19 Nov night (the Range): one lane of a map, as content writes it.</summary>
    public sealed class RangeLane { public string Id, Enemy; public int Count; public float Every, Width; public Vec2 From, To; }

    public sealed class MapData
    {
        public string Name = "map";
        public float Width = 200, Height = 140;
        public Vec2 Hearthfire;
        /// <summary>How far the core sees on this map, live, when that is past its level's sight. 0: the level alone decides.</summary>
        public float StartRevealRadius;
        /// <summary>Every rift counts as seen for the dusk preview, no outpost needed (a gentle first map).</summary>
        public bool RiftsAlwaysVisible;
        /// <summary>The ring this map loads, overriding the build's (-1: the build decides).</summary>
        public int MaxRing = -1;
        public Prebuilt Prebuilt;
        public EndlessWaves Endless;
        /// <summary>"dayOnly" (9 Nov, the belt test bed): the clock stays in daylight, no dusk, no night, no waves, no win.</summary>
        public bool DayOnly;
        /// <summary>
        /// 19 Nov night (his order, the Range): a test map's own settings, all from the map file. "lanes": [{"enemy", "count", "everySeconds",
        /// "from", "to"}]: a line of count of one kind every so many seconds walks from to to, where it leaves (World.AddLane). "endlessPile": the
        /// pile is never spent. "fireCannotGoOut": no fire to lose. "revealAll": no fog. "towerCounters": each tower counts its damage, kills and
        /// shots by enemy kind (Sim.TowerCounters). With "dayOnly", no night clock.
        /// </summary>
        [SaveAdded(26)] public List<RangeLane> Lanes;
        [SaveAdded(26)] public bool EndlessPile, FireCannotGoOut, RevealAll, TowerCounters, BuildAnywhere;
        /// <summary>19 Nov night (his words: "unlimited building with unlimited arrows"): every tower stays full of the ammo chosen for it (SetTowerAmmo), no belt needed.</summary>
        [SaveAdded(26)] public bool EndlessAmmo;
        /// <summary>19 Nov night (the Range): no wall falls ("range": {"wallsHold": true}).</summary>
        [SaveAdded(26)] public bool WallsHold;
        /// <summary>19 Nov night: the Range's lane monsters attack nothing ("range": {"lanePassive"}, true unless it says false).</summary>
        [SaveAdded(26)] public bool LanePassive;
        /// <summary>19 Nov night (world): "bare": a functional map, drawn as ground only (no dressing, mountains, forest, props or rifts). The sim reads nothing from it.</summary>
        [SaveAdded(26)] public bool Bare;
        public readonly List<MapNode> Nodes = new List<MapNode>();
        public readonly List<MapWater> Water = new List<MapWater>();
        public readonly List<MapMountain> Mountains = new List<MapMountain>();
        public readonly List<MapMountain> Forest = new List<MapMountain>();
        /// <summary>10 Nov: zones that take belts, bridges and junctions only ("beltOnly": [{id, polygon}]).</summary>
        public readonly List<MapMountain> BeltOnly = new List<MapMountain>();
        /// <summary>10 Nov: the dead soil, the map's "groundZones" entries of zone "rift". Enemies on it survive the day and tonight's wave gathers there.</summary>
        public readonly List<MapMountain> DeadSoil = new List<MapMountain>();
        public readonly List<MapPlateau> Plateaus = new List<MapPlateau>();
        public readonly List<MapMarker> Rifts = new List<MapMarker>();
        public readonly List<MapMarker> Ruins = new List<MapMarker>();
        /// <summary>Items in the pile at the start. Default wood 40, stone 20 when the file has none.</summary>
        public Dictionary<string, int> StartPile = new Dictionary<string, int> { { "wood", 40 }, { "stone", 20 } };
        /// <summary>The core's level at the start, before the prebuilt list is placed. SimOptions.StartLevel overrides it.</summary>
        public int StartLevel = 1;
        /// <summary>16 Nov, the abbey ("opensAtNight"): the game starts on night 0 with the prebuilt base, then day 1.</summary>
        [SaveAdded(4)] public bool OpensAtNight;
        /// <summary>16 Nov, the abbey ("lastNight"): surviving this night wins at the next dawn; 0: the calendar's nights.</summary>
        [SaveAdded(4)] public int LastNight;
        /// <summary>16 Nov, the abbey without end ("noWin"): no night wins; the score is the nights survived.</summary>
        [SaveAdded(6)] public bool NoWin;
        /// <summary>
        /// 16 Nov, moon nights ("moons": {"full": [4, 8], "blood": [12], "fullEvery": 4, "bloodEvery": 12}): up to the last night the lists name, only
        /// those; past it, a blood moon every BloodMoonEvery nights and a full moon every FullMoonEvery, blood winning a tie. Null or 0: none.
        /// </summary>
        [SaveAdded(7)] public int[] FullMoons, BloodMoons;
        [SaveAdded(7)] public int FullMoonEvery, BloodMoonEvery;

        /// <summary>The moon of this night: Forms.Night (none), FullMoon or BloodMoon.</summary>
        public byte MoonOf(int night)
        {
            int listed = -1;
            if (FullMoons != null) foreach (int n in FullMoons) listed = Math.Max(listed, n);
            if (BloodMoons != null) foreach (int n in BloodMoons) listed = Math.Max(listed, n);
            if (night <= listed)
            {
                if (BloodMoons != null && Array.IndexOf(BloodMoons, night) >= 0) return Forms.BloodMoon;
                if (FullMoons != null && Array.IndexOf(FullMoons, night) >= 0) return Forms.FullMoon;
                return Forms.Night;
            }
            if (night > 0 && BloodMoonEvery > 0 && night % BloodMoonEvery == 0) return Forms.BloodMoon;
            if (night > 0 && FullMoonEvery > 0 && night % FullMoonEvery == 0) return Forms.FullMoon;
            return Forms.Night;
        }
        /// <summary>
        /// 16 Nov, the abbey: maps/&lt;map&gt;-nights.txt beside the map file, read at every restart. A header "night &lt;kind&gt; ..." then one line a night,
        /// "&lt;night&gt; &lt;count&gt; ...": each count is that kind's whole night over all open rifts, in place of the map's; groups, spacing and bosses
        /// stay the map's. Lines starting with # are notes. Null without the file.
        /// </summary>
        [SaveAdded(4)] public List<(int night, string enemy, int count)> NightCounts;

        /// <summary>This map with a nights file's text read over its waves (FromFile does it when the file is there; a game reading its maps another way calls it).</summary>
        public MapData WithNights(string text)
        {
            NightCounts = text == null ? null : ParseNights(text, Key);
            return this;
        }

        static List<(int, string, int)> ParseNights(string text, string key)
        {
            var list = new List<(int, string, int)>();
            string[] header = null;
            int lineNo = 0;
            foreach (var raw in text.Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var cells = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (header == null)
                {
                    if (cells[0] != "night") throw new ContentException($"{key}-nights.txt line {lineNo}: the first line must start with \"night\" then the enemy kinds");
                    header = cells;
                    continue;
                }
                if (!int.TryParse(cells[0], out int night) || night < 0) throw new ContentException($"{key}-nights.txt line {lineNo}: \"{cells[0]}\" is not a night number");
                if (cells.Length != header.Length) throw new ContentException($"{key}-nights.txt line {lineNo}: {cells.Length - 1} counts for {header.Length - 1} kinds");
                for (int i = 1; i < cells.Length; i++)
                {
                    if (!int.TryParse(cells[i], out int count) || count < 0) throw new ContentException($"{key}-nights.txt line {lineNo}: \"{cells[i]}\" is not a count");
                    list.Add((night, header[i], count));
                }
            }
            return list;
        }

        /// <summary>This map with the tutorial's pile and pieces in place of its own.</summary>
        internal MapData ForTutorial(TutorialPlan t)
        {
            var m = (MapData)MemberwiseClone();
            if (t.HasStartPile) m.StartPile = t.StartPile;
            if (t.HasPrebuilt) m.Prebuilt = t.Prebuilt;
            return m;
        }
        /// <summary>Lower left corner: the map is centred on (0, 0).</summary>
        public Vec2 Origin => new Vec2(-Width / 2, -Height / 2);
        /// <summary>The name rings.json uses for this map's patch, like maps/first.</summary>
        public string Key = "maps/first";
        /// <summary>The file as read, kept so a ring patch can be laid on top.</summary>
        public JObject Raw;

        /// <summary>key is maps/ plus the file name: rings.json patches a map by it and a save names the map by it, so a caller must always give the real one.</summary>
        public static MapData FromFile(string path)
        {
            var m = FromJson(File.ReadAllText(path), "maps/" + Path.GetFileNameWithoutExtension(path));
            string nights = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + "-nights.txt");
            if (File.Exists(nights)) m.WithNights(File.ReadAllText(nights));
            return m;
        }

        public static MapData FromJson(string text, string key) => FromJObject(JObject.Parse(text), key);

        /// <summary>This map with one ring's patch laid on top (same merge rule as the content files). Itself when the ring has none.</summary>
        public MapData WithRingPatch(JObject ringPatch)
        {
            if (ringPatch == null || Raw == null || !(ringPatch[Key] is JObject p)) return this;
            var m = FromJObject((JObject)ContentSet.Merge(Raw, p), Key);
            m.NightCounts = NightCounts;
            return m;
        }

        static MapData FromJObject(JObject j, string key)
        {
            // A map in tiles: every position and length is a tile count. One still in world units reads as it stands.
            float tile = J.S(j, "lengthsIn") == "tiles" ? GameContent.TileSize : 1f;
            Vec2 V(JToken t) => J.V(t) * tile;
            var m = new MapData
            {
                Key = key, Raw = j,
                Name = (string)j["name"] ?? "map",
                Width = J.F(j, "width", 200) * tile,
                Height = J.F(j, "height", 140) * tile,
                Hearthfire = V(j["hearthfire"]?["pos"]),
                StartRevealRadius = J.F(j, "startRevealRadius", 0) * tile,
                RiftsAlwaysVisible = J.B(j, "riftsAlwaysVisible", false),
                MaxRing = J.I(j, "maxRing", -1),
            };
            ReadMapGround(j, m, tile);
            if (j["rifts"] is JArray rifts)
                foreach (JObject r in rifts) m.Rifts.Add(new MapMarker { Name = (string)r["id"], Pos = V(r["pos"]), WidthTiles = r["widthTiles"] != null ? (float)r["widthTiles"] : 0f, OpensNight = J.I(r, "opensNight", 0), Side = (string)r["side"] });
            if (j["ruins"] is JArray ruins)
                foreach (JObject r in ruins) m.Ruins.Add(new MapMarker { Name = (string)r["id"], Pos = V(r["pos"]), Reward = J.ItemMap(r["reward"]) });
            if (j["startPile"] is JObject sp) m.StartPile = J.ItemMap(sp);
            m.StartLevel = J.I(j, "startLevel", 1);
            m.OpensAtNight = J.B(j, "opensAtNight", false);
            m.LastNight = J.I(j, "lastNight", 0);
            m.NoWin = J.B(j, "noWin", false);
            if (j["moons"] is JObject mo)
            {
                m.FullMoonEvery = J.I(mo, "fullEvery", 0); m.BloodMoonEvery = J.I(mo, "bloodEvery", 0);
                if (mo["full"] is JArray fl) { var l = new List<int>(); foreach (var x in fl) l.Add((int)x); m.FullMoons = l.ToArray(); }
                if (mo["blood"] is JArray bl) { var l = new List<int>(); foreach (var x in bl) l.Add((int)x); m.BloodMoons = l.ToArray(); }
            }
            if (j["prebuilt"] is JObject pb) m.Prebuilt = ReadPrebuilt(pb, tile);
            ReadMapSwitches(j, m, tile);
            if (j["endless"] is JObject en)
            {
                var e = new EndlessWaves { PerMinute = J.F(en, "perMinute", 30), BreakerShare = J.F(en, "breakerShare", 0), FromMinute = J.F(en, "fromMinute", 0) };
                if (en["mix"] is JObject mix) foreach (var kv in mix.Properties()) e.Mix.Add((kv.Name, (float)kv.Value));
                m.Endless = e;
            }
            return m;
        }

        /// <summary>A row's polygon, in metres; what names the row when it has fewer than three points.</summary>
        static Vec2[] MapPolygon(JObject row, float tile, string what)
        {
            var poly = (JArray)row["polygon"];
            if (poly == null || poly.Count < 3) throw new ContentException($"{what}: a polygon needs at least three points");
            var pts = new Vec2[poly.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = J.V(poly[i]) * tile;
            return pts;
        }

        /// <summary>What the ground of a map is made of: nodes, water, mountains, the rifts' dead soil, belt only ground, forest, plateaus and their ramps.</summary>
        static void ReadMapGround(JObject j, MapData m, float tile)
        {
            Vec2 V(JToken t) => J.V(t) * tile;
            if (j["nodes"] is JArray nodes)
                foreach (JObject n in nodes)
                    m.Nodes.Add(new MapNode
                    {
                        Name = (string)n["id"], Kind = J.S(n, "kind"), Pos = V(n["pos"]),
                        Radius = J.F(n, "radius", 2.5f) * tile, Amount = J.F(n, "amount", 100), Purity = J.F(n, "purity", 1),
                    });
            if (j["water"] is JArray water)
                foreach (JObject w in water)
                {
                    var poly = (JArray)w["polygon"];
                    var pts = new Vec2[poly.Count];
                    for (int i = 0; i < pts.Length; i++) pts[i] = V(poly[i]);
                    var mw = new MapWater { Name = (string)w["id"], Polygon = pts, Freezes = J.B(w, "freezes", false), River = J.S(w, "kind") == "river" };
                    if (w["fords"] is JArray fords) foreach (var f in fords) mw.Fords.Add(V(f));
                    m.Water.Add(mw);
                }
            if (j["mountains"] is JArray mountains)
                foreach (JObject mt in mountains)
                {
                    if (J.B(mt, "passable", false)) continue; // drawn only: the sim treats it as ground
                    var pts = MapPolygon(mt, tile, $"mountain {(string)mt["id"]}");
                    m.Mountains.Add(new MapMountain { Name = (string)mt["id"], Polygon = pts });
                }
            if (j["groundZones"] is JArray zones)
                foreach (JObject z in zones)
                {
                    if (J.S(z, "zone") != "rift") continue; // the other zones are the ground's look only
                    var pts = MapPolygon(z, tile, "groundZones rift");
                    m.DeadSoil.Add(new MapMountain { Name = "rift", Polygon = pts });
                }
            if (j["beltOnly"] is JArray beltOnly)
                foreach (JObject bo in beltOnly)
                {
                    var pts = MapPolygon(bo, tile, $"beltOnly {(string)bo["id"]}");
                    m.BeltOnly.Add(new MapMountain { Name = (string)bo["id"], Polygon = pts });
                }
            if (j["forest"] is JArray forest)
                foreach (JObject fo in forest)
                {
                    var pts = MapPolygon(fo, tile, $"forest {(string)fo["id"]}");
                    m.Forest.Add(new MapMountain { Name = (string)fo["id"], Polygon = pts });
                }
            if (j["plateaus"] is JArray plateaus)
                foreach (JObject pl in plateaus)
                {
                    var pts = MapPolygon(pl, tile, $"plateau {(string)pl["id"]}");
                    var p = new MapPlateau { Name = (string)pl["id"], Polygon = pts };
                    if (pl["slope"] is JObject sl && sl["foot"] != null && sl["top"] != null) p.SlopeRun = Vec2.Dist(V(sl["foot"]), V(sl["top"]));
                    p.Height = J.F(pl, "height", MapRow.DefaultPlateauHeight);
                    if (pl["ramps"] is JArray ramps)
                        foreach (JArray r in ramps)
                        {
                            if (r.Count != 2) throw new ContentException($"plateau {p.Name}: a ramp is two points");
                            p.Ramps.Add((V(r[0]), V(r[1])));
                        }
                    m.Plateaus.Add(p);
                }
            if (m.Plateaus.Count > 255) throw new ContentException("at most 255 plateaus on a map");
        }

        /// <summary>What a map starts with already built: buildings (and how each is set), junctions, belts, walls, units.</summary>
        static Prebuilt ReadPrebuilt(JObject pb, float tile)
        {
            Vec2 V(JToken t) => J.V(t) * tile;
            var p = new Prebuilt();
            if (pb["buildings"] is JArray bs)
                foreach (JObject b in bs)
                {
                    if (b["fill"] != null) p.Fill[p.Buildings.Count] = J.F(b, "fill", 0f);
                    if (b["rally"] != null) p.Rally[p.Buildings.Count] = V(b["rally"]);
                    if (J.S(b, "item") is string pick) p.Item[p.Buildings.Count] = pick;
                    int bi = p.Buildings.Count;
                    if (b["level"] != null) (p.Level ??= new Dictionary<int, int>())[bi] = J.I(b, "level", 1);
                    if (J.S(b, "focus") is string fo) (p.Focus ??= new Dictionary<int, string>())[bi] = fo;
                    if (J.S(b, "rule") is string ru) (p.Rule ??= new Dictionary<int, string>())[bi] = ru;
                    if (J.S(b, "filter") is string fi) (p.Filter ??= new Dictionary<int, string>())[bi] = fi;
                    if (J.S(b, "ammo") is string am) (p.Ammo ??= new Dictionary<int, string>())[bi] = am;
                    if (b["paused"] != null) (p.Paused ??= new Dictionary<int, bool>())[bi] = J.B(b, "paused", false);
                    p.Buildings.Add((J.S(b, "kind"), V(b["pos"]), J.I(b, "rotation", 0)));
                }
            if (pb["splitters"] is JArray ss) foreach (JObject sx in ss) p.Splitters.Add((V(sx["pos"]), J.I(sx, "rotation", 0)));
            if (pb["belts"] is JArray bl)
                foreach (var line in bl)
                {
                    var pts = new List<Vec2>();
                    var arr = line is JObject lo ? lo["points"] as JArray : line as JArray;
                    if (arr != null) foreach (var pt in arr) pts.Add(V(pt));
                    p.Belts.Add(pts);
                }
            if (pb["walls"] is JArray ws) foreach (JObject w in ws) p.Walls.Add((V(w["from"]), V(w["to"]), J.S(w, "kind"), J.F(w, "hp", 0f)));
            if (pb["units"] is JArray us) { p.Units = new List<(string, Vec2)>(); foreach (JObject u in us) p.Units.Add((J.S(u, "kind"), V(u["pos"]))); }
            return p;
        }

        /// <summary>A map's switches (day only, endless pile, bare...), its "range" block, and its lanes.</summary>
        static void ReadMapSwitches(JObject j, MapData m, float tile)
        {
            Vec2 V(JToken t) => J.V(t) * tile;
            m.DayOnly = J.B(j, "dayOnly", false);
            m.EndlessPile = J.B(j, "endlessPile", false); m.FireCannotGoOut = J.B(j, "fireCannotGoOut", false); m.RevealAll = J.B(j, "revealAll", false); m.TowerCounters = J.B(j, "towerCounters", false); m.Bare = J.B(j, "bare", false); m.EndlessAmmo = J.B(j, "endlessAmmo", false);
            // 19 Nov night (content's shape): a "range" block holds the same, with noNight, noLose, allUnlocked and buildAnywhere; it turns on the counters and lifts the fog.
            var range = j["range"] as JObject;
            if (range != null)
            {
                m.DayOnly |= J.B(range, "noNight", false); m.FireCannotGoOut |= J.B(range, "noLose", false); m.EndlessPile |= J.B(range, "endlessPile", false);
                m.BuildAnywhere = J.B(range, "buildAnywhere", false); m.Bare |= J.B(range, "bare", false); m.EndlessAmmo |= J.B(range, "endlessAmmo", false); m.WallsHold = J.B(range, "wallsHold", false); m.LanePassive = J.B(range, "lanePassive", true);
                if (J.B(range, "allUnlocked", false)) m.StartLevel = 99;   // clamped to the top level
                m.RevealAll = true; m.TowerCounters = true;
            }
            if ((range?["lanes"] ?? j["lanes"]) is JArray lanesJ)
            {
                m.Lanes = new List<RangeLane>();
                foreach (JObject l in lanesJ)
                    m.Lanes.Add(new RangeLane { Id = J.S(l, "id") ?? ("lane_" + m.Lanes.Count), Enemy = J.S(l, "enemy"), Count = J.I(l, "count", 10), Every = J.F(l, "everySeconds", 20f), From = V(l["from"]), To = V(l["to"]), Width = l["width"] != null ? (float)l["width"] * tile : 0f });
            }
        }
    }

    // ----- the game layer's own settings, read from content -----

    public sealed class SeasonConfig
    {
        public string Name;
        public float DayScale = 1, NightScale = 1, UnitSpeedScale = 1, WoodsRegrowPerMinute, BeltSpeedScale = 1;
        public bool WoodsRegrow, LakesFrozen;
        /// <summary>Scale on every node's regrowth this season (0: nothing grows back).</summary>
        public float RegrowMultiplier = 1;
    }

    public sealed class CalendarConfig
    {
        public float DaySeconds = 120, DuskSeconds = 20, NightSeconds = 120;
        public int NightsPerSeason = 3;
        public readonly List<SeasonConfig> Seasons = new List<SeasonConfig>();
        public int TotalNights => NightsPerSeason * Math.Max(1, Seasons.Count);
    }

    /// <summary>One kind in a night's wave: how many, in how many groups, how far apart. Each group comes out whole, as a swarm.</summary>
    public sealed class WaveEntry
    {
        public int Enemy; public int Count; public int Groups = 1; public float SecondsApart;
        /// <summary>19 Nov, rules 52 (a wave is a composed attack): seconds after the wave starts before this row's first group comes out ("delaySeconds").</summary>
        [SaveAdded(23)] public float DelaySeconds;
        /// <summary>19 Nov, rules 52: the dome holder kind this row keeps under ("follows": "shield_husk"), -1 none.</summary>
        [SaveAdded(23)] public int Follows = -1;
        /// <summary>19 Nov night, rules 82 (content: "one runner every N seconds for the whole day"): a day row's trickle, a group of Count every this many seconds from its delay to the day's end; 0 none.</summary>
        [SaveAdded(25)] public float EverySeconds;
    }

    /// <summary>
    /// 16 Nov ("afterLastNight", content e312358): with L the last listed night, night L+i repeats night L's byRift rows, counts times
    /// CountGrowth^i (rounded), enemy strength times StrengthGrowth^i on top of night L's. When i is a multiple of BossEvery the k-th boss comes
    /// (k from 0): BossPool[k mod size] on its rift, its hit points times its last hand made hpScale (1 if none) times BossHpGrowth to the
    /// number of times it has come since L (its first time counts 1).
    /// </summary>
    public sealed class AfterLastNight
    {
        public float CountGrowth = 1.2f, StrengthGrowth = 1.1f, BossHpGrowth = 1.25f;
        public int BossEvery = 2;
        public readonly List<(int enemy, string rift)> BossPool = new List<(int, string)>();
    }

    public sealed class NightWaves
    {
        public int Night;
        public readonly List<WaveEntry> PerRift = new List<WaveEntry>();
        /// <summary>"total" instead of "perRift" (Yassine, 8 Nov evening): the counts are for the whole night, split over the open rifts as evenly as they go, the remainder to the first ones.</summary>
        public bool Total;
        public int Boss = -1;
        public int BossRift;
        /// <summary>16 Nov, the abbey: this night lasts at most this many seconds ("maxSeconds"); 0: the calendar's night.</summary>
        [SaveAdded(4)] public float MaxSeconds;
        /// <summary>16 Nov ("endsWhenClear"): the night ends once no enemy is alive and none is left to come. Every night already does (CalendarAfterStep); kept as read.</summary>
        [SaveAdded(4)] public bool EndsWhenClear;
        /// <summary>16 Nov, the abbey's wave design ("byRift": {"rift_a": [rows], ...}): each rift's own rows, counts for that rift's whole night. Null: the night uses perRift or total.</summary>
        [SaveAdded(4)] public List<(string rift, WaveEntry row)> ByRift;
        /// <summary>16 Nov ("bosses": [{"enemy", "rift", "hpScale"}]): more than one boss a night, each out of its rift, its hit points times hpScale. Null: none past "boss".</summary>
        [SaveAdded(4)] public List<(int enemy, string rift, float hpScale)> Bosses;
        /// <summary>16 Nov (Yassine: "waves of monsters don't stop coming from the rift, during the day and the night"): the day before this night, each rift's rows ("day": {"byRift": ...}), whole day counts, groups spread over the day. Null: none.</summary>
        [SaveAdded(8)] public List<(string rift, WaveEntry row)> Day;
    }

    public sealed class WavesConfig
    {
        public float NightlyGrowth = 1.2f;
        /// <summary>Every enemy spawned on night n has hp and hits times this to the power n minus 1, bosses too (8 Nov night). 1: no change.</summary>
        public float NightlyStrength = 1f;
        /// <summary>10 Nov, the valley: on a map with two rifts or more, one rift sends each night (picked at dusk, never the same three nights running); a boss night opens them all.</summary>
        public bool OneRiftPerNight;
        /// <summary>10 Nov: a few enemies kept near each rift by day ("roamers": [{enemy, count, rift, radiusTiles}]).</summary>
        public readonly List<RoamerGroup> Roamers = new List<RoamerGroup>();
        public readonly List<NightWaves> Nights = new List<NightWaves>();
        /// <summary>16 Nov, the abbey without end ("afterLastNight"): how the nights past the last listed one grow. Null: the old nightlyGrowth on per rift rows.</summary>
        [SaveAdded(6)] public AfterLastNight AfterLast;
        /// <summary>A map's few enemies by day. Null: none.</summary>
        public DayTrickle Day;
    }

    /// <summary>Count enemies of kind Enemy kept by day within Radius metres of rift Rift (its index in the map's list).</summary>
    public sealed class RoamerGroup { public int Enemy, Count, Rift; public float Radius; }

    /// <summary>From day FromNight on, every EverySeconds of daylight Count enemies walk out of an open rift, spared by the light.</summary>
    public sealed class DayTrickle
    {
        public int Enemy, Count = 1, FromNight = 1;
        public float EverySeconds = 60;
    }

    public sealed class HeroConfig
    {
        public float Speed = 6, Hp = 150, AuraRadius = 6, AuraSpeedBonus = 0.5f;
        public int StackMax = 10;
        public float BowDamage = 10, BowRange = 9, BowShotsPerSecond = 1;
        public DamageKind BowDamageKind = DamageKind.Pierce;
        public float SwordDamage = 25, SwordRange = 1.8f, SwordHitsPerSecond = 1.2f;
        /// <summary>11 Nov night: the sword swings through an arc this wide in front of him and hits every enemy on his floor inside it (0: one enemy, as before).</summary>
        public float SwordArcDegrees = 120;
        /// <summary>13 Nov: seconds an enemy hit by the sword cannot strike (its wind-up is dropped); 0 turns the stagger off.</summary>
        public float SwordStaggerSeconds = 0.5f;
        public DamageKind SwordDamageKind = DamageKind.Physical;
        public float GatherSecondsPerItem = 1, LoadSecondsPerItem = 0.2f, RevealRadius = 10, RespawnSeconds = 20;
        /// <summary>How far from the hero things are built and taken down; 0 anywhere.</summary>
        public float BuildRadius;
        /// <summary>14 Nov (Yassine: "the zone of building of the hero during the night should be very small, like his range of bow"): the build
        /// circle round the hero at night (hero.json nightBuildRadius, the bow's range when absent; 0: the day's circle at night too).</summary>
        [Hollowtide.Core.SaveAdded] public float NightBuildRadius;
        /// <summary>14 Nov (Yassine): in winter the circle by day too (hero.json winterBuildRadius, the night's when absent; 0: the day's circle in winter).</summary>
        [Hollowtide.Core.SaveAdded] public float WinterBuildRadius;
        /// <summary>17 Nov, rules 25: from the first of this season on (hero.json nightShrinkFrom, "winter"), the night's build range shrinks from the day's to nightBuildRadius.</summary>
        [Hollowtide.Core.SaveAdded(9)] public string NightShrinkFrom = "winter";
        /// <summary>Over these first seconds of the night (hero.json nightShrinkSeconds); 0: the whole night (its cap).</summary>
        [Hollowtide.Core.SaveAdded(9)] public float NightShrinkSeconds;
    }

    public sealed class HearthfireLevel { public int Level; public int WoodToReach; public List<(int item, int count)> ToNext = new List<(int, int)>(); public int UnitCap; public float RevealRadius; public float HealPerSecondByDay = -1; }

    /// <summary>Everything Sim.Create needs, built from a ContentSet: Core tables plus this game's settings.</summary>
    /// <summary>
    /// One technology of the ember tree (tech.json): bought with one ember, in its column a tier at a time (tier 2 needs every tier 1 of its column).
    /// Effect is one of TechEffects; Amount its number (a percent, metres, a total or a multiplier, as the effect says).
    /// </summary>
    public sealed class TechKind
    {
        public string Id, Column, Name, Line, Icon, Effect; public int Tier; public float Amount;
        /// <summary>18 Nov, the tree (docs/tech-tree.md): its branch (hero, towers, economy, fortress; null: an old column row, bought tier by tier),
        /// embers it costs, rows to buy first, a fork whose side picked must be bought whole first, its own fork and side (buying one side
        /// locks the others), the tower family an effect is for (null: every tower) and the wall material (null: both).</summary>
        [SaveAdded(15)] public string Branch, RequiresSideOf, Fork, Side, Family, Material;
        [SaveAdded(15)] public int Cost = 1;
        [SaveAdded(15)] public string[] Requires;
    }

    public static class TechEffects
    {
        public const string ArrowDamagePct = "arrowDamagePct", TowerRangeAdd = "towerRangeAdd", TowerReloadPct = "towerReloadPct", BallistaBoltsPerShot = "ballistaBoltsPerShot",
            HeroCarry = "heroCarry", HeroSpeedPct = "heroSpeedPct", HeroBowDamageMul = "heroBowDamageMul", HeroRespawnMul = "heroRespawnMul",
            RefinerSpeedPct = "refinerSpeedPct", MineSpeedPct = "mineSpeedPct", TreeRegrowMul = "treeRegrowMul", BeltSpeedPct = "beltSpeedPct", CatapultLeadShot = "catapultLeadShot",
            // 18 Nov, the tree (docs/tech-tree.md)
            TowerDamagePct = "towerDamagePct", NightBuildRadius = "nightBuildRadius", HeroBowRange = "heroBowRange", HeroBowArrows = "heroBowArrows", HeroAxeReach = "heroAxeReach",
            HeroAxeArcDegrees = "heroAxeArcDegrees", HeroAxeStunSeconds = "heroAxeStunSeconds", MarkAndCleave = "markAndCleave", VolleyRadius = "volleyRadius", ArrowsIgnite = "arrowsIgnite",
            BlastRadius = "blastRadius", RockSplits = "rockSplits", ChainJumps = "chainJumps", BoltStunSeconds = "boltStunSeconds", FlyersFirst = "flyersFirst",
            BuildCostPct = "buildCostPct", AmmoDayMul = "ammoDayMul", AmmoNightMul = "ammoNightMul", Boneworks = "boneworks", RepairPct = "repairPct", WallHpPct = "wallHpPct",
            GateHpPct = "gateHpPct", WallAttackers = "wallAttackers", TrapCharges = "trapCharges", TrapStopSeconds = "trapStopSeconds", TrapPushDamage = "trapPushDamage", BlueprintDawn = "blueprintDawn";
        /// <summary>18 Nov (ui): the effects the sim applies today; the rest of All are read and do nothing yet ("coming soon" on the tree).</summary>
        public static readonly string[] Live = { ArrowDamagePct, TowerRangeAdd, TowerReloadPct, BallistaBoltsPerShot, HeroCarry, HeroSpeedPct, HeroBowDamageMul, HeroRespawnMul, RefinerSpeedPct, MineSpeedPct,
            TreeRegrowMul, BeltSpeedPct, CatapultLeadShot, TowerDamagePct, NightBuildRadius, HeroBowRange, HeroAxeReach };
        public static readonly string[] All = { ArrowDamagePct, TowerRangeAdd, TowerReloadPct, BallistaBoltsPerShot, HeroCarry, HeroSpeedPct, HeroBowDamageMul, HeroRespawnMul, RefinerSpeedPct, MineSpeedPct, TreeRegrowMul, BeltSpeedPct, CatapultLeadShot,
            TowerDamagePct, NightBuildRadius, HeroBowRange, HeroBowArrows, HeroAxeReach, HeroAxeArcDegrees, HeroAxeStunSeconds, MarkAndCleave, VolleyRadius, ArrowsIgnite, BlastRadius, RockSplits,
            ChainJumps, BoltStunSeconds, FlyersFirst, BuildCostPct, AmmoDayMul, AmmoNightMul, Boneworks, RepairPct, WallHpPct, GateHpPct, WallAttackers, TrapCharges, TrapStopSeconds, TrapPushDamage, BlueprintDawn };
    }

    public sealed class GameContent
    {
        public GameTables Tables;
        /// <summary>
        /// 19 Nov, rules 57 (content's advice rows): advice.json's rows with "when": "first_seen" (its id, and the enemy kind whose first showing
        /// fires it) and the row with "when": "full_moon". Read from content at every start, never saved.
        /// </summary>
        [NotSaved] public List<(string id, int enemy)> AdviceFirstSeen = new List<(string, int)>();
        [NotSaved] public string AdviceFullMoon;
        /// <summary>19 Nov night, rules 77 (content): the row with "when": "blood_moon", fired at a blood moon's dusk in place of the full_moon row.</summary>
        [NotSaved] public string AdviceBloodMoon;
        /// <summary>19 Nov night, rules 80 (content, design: before each night with a new kind the game says what to build): rows with "when": "night_coming", "night": N and an optional "map" (matched against the map's name, case aside), fired once early on day N, the day before night N.</summary>
        [NotSaved] public List<(string id, int night, string map)> AdviceNightComing = new List<(string, int, string)>();
        /// <summary>19 Nov night, rules 81: rows with "when": "dawn_hurt", "night": N, optional "map": fired at the dawn after night N if a wall, gate, tower or building is hurt or a ruin.</summary>
        [NotSaved] public List<(string id, int night, string map)> AdviceDawnHurt = new List<(string, int, string)>();
        /// <summary>The ember tree, in file order, and the core level the first ember comes at (one per level from there).</summary>
        public readonly List<TechKind> Techs = new List<TechKind>();
        public int EmbersFromLevel = 2;
        /// <summary>18 Nov, the ember pace (tech.json): embers per base level from EmbersFromLevel, at each dawn after a night survived, for the first boss killed.</summary>
        [SaveAdded(15)] public int EmbersPerLevel = 1, EmbersPerNight, EmbersFirstBoss;
        /// <summary>tutorial.json, or null.</summary>
        public TutorialPlan Tutorial;
        /// <summary>12 Nov: the guided games in order (tutorial.json "games"); Tutorial is the first. Empty without tutorial.json.</summary>
        public List<TutorialPlan> Guided = new List<TutorialPlan>();
        /// <summary>The "start" game's number in Guided (0 when the file names none).</summary>
        public int GuidedStart;
        public CalendarConfig Calendar = new CalendarConfig();
        public WavesConfig Waves = new WavesConfig();
        public HeroConfig Hero = new HeroConfig();
        public readonly List<HearthfireLevel> HearthfireLevels = new List<HearthfireLevel>();
        public int HearthfireKind = -1, OutpostKind = -1;
        /// <summary>The core level the stone upgrade needs.</summary>
        public int ReinforceLevel = 1;
        /// <summary>18 Nov: the fire level the iron upgrade (level 3) needs (the hearthfire row's "ironUpgradeLevel"; absent: ReinforceLevel).</summary>
        [SaveAdded(14)] public int IronUpgradeLevel = 1;
        public float OutpostReveal = 14, OutpostSeesRiftWithin = 14;
        public int HeroUnitKind = -1;
        public ShotKind BowShot, SwordShot;
        public int Wood = -1;
        /// <summary>Which item each node kind gives: woods to wood, quarry to stone and so on.</summary>
        public readonly Dictionary<string, int> NodeItem = new Dictionary<string, int>();
        /// <summary>Per node kind name: wood grown back per second (0 none) and the most it grows back to (0: its starting amount).</summary>
        public readonly Dictionary<string, (float perSecond, float max)> NodeRegrow = new Dictionary<string, (float, float)>();
        /// <summary>Per node kind name: seconds an extractor takes per item there (nodes.json secondsPerItem), overriding the extractor's own.</summary>
        public readonly Dictionary<string, float> NodeSeconds = new Dictionary<string, float>();
        /// <summary>Seconds Take down needs on a node of this kind (a tree); absent or 0: at once.</summary>
        public readonly Dictionary<string, float> NodeCutSeconds = new Dictionary<string, float>();
        /// <summary>
        /// The sockets of a building kind turned by a rotation, from the catalog alone (no world needed): each as its side (0 north,
        /// 1 east, 2 south, 3 west) and whether belts go in there; inputs first, then outputs, sides in that order. The very sides
        /// placement and Check link belts to. Empty for "splitter" (a fork has no fixed sides) and for an unknown kind.
        /// </summary>
        public IReadOnlyList<(int side, bool input)> Sockets(string kind, int rotation)
        {
            var list = new List<(int, bool)>();
            int k = Tables.FindBuilding(kind);
            if (k < 0) return list;
            int rot = ((rotation % 360) + 360) % 360 / 90 * 90;
            int ins = Sides.Rotate(World.InSidesFor(Tables.Buildings[k]), rot), outs = Sides.Rotate(World.OutSidesFor(Tables.Buildings[k]), rot);
            for (int s = 0; s < 4; s++) if ((ins & (1 << s)) != 0) list.Add((s, true));
            for (int s = 0; s < 4; s++) if ((outs & (1 << s)) != 0) list.Add((s, false));
            return list;
        }

        /// <summary>How long a tile is in world units (metres): the one place that says it. Every length in content is a count of tiles. One metre since the grid was halved (DESIGN.md, 7 Nov night).</summary>
        public const float TileSize = 1f;

        /// <summary>World units per content length: TileSize once the content file says "lengthsIn": "tiles", 1 for one still in world units.</summary>
        [ThreadStatic] static float lengthScale;
        static float LengthScale => lengthScale > 0 ? lengthScale : 1f;

        /// <summary>A length or a speed from content, in world units. The default is already in world units.</summary>
        /// <summary>A list of side names ("north", "east", "south", "west") as Sides bits. An unknown name is a content error.</summary>
        static int SideBits(JToken token, string row, string key)
        {
            int bits = 0;
            foreach (var x in token is JArray a ? (IEnumerable<JToken>)a : new[] { token })
            {
                int bit = Sides.Parse((string)x);
                if (bit == 0) throw new ContentException($"{row} \"{key}\" has unknown side {x}");
                bits |= bit;
            }
            return bits;
        }

        static float Len(JObject o, string key, float worldDefault) => o[key] != null ? (float)o[key] * LengthScale : worldDefault;

        /// <summary>The stone upgrade's hit point scale (limits.json stoneHpScale, default 2).</summary>
        public float StoneHpScale = 2f;
        /// <summary>17 Nov: level 3 (iron) hit points, times the stone ones (limits.json "ironHpScale").</summary>
        [SaveAdded(12)] public float IronHpScale = 1.5f;
        /// <summary>limits.json: World.CrowdSpacingScale unless SimOptions sets one.</summary>
        public float CrowdSpacing = DefaultCrowdSpacing;
        public const float DefaultCrowdSpacing = 1.25f;
        /// <summary>limits.json: how wide a rift's portal is, in world units, and the seconds a group takes to walk out of it.</summary>
        public float PortalWidth = 10f, PortalSpawnSeconds = 2f;
        /// <summary>15 Nov, level 12: how many of a night's leftovers shelter on the dead soil at dawn, per rift (limits.shelterPerRift); the rest burn.</summary>
        [SaveAdded(2)] public int ShelterPerRift = 100;
        /// <summary>16 Nov, rules 19: the longest a night lasts (limits.json "nightCapSeconds"); it ends sooner when cleared. Reaching it is a finding.</summary>
        [SaveAdded(8)] public float NightCapSeconds = 300f;
        /// <summary>
        /// 18 Nov (design: tune his next nights without restarting his game): limits.json "enemyCountScale" multiplies every wave row's count
        /// from the next dusk (rounded up; bosses not), "enemyHpScale" and "enemyDamageScale" every enemy's health and hits on top of the rows.
        /// Read fresh at every start and resume (content, not the save). 1 by default.
        /// </summary>
        [SaveAdded(22)] public float EnemyCountScale = 1f, EnemyHpScale = 1f, EnemyDamageScale = 1f;
        public int WoodsNodeKind = -1;
        public int TicksPerFrameCap = 4;
        /// <summary>False when the belt or the splitter is above the build's ring: placing one is refused.</summary>
        public bool BeltAllowed = true, SplitterAllowed; // the fork is gone from the build bar (7 Nov, the junction): only a content "splitter" row brings it back
        /// <summary>Per item: true when its ring is inside this build. Items above it exist by name only.</summary>
        public bool[] ItemAllowed;
        public int MaxRing = 3;
        /// <summary>rings.json for the ring this content was built for (null when none): the sim lays its map part on the map.</summary>
        public JObject RingPatch;
        /// <summary>Hit points the Hearthfire gets back per second during the Day phase, never above its maximum.</summary>
        public float HearthfireHealPerSecondByDay;
        /// <summary>11 Nov: within this many metres of the core the hero heals HeroHealPerSecond and every other unit UnitHealPerSecond; nowhere else.</summary>
        public float HealRadius = 10f, HeroHealPerSecond = 3f, UnitHealPerSecond = 2f;
        /// <summary>The enemy kind marked guardsRift: one sits on each rift and its death closes that rift. -1 when none at this ring.</summary>
        public int RiftGuardKind = -1;

        /// <summary>The node kinds when nodes.json is missing, and the order they load in. nodes.json may change the item and add kinds.</summary>
        static readonly Dictionary<string, string> NodeKindToItem = new Dictionary<string, string>
        {
            { "woods", "wood" }, { "quarry", "stone" }, { "iron", "iron_ore" }, { "coal", "coal" },
            { "copper", "copper" }, { "lapis", "lapis" }, { "silver", "silver" },
        };

        /// <summary>Default flight speeds per projectile, metres per second. 0 lands at once.</summary>
        static readonly Dictionary<string, float> ProjectileSpeeds = new Dictionary<string, float>
        {
            { "arrow", 24 }, { "stoneArrow", 24 }, { "ironArrow", 24 }, { "fireArrow", 24 }, { "frost", 16 }, { "rock", 12 },
            { "firePot", 12 }, { "icePot", 12 }, { "flame", 0 }, { "arc", 0 }, { "holyPulse", 0 },
        };

        /// <summary>Builds the tables. maxRing drops buildings, enemies and units of later rings (1 for a ring one build). profile picks the limits block.</summary>
        public static GameContent Build(ContentSet c, int maxRing = 3, string profile = "desktop")
        {
            var g = new GameContent { MaxRing = maxRing, RingPatch = c.Rings[maxRing.ToString(CultureInfo.InvariantCulture)] as JObject };
            c = c.ForRing(maxRing);
            ReadTech(c, g);
            lengthScale = J.S(c.Limits, "lengthsIn") == "tiles" ? TileSize : 1f;
            var t = new GameTables();
            g.Tables = t;
            ReadItemsAndNodes(c, g, t, maxRing);
            ReadLimits(c, g, t, profile);   // limits first: they size everything
            ReadEnemies(c, g, t, maxRing);   // before buildings, so spawns can refer to them
            LinkEnemies(c, t);
            ReadUnits(c, t, maxRing);
            ReadHero(c, g, t);
            ReadBuildings(c, g, t, maxRing);   // buildings, belts, walls, traps
            ReadSeasons(c, g);

            // Waves.
            g.Waves.NightlyGrowth = J.F(c.Waves, "nightlyGrowth", 1.2f);
            g.Waves.NightlyStrength = J.F(c.Waves, "nightlyStrength", 1f);
            ReadNights(c.Waves, t, c.Enemies, g.Waves, "waves.json");

            ReadWallKindScales(c, t);   // once the walls are known
            ReadAdvice(c, g, t);
            ReadPrefers(c, t);         // once the buildings are known

            t.Seal();
            return g;
        }

        /// <summary>The guided games, the ember numbers and the technologies.</summary>
        static void ReadTech(ContentSet c, GameContent g)
        {
            if (c.Tutorial.Count > 0) { g.Guided = TutorialPlan.ReadAll(c.Tutorial); g.GuidedStart = TutorialPlan.Resolve(c.Tutorial, -1, null); g.Tutorial = g.Guided[g.GuidedStart]; }
            g.EmbersFromLevel = J.I(c.Tech, "embersFromLevel", 2);
            g.EmbersPerLevel = J.I(c.Tech, "embersPerLevel", 1);
            g.EmbersPerNight = J.I(c.Tech, "embersPerNight", 0);
            g.EmbersFirstBoss = J.I(c.Tech, "embersFirstBoss", 0);
            if (c.Tech["techs"] is JArray techs)
                foreach (JObject tr in techs)
                {
                    var tk = new TechKind { Id = J.S(tr, "id"), Column = J.S(tr, "column"), Tier = J.I(tr, "tier", 1), Name = J.S(tr, "name"), Line = J.S(tr, "line"), Icon = J.S(tr, "icon"), Effect = J.S(tr, "effect"), Amount = J.F(tr, "amount", 0),
                        Branch = J.S(tr, "branch"), RequiresSideOf = J.S(tr, "requiresSideOf"), Fork = J.S(tr, "fork"), Side = J.S(tr, "side"), Family = J.S(tr, "family"), Material = J.S(tr, "material"), Cost = J.I(tr, "cost", 1),
                        Requires = tr["requires"] is JArray rq ? rq.ToObject<string[]>() : null };
                    if (tk.Id == null) throw new ContentException("tech.json: a technology with no id");
                    if (System.Array.IndexOf(TechEffects.All, tk.Effect) < 0) throw new ContentException($"tech.json {tk.Id}: unknown effect {tk.Effect} ({string.Join(", ", TechEffects.All)})");
                    g.Techs.Add(tk);
                }
        }

        /// <summary>The items (their level, raw, junk, retired) and the node kinds.</summary>
        static void ReadItemsAndNodes(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Items.Properties()) t.Items.Add(p.Name);
            // Items stay known by name at every ring, but a recipe or a tower feed that uses an item above the ring is dropped.
            var itemAllowed = new bool[t.Items.Count];
            foreach (var p in c.Items.Properties()) itemAllowed[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "ring", 1) <= maxRing;
            g.ItemAllowed = itemAllowed;
            t.ItemRing = new int[t.Items.Count];
            foreach (var p in c.Items.Properties()) t.ItemRing[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "ring", 1);
            t.ItemLevel = new int[t.Items.Count];
            t.ItemRaw = new bool[t.Items.Count];
            foreach (var p in c.Items.Properties())
            {
                t.ItemLevel[t.Items.Find(p.Name)] = J.I((JObject)p.Value, "level", 1);
                t.ItemRaw[t.Items.Find(p.Name)] = J.B((JObject)p.Value, "raw", false);
                if (J.B((JObject)p.Value, "junk", false)) { t.ItemJunk ??= new bool[t.Items.Count]; if (t.ItemJunk.Length < t.Items.Count) System.Array.Resize(ref t.ItemJunk, t.Items.Count); t.ItemJunk[t.Items.Find(p.Name)] = true; }
                if (J.B((JObject)p.Value, "retired", false)) t.RetiredItem = t.Items.Find(p.Name); // 15 Nov: the plank, kept for old saves
            }
            g.Wood = t.Items.Find("wood");
            void AddNodeKind(string name, string defaultItem)
            {
                var nodeRow = c.Nodes?[name] as JObject; // nodes.json may be missing
                int item = t.Items.Find((nodeRow != null ? J.S(nodeRow, "item") : null) ?? defaultItem);
                if (item < 0) return;
                t.NodeKinds.Add(name);
                g.NodeItem[name] = item;
                if (nodeRow != null) g.NodeRegrow[name] = (J.F(nodeRow, "regrowPerSecond", 0), J.F(nodeRow, "maxAmount", 0));
                if (nodeRow != null && nodeRow["secondsPerItem"] != null) g.NodeSeconds[name] = J.F(nodeRow, "secondsPerItem", 0);
                if (nodeRow != null && nodeRow["cutSeconds"] != null) g.NodeCutSeconds[name] = J.F(nodeRow, "cutSeconds", 0);
            }
            foreach (var kv in NodeKindToItem) AddNodeKind(kv.Key, kv.Value);
            if (c.Nodes != null) foreach (var row in c.Nodes.Properties()) if (!NodeKindToItem.ContainsKey(row.Name)) AddNodeKind(row.Name, null);   // a kind new in nodes.json
            g.WoodsNodeKind = t.NodeKinds.Find("woods");
            if (g.WoodsNodeKind >= 0) t.BlockingNodeKinds = new[] { g.WoodsNodeKind }; // trees block walkers until cut (4 Nov, second batch)
        }

        /// <summary>limits.json: the sizes of the stores, the tuning knobs, the forms of the enemies by day, night and moon.</summary>
        static void ReadLimits(ContentSet c, GameContent g, GameTables t, string profile)
        {
            var lim = new Limits();
            g.StoneHpScale = J.F(c.Limits, "stoneHpScale", 2f);
            g.IronHpScale = J.F(c.Limits, "ironHpScale", 1.5f);
            t.MinesPerDeposit = J.I(c.Limits, "minesPerDeposit", 4);
            g.NightCapSeconds = J.F(c.Limits, "nightCapSeconds", 300f);
            t.BurnSecondsWood = J.F(c.Limits, "burnSecondsWood", 10f);   // 19 Nov night, rules 64
            g.EnemyCountScale = J.F(c.Limits, "enemyCountScale", 1f); g.EnemyHpScale = J.F(c.Limits, "enemyHpScale", 1f); g.EnemyDamageScale = J.F(c.Limits, "enemyDamageScale", 1f);   // 18 Nov: tuning knobs   // 16 Nov, rules 19: a night ends on clear, at most this long
            if (c.Limits["enemyForms"] is JObject forms)   // 16 Nov, day and night forms and moon nights
            {
                float F(string form, string key) => forms[form] is JObject o ? J.F(o, key, 1f) : 1f;
                t.DaySpeed = F("day", "speed"); t.DayDamage = F("day", "damage"); t.DayHp = F("day", "hp"); t.DaySize = F("day", "size");
                t.NightSpeed = F("night", "speed"); t.NightDamage = F("night", "damage"); t.NightHp = F("night", "hp"); t.NightSize = F("night", "size");
                t.FullMoonSpeed = F("fullMoon", "speed"); t.FullMoonDamage = F("fullMoon", "damage"); t.FullMoonHp = F("fullMoon", "hp"); t.FullMoonSize = F("fullMoon", "size");
                t.BloodMoonSpeed = F("bloodMoon", "speed"); t.BloodMoonDamage = F("bloodMoon", "damage"); t.BloodMoonHp = F("bloodMoon", "hp"); t.BloodMoonSize = F("bloodMoon", "size");
            }
            t.DepositsUnlimited = J.B(c.Limits, "depositsUnlimited", true);
            g.CrowdSpacing = J.F(c.Limits, "crowdSpacing", g.CrowdSpacing);
            g.PortalWidth = J.F(c.Limits, "portalWidthTiles", 5f) * TileSize;
            g.ShelterPerRift = J.I(c.Limits, "shelterPerRift", 100);
            g.PortalSpawnSeconds = J.F(c.Limits, "portalSpawnSeconds", 2f);
            if (c.Limits[profile] is JObject lp)
            {
                lim.MaxEnemies = J.I(lp, "maxEnemies", lim.MaxEnemies);
                lim.MaxProjectiles = J.I(lp, "maxProjectiles", lim.MaxProjectiles);
                lim.MaxBeltItems = J.I(lp, "maxBeltItems", lim.MaxBeltItems);
                lim.MaxUnits = J.I(lp, "maxUnits", lim.MaxUnits);
                g.TicksPerFrameCap = J.I(lp, "ticksPerFrameCap", g.TicksPerFrameCap);
            }
            t.Limits = lim;
        }

        /// <summary>Every enemy row of the ring, as its typed kind.</summary>
        static void ReadEnemies(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Enemies.Properties())
            {
                var e = (JObject)p.Value;
                if (J.I(e, "ring", 1) > maxRing) continue;
                var k = new GameEnemyKind
                {
                    Name = p.Name, Hp = J.F(e, "hp", 10), Speed = Len(e, "speed", 3), Damage = J.F(e, "damage", 1),
                    AttacksPerSecond = J.F(e, "attacksPerSecond", 1), Armor = J.F(e, "armor", 0),
                    Radius = Len(e, "size", 0.8f) * 0.5f, SeeksWeakSpot = J.B(e, "seeksWeakSpot", false), Flies = J.B(e, "flies", false), Ethereal = J.B(e, "ethereal", false), Climbs = J.B(e, "climbs", false),
                    AttackRange = Len(e, "range", Len(e, "attackRange", Len(e, "reach", 1.0f))), // metres beyond its own edge; default contact
                    WindupSeconds = J.F(e, "windupSeconds", 0),
                    Stationary = J.B(e, "stationary", false), Targets = Target(J.S(e, "targets"), p.Name),
                    IgnitesOnTouch = J.B(e, "ignitesOnTouch", false), FreezesTowerSeconds = J.F(e, "freezesTowerSeconds", 0), FreezeAuraRadius = Len(e, "freezeAuraRadius", 3f),
                    Boss = J.B(e, "boss", false), Breaker = Behaviour(J.S(e, "behaviour"), p.Name),
                    BurnPerSecondOnBuildings = J.F(e, "burnPerSecondOnBuildings", 10),
                    FreezeOncePerTower = J.B(e, "freezeOncePerTower", false),
                    // The four bosses (DESIGN.md, 7 Nov): each key absent means off.
                    LeapsWallLevel = J.I(e, "leapsWallLevel", 0), LeapSeconds = J.F(e, "leapSeconds", 1),
                    // The 8 Nov rules: each boss breaks a basic base its own way.
                    BreathEverySeconds = J.F(e, "breathEverySeconds", 12), BreathLength = Len(e, "breathTiles", 0), BreathHalfAngle = J.F(e, "breathDegrees", 60) * 0.5f,
                    BreathBurnSeconds = J.F(e, "breathBurnSeconds", 6), BreathBurnPerSecond = J.F(e, "breathBurnPerSecond", 0), BreathStoneScale = J.F(e, "breathStoneScale", 0.1f),
                    BreathUnitBurnSeconds = J.F(e, "breathUnitBurnSeconds", 3), BreathUnitBurnPerSecond = J.F(e, "breathUnitBurnPerSecond", 0), ChargeThrow = Len(e, "chargeThrowTiles", 0), ChargeTrampleDamage = J.F(e, "chargeTrampleDamage", 0),
                    SmashEverySeconds = J.F(e, "smashEverySeconds", 0), SmashRadius = Len(e, "smashTiles", 0), SmashDamage = J.F(e, "smashDamage", 0), SmashKillsUnits = J.B(e, "smashKillsUnits", false),
                    ChargeWithin = Len(e, "chargeWithinTiles", 0), ChargeSpeedScale = J.F(e, "chargeSpeedScale", 2), ChargeDamage = J.F(e, "chargeDamage", 0), ChargeRecoverySeconds = J.F(e, "chargeRecoverySeconds", 3), ChargeBackOff = Len(e, "chargeBackOffTiles", 0),
                    IgnoresTowers = J.B(e, "ignoresTowers", false), OnlyTowersHurt = J.B(e, "onlyTowersHurt", false),
                };
                if (J.B(e, "guardsRift", false)) { k.Stationary = true; if (g.RiftGuardKind < 0) g.RiftGuardKind = t.Enemies.Count; }
                for (int d = 0; d < DamageKinds.Count; d++) k.DamageMultiplier[d] = 1f;
                if (e["weakTo"] is JObject weak) foreach (var w in weak.Properties()) k.DamageMultiplier[(int)Damage(w.Name, p.Name)] *= (float)w.Value;
                if (e["resist"] is JObject res) foreach (var r in res.Properties()) k.DamageMultiplier[(int)Damage(r.Name, p.Name)] *= Math.Max(0f, 1f - (float)r.Value);
                k.DamageToBuildings = J.F(e, "damageToBuildings", -1);
                k.WallDamageScale = J.F(e, "wallDamageScale", 1f); k.HurtFloor = J.F(e, "hurtFloor", 0f);
                k.DomeRadius = Len(e, "domeRadiusTiles", 0); k.DomeCapacity = J.I(e, "domeCapacity", 0); k.DomeGather = Len(e, "domeGatherTiles", 0); k.DomeCrackSeconds = J.F(e, "domeCrackSeconds", 3f);
                if (k.DomeGather <= 0) k.DomeGather = k.DomeRadius * 3f;
                k.PileClimbs = J.B(e, "pileClimbs", false); k.ClimbSeconds = J.F(e, "climbSeconds", 1f);
                k.BlastRadius = Len(e, "blastRadiusTiles", 0); k.BlastDamage = J.F(e, "blastDamage", 0); k.BlastWallDamage = J.F(e, "blastWallDamage", 0); k.FuseSeconds = J.F(e, "fuseSeconds", 1f);
                k.ClubReach = J.F(e, "clubReachTiles", 0f) * TileSize;
                k.SiegeHoldSeconds = J.F(e, "siegeHoldSeconds", 25f); k.SiegeStep = J.F(e, "siegeStepTiles", 6f) * TileSize;   // rules 79
                k.SiegeWalls = J.B(e, "siegeWalls", false); k.BreathSweepDegrees = J.F(e, "breathSweepDegrees", 0);
                if (e["vsMaterial"] is JObject vm) { k.VsMaterial = new float[] { 1f, 1f, 1f }; foreach (var m in vm.Properties()) { int mi = Array.IndexOf(Materials.Names, m.Name); if (mi >= 0) k.VsMaterial[mi] = (float)m.Value; } }
                if (J.S(e, "class") is string cls) { int ci = t.EnemyClasses.IndexOf(cls); if (ci < 0) { ci = t.EnemyClasses.Count; t.EnemyClasses.Add(cls); } k.Class = ci; }
                // A ranged enemy's own arrow (feel, 8 Nov): "projectile", or boneArrow for one that shoots over walls.
                string own = J.S(e, "projectile") ?? (J.B(e, "shootsOverWalls", false) ? "boneArrow" : null);
                if (own != null)
                {
                    int pi = t.Projectiles.Add(own);
                    k.Shot = new GameShotKind { Projectile = pi, Damage = k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage, ShotsPerSecond = k.AttacksPerSecond, ProjectileSpeed = Speed(own, e) };
                }
                if (e["dives"] is JObject dive)
                {
                    k.DiveEverySeconds = J.F(dive, "everySeconds", 6);
                    k.DiveTakes = Math.Max(1, J.I(dive, "takesItems", 1));
                    if (dive["targets"] is JArray dt)
                        foreach (var v in dt)
                        {
                            string what = (string)v;
                            if (what == "belt") k.DiveBelts = true;
                            else if (what == "refiner") k.DiveRefiners = true;
                            else throw new ContentException($"{p.Name}: dives targets are belt and refiner, not {what}");
                        }
                }
                switch (J.S(e, "swims"))
                {
                    case null: break;
                    case "also": k.Swims = 1; break;
                    case "only": k.Swims = 2; break;
                    default: throw new ContentException($"{p.Name}: swims is \"also\" or \"only\", not {J.S(e, "swims")}");
                }
                if (e["shield"] is JObject shield)
                {
                    k.ShieldArcDegrees = J.F(shield, "arcDegrees", 180);
                    k.ShieldFrontTakes = Math.Max(0f, Math.Min(1f, J.F(shield, "frontTakes", 0)));
                    k.ShieldBackTakes = Math.Max(0f, J.F(shield, "backTakes", 1));
                    if (shield["blocks"] is JArray blocks) foreach (var bk in blocks) k.ShieldBlocks |= 1 << (int)Damage((string)bk, p.Name + " shield");
                }
                k.ShieldBurns = J.B(e, "shieldBurns", false);
                k.Rank = J.I(e, "rank", -1);   // 17 Nov, right of way
                k.NoStagger = J.B(e, "noStagger", false);
                k.FireArrowEverySeconds = J.F(e, "fireArrowEverySeconds", 0);
                k.FireArrowDrawSeconds = J.F(e, "fireArrowDrawSeconds", 3f);                    // 11 Nov evening: 3 s with the bow drawn
                k.FireArrowDamage = J.F(e, "fireArrowDamage", 0);
                k.RaiseEverySeconds = J.F(e, "raiseEverySeconds", 0);
                k.RaiseRadius = Len(e, "raiseRadius", 6);
                k.SummonEverySeconds = J.F(e, "summonEverySeconds", 0);
                k.HoldsPhase = J.B(e, "holdsNight", false);
                if (e["immune"] is JArray imm) foreach (var i in imm) k.DamageMultiplier[(int)Damage((string)i, p.Name)] = 0f;
                k.Ring = J.I(e, "ring", 1);
                t.Enemies.Add(k);
            }
        }

        /// <summary>What an enemy row says of other enemies and of items (on death, summons, junk, throws, spawns): read once every kind is known.</summary>
        static void LinkEnemies(ContentSet c, GameTables t)
        {
            foreach (var p in c.Enemies.Properties())
            {
                int ki = t.FindEnemy(p.Name);
                if (ki < 0) continue;
                if (p.Value["onDeath"] is JObject od)
                {
                    t.Enemies[ki].OnDeathKind = t.FindEnemy(J.S(od, "enemy"));
                    if (t.Enemies[ki].OnDeathKind < 0) throw new ContentException($"{p.Name}: onDeath names an unknown enemy {J.S(od, "enemy")}");
                    t.Enemies[ki].OnDeathCount = J.I(od, "count", 1);
                }
                if (p.Value["summons"] is JArray sl)                          // the necromancer's bosses, weakest first; one outside the run's ring is left out
                {
                    var list = new List<int>();
                    foreach (var sn in sl)
                    {
                        if (c.Enemies[(string)sn] == null) throw new ContentException($"{p.Name}: summons names an unknown enemy {(string)sn}");
                        int sk = t.FindEnemy((string)sn);
                        if (sk >= 0) list.Add(sk);
                    }
                    t.Enemies[ki].Summons = list.ToArray();
                }
                if (p.Value["throwsJunk"] is JObject tj)
                {
                    var jk = t.Enemy(ki);
                    jk.JunkItem = t.Items.Find(J.S(tj, "item") ?? "");
                    if (jk.JunkItem < 0) throw new ContentException($"{p.Name}: throwsJunk names an unknown item {J.S(tj, "item")}");
                    jk.JunkEverySeconds = J.F(tj, "everySeconds", 4f); jk.JunkRange = J.F(tj, "rangeTiles", 8f) * TileSize; jk.JunkCount = Math.Max(1, J.I(tj, "count", 1));
                }
                if (p.Value["throws"] is JObject th)
                {
                    var tk = t.Enemies[ki];
                    tk.ThrowsKind = t.FindEnemy(J.S(th, "enemy"));
                    tk.LoadReachTiles = J.F(th, "loadReachTiles", 3f); tk.ThrowLandDamage = J.F(th, "landDamage", 0f); tk.ThrowLandRadiusTiles = J.F(th, "landRadiusTiles", 1.5f);
                    tk.ThrowLifeLoss = J.F(th, "lifeLoss", 0.5f); tk.ThrowScatterTiles = J.F(th, "scatterTiles", 1.5f); tk.ThrowFlightSeconds = J.F(th, "flightSeconds", 1.5f);
                }
                if (!(p.Value["spawns"] is JObject sp)) continue;
                var k = t.Enemies[ki];
                k.SpawnsKind = t.FindEnemy(J.S(sp, "enemy"));
                k.SpawnEverySeconds = J.F(sp, "everySeconds", 3);
                k.SpawnsCount = J.I(sp, "count", 1);
            }
        }

        /// <summary>Every unit row of the ring.</summary>
        static void ReadUnits(ContentSet c, GameTables t, int maxRing)
        {
            foreach (var p in c.Units.Properties())
            {
                var u = (JObject)p.Value;
                if (J.I(u, "ring", 1) > maxRing) continue;
                var shot = new GameShotKind
                {
                    Projectile = u["projectile"] == null || u["projectile"].Type == JTokenType.Null ? -1 : t.Projectiles.Add((string)u["projectile"]),
                    Damage = J.F(u, "damage", 5), ShotsPerSecond = J.F(u, "attacksPerSecond", 1),
                    DamageKind = Damage(J.S(u, "damageKind") ?? "physical", p.Name), Effect = Effect(J.S(u, "effect"), out bool pierce),
                    EffectSeconds = J.F(u, "effectSeconds", 2), ConeDegrees = J.F(u, "coneDegrees", 0),
                };
                shot.ArmorPierce = pierce;
                shot.Vs = Vs(t, u["vs"], null);   // rules 58
                if (shot.Projectile >= 0) shot.ProjectileSpeed = Speed(t.Projectiles[shot.Projectile], u);
                ReadEffectNumbers(shot, u);
                var uk = new UnitKind
                {
                    Name = p.Name, Hp = J.F(u, "hp", 50), Speed = Len(u, "speed", 3), Range = Len(u, "range", 6),
                    Radius = Len(u, "size", 0.8f) * 0.5f, HitsAir = J.B(u, "hitsAir", false), Blocks = J.B(u, "blocks", false), Shot = shot,
                    RevealRadius = Len(u, "revealRadius", 6),
                };
                if (u["weakTo"] is JObject uw) foreach (var w in uw.Properties()) uk.DamageMultiplier[(int)Damage(w.Name, p.Name)] *= (float)w.Value;
                if (u["resist"] is JObject ur) foreach (var r in ur.Properties()) uk.DamageMultiplier[(int)Damage(r.Name, p.Name)] *= Math.Max(0f, 1f - (float)r.Value);
                t.Units.Add(uk);
                t.UnitRing.Add(J.I(u, "ring", 1));
            }
        }

        /// <summary>The hero is a special unit; its two weapons are shots built from hero.json.</summary>
        static void ReadHero(ContentSet c, GameContent g, GameTables t)
        {
            var h = c.Hero;
            g.Hero = new HeroConfig
            {
                Speed = Len(h, "speed", 6), Hp = J.F(h, "hp", 150), StackMax = J.I(h, "stackMax", 10),
                AuraRadius = Len(h, "auraRadius", 6), AuraSpeedBonus = J.F(h, "auraSpeedBonus", 0.5f),
                BowDamage = J.F(h, "bowDamage", 10), BowRange = Len(h, "bowRange", 9), BowShotsPerSecond = J.F(h, "bowShotsPerSecond", 1),
                BowDamageKind = Damage(J.S(h, "bowDamageKind") ?? "pierce", "hero"),
                SwordDamage = J.F(h, "swordDamage", 25), SwordRange = Len(h, "swordRange", 1.8f), SwordHitsPerSecond = J.F(h, "swordHitsPerSecond", 1.2f), SwordArcDegrees = J.F(h, "swordArcDegrees", 120), SwordStaggerSeconds = J.F(h, "swordStaggerSeconds", 0.5f),
                SwordDamageKind = Damage(J.S(h, "swordDamageKind") ?? "physical", "hero"),
                GatherSecondsPerItem = J.F(h, "gatherSecondsPerItem", 1), LoadSecondsPerItem = J.F(h, "loadSecondsPerItem", 0.2f),
                RevealRadius = Len(h, "revealRadius", 10), RespawnSeconds = J.F(h, "respawnSeconds", 20), BuildRadius = Len(h, "buildRadius", 0),
            };
            g.Hero.NightBuildRadius = Len(h, "nightBuildRadius", g.Hero.BowRange);
            g.Hero.WinterBuildRadius = Len(h, "winterBuildRadius", g.Hero.NightBuildRadius);
            g.Hero.NightShrinkFrom = J.S(h, "nightShrinkFrom") ?? "winter";
            g.Hero.NightShrinkSeconds = J.F(h, "nightShrinkSeconds", 0);
            int arrow = t.Projectiles.Add("arrow");
            g.BowShot = new GameShotKind { Projectile = arrow, Damage = g.Hero.BowDamage, ShotsPerSecond = g.Hero.BowShotsPerSecond, DamageKind = g.Hero.BowDamageKind, ProjectileSpeed = Speed("arrow", h) };
            g.SwordShot = new GameShotKind { Projectile = -1, Damage = g.Hero.SwordDamage, ShotsPerSecond = g.Hero.SwordHitsPerSecond, DamageKind = g.Hero.SwordDamageKind, ConeDegrees = g.Hero.SwordArcDegrees, Swing = g.Hero.SwordArcDegrees > 0 };
            g.BowShot.Vs = g.SwordShot.Vs = Vs(t, h["vs"], null);   // rules 58
            g.SwordShot.Vs = Vs(t, h["swordVs"], g.BowShot.Vs);      // 19 Nov night (content: the axe kills a catapult in two blows, the bow does not): the sword's own, else "vs"
            g.HeroUnitKind = t.Units.Count;
            t.Units.Add(new UnitKind { Name = "hero", Hp = g.Hero.Hp, Speed = g.Hero.Speed, Range = g.Hero.BowRange, HitsAir = true, Shot = g.BowShot });
            t.UnitRing.Add(1);
        }

        /// <summary>buildings.json: the belt rows, the walls, the traps and every building of the ring.</summary>
        static void ReadBuildings(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Buildings.Properties())
            {
                var b = p.Value as JObject;
                if (b == null) continue;
                if (ReadBeltRow(g, t, p.Name, b, maxRing)) continue;
                if (p.Name == "walls") { ReadWalls(t, b, maxRing); continue; }
                if (J.I(b, "ring", 1) > maxRing) continue;
                string kind = J.S(b, "kind") ?? (p.Name == "belt_junction" || p.Name == "belt_merge" ? "merge" : null); // the junction: one tile, belts in and out on any side
                if (kind == "trap") { ReadTrap(t, p.Name, b); continue; }   // 17 Nov: the stake trap, its own table
                ReadBuilding(g, t, p.Name, b, kind);
            }
            if (g.HearthfireKind < 0) throw new ContentException("buildings.json has no hearthfire");
            // A step that changes the material and does not say its own takes the game's: how much sturdier stone and iron are (limits),
            // and the fire level each needs (the hearthfire row, read by now whatever its place in the file).
            foreach (var bk in t.Buildings)
                if (bk.Tiers != null)
                    foreach (var tier in bk.Tiers)
                    {
                        if (tier.Material == 0) { if (tier.UnlockLevel < 0) tier.UnlockLevel = 0; continue; }
                        if (tier.HpScale <= 0 && tier.Hp <= 0) tier.HpScale = tier.Material == Materials.Stone ? g.StoneHpScale : g.IronHpScale;
                        if (tier.UnlockLevel < 0) tier.UnlockLevel = tier.Material == Materials.Stone ? g.ReinforceLevel : g.IronUpgradeLevel;
                    }
            if (g.HearthfireLevels.Count == 0) g.HearthfireLevels.Add(new HearthfireLevel { Level = 1, UnitCap = 5, RevealRadius = 20 });
        }

        /// <summary>The belt's own rows (belt, belt_water, belt_bridge, splitter). True: the row was one of them.</summary>
        static GameBeltRow BeltRowOf(JObject b) => new GameBeltRow { Ring = J.I(b, "ring", 1), Level = J.I(b, "level", 1), Retired = J.B(b, "retired", false) };

        static bool ReadBeltRow(GameContent g, GameTables t, string name, JObject b, int maxRing)
        {
            if (name == "belt")
            {
                g.BeltAllowed = J.I(b, "ring", 1) <= maxRing;
                t.BeltRow = BeltRowOf(b);
                t.Belt.CostPerTile = CostOf(t, b["costPerTile"] ?? b["costPerMetre"]);
                t.Belt.Speed = Len(b, "speed", 1.5f);
                t.Belt.Spacing = Len(b, "spacing", 0.75f);
                t.Belt.PieceHp = J.F(b, "hp", 30);
                t.Belt.BuildSeconds = J.F(b, "buildSeconds", 0);
                return true;
            }
            if (name == "belt_water") { t.BeltWaterRow = BeltRowOf(b); t.Belt.WaterAllowed = J.I(b, "ring", 1) <= maxRing; t.Belt.WaterCost = CostOf(t, b["costPerTile"]); t.Belt.WaterLevel = J.I(b, "level", 1); return true; }
            if (name == "belt_bridge") { t.BeltBridgeRow = BeltRowOf(b); t.Belt.BridgeAllowed = J.I(b, "ring", 1) <= maxRing; t.Belt.BridgeCost = CostOf(t, b["costPerTile"]); t.Belt.BridgeHp = J.F(b, "hp", 60); t.Belt.BridgeBuildSeconds = J.F(b, "buildSeconds", 0); return true; }
            if (name == "splitter") { t.Belt.SplitterCost = CostOf(t, b["cost"]); t.Belt.SplitterHp = J.F(b, "hp", 60); t.Belt.SplitterBuildSeconds = J.F(b, "buildSeconds", 0); g.SplitterAllowed = J.I(b, "ring", 1) <= maxRing; return true; }
            return false;
        }

        /// <summary>The wall kinds of the ring, then what each says of the others (its gate, what it upgrades to, what a retired one becomes).</summary>
        static void ReadWalls(GameTables t, JObject b, int maxRing)
        {
            foreach (var w in b.Properties())
            {
                var wo = (JObject)w.Value;
                if (J.I(wo, "ring", 1) > maxRing) continue;
                bool gate = w.Name == "gate" || J.B(wo, "beltsCross", false) || w.Name.EndsWith("_gate");
                t.Walls.Add(new GameWallKind
                {
                    Name = w.Name, Level = J.I(wo, "level", 1), Hp = J.F(wo, "hp", 100), CostPerTile = CostOf(t, wo["costPerTile"] ?? wo["costPerMetre"]), FixedCost = CostOf(t, wo["cost"]),
                    Burns = J.B(wo, "burns", false), BeltsCross = gate || J.B(wo, "beltsCross", false), FixedLength = gate ? J.F(wo, "width", 3) : J.F(wo, "width", 0),
                    RepairPerItem = J.F(wo, "repairPerItem", 10), MaxAttackersPerEdge = J.I(wo, "maxAttackersPerEdge", 0), ArrowTakes = J.F(wo, "arrowTakes", 1f), BuildSeconds = J.F(wo, "buildSeconds", 0),
                    Retired = J.B(wo, "retired", false), BurnRate = J.F(wo, "burnRate", 1f), BossTakes = J.F(wo, "bossTakes", 1f), PileToClimb = J.I(wo, "pileToClimb", 0), Material = MaterialOf(J.S(wo, "material"), J.B(wo, "burns", false) ? Materials.Wood : Materials.Stone), ClimbRows = J.I(wo, "climbRows", 3), BlocksClimbers = J.B(wo, "blocksClimbers", false), UpgradeCost = wo["upgradeCostPerTile"] != null || wo["upgradeCost"] != null ? CostOf(t, wo["upgradeCostPerTile"] ?? wo["upgradeCost"]) : null, RuinCost = wo["ruinCostPerTile"] != null || wo["ruinCost"] != null ? CostOf(t, wo["ruinCostPerTile"] ?? wo["ruinCost"]) : null,
                });
                // Mended by hand with what it is built of: its first cost item (wood for a palisade, stone for a stone wall).
                var wk = t.Walls[t.Walls.Count - 1];
                ((GameWallKind)wk).Ring = J.I(wo, "ring", 1);
                wk.RepairItem = J.S(wo, "repairItem") is string ri ? t.Items.Find(ri) : wk.CostPerTile.Items.Length > 0 ? wk.CostPerTile.Items[0] : wk.FixedCost.Items.Length > 0 ? wk.FixedCost.Items[0] : -1;
            }
            // Each wall's own gate, of its material: the row's "gate" key, else the row named gate_<wall> (gate_plank, gate_stone).
            foreach (var w in b.Properties())
            {
                int wi = t.FindWall(w.Name);
                if (wi >= 0 && J.S((JObject)w.Value, "upgradeTo") is string up) t.Walls[wi].UpgradeTo = t.FindWall(up); // a later ring's gate: -1, the top here
                // 15 Nov: a retired kind's standing pieces become "retiredAs" from rules level 14; by default the wooden gate for a gate, the wooden wall for a wall.
                if (wi >= 0 && t.Walls[wi].Retired) t.Walls[wi].RetiredAs = t.FindWall(J.S((JObject)w.Value, "retiredAs") ?? (t.Walls[wi].BeltsCross ? "gate" : "palisade"));
                if (wi < 0 || t.Walls[wi].BeltsCross) continue;
                t.Walls[wi].GateKind = J.S((JObject)w.Value, "gate") is string gname ? t.FindWall(gname) : t.FindWall("gate_" + w.Name);
            }
        }

        /// <summary>A trap row.</summary>
        static void ReadTrap(GameTables t, string name, JObject b)
        {
            var tk = new TrapKind
            {
                Name = name, Cost = CostOf(t, b["cost"]), Level = J.I(b, "level", 1), MaxTiles = J.I(b, "maxTiles", 4), Charges = J.I(b, "charges", 8),
                BigCharges = J.I(b, "bigCharges", 3), Damage = J.F(b, "damage", 20), StopSeconds = J.F(b, "stopSeconds", 0.6f), BurnSeconds = J.F(b, "burnSeconds", 4),
                PushDamage = J.F(b, "pushDamage", 30), BigRadius = J.F(b, "bigRadius", 0.8f), Material = MaterialOf(J.S(b, "material"), Materials.Wood),
            };
            if (J.S(b, "damageKind") is string dk && Enum.TryParse(dk, true, out DamageKind parsed)) tk.DamageKind = parsed;
            tk.Shot = new GameShotKind { Projectile = -1, Damage = tk.Damage, DamageKind = tk.DamageKind, Vs = Vs(t, b["vs"], null) };
            t.AddTrapKind(tk);
        }

        /// <summary>
        /// A row's upgrade ladder, its "tiers": each step's name, "price", what a tower's "rateScale", "damageScale" and "rangeScale" are from
        /// then on, its health ("hp": that many, or "hpScale": times what it had), its "model", the "material" it turns the building into
        /// ("stone", "iron"; such a step takes the game's stone or iron health scale and fire level unless it writes "hpScale" or
        /// "unlockLevel"). Null: no ladder. The keys of the two old ladders are refused: one ladder, one place.
        /// </summary>
        static TowerTier[] ReadTiers(GameTables t, string name, JObject b)
        {
            foreach (string old in new[] { "stoneUpgradeCost", "ironUpgradeCost", "levelDamage", "levelRange", "levelRate" })
                if (b[old] != null) throw new ContentException($"{name}: \"{old}\" is the old upgrade ladder; write the step in \"tiers\"");
            if (!(b["tiers"] is JArray tiers) || tiers.Count == 0) return null;
            var list = new TowerTier[tiers.Count];
            for (int ti = 0; ti < tiers.Count; ti++)
            {
                var tr = (JObject)tiers[ti];
                list[ti] = new TowerTier
                {
                    Name = J.S(tr, "name") ?? ("tier" + (ti + 1)), Model = J.S(tr, "model"), Cost = CostOf(t, tr["price"] ?? tr["cost"]),
                    RateScale = J.F(tr, "rateScale", 1f), DamageScale = J.F(tr, "damageScale", 1f), RangeScale = J.F(tr, "rangeScale", 1f),
                    Hp = J.F(tr, "hp", 0f), HpScale = J.F(tr, "hpScale", 0f), UnlockLevel = J.I(tr, "unlockLevel", -1),
                    Material = J.S(tr, "material") == null ? (byte)0 : MaterialOf(J.S(tr, "material"), Materials.Wood),
                };
                if (J.S(tr, "material") != null && list[ti].Material == Materials.Wood) throw new ContentException($"{name} tier {list[ti].Name}: material is stone or iron, not {J.S(tr, "material")}");
            }
            return list;
        }

        /// <summary>A building row: its numbers, then what its kind adds (ReadRole), then its sides and switches. A maker with no recipe and a tower with no feed are left out.</summary>
        static void ReadBuilding(GameContent g, GameTables t, string name, JObject b, string kind)
        {
            var itemAllowed = g.ItemAllowed;
            var bk = new GameBuildingKind
            {
                Ring = J.I(b, "ring", 1), ContentKind = kind,
                Name = name, Cost = CostOf(t, b["cost"]), Hp = J.F(b, "hp", 100), Size = J.F(b, "tiles", 1) * TileSize,
                HopperMax = J.I(b, "hopperMax", 10), Range = Len(b, "range", 8), MinRange = Len(b, "minRange", 0),
                HitsAir = J.B(b, "hitsAir", false), HitsGround = J.B(b, "hitsGround", true), PiercesDome = J.B(b, "piercesDome", false), ShorePlacement = J.S(b, "placement") == "shore", HitsWaterOnly = J.B(b, "hitsWaterOnly", false), WallRepairPerSecond = J.F(b, "wallRepairPerSecond", 0),
                SecondsPerItem = J.F(b, "secondsPerItem", 1), RevealRadius = Len(b, "revealRadius", 6), WorkRadius = Len(b, "workRadius", 0),
            };
            bk.InputCap = bk.HopperMax;
            bk.BuildSeconds = J.F(b, "buildSeconds", 0);
            bk.Level = J.I(b, "level", 1);
            bk.Retired = J.B(b, "retired", false); bk.RepairShare = J.F(b, "repairShare", 0.5f);
            bk.AimDensest = J.S(b, "aim") == "densest";
            bk.VolleyArrows = J.I(b, "volleyArrows", 0);
            bk.Tiers = ReadTiers(t, name, b);
            if (b["nodeKinds"] is JArray nkArr)
            {
                var kinds = new List<int>();
                foreach (var x in nkArr) { int nk = t.NodeKinds.Find((string)x); if (nk >= 0) kinds.Add(nk); }
                bk.NodeKinds = kinds.ToArray();
            }
            ReadRole(g, t, bk, name, b, kind, itemAllowed);
            // DESIGN.md, 8 Nov, "Makers take in at the back and give out at the front": "in" and "out" list side names at rotation 0.
            if (b["in"] != null) bk.InSides = SideBits(b["in"], name, "in");
            bk.MaxPerMap = J.I(b, "maxPerMap", 0);
            bk.Overflow = J.B(b, "overflow", false);
            bk.BeltGate = J.B(b, "beltGate", false);
            bk.Family = J.S(b, "family");
            if (b["doorTiles"] is JArray dt) bk.DoorTiles = dt.ToObject<int[]>();
            bk.BeltFilter = J.B(b, "beltFilter", false);
            bk.Watcher = J.B(b, "watcher", false);
            bk.EmptySeconds = J.F(b, "emptySeconds", 3f);
            bk.Switch = J.B(b, "switch", false);   // 17 Nov, the lever switch
            bk.Lever = J.B(b, "lever", false);
            bk.PullSeconds = J.F(b, "pullSeconds", 1f);
            if (J.S(b, "front") != null) bk.FrontSide = SideBits(new JArray(J.S(b, "front")), name, "front");
            if (b["out"] != null) bk.OutSides = SideBits(b["out"], name, "out");
            if ((bk.Role == BuildingRole.Refiner || bk.Role == BuildingRole.Barracks) && bk.Recipes.Length == 0 && !bk.Retired) return; // a retired maker stays, so old saves still know it
            if (bk.Role == BuildingRole.Tower && Array.TrueForAll(bk.FeedByItem, f => f == null)) return;
            int idx = t.Buildings.Count;
            t.Buildings.Add(bk);
            if (kind == "hearthfire") g.HearthfireKind = idx;
            if (kind == "outpost") g.OutpostKind = idx;
        }

        /// <summary>What a building's kind adds to its row: its role and that role's own numbers.</summary>
        static void ReadRole(GameContent g, GameTables t, GameBuildingKind bk, string name, JObject b, string kind, bool[] itemAllowed)
        {
            switch (kind)
            {
                case "tower": bk.Role = BuildingRole.Tower; ReadTowerFeeds(t, bk, name, b, itemAllowed); break;
                case "refiner":
                case "barracks":
                    bk.Role = kind == "refiner" ? BuildingRole.Refiner : BuildingRole.Barracks;
                    bk.Recipes = Recipes(t, b["recipes"], name, itemAllowed);
                    // 10 Nov: the stock a maker holds, each input item and its whole output; content "inputCap" and "outputCap".
                    bk.InputCap = J.I(b, "inputCap", bk.HopperMax);
                    bk.OutputCap = J.I(b, "outputCap", 10);
                    if (bk.Role == BuildingRole.Barracks)
                    {
                        // Up to queueMax more units of each kind: per item, queueMax times the most any one recipe needs of it.
                        bk.QueueMax = J.I(b, "queueMax", 5);
                        bk.ItemCaps = new int[t.Items.Count];
                        foreach (var rec in bk.Recipes)
                            for (int i = 0; i < rec.In.Length; i++) bk.ItemCaps[rec.In[i]] = Math.Max(bk.ItemCaps[rec.In[i]], bk.QueueMax * rec.InCount[i]);
                    }
                    break;
                case "extractor":
                    bk.Role = BuildingRole.Extractor;
                    // With no belt (or a full one) it holds one item and stops: nothing is stockpiled to burst out when a belt comes.
                    bk.OutputCap = J.I(b, "outputCap", 1);
                    bk.FewNodes = J.I(b, "fewNodes", name == "lumber_camp" ? 3 : 0);
                    break;
                case "unloader":
                    bk.Role = BuildingRole.Unloader;
                    bk.OutputCap = J.I(b, "outputCap", 1);
                    bk.SecondsPerItem = 1f / J.F(b, "itemsPerSecond", 1);
                    break;
                case "merge": bk.Role = BuildingRole.Merge; break;
                case "storehouse": bk.Role = BuildingRole.Storehouse; break;
                case "outpost":
                    bk.Role = BuildingRole.Storehouse;
                    bk.NoLight = true;
                    g.OutpostReveal = Len(b, "revealRadius", 14);
                    bk.RevealRadius = g.OutpostReveal;
                    g.OutpostSeesRiftWithin = Len(b, "seesRiftWithin", 14);
                    break;
                case "hearthfire": ReadHearthfire(g, t, bk, b); break;
                default: bk.Role = BuildingRole.Plain; break;
            }
        }

        /// <summary>A tower's feeds (one way of shooting per item it takes) and which it uses first.</summary>
        static void ReadTowerFeeds(GameTables t, GameBuildingKind bk, string name, JObject b, bool[] itemAllowed)
        {
            bk.FeedByItem = new ShotKind[t.Items.Count];
            var priority = new List<int>();
            if (b["feedPriority"] is JArray fp)
                foreach (var x in fp) { int it = t.Items.Find((string)x); if (it >= 0) priority.Add(it); }
            if (b["feeds"] is JObject feeds)
                foreach (var f in feeds.Properties())
                {
                    int item = t.Items.Find(f.Name);
                    if (item < 0) throw new ContentException($"{name} feeds on unknown item {f.Name}");
                    if (!itemAllowed[item]) continue;
                    bk.FeedByItem[item] = Feed(t, (JObject)f.Value, name);
                    bk.FeedByItem[item].Vs = Vs(t, ((JObject)f.Value)["vs"], Vs(t, b["vs"], null));   // rules 58: the feed's own, else the tower's
                }
            // feedPriority from content, best first; without it, the feeds in the order they are written (the last is the best,
            // since content lists plain arrows, then iron, then fire).
            if (priority.Count == 0 && b["feeds"] is JObject fo)
            {
                var names = new List<string>();
                foreach (var f in fo.Properties()) names.Add(f.Name);
                for (int i = names.Count - 1; i >= 0; i--) { int it = t.Items.Find(names[i]); if (it >= 0 && bk.FeedByItem[it] != null) priority.Add(it); }
            }
            priority.RemoveAll(it => bk.FeedByItem[it] == null);
            bk.FeedPriority = priority.ToArray();
        }

        /// <summary>The fire's own row: its healing and its levels.</summary>
        static void ReadHearthfire(GameContent g, GameTables t, GameBuildingKind bk, JObject b)
        {
            // The base: whatever a belt or the hero brings joins the pile, like a storehouse. Growing it is a command.
            bk.Role = BuildingRole.Storehouse;
            bk.Removable = false;
            g.HearthfireHealPerSecondByDay = J.F(b, "healPerSecondByDay", 0);
            g.HealRadius = Len(b, "healRadius", 10);
            g.HeroHealPerSecond = J.F(b, "heroHealPerSecond", 3);
            g.UnitHealPerSecond = J.F(b, "unitHealPerSecond", 2);
            g.ReinforceLevel = J.I(b, "reinforceLevel", 1);
            g.IronUpgradeLevel = J.I(b, "ironUpgradeLevel", g.ReinforceLevel);
            if (b["levels"] is JArray levels)
                foreach (JObject l in levels)
                {
                    var bill = new List<(int, int)>();
                    if (l["toNext"] is JArray toNext)
                        foreach (JObject line in toNext) bill.Add((t.Items.Find(J.S(line, "item")), J.I(line, "count", 0)));
                    g.HearthfireLevels.Add(new HearthfireLevel { ToNext = bill, Level = J.I(l, "level", 1), WoodToReach = J.I(l, "woodToReach", 0), UnitCap = J.I(l, "unitCap", 5), RevealRadius = l["sightTiles"] != null ? J.F(l, "sightTiles", 10) * TileSize : Len(l, "revealRadius", 20), HealPerSecondByDay = J.F(l, "healPerSecondByDay", -1) });
                }
        }

        /// <summary>seasons.json: the lengths of day, dusk and night, and each season.</summary>
        static void ReadSeasons(ContentSet c, GameContent g)
        {
            var s = c.Seasons;
            g.Calendar = new CalendarConfig
            {
                DaySeconds = J.F(s, "daySeconds", 120), DuskSeconds = J.F(s, "duskSeconds", 20), NightSeconds = J.F(s, "nightSeconds", 120),
                NightsPerSeason = J.I(s, "nightsPerSeason", 3),
            };
            var seasonsObj = s["seasons"] as JObject ?? new JObject();
            var order = new List<string>();
            if (s["order"] is JArray ord) foreach (var o in ord) order.Add((string)o);
            else foreach (var p in seasonsObj.Properties()) order.Add(p.Name);
            foreach (var name in order)
            {
                var so = seasonsObj[name] as JObject ?? throw new ContentException("season " + name + " is listed in order but missing");
                g.Calendar.Seasons.Add(new SeasonConfig
                {
                    Name = name, DayScale = J.F(so, "dayScale", 1), NightScale = J.F(so, "nightScale", 1), UnitSpeedScale = J.F(so, "unitSpeedScale", 1),
                    WoodsRegrow = J.B(so, "woodsRegrow", false), WoodsRegrowPerMinute = J.F(so, "woodsRegrowPerMinute", 0), LakesFrozen = J.B(so, "lakesFrozen", false), BeltSpeedScale = J.F(so, "beltSpeedScale", 1),
                    RegrowMultiplier = J.F(so, "regrowMultiplier", J.B(so, "woodsRegrow", false) ? 1 : 0),
                });
            }
            if (g.Calendar.Seasons.Count == 0) g.Calendar.Seasons.Add(new SeasonConfig { Name = "summer" });
        }

        /// <summary>18 Nov, rules 48 (the ram carrier): an enemy's "wallKindScale" {wall kind: multiplier} on its blows to that kind, and to that kind's own gate unless the gate is listed too.</summary>
        static void ReadWallKindScales(ContentSet c, GameTables t)
        {
            foreach (var ek in t.Enemies)
            {
                if (!(c.Enemies[ek.Name] is JObject er) || !(er["wallKindScale"] is JObject ws)) continue;
                var scale = new float[t.Walls.Count];
                for (int i = 0; i < scale.Length; i++) scale[i] = 1f;
                foreach (var w in ws.Properties())
                {
                    int wi = t.FindWall(w.Name);
                    if (wi < 0) continue;   // a wall of a later ring
                    scale[wi] = (float)w.Value;
                    int gi = t.Walls[wi].GateKind;
                    if (gi >= 0 && ws[t.Walls[gi].Name] == null) scale[gi] = (float)w.Value;
                }
                ek.WallKindScale = scale;
            }
        }

        /// <summary>19 Nov, rules 57: advice rows the sim fires from content.</summary>
        static void ReadAdvice(ContentSet c, GameContent g, GameTables t)
        {
            if (c.Advice?["advice"] is JArray adv)
                foreach (var row in adv)
                {
                    if (!(row is JObject ao) || !(J.S(ao, "id") is string aid)) continue;
                    string when = J.S(ao, "when");
                    if (when == "first_seen" && J.S(ao, "enemy") is string en && t.FindEnemy(en) >= 0) g.AdviceFirstSeen.Add((aid, t.FindEnemy(en)));
                    if (when == "full_moon") g.AdviceFullMoon = aid;
                    if (when == "blood_moon") g.AdviceBloodMoon = aid;
                    if (when == "night_coming" && J.I(ao, "night", 0) > 0) g.AdviceNightComing.Add((aid, J.I(ao, "night", 0), J.S(ao, "map")));
                    if (when == "dawn_hurt" && J.I(ao, "night", 0) > 0) g.AdviceDawnHurt.Add((aid, J.I(ao, "night", 0), J.S(ao, "map")));
                }
        }

        /// <summary>19 Nov, rules 52: "prefers", building names a shooter takes first.</summary>
        static void ReadPrefers(ContentSet c, GameTables t)
        {
            foreach (var ek in t.Enemies)
            {
                if (!(c.Enemies[ek.Name] is JObject er) || !(er["prefers"] is JArray pr)) continue;
                var list = new List<int>();
                foreach (var n in pr) { int bi = t.FindBuilding((string)n); if (bi >= 0) list.Add(bi); }
                ek.Prefers = list.ToArray();
            }
        }

        /// <summary>A map's own "waves" key, in place of the ring's. Same rows as rings.json; growth stays the ring's unless the key sets it.</summary>
        internal WavesConfig ReadMapWaves(JObject waves, string mapName)
        {
            var w = new WavesConfig { NightlyGrowth = J.F(waves, "nightlyGrowth", Waves.NightlyGrowth), NightlyStrength = J.F(waves, "nightlyStrength", Waves.NightlyStrength), OneRiftPerNight = waves["oneRiftPerNight"] != null && (bool)waves["oneRiftPerNight"] };
            ReadNights(waves, Tables, null, w, "map " + mapName);
            if (waves["afterLastNight"] is JObject al)
            {
                w.AfterLast = new AfterLastNight { CountGrowth = J.F(al, "countGrowth", 1.2f), StrengthGrowth = J.F(al, "strengthGrowth", 1.1f), BossHpGrowth = J.F(al, "bossHpGrowth", 1.25f), BossEvery = Math.Max(1, J.I(al, "bossEveryNights", 2)) };
                if (al["bossPool"] is JArray pool)
                    foreach (JObject bp in pool)
                    {
                        int ek = Tables.FindEnemy(J.S(bp, "enemy"));
                        if (ek < 0) throw new ContentException($"map {mapName} afterLastNight names unknown boss {J.S(bp, "enemy")}");
                        w.AfterLast.BossPool.Add((ek, J.S(bp, "rift")));
                    }
            }
            if (waves["roamers"] is JArray roamers)
                foreach (JObject ro in roamers)
                {
                    string en = J.S(ro, "enemy");
                    int ek = Tables.FindEnemy(en);
                    if (ek < 0) continue; // a later ring's enemy: not in this build
                    w.Roamers.Add(new RoamerGroup { Enemy = ek, Count = J.I(ro, "count", 1), Rift = J.I(ro, "rift", 0), Radius = J.F(ro, "radiusTiles", 20) * TileSize });
                }
            if (waves["day"] is JObject day)
            {
                string en = J.S(day, "enemy");
                int ek = Tables.FindEnemy(en);
                if (ek < 0) throw new ContentException($"map {mapName} day waves name unknown enemy {en}");
                w.Day = new DayTrickle { Enemy = ek, Count = J.I(day, "count", 1), EverySeconds = J.F(day, "everySeconds", 60), FromNight = J.I(day, "fromNight", 1) };
            }
            return w;
        }

        /// <summary>16 Nov (RetryNight, SetNightWave): one night row as a map's waves.nights holds it (byRift, bosses, perRift or total, maxSeconds...). ContentException when it names what this build lacks.</summary>
        internal NightWaves ReadNightRow(string json, int night)
        {
            var row = JObject.Parse(json);
            row["night"] = night;
            var w = new WavesConfig();
            ReadNights(new JObject { ["nights"] = new JArray(row) }, Tables, null, w, "the wave given");
            return w.Nights[0];
        }

        /// <summary>The night rows of one waves block. An enemy of a later ring is skipped when enemies knows it; with no enemies list every name must be in this build.</summary>
        static void ReadNights(JObject wv, Tables t, JObject enemies, WavesConfig into, string where)
        {
            if (wv["nights"] is JArray nights)
                foreach (JObject n in nights)
                {
                    var nw = new NightWaves { Night = J.I(n, "night", into.Nights.Count + 1), BossRift = J.I(n, "bossRift", 0), MaxSeconds = J.F(n, "maxSeconds", 0f), EndsWhenClear = J.B(n, "endsWhenClear", false) };
                    if (n["perRift"] != null && n["total"] != null) throw new ContentException($"{where} night {nw.Night}: perRift or total, not both");
                    if (n["byRift"] is JObject br)
                    {
                        if (n["perRift"] != null || n["total"] != null) throw new ContentException($"{where} night {nw.Night}: byRift, perRift or total, only one");
                        nw.ByRift = new List<(string, WaveEntry)>();
                        foreach (var rp in br.Properties())
                            if (rp.Value is JArray rows)
                                foreach (JObject e in rows)
                                {
                                    int ek = t.FindEnemy(J.S(e, "enemy"));
                                    if (ek < 0) { if (enemies?[J.S(e, "enemy")] == null) throw new ContentException($"{where} names unknown enemy {J.S(e, "enemy")}"); continue; }
                                    nw.ByRift.Add((rp.Name, new WaveEntry { Enemy = ek, Count = J.I(e, "count", 0), Groups = J.I(e, "groups", 1), SecondsApart = J.F(e, "secondsApart", 0), DelaySeconds = J.F(e, "delaySeconds", 0), Follows = J.S(e, "follows") is string fw ? t.FindEnemy(fw) : -1 }));
                                }
                    }
                    if (n["day"] is JObject day && day["byRift"] is JObject dbr)
                    {
                        nw.Day = new List<(string, WaveEntry)>();
                        foreach (var rp in dbr.Properties())
                            if (rp.Value is JArray rows)
                                foreach (JObject e in rows)
                                {
                                    int ek = t.FindEnemy(J.S(e, "enemy"));
                                    if (ek < 0) { if (enemies?[J.S(e, "enemy")] == null) throw new ContentException($"{where} names unknown enemy {J.S(e, "enemy")}"); continue; }
                                    nw.Day.Add((rp.Name, new WaveEntry { Enemy = ek, Count = J.I(e, "count", 0), Groups = J.I(e, "groups", 1), SecondsApart = J.F(e, "secondsApart", 0), DelaySeconds = J.F(e, "delaySeconds", 0), Follows = J.S(e, "follows") is string fw ? t.FindEnemy(fw) : -1, EverySeconds = J.F(e, "everySeconds", 0) }));
                                }
                    }
                    if (n["bosses"] is JArray bosses)
                    {
                        nw.Bosses = new List<(int, string, float)>();
                        foreach (JObject b in bosses)
                        {
                            int ek = t.FindEnemy(J.S(b, "enemy"));
                            if (ek < 0) { if (enemies?[J.S(b, "enemy")] == null) throw new ContentException($"{where} names unknown boss {J.S(b, "enemy")}"); continue; }
                            nw.Bosses.Add((ek, J.S(b, "rift"), J.F(b, "hpScale", 1f)));
                        }
                    }
                    nw.Total = n["total"] != null;
                    if ((n["perRift"] ?? n["total"]) is JArray pr)
                        foreach (JObject e in pr)
                        {
                            string en = J.S(e, "enemy");
                            int ek = t.FindEnemy(en);
                            if (ek < 0)
                            {
                                if (enemies?[en] == null) throw new ContentException($"{where} names unknown enemy {en}");
                                continue; // a later ring than this build
                            }
                            nw.PerRift.Add(new WaveEntry { Enemy = ek, Count = J.I(e, "count", 0), Groups = J.I(e, "groups", 1), SecondsApart = J.F(e, "secondsApart", 0), DelaySeconds = J.F(e, "delaySeconds", 0), Follows = J.S(e, "follows") is string fw ? t.FindEnemy(fw) : -1 });
                        }
                    string boss = J.S(n, "boss");
                    if (boss != null) nw.Boss = t.FindEnemy(boss);
                    into.Nights.Add(nw);
                }
        }

        static DamageKind Damage(string name, string where)
        {
            if (!DamageKinds.TryParse(name, out var k)) throw new ContentException($"{where}: unknown damage kind {name}");
            return k;
        }

        static bool Behaviour(string name, string where)
        {
            switch (name)
            {
                case null: case "walker": return false;
                case "breaker": return true;
                default: throw new ContentException($"{where}: unknown behaviour {name} (walker, breaker)");
            }
        }

        static EnemyTarget Target(string name, string where)
        {
            switch (name)
            {
                case null: case "hearthfire": return EnemyTarget.Goal;
                case "extractor": return EnemyTarget.Extractors;
                case "units": return EnemyTarget.Units;
                case "nearest_building": return EnemyTarget.AnyBuilding;
                case "none": return EnemyTarget.Nothing;
                case "tower_or_refiner": return EnemyTarget.TowerOrRefiner;
                case "least_guarded": return EnemyTarget.LeastGuarded;
                default: throw new ContentException($"{where}: unknown targets value {name} (hearthfire, extractor, units, nearest_building, tower_or_refiner, least_guarded, none)");
            }
        }

        static OnHit Effect(string name, out bool pierce)
        {
            pierce = false;
            switch (name)
            {
                case null: return OnHit.None;
                case "burn": return OnHit.Burn;
                case "slow": return OnHit.Slow;
                case "freeze": return OnHit.Freeze;
                case "stun": return OnHit.Stun;
                case "pierce": pierce = true; return OnHit.None;
                default: throw new ContentException("unknown effect " + name);
            }
        }

        static float Speed(string projectile, JObject source, bool feed = false)
        {
            if (source["projectileSpeed"] != null) return (float)source["projectileSpeed"] * LengthScale;
            if (feed && source["speed"] != null) return (float)source["speed"]; // a feed's flight speed (a hero or unit row's "speed" is its walk) in metres a second (the catapult's pots and rock, content 0e9f67b)
            return ProjectileSpeeds.TryGetValue(projectile, out float v) ? v : 18f; // this table is in world units, as tuned
        }

        /// <summary>19 Nov, rules 58: a "vs" block as a multiplier per monster class (1 where not listed); fallback when there is no block.</summary>
        /// <summary>19 Nov night, rules 64: a "material" word (wood, stone, iron), else the fallback.</summary>
        static byte MaterialOf(string name, byte fallback) { int i = name == null ? -1 : Array.IndexOf(Materials.Names, name); return i >= 0 ? (byte)i : fallback; }

        static float[] Vs(Tables t, JToken v, float[] fallback)
        {
            if (!(v is JObject o)) return fallback;
            var a = new float[t.EnemyClasses.Count];
            for (int i = 0; i < a.Length; i++) a[i] = 1f;
            foreach (var p in o.Properties()) { int ci = t.EnemyClasses.IndexOf(p.Name); if (ci >= 0) a[ci] = (float)p.Value; }
            return a;
        }

        static ShotKind Feed(Tables t, JObject f, string where)
        {
            string proj = J.S(f, "projectile");
            var s = new GameShotKind
            {
                WritesShotsPerItem = f["shotsPerItem"] != null, WritesDamage = f["damage"] != null,
                Projectile = proj == null ? -1 : t.Projectiles.Add(proj),
                Damage = J.F(f, "damage", 1), ShotsPerSecond = J.F(f, "shotsPerSecond", 1),
                DamageKind = Damage(J.S(f, "damageKind") ?? "physical", where),
                Effect = Effect(J.S(f, "effect"), out bool pierce),
                EffectSeconds = J.F(f, "effectSeconds", 2), Splash = Len(f, "splashRadius", 0),
                ConeDegrees = J.F(f, "coneDegrees", 0), Chain = J.I(f, "chain", 0), PierceCount = Math.Max(1, J.I(f, "pierceCount", 1)), PierceAir = Math.Max(0, J.I(f, "pierceAir", 0)), CracksDome = J.B(f, "cracksDome", false), Skims = J.B(f, "skims", false), FullUpToHp = J.F(f, "fullUpToHp", 0),
                ShotsPerItem = Math.Max(1, J.I(f, "shotsPerItem", 1)), StoreMax = J.I(f, "storeMax", 0),
            };
            s.ArmorPierce = pierce;
            s.ProjectileSpeed = proj == null ? 0 : Speed(proj, f, true);
            ReadEffectNumbers(s, f);
            return s;
        }

        /// <summary>
        /// The effect's own numbers, when content gives them: burnDamagePerSecond, burnSeconds, slowFactor (0.6 means 60 percent speed),
        /// slowSeconds, freezeSeconds, stunSeconds. Missing ones fall back to effectSeconds, half the hit's damage per second for a burn,
        /// and 0.5 for a slow.
        /// </summary>
        static void ReadEffectNumbers(ShotKind s, JObject f)
        {
            switch (s.Effect)
            {
                case OnHit.Burn: s.EffectAmount = J.F(f, "burnDamagePerSecond", 0); s.EffectSeconds = J.F(f, "burnSeconds", s.EffectSeconds); break;
                case OnHit.Slow: s.EffectAmount = J.F(f, "slowFactor", 0); s.EffectSeconds = J.F(f, "slowSeconds", s.EffectSeconds); break;
                case OnHit.Freeze: s.EffectSeconds = J.F(f, "freezeSeconds", s.EffectSeconds); break;
                case OnHit.Stun: s.EffectSeconds = J.F(f, "stunSeconds", s.EffectSeconds); break;
            }
        }

        static Recipe[] Recipes(Tables t, JToken token, string where, bool[] itemAllowed)
        {
            var list = new List<Recipe>();
            if (token is JArray arr)
                foreach (JObject r in arr)
                {
                    var rec = new Recipe { Seconds = J.F(r, "seconds", 1) };
                    ItemsOf(t, r["in"], where, out rec.In, out rec.InCount);
                    ItemsOf(t, r["out"], where, out rec.Out, out rec.OutCount);
                    bool usable = true;
                    foreach (int it in rec.In) usable &= itemAllowed[it];
                    foreach (int it in rec.Out) usable &= itemAllowed[it];
                    if (!usable) continue; // uses an item of a later ring
                    string unit = J.S(r, "unit");
                    if (unit != null)
                    {
                        rec.UnitKind = t.FindUnit(unit);
                        if (rec.UnitKind < 0) continue; // a unit of a later ring
                    }
                    list.Add(rec);
                }
            return list.ToArray();
        }

        static void ItemsOf(Tables t, JToken token, string where, out int[] items, out int[] counts)
        {
            var i = new List<int>(); var c = new List<int>();
            if (token is JObject o)
                foreach (var p in o.Properties())
                {
                    int it = t.Items.Find(p.Name);
                    if (it < 0) throw new ContentException($"{where}: unknown item {p.Name}");
                    i.Add(it); c.Add((int)p.Value);
                }
            items = i.ToArray(); counts = c.ToArray();
        }

        /// <summary>A price, whole numbers or decimals (decimals make sense per metre).</summary>
        static Cost CostOf(Tables t, JToken token)
        {
            if (!(token is JObject o)) return Cost.Free;
            var items = new List<int>(); var counts = new List<float>();
            foreach (var p in o.Properties())
            {
                int it = t.Items.Find(p.Name);
                if (it < 0) throw new ContentException("cost: unknown item " + p.Name);
                items.Add(it); counts.Add((float)p.Value);
            }
            return new Cost(items.ToArray(), counts.ToArray());
        }
    }

    /// <summary>Small readers that turn missing JSON fields into defaults.</summary>
    static class J
    {
        public static float F(JObject o, string k, float def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (float)o[k];
        public static int I(JObject o, string k, int def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (int)o[k];
        public static bool B(JObject o, string k, bool def) => o[k] == null || o[k].Type == JTokenType.Null ? def : (bool)o[k];
        public static string S(JObject o, string k) => o[k] == null || o[k].Type == JTokenType.Null ? null : (string)o[k];
        public static Vec2 V(JToken t)
        {
            if (t is JArray a && a.Count >= 2) return new Vec2((float)a[0], (float)a[1]);
            if (t is JObject o) return new Vec2(F(o, "x", 0), F(o, "y", 0));
            return Vec2.Zero;
        }
        public static Dictionary<string, int> ItemMap(JToken t)
        {
            var d = new Dictionary<string, int>();
            if (t is JObject o) foreach (var p in o.Properties()) d[p.Name] = (int)p.Value;
            return d;
        }
    }
}
