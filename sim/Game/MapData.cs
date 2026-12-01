using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // A map as read from its file: ground, water, mountains, plateaus and ramps, nodes, rifts, ruins, what stands at the start, lanes, its own switches.
    public sealed class MapNode { public string Name; public string Kind; public Vec2 Pos; public float Radius; public float Amount; public float Purity = 1; /** <summary>23 Nov: the node's "tree" word ("pine", "leafy"), for the drawing (NodeView.Tree); null when it names none.</summary> */ [SaveAdded(28)] public string Tree; }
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
        /// <summary>FTT-123: by index in Buildings, how many steps of its ladder it stands on ("steps", plank included). Null when none is given.</summary>
        [SaveAdded(33)] public Dictionary<int, int> Steps;
        /// <summary>FTT-419 ("traps": [{"kind", "from", "to"}] in prebuilt): stake traps laid at the start, one row each, as PlaceTrap lays them. Null when none.</summary>
        [SaveAdded(53)] public List<(string kind, Vec2 from, Vec2 to)> Traps;
        /// <summary>FTT-419: by index in Belts, the lines that are water belts ("belts": [{"points": [...], "kind": "belt_water"}]); the others are plain belts. Null when none.</summary>
        [SaveAdded(53)] public HashSet<int> WaterBelts;
        /// <summary>1 Dec (his words: "copy all the buildings even stone ones and have them there level 1"): every building stands whatever
        /// the core level ("anyLevel": true); off, a building above the map's level is refused as before.</summary>
        [SaveAdded(56)] public bool AnyLevel;
        /// <summary>1 Dec ("I've also removed some trees"): the places of the nodes he took away ("cleared": [[x, y], ...] in tiles), left out
        /// before anything is laid. Null when none.</summary>
        [SaveAdded(56)] public List<Vec2> Cleared;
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

    public sealed partial class MapData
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
        /// pile is never spent. "fireCannotGoOut": no fire to lose. "towerCounters": each tower counts its damage, kills and
        /// shots by enemy kind (Sim.TowerCounters). With "dayOnly", no night clock.
        /// </summary>
        [SaveAdded(26)] public List<RangeLane> Lanes;
        [SaveAdded(26)] public bool EndlessPile, FireCannotGoOut, TowerCounters, BuildAnywhere;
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
            ReadTracks(j, m, tile);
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
                        Radius = J.F(n, "radius", 2.5f) * tile, Amount = J.F(n, "amount", 100), Purity = J.F(n, "purity", 1), Tree = J.S(n, "tree"),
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
                    if (p.Ramps.Count > 0 && Grid.TooSteep(p.Height, p.SlopeRun)) throw new ContentException($"plateau {p.Name}: its slope leans more than {Grid.SteepestGrade} m up per metre along (height {p.Height}, slope run {p.SlopeRun})"); m.Plateaus.Add(p);
                }
            if (m.Plateaus.Count > 255) throw new ContentException("at most 255 plateaus on a map");
        }

        /// <summary>What a map starts with already built: buildings (and how each is set), junctions, belts, walls, units.</summary>
        internal static Prebuilt ReadPrebuilt(JObject pb, float tile)
        {
            Vec2 V(JToken t) => J.V(t) * tile;
            var p = new Prebuilt { AnyLevel = J.B(pb, "anyLevel", false) };
            if (pb["cleared"] is JArray cl) { p.Cleared = new List<Vec2>(); foreach (var c in cl) p.Cleared.Add(V(c)); }
            if (pb["buildings"] is JArray bs)
                foreach (JObject b in bs)
                {
                    if (b["fill"] != null) p.Fill[p.Buildings.Count] = J.F(b, "fill", 0f);
                    if (b["rally"] != null) p.Rally[p.Buildings.Count] = V(b["rally"]);
                    if (J.S(b, "item") is string pick) p.Item[p.Buildings.Count] = pick;
                    int bi = p.Buildings.Count;
                    if (b["level"] != null) (p.Level ??= new Dictionary<int, int>())[bi] = J.I(b, "level", 1);
                    if (b["steps"] != null) (p.Steps ??= new Dictionary<int, int>())[bi] = J.I(b, "steps", 0);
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
                    if (line is JObject wo && J.S(wo, "kind") == "belt_water") (p.WaterBelts ??= new HashSet<int>()).Add(p.Belts.Count);
                    if (arr != null) foreach (var pt in arr) pts.Add(V(pt));
                    p.Belts.Add(pts);
                }
            if (pb["traps"] is JArray ts) { p.Traps = new List<(string, Vec2, Vec2)>(); foreach (JObject tr in ts) p.Traps.Add((J.S(tr, "kind"), V(tr["from"]), V(tr["to"]))); }
            if (pb["walls"] is JArray ws) foreach (JObject w in ws) p.Walls.Add((V(w["from"]), V(w["to"]), J.S(w, "kind"), J.F(w, "hp", 0f)));
            if (pb["units"] is JArray us) { p.Units = new List<(string, Vec2)>(); foreach (JObject u in us) p.Units.Add((J.S(u, "kind"), V(u["pos"]))); }
            return p;
        }

        /// <summary>A map's switches (day only, endless pile, bare...), its "range" block, and its lanes.</summary>
        static void ReadMapSwitches(JObject j, MapData m, float tile)
        {
            Vec2 V(JToken t) => J.V(t) * tile;
            m.DayOnly = J.B(j, "dayOnly", false);
            m.EndlessPile = J.B(j, "endlessPile", false); m.FireCannotGoOut = J.B(j, "fireCannotGoOut", false); m.TowerCounters = J.B(j, "towerCounters", false); m.Bare = J.B(j, "bare", false); m.EndlessAmmo = J.B(j, "endlessAmmo", false);
            // 19 Nov night (content's shape): a "range" block holds the same, with noNight, noLose, allUnlocked and buildAnywhere; it turns on the counters.
            var range = j["range"] as JObject;
            if (range != null)
            {
                m.DayOnly |= J.B(range, "noNight", false); m.FireCannotGoOut |= J.B(range, "noLose", false); m.EndlessPile |= J.B(range, "endlessPile", false);
                m.BuildAnywhere = J.B(range, "buildAnywhere", false); m.Bare |= J.B(range, "bare", false); m.EndlessAmmo |= J.B(range, "endlessAmmo", false); m.WallsHold = J.B(range, "wallsHold", false); m.LanePassive = J.B(range, "lanePassive", true);
                if (J.B(range, "allUnlocked", false)) m.StartLevel = 99;   // clamped to the top level
                m.TowerCounters = true;
            }
            if ((range?["lanes"] ?? j["lanes"]) is JArray lanesJ)
            {
                m.Lanes = new List<RangeLane>();
                foreach (JObject l in lanesJ)
                    m.Lanes.Add(new RangeLane { Id = J.S(l, "id") ?? ("lane_" + m.Lanes.Count), Enemy = J.S(l, "enemy"), Count = J.I(l, "count", 10), Every = J.F(l, "everySeconds", 20f), From = V(l["from"]), To = V(l["to"]), Width = l["width"] != null ? (float)l["width"] * tile : 0f });
            }
        }
    }
}
