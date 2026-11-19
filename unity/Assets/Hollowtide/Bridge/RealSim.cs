using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using G = Hollowtide.Game;
using U = Hollowtide.UI;

namespace Hollowtide.Bridge
{
    // The adapter over shift-sim's real sim (namespace Hollowtide.Game). It turns the UI's commands
    // into the sim's command records, the sim's events into WorldEvents, and copies State into the
    // render snapshot after each tick. This is the only Bridge file that knows the sim's API.
    public sealed class RealSim : ISimSource
    {
        public int MaxRing = 0;
        // A look check's enemy to enemy spacing (the space= switch); 1 is the game's own.
        public static float CrowdSpacing = 1f;
        // Playtest: shift-sim's bot plays the run, one Step before every tick, through the same sim.
        public bool UseBot;
        // A recorded bot game (the replay viewer, 13 Nov): shift-sim's bot with a personality and its jitter seed, as its tournament
        // runs it (sim c317db1); TournamentNights gives the run the tournament's length (12 nights). The viewer replays the same
        // log with the same flag, so the game comes out the same tick for tick.
        public string BotName; public ulong BotSeed; public bool TournamentNights;
        // Called after every tick with that tick's events (the recorder counts kills and watches the clock). On the sim thread.
        public delegate void TickWatch(ReadOnlySpan<Hollowtide.Core.SimEvent> events);
        public TickWatch Watch;
        // Where a tick's time goes (13 Nov, the slow -botrun): the bot's Step, the sim's Tick and the watcher, summed while on.
        public bool Timing; public long BotTicks, SimTicks, WatchTicks; public int TimedTicks;
        public static readonly System.Diagnostics.Stopwatch TimingClock = System.Diagnostics.Stopwatch.StartNew();
        public static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        // The next run is a replay (set by the bridge before a restart; taken by Create): the log, and whether it needs the
        // tournament's nights.
        public static ReplayFile NextReplay; public static bool NextTournamentNights;
        G.Bot bot;
        int botLogRead;
        readonly List<string> botLines = new List<string>();
        // Lines the bot wrote since the last call (thread safe: the sim may tick on its own thread).
        public void DrainBotLog(List<string> into) { lock (botLines) { into.AddRange(botLines); botLines.Clear(); } }
        G.Sim sim;
        readonly List<string> items = new List<string>(), buildings = new List<string>(), enemies = new List<string>(), units = new List<string>(), projectiles = new List<string>();
        public IReadOnlyList<string> ItemNames => items;
        public IReadOnlyList<string> BuildingNames => buildings;
        public IReadOnlyList<string> EnemyNames => enemies;
        readonly List<bool> flying = new List<bool>();
        public IReadOnlyList<bool> EnemyFlying => flying;
        public IReadOnlyList<string> UnitNames => units;
        public IReadOnlyList<string> ProjectileNames => projectiles;
        readonly List<string> walls = new List<string>();
        public IReadOnlyList<string> WallNames => walls;
        // The sim's snapping, for the UI's ghost, so a preview lands exactly where the build will.
        // Before the first sim exists there is no grid to ask, so the same rule by hand: tile centres on
        // odd numbers, never the raw point.
        public static UnityEngine.Vector2 SnapTile(UnityEngine.Vector2 p)
        {
            if (current == null) return new UnityEngine.Vector2(OnTile(p.x), OnTile(p.y));
            var v = current.sim.SnapTile(new Vec2(p.x, p.y));
            return new UnityEngine.Vector2(v.x, v.y);
        }
        static float OnTile(float v) { float t = G.GameContent.TileSize; return (UnityEngine.Mathf.Floor(v / t) + 0.5f) * t; }
        public static UnityEngine.Vector2 SnapBuilding(UnityEngine.Vector2 p, float size)
        {
            float t = G.GameContent.TileSize;
            if (current == null) return UnityEngine.Mathf.RoundToInt(size / t) % 2 == 1 ? SnapTile(p) : new UnityEngine.Vector2(UnityEngine.Mathf.Round(p.x / t) * t, UnityEngine.Mathf.Round(p.y / t) * t);
            var v = current.sim.SnapBuilding(new Vec2(p.x, p.y), size);
            return new UnityEngine.Vector2(v.x, v.y);
        }
        // A building's sockets, copied out of the sim's reused list: (pos, side 0 north 1 east 2 south
        // 3 west, input, free). Call on the sim thread (SimRunner.Ask).
        // The building card (sim 1b6cb19): its rates per item over the last minute, and for a tower its shots a minute now
        // and at most, its range and the damage of a shot. Null when there is no such building. On the sim thread.
        // One answer for the card, copied on the sim thread. Cooking: the item a recipe makes (-1 none) or the
        // unit a barracks makes (-1 none), how far along, the seconds left; Missing: what an idle maker waits for.
        public sealed class CardAnswer
        {
            public readonly List<G.ItemRate> Rates = new List<G.ItemRate>();
            public bool Tower; public G.TowerStatsView Stats;
            public int CookItem = -1, CookUnit = -1; public float Progress, SecondsLeft;
            public readonly List<G.ItemShort> Missing = new List<G.ItemShort>();
            // The maker card (sim ebdcc6b): one line per recipe, the in and out stock with their caps.
            public readonly List<G.MakeLine> Makes = new List<G.MakeLine>();
            public readonly List<G.StockLine> Ins = new List<G.StockLine>(), Outs = new List<G.StockLine>();
            // The ember tree on this building (design, 11 Nov "tech boosts show on the building"): the bought techs that
            // boost it now, and how its numbers stand without them (rates are measured, so made / RateScale is the plain
            // rate; a tower's range and shots already carry the techs, so RangeAdd and ReloadScale give the plain ones).
            public readonly List<string> Boosts = new List<string>();
            public float RateScale = 1f, RangeAdd, ReloadScale = 1f;
        }

        // The enemy card (sim 6baec9d): one live enemy by id (null when gone), or a kind as it would come tonight. Asked on the sim thread.
        public sealed class EnemyAnswer
        {
            public G.EnemyCard Card;
            public readonly List<G.DamageLine> Resists = new List<G.DamageLine>(), WeakTo = new List<G.DamageLine>();
        }

        public EnemyAnswer EnemyCardOf(int enemyId)
        {
            var a = new EnemyAnswer();
            return sim.State.EnemyCard(enemyId, out a.Card, a.Resists, a.WeakTo) ? a : null;
        }

        // 19 Nov (the dragon to content's size): a kind's body radius in metres (content "size" / 2), 0 for an unknown kind.
        public bool ThrowsJunk(int kind) => kind >= 0 && kind < sim.Content.Tables.Enemies.Count && sim.Content.Tables.Enemies[kind].JunkItem >= 0;   // rules 86
        public float EnemyRadius(int kind) => kind >= 0 && kind < sim.Content.Tables.Enemies.Count ? sim.Content.Tables.Enemies[kind].Radius : 0f;

        public EnemyAnswer EnemyKindCardOf(int kind)
        {
            if (kind < 0 || kind >= sim.Content.Tables.Enemies.Count) return null;
            var a = new EnemyAnswer();
            a.Card = sim.State.EnemyKindCard(kind, a.Resists, a.WeakTo);
            return a;
        }

        public CardAnswer StatsOf(int buildingId)
        {
            var st = sim.State;
            var bs = st.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                if (b.Id != buildingId) continue;
                var a = new CardAnswer();
                st.BuildingStats(b, a.Rates);
                var kind = st.BuildingKindOf(b);
                a.Tower = kind.FeedByItem != null;
                if (a.Tower) a.Stats = st.TowerStats(b);
                st.MakerCard(b, a.Makes, a.Ins, a.Outs);
                // The sim's own boost list and plain numbers (sim 496ea8e); scales are boosted over plain, 1 where nothing applies.
                var boostLines = new List<G.BoostLine>();
                st.Boosts(b, boostLines);
                foreach (var bl in boostLines) a.Boosts.Add(bl.TechId);
                var r = st.Rates(b);
                if (r.PlainPerMinute > 0 && r.PerMinute > 0) a.RateScale = r.PerMinute / r.PlainPerMinute;
                if (a.Tower) { a.RangeAdd = r.Range - r.PlainRange; if (r.ShotsPerMinute > 0) a.ReloadScale = r.PlainShotsPerMinute / r.ShotsPerMinute; }
                var job = st.BuildingJob(b, a.Missing);
                if (job.Recipe >= 0 && job.Recipe < kind.Recipes.Length)
                {
                    var rec = kind.Recipes[job.Recipe];
                    if (job.UnitKind >= 0) a.CookUnit = job.UnitKind;
                    else if (rec.Out.Length > 0) a.CookItem = rec.Out[0];
                    a.Progress = job.Progress;
                    a.SecondsLeft = rec.Seconds * (1f - job.Progress);
                }
                return a;
            }
            return null;
        }

        public List<(UnityEngine.Vector2 pos, int side, bool input, bool free)> SocketsOf(int buildingId)
        {
            var list = new List<(UnityEngine.Vector2, int, bool, bool)>();
            foreach (var k in sim.Sockets(buildingId)) list.Add((new UnityEngine.Vector2(k.Pos.x, k.Pos.y), k.Side, k.In, k.Free));
            return list;
        }

        // A maker's one in side and one out side (0 north, 1 east, 2 south, 3 west) at that rotation, from the
        // catalog alone (Content.Sockets, which reads no world state, so any thread). Null when the kind has
        // not exactly one of each.
        public (int inSide, int outSide)? MakerSides(string kind, int rotation)
        {
            if (sim == null || kind == null) return null;
            int ins = -1, outs = -1, nIn = 0, nOut = 0;
            foreach (var (side, input) in sim.Content.Sockets(kind, rotation))
                if (input) { ins = side; nIn++; } else { outs = side; nOut++; }
            return nIn == 1 && nOut == 1 ? (ins, outs) : ((int, int)?)null;
        }

        // The belts connected to a standing building, copied out of the sim's reused list. Call on the sim thread.
        public List<U.UiPieceLink> LinksOf(int buildingId)
        {
            var list = new List<U.UiPieceLink>();
            foreach (var l in sim.BuildingLinks(buildingId)) list.Add(new U.UiPieceLink { otherId = l.OtherId, otherKind = l.OtherKind, outFlow = l.Out, side = l.Side });
            return list;
        }

        // The belt the sim would lay from one building's output to another's input: (ok, reason, points).
        public (bool ok, string reason, List<UnityEngine.Vector2> points) Route(int fromId, int toId)
        {
            var r = sim.RouteBelt(fromId, toId);
            var pts = new List<UnityEngine.Vector2>();
            if (r.Points != null) foreach (var p in r.Points) pts.Add(new UnityEngine.Vector2(p.x, p.y));
            // no_output (sim 9bf7d39): the maker's output already runs into a belt; where, for ui's red mark. Kept per pair, read
            // from the main thread (TryRouteOutputAt), so behind a lock.
            long key = ((long)fromId << 32) | (uint)toId;
            lock (outputAt)
            {
                if (r.Reason == "no_output") outputAt[key] = new UnityEngine.Vector2(r.OutputAt.x, r.OutputAt.y); else outputAt.Remove(key);
                // The output is taken but an existing junction on its belt can carry it (sim 26c9b3c, FromJunction).
                if (r.Reason == "no_output" && r.FromJunction) fromJunction.Add(key); else fromJunction.Remove(key);
            }
            return (r.Ok, r.Reason, pts);
        }

        // His belt gesture (13 Nov evening, sim 1b7e1cd): a belt out of a building to the tile or belt where the drag ends (RouteOut),
        // and from open ground or a belt into a building (RouteIn). Ok only for a route PlaceBelt takes; the sim's reason as is.
        public (bool ok, string reason, List<UnityEngine.Vector2> points) RouteOut(int fromId, UnityEngine.Vector2 to) => Points(sim.RouteOut(fromId, new Vec2(to.x, to.y)));
        public (bool ok, string reason, List<UnityEngine.Vector2> points) RouteIn(UnityEngine.Vector2 from, int toId) => Points(sim.RouteIn(new Vec2(from.x, from.y), toId));
        // Named ports (sim 311af55, ui's case 5: the entry nearest the pointer): a building's inputs or outputs in the sim's fixed order (the
        // index is the port number), and the routes into, out of and between named ports (-1: any free one).
        public List<(UnityEngine.Vector2 tile, int side, bool taken)> Ports(int id, bool inputs)
        {
            var list = new List<(UnityEngine.Vector2, int, bool)>();
            foreach (var p in inputs ? sim.Inputs(id) : sim.Outputs(id)) list.Add((new UnityEngine.Vector2(p.Tile.x, p.Tile.y), p.Side, p.Taken));
            return list;
        }
        public (bool ok, string reason, List<UnityEngine.Vector2> points) RouteInPort(UnityEngine.Vector2 from, int toId, int port) => Points(sim.RouteIn(new Vec2(from.x, from.y), toId, port));
        public (bool ok, string reason, List<UnityEngine.Vector2> points) RouteOutPort(int fromId, UnityEngine.Vector2 to, int port) => Points(sim.RouteOut(fromId, new Vec2(to.x, to.y), port));
        public (bool ok, string reason, List<UnityEngine.Vector2> points) RouteBeltPorts(int fromId, int toId, int outPort, int inPort) => Points(sim.RouteBelt(fromId, toId, outPort, inPort));
        static (bool ok, string reason, List<UnityEngine.Vector2> points) Points(G.Sim.BeltRoute r)
        {
            var pts = new List<UnityEngine.Vector2>();
            if (r.Points != null) foreach (var p in r.Points) pts.Add(new UnityEngine.Vector2(p.x, p.y));
            return (r.Ok, r.Reason, pts);
        }

        readonly Dictionary<long, UnityEngine.Vector2> outputAt = new Dictionary<long, UnityEngine.Vector2>();
        readonly HashSet<long> fromJunction = new HashSet<long>();
        public bool RouteFromJunction(int fromId, int toId)
        {
            long key = ((long)fromId << 32) | (uint)toId;
            lock (outputAt) return fromJunction.Contains(key);
        }
        public bool RouteOutputAt(int fromId, int toId, out UnityEngine.Vector2 at)
        {
            long key = ((long)fromId << 32) | (uint)toId;
            lock (outputAt) return outputAt.TryGetValue(key, out at);
        }

        // A belt from any point to any point, the way the sim would lay it (RouteBeltPoints).
        public (bool ok, string reason, List<UnityEngine.Vector2> points, bool reversed) RoutePoints(UnityEngine.Vector2 from, UnityEngine.Vector2 to)
        {
            var r = sim.RouteBeltPoints(new Vec2(from.x, from.y), new Vec2(to.x, to.y));
            var pts = new List<UnityEngine.Vector2>();
            if (r.Points != null) foreach (var p in r.Points) pts.Add(new UnityEngine.Vector2(p.x, p.y));
            return (r.Ok, r.Reason, pts, r.Reversed);
        }

        RunLog log;
        string runMap;

        // A click the screen blocked before sending (UiGameBridge.NoteBlocked), into the refused side file. Main thread.
        public void NoteBlocked(string tried, string kind, UnityEngine.Vector2? at, string reason, string words)
            => log?.Refused?.Screen(sim.TickCount, tried, kind, at.HasValue ? new[] { at.Value.x, at.Value.y } : null, reason, words);
        static RealSim current;

        // F10: the current layout as a map-style file next to the run log (buildings, belts, forks,
        // walls with their places and turns), and a note in the log saying so. On the sim thread.
        public string DumpLayout()
        {
            if (log == null) return "no run log (web, or switched off)";
            var st = sim.State;
            var buildings = new Newtonsoft.Json.Linq.JArray();
            var bs = st.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                buildings.Add(new Newtonsoft.Json.Linq.JObject { ["id"] = b.Id, ["kind"] = st.BuildingKindOf(b).Name, ["x"] = b.Pos.x, ["y"] = b.Pos.y, ["rotation"] = b.Rotation, ["material"] = b.Material });
            }
            var belts = new Newtonsoft.Json.Linq.JArray();
            for (int i = 0; i < st.Belts.High; i++)
            {
                if (!st.Belts.IsAlive(i)) continue;
                ref readonly var p = ref st.Belts.Get(i);
                belts.Add(new Newtonsoft.Json.Linq.JObject { ["id"] = p.Id, ["from"] = new Newtonsoft.Json.Linq.JArray(p.From.x, p.From.y), ["to"] = new Newtonsoft.Json.Linq.JArray(p.To.x, p.To.y) });
            }
            var forks = new Newtonsoft.Json.Linq.JArray();
            var sp = st.Splitters;
            for (int i = 0; i < sp.High; i++)
            {
                if (!sp.IsAlive(i)) continue;
                ref readonly var f = ref sp.Get(i);
                forks.Add(new Newtonsoft.Json.Linq.JObject { ["id"] = f.Id, ["x"] = f.Pos.x, ["y"] = f.Pos.y, ["rotation"] = f.Rotation });
            }
            var layout = new Newtonsoft.Json.Linq.JObject { ["map"] = runMap, ["tick"] = sim.TickCount, ["buildings"] = buildings, ["belts"] = belts, ["splitters"] = forks };
            string path = log.Path.Replace(".jsonl", $"-layout-{sim.TickCount}.json");
            System.IO.File.WriteAllText(path, layout.ToString());
            return path;
        }

        // The traps' core events (sim 0afa27d) have no EventType name; sound keys rows by name (17 Nov, sound: TrapSprung and the rest).
        public string EventName(int type) => type switch
        {
            Hollowtide.Core.CoreEvents.TrapSprung => "TrapSprung", Hollowtide.Core.CoreEvents.TrapGone => "TrapGone",
            Hollowtide.Core.CoreEvents.TrapBurning => "TrapBurning", Hollowtide.Core.CoreEvents.TrapPushed => "TrapPushed",
            Hollowtide.Core.CoreEvents.TrapHit => "TrapHit",
            Hollowtide.Core.CoreEvents.TrapSprungBig => "TrapSprung.big",
            (int)G.EventType.RiftWoke => "RiftOpened",   // sound c310a44c: the 6 s rumble; the row named RiftWoke is the dusk horn (RiftChosen)   // 18 Nov (sim 16425442, sound's row): the big boom under the plain impale
            Hollowtide.Core.CoreEvents.EnemyStruck => "EnemyStruck", Hollowtide.Core.CoreEvents.SignalChanged => "SignalChanged",
            _ => ((G.EventType)type).ToString(),
        };
        public MapView Map { get; } = new MapView();
        public readonly List<float> RiftWidths = new List<float>();
        // Each rift's first night (sim Rift.OpensNight, the map's rifts[].opensNight; 0 from the start), in the order of Map.Rifts.
        public readonly List<int> RiftOpensNight = new List<int>();
        // Each plateau's slope length, foot to top, in the order of Map.Plateaus (16 Nov, sim 1e69c97: the map's plateau "slope";
        // 0 when it has none, the sim's Grid.RampRunMetres then). The world draws each ramp this long, as the sim walks it.
        public readonly List<float> PlateauRuns = new List<float>();
        public readonly List<float> PlateauHeights = new List<float>();
        // 18 Nov (content a4d4d8c1): the woods nodes whose "tree" is "pine" (feel's conifer), by node id; the rest are leafy. Null when
        // the map writes no "tree" at all (the world then picks from the node id).
        public HashSet<string> PineNodeIds;
        Hollowtide.View.SnapshotFiller filler;
        public G.Sim Sim => sim;


        // Look checks only (address switch feed=tesla_tower_silver): the sim's DebugFeed. "wood+" is a mix:
        // half of what the tower holds moves onto this item and the rest stays. On the sim thread.
        public string DebugFeed(string buildingKind, string item)
        {
            bool mix = item.EndsWith("+");
            var r = sim.Apply(new G.DebugFeed(buildingKind, mix ? item.Substring(0, item.Length - 1) : item, mix));
            return r.Ok ? "fed" : r.Reason;
        }

        // Look checks only (address switches spawnat=x_y and hp=0.3): the sim's DebugSpawnEnemyAt (b789bea), count of
        // that kind on the nearest open ground to (x, y) at that share of their health. On the sim thread.
        // Sets a unit burning for some seconds (sim c317db1, DebugBurnUnit): the parade's flames check, exact, with no dragon to steer.
        public string DebugBurnUnit(int unitId, float seconds)
        {
            var r = sim.Apply(new G.DebugBurnUnit(unitId, seconds));
            return r.Ok ? "ok" : r.Reason;
        }

        // Scenes (sim rules 71): every live enemy of a kind walks beside a holder kind from now on (a wave row's "follows"), as
        // ThrownRunnerTests does for runners and the skeleton catapult. Returns how many were told.
        public int DebugFollow(string kind, string holder)
        {
            var w = sim.World;
            int k = w.Tables.FindEnemy(kind), hk = w.Tables.FindEnemy(holder), n = 0;
            if (k < 0 || hk < 0) return 0;
            var kinds = w.Enemies.Kind;
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && kinds[s] == k) { w.Follows(w.Enemies.IdOf(s), hk); n++; }
            return n;
        }

        public string DebugSpawnAt(string kind, float x, float y, int count, float hp01)
        {
            var r = sim.Apply(new G.DebugSpawnEnemyAt(kind, new Hollowtide.Core.Vec2(x, y), count, hp01));
            return r.Ok ? "ok" : r.Reason;
        }

        // Look checks only (address switch beltfeed=x_y_item): one item of that kind put at the start of the belt
        // piece on the tile at (x, y), as if a maker had just given it. The sim's own way in (CanAppend, AppendItem)
        // is internal to Hollowtide.Core and the bridge is not a friend of it, so a test run reaches it by name;
        // play never calls this. On the sim thread. Answers dropped, full, no belt, no item, or sim changed.
        static System.Reflection.MethodInfo canAppend, appendItem;
        public string DebugBeltDrop(float x, float y, string item)
        {
            var w = sim.World;
            int kind = sim.Content.Tables.Items.Find(item);
            if (kind < 0) return "no item " + item;
            int slot = w.BeltOn(w.Grid.CellOf(new Vec2(x, y)));
            if (slot < 0) return "no belt";
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            canAppend ??= typeof(Hollowtide.Core.World).GetMethod("CanAppend", any);
            appendItem ??= typeof(Hollowtide.Core.World).GetMethod("AppendItem", any);
            if (canAppend == null || appendItem == null) return "sim changed";
            if (!(bool)canAppend.Invoke(w, new object[] { slot, sim.Content.Tables.Belt.Spacing })) return "full";
            return (bool)appendItem.Invoke(w, new object[] { slot, kind, 0f }) ? "dropped" : "store full";
        }


        public void Create(IReadOnlyDictionary<string, string> content, string map, ulong seed, Caps caps)
        {
            var files = new Dictionary<string, string>();
            foreach (var name in ContentSet.FileNames) if (content.TryGetValue(name, out var t)) files[name] = t;
            if (!content.TryGetValue(map, out var mapText)) throw new Exception("map not found in content: " + map);
            if (NextReplay != null) { Replay = NextReplay; TournamentNights = NextTournamentNights; NextReplay = null; NextTournamentNights = false; replayNext = 0; }
            var mapData = MapData.FromJson(mapText, map);
            mapHash = SaveSlot.MapHash(mapText);
            bool web = caps.TicksPerFrame <= 2;
            var options = new SimOptions { MaxRing = MaxRing, Profile = web ? "web" : "desktop", Tutorial = UiGameBridge.TutorialRun, GuidedId = UiGameBridge.TutorialRun ? UiGameBridge.GuidedRunId : null, CrowdSpacingScale = CrowdSpacing };
            if (TournamentNights) options.ExtraNights = Math.Max(0, 12 - GameContent.Build(ContentSet.FromJson(files), MaxRing, web ? "web" : "desktop").Calendar.TotalNights);   // the tournament's length (sim c317db1)
            keptMap = mapData; keptFiles = files; keptOptions = options;
            bool resumed = false;
            // Continue from the start menu: the save was already replayed off the main thread (SaveResume).
            var ready = SaveResume.Take(map);
            if (ready != null)
            {
                sim = ready;
                resumed = true;
                ResumeText = null;
                sim.Apply(new G.SetSpeed(1));
                UnityEngine.Debug.Log($"save: resumed at tick {sim.TickCount}, differs {SaveSlot.ResumeDiffers}");
            }
            if (ResumeText != null)
            {
                try
                {
                    sim = G.Sim.Resume(mapData, ContentSet.FromJson(files), ResumeText, options);
                    if (sim.Outcome == G.Outcome.Running) { resumed = true; SaveSlot.ResumeDiffers = sim.ResumeDiffers; sim.Apply(new G.SetSpeed(1)); }
                    else SaveSlot.Clear();
                    UnityEngine.Debug.Log($"save: resumed at tick {sim.TickCount}, differs {sim.ResumeDiffers}");
                }
                catch (ContentException e) { UnityEngine.Debug.Log("save: not resumed, starting new: " + e.Message); SaveSlot.Clear(); }
                ResumeText = null;
            }
            if (!resumed) sim = G.Sim.Create(mapData, ContentSet.FromJson(files), seed, options);
            filler = new Hollowtide.View.SnapshotFiller(sim);   // what the screen reads (sim/View, shared with the headless film recorder)
            savesRun = SaveSlot.Enabled && !UiGameBridge.TutorialRun && !UiGameBridge.TestMapRun && map != GameMaps.Sandbox && Replay == null;
            runSeed = ready != null ? SaveResume.Seed : seed;
            lastPhase = -1;
            // A new run: the old run's state file must never be paired with this run's log.
            // A resumed game that is not exactly his (SaveResume.Mismatch, the replay's tick or hash differ): played, never written
            // over his save (13 Nov night).
            // A game resumed from another version's save is this version's game from now on: it saves as any (15 Nov).
            if (resumed && ready != null && SaveSlot.ResumeDiffers && !SaveSlot.ResumedOther) { savesRun = false; UnityEngine.Debug.Log("save: resumed game differs from the save: the slot is not written by this run"); }
            if (savesRun && !resumed) SaveSlot.ClearState();
            saveClock.Restart();
            saveDirty = false;
            // The command log for replays (Mac app only): a new file for this run, the old one closed.
            runMap = map;
            current?.log?.Dispose();
            log = RunLog.Start(map, seed, MaxRing, web ? "web" : "desktop", UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer, UiGameBridge.TutorialRun, UnityEngine.Mathf.Max(0, sim.State.Tutorial.Game), sim.World.Rules);   // "rules" in the header (sim c7d278a, World.Rules): a replay gets the same rules   // the guided game this run plays (the sim resolved its id)
            current = this;
            ErrorLog.TickNow = () => current?.sim?.TickCount ?? -1;   // the errors side file's tick
            ErrorInbox.TickNow = ErrorLog.TickNow;
            var st = sim.State;
            if (UseBot) bot = new G.Bot(sim);
            else if (BotName != null) bot = new G.Bot(sim, personality: G.Personality.Named(BotName).Scaled(), jitterSeed: BotSeed);   // as sim's tournament plays it (sim e117f53)

            for (int i = 0; i < st.ItemCount; i++) items.Add(st.ItemName(i));
            for (int i = 0; i < 256; i++) { var n = st.BuildingKindName(i); if (n == null) break; buildings.Add(n); }
            for (int i = 0; i < 256; i++) { var n = st.EnemyKindName(i); if (n == null) break; enemies.Add(n); }
            flying.Clear();
            for (int i = 0; i < enemies.Count; i++) flying.Add(sim.Content.Tables.Enemies[i].Flies);
            for (int i = 0; i < 256; i++) { var n = st.UnitKindName(i); if (n == null) break; units.Add(n); }
            for (int i = 0; i < 64; i++) { var n = st.WallKindName(i); if (n == null) break; walls.Add(n); }
            for (int i = 0; i < 256; i++) { string n; try { n = st.ProjectileName(i); } catch { n = null; } if (n == null) break; projectiles.Add(n); }

            Hollowtide.View.MapFill.Fill(Map, sim, mapData, mapText);   // the map's static parts (sim/View, shared with the film header)
            // Each rift's portal width, in the order of Map.Rifts (15 Nov, sim bbbebb3: ranks walk out as wide as it; the world draws the arch that wide).
            // 17 Nov (content 2914a4a, Yassine: "lower and gentler"): each plateau's drawn height, the map's plateau "height" in
            // metres (6 when absent); the sim has no height, only floors, so it is read here off the map's own text.
            PlateauHeights.Clear();
            try
            {
                var pls = Newtonsoft.Json.Linq.JObject.Parse(mapText)["plateaus"] as Newtonsoft.Json.Linq.JArray;
                if (pls != null) foreach (var pl in pls) PlateauHeights.Add(pl["height"] != null ? (float)pl["height"] : 6f);
            }
            catch (Exception) { PlateauHeights.Clear(); }
            PineNodeIds = null;
            try
            {
                if (Newtonsoft.Json.Linq.JObject.Parse(mapText)["nodes"] is Newtonsoft.Json.Linq.JArray nds)
                    foreach (var nd in nds)
                    {
                        var tree = (string)nd["tree"];
                        if (tree == null) continue;
                        PineNodeIds ??= new HashSet<string>();
                        if (tree == "pine" && (string)nd["id"] != null) PineNodeIds.Add((string)nd["id"]);
                    }
            }
            catch (Exception) { PineNodeIds = null; }
            PlateauRuns.Clear();
            foreach (var pl in mapData.Plateaus) PlateauRuns.Add(pl.SlopeRun > 0 ? pl.SlopeRun : Hollowtide.Core.Grid.RampRunMetres);
            RiftWidths.Clear();
            foreach (var r in st.Rifts) RiftWidths.Add(sim.World.PortalWidthAt(r.Pos));
            RiftOpensNight.Clear();
            foreach (var r in st.Rifts) RiftOpensNight.Add(r.OpensNight);
        }

        static Vec2 V(UnityEngine.Vector2 v) => new Vec2(v.x, v.y);

        static G.TargetRule Rule(U.UiTargetRule r) => r switch
        {
            U.UiTargetRule.Strongest => G.TargetRule.Strongest,
            U.UiTargetRule.Weakest => G.TargetRule.Weakest,
            U.UiTargetRule.FlyersFirst => G.TargetRule.FlyersFirst,
            U.UiTargetRule.Nearest => G.TargetRule.Nearest,
            _ => G.TargetRule.ClosestToHearthfire,
        };

        // An item name to its index. An unknown name becomes one past the end, so the sim refuses it (wrong_item) and never reads it as a clear.
        static int UnloaderItemIndex(string item) { int at = current.items.IndexOf(item); return at >= 0 ? at : current.items.Count; }

        bool WasUpgraded(int id) => sim.State.Walls.TryResolve(id, out int slot) && sim.State.Walls.Get(slot).UpgradedFrom >= 0;

        // UI command to sim command. A sim command passed directly also works (tests, scripted openings).
        static Command ToSim(object c)
        {
            switch (c)
            {
                case Command g: return g;
                case U.PlaceBuilding b: return new G.PlaceBuilding(b.kind, V(b.pos), b.rotation) { ByPlayer = b.byPlayer ? true : (bool?)null };   // the player's own: loose belt ends beside a junction join it (sim ed28461)
                case U.PlaceBelt b: { var pts = new List<Vec2>(); foreach (var p in b.points) pts.Add(V(p)); return new G.PlaceBelt(pts) { Kind = b.kind, PressedOn = b.pressedOn, ReleasedOn = b.releasedOn }; }   // the drag's ends (sim e26fa93): kept in the run log
                // A drawn wall, straight or with corners, is one polyline: one plan, all legs or none.
                case U.PlaceWall w when w.points != null && w.points.Count >= 2:
                {
                    var pts = new List<Vec2>(w.points.Count);
                    foreach (var p in w.points) pts.Add(V(p));
                    return new G.PlaceWall(pts, w.kind);
                }
                case U.PlaceWall w: return new G.PlaceWall(V(w.from), V(w.to), w.kind);
                // A stake trap row (ui d733167, sim 0afa27d): first and last tile of up to 4 in a line; one plan, one cost for the row.
                case U.PlaceTrap t: return new G.PlaceTrap(t.kind, V(t.from), V(t.to)) { Facing = t.facing >= 0 && t.facing <= 3 ? t.facing : (int?)null };   // sim e56ecf30: where the stakes point
                case U.FlipGate f: return new G.FlipGate(f.id);
                case U.SetFilter f: return new G.SetFilter(f.id, f.item);
                // Taking down an upgraded wall takes the upgrade back; the old wall stands there again.
                case U.Remove r: return current != null && current.WasUpgraded(r.id) ? new G.UndoWallUpgrade(r.id) : new G.Remove(r.id);
                // 12 Nov: a second Remove is refused (already_coming_down); Undo of a take down calls it off (sim e1dbc97).
                case U.CancelTakeDown ct: return new G.CancelTakeDown(ct.id);
                case U.TutorialButton tb: return new G.TutorialButton(tb.label);   // a guided step's button ("Got it"), sim 425fc3f
                case U.SelectBuilding sb: return new G.SelectBuilding(sb.id);       // a building's card opened in a guided game, sim d4ac6a2
                case U.Research rs: return new G.Research(rs.id);
                case U.SetPaused sp: return new G.SetPaused(sp.id, sp.paused);              // sim bd7170c
                case U.RecallHero _: return new G.RecallHero();
                case U.DismissUnit du: return new G.DismissUnit(new List<int>(du.ids));
                case U.SetFocus sf: return new G.SetFocus(new List<int>(sf.ids), sf.rule);   // sim 6baec9d, null rule clears
                case U.DebugWaveMultiplier wm: return new G.DebugWaveMultiplier(wm.multiplier);
                case U.DebugBuildRadius br: return new G.DebugBuildRadius(br.tiles);
                case U.PlaceBeltPiece bp: return new G.PlaceBeltPiece(V(bp.pos), bp.toSide) { Kind = bp.kind };
                case U.UpgradeBuilding ub: return new G.UpgradeBuilding(ub.id);
                case U.MoveBuilding mb: return new G.MoveBuilding(mb.id, V(mb.pos), mb.rotation);
                case U.UpgradeTower ut: return new G.UpgradeTower(ut.id);
                case U.ResetTowerCounters rc: return new G.ResetTowerCounters(rc.id);   // the Range (sim 80d85382)
                case U.SetTowerAmmo sa: return new G.SetTowerAmmo(sa.id, sa.item);   // sim 33b4812a   // 19 Nov (ui e773f118): a tower one tier up
                case U.SetTargetRule r: return new G.SetTargetRule(r.id, Rule(r.rule));
                case U.SetUnloaderItem u: return new G.SetUnloaderItem(u.id, u.item == null ? -1 : UnloaderItemIndex(u.item));
                case U.RepairWall w: return new G.RepairWall(w.id);
                case U.RestoreWall rw: return new G.RestoreWall(rw.ruinId);
                case U.MakeGate mg: return new G.MakeGate(mg.wallId);        // 19 Nov night, sim c1a1efcd: a wall stretch made a gate
                case U.GateToWall gw: return new G.GateToWall(gw.gateId);    // and back to wall
                case U.RepairBuilding rb: return new G.RepairBuilding(rb.id);   // sim 0edd38ca: a hurt building mended whole (ui 5429675e)   // sim 7783134f: a ruin built up again (ui 4c0df269)
                case U.SetRally r: return new G.SetRally(r.barracksId, V(r.pos));
                case U.SetSpeed s: return new G.SetSpeed(s.speed);
                case U.HeroMove m: return new G.HeroMove(V(m.pos));
                case U.HeroGather g: return new G.HeroGather(g.nodeId);
                case U.HeroLoad l: return new G.HeroLoad(l.storehouseId, l.item);
                case U.HeroUnload u: return new G.HeroUnload(u.targetId);
                case U.HeroToggleWeapon _: return new G.HeroToggleWeapon();
                case U.HeroCallUnits h: return new G.HeroCallUnits(h.radius);
                case U.CallUnits cu: return new G.CallUnits(new List<int>(cu.ids));
                case U.RebuildAll ra: return new G.RebuildAll(new List<int>(ra.ids));   // sim 839a70d, one answer per ruin (perId)
                case U.DebugEndlessPile ep: return new G.EndlessPile(ep.on);
                case U.MoveUnits mu: return new G.MoveUnits(new List<int>(mu.ids), new Vec2(mu.pos.x, mu.pos.y));
                // 10 Nov unit orders (sim 63c6783): ids may hold units, the hero and (attack only) towers; per id answers.
                case U.AttackTarget at: return new G.AttackTarget(new List<int>(at.ids), at.enemyId);
                case U.AttackMove am: return new G.AttackMove(new List<int>(am.ids), new Vec2(am.pos.x, am.pos.y));
                case U.HeroReleaseUnits _: return new G.HeroReleaseUnits();
                case U.GrowHearthfire _: return new G.GrowHearthfire();
                case U.Rebuild r: return new G.Rebuild(r.id);
                case U.RemoveBeltRun rb: return new G.RemoveBeltRun(rb.id);
                case U.DebugSetCoreLevel l: return new G.DebugSetCoreLevel(l.level);
                case U.DebugSetSpawnBatch sb: return new G.DebugSetSpawnBatch(sb.seconds);
                case U.SkipTutorial _: return new G.SkipTutorial();
                case U.StartRealGame _: return new G.StartRealGame();
                case U.DebugSetSpawnRate sr: return new G.DebugSetSpawnRate(sr.kind, sr.perMinute);
                case U.DebugSpawnEnemy d: return new G.DebugSpawnEnemy(d.kind, d.riftIndex, d.count);
                case U.DebugSpawnUnit d: return new G.DebugSpawnUnit(d.kind, V(d.pos), d.count);
                case U.DebugGive d: return new G.DebugGive(d.item, d.count);
                case U.DebugSetPhase d: return new G.DebugSetPhase(d.phase);
                case U.DebugSetNextNight d: return new G.DebugSetNextNight(d.enemy, d.count);
                case U.NightTrials d: return new G.NightTrials(d.on);   // 16 Nov, night trials: dusk kept, a result at dawn and on defeat
                case U.RetryNight d: return new G.RetryNight(d.wave);   // back to this night's dusk; wave null plays the same wave again   // 16 Nov: the admin's Next night chapter, a whole night's count of one kind
                case U.MoveGroup mg: return new G.MoveGroup(new List<int>(mg.buildingIds), new List<int>(mg.beltIds), mg.dx, mg.dy, mg.turns, mg.boxX, mg.boxY, mg.boxW, mg.boxH);
                case U.DebugSetSeason d: return new G.DebugSetSeason(d.season);
                case U.DebugSkipNight _: return new G.DebugSkipNight();
                case U.DebugFireImmortal d: return new G.DebugFireImmortal(d.on);
                case U.DebugRevealAll d: return new G.DebugRevealAll(d.on);
                case U.DebugKillAllEnemies _: return new G.DebugKillAllEnemies();
                case U.DebugHeroGodMode d: return new G.DebugHeroGodMode(d.on);
                case U.DebugFillHoppers _: return new G.DebugFillHoppers();
                default: return null;
            }
        }

        public bool Apply(object command, out string reason)
        {
            var answer = ApplyFull(command);
            reason = answer.reason;
            return answer.ok;
        }

        // A command, with the sim's whole answer. On the sim thread.
        public U.UiResult ApplyFull(object command)
        {
            var c = ToSim(command);
            if (c == null) return U.UiResult.No("unknown_command");
            int tickNow = sim.TickCount;
            if (!(c is G.SetSpeed)) ErrorInbox.Doing = c.GetType().Name;   // what the player was doing, for the errors inbox
            var r = sim.Apply(c);
            log?.Command(tickNow, c);
            if (!r.Ok) log?.Refused?.Sim(tickNow, c, r.Reason);   // the player's refused click, in the side file (13 Nov)
            saveDirty = true;
            return ToUi(r, command);
        }

        // The sim's answer in the UI's words, every list copied out: the sim reuses its own. The one
        // place a field of Result is read, for a command and for a check alike.
        U.UiResult ToUi(G.Result r, object command)
        {
            var (plan, cost) = PlanOf(r);
            Dictionary<string, int> refund = null;
            if (r.Ok && r.Refund != null && r.Refund.Count > 0) { refund = new Dictionary<string, int>(); foreach (var kv in r.Refund) refund[kv.Key] = kv.Value; }
            return new U.UiResult { ok = r.Ok, reason = r.Reason, refund = refund, plan = plan, cost = cost, tiles = TilesOf(r), inReach = InReachOf(command, r), inReachNeeded = NeededOf(command, r), links = LinksOf(r), points = PointsOf(r), reversed = r.Reversed, endsBesideBelt = r.EndsBesideBelt, cutAtCircle = r.CutAtCircle, bridges = BridgesOf(r), bridgeCost = BridgeCostOf(r), crossAt = CrossAtOf(r), missing = MissingOf(r), rotation = RotationOf(r), turned = r.Turned, replaced = r.Replaced, upgraded = r.Upgraded, pays = PaysOf(r), perId = PerIdOf(r), warning = r.Warning, refusedAt = r.RefusedAt.HasValue ? new UnityEngine.Vector2(r.RefusedAt.Value.x, r.RefusedAt.Value.y) : (UnityEngine.Vector2?)null, lockedItem = r.LockedItem, spliced = r.Spliced, lineTiles = LineTilesOf(r) };
        }
        // A merge dropped on a belt: the rotation it takes; null off a belt.
        // A drawn belt line's answer tile by tile (sim 1b7e1cd, Result.LineTiles): "new", "replace", "bridge", "join" or the tile's
        // refusal code, for ui's ghost; null when the sim gave none (not a belt). Copied: the sim reuses its own list.
        static List<U.UiLineTile> LineTilesOf(G.Result r)
        {
            if (r.LineTiles == null) return null;
            var list = new List<U.UiLineTile>(r.LineTiles.Count);
            foreach (var t in r.LineTiles) list.Add(new U.UiLineTile { pos = new UnityEngine.Vector2(t.Pos.x, t.Pos.y), status = t.Status });
            return list;
        }

        static int? RotationOf(G.Result r) => r.Rotation >= 0 ? r.Rotation : (int?)null;
        // What a placement takes from the pile, item by item, with planks standing in for wood (sim's Result.Pays); null
        // when the sim does not say, and the screen then works it out from the pile.
        // A box selection's answer, one per id (sim's Result.PerUnit: CallUnits, MoveUnits, later RebuildAll), copied out; null otherwise.
        static List<U.UiIdAnswer> PerIdOf(G.Result r)
        {
            if (r.PerUnit == null) return null;
            var l = new List<U.UiIdAnswer>(r.PerUnit.Count);
            foreach (var a in r.PerUnit) l.Add(new U.UiIdAnswer { id = a.Id, reason = a.Reason });
            return l;
        }
        static Dictionary<string, int> PaysOf(G.Result r)
        {
            if (r.Pays == null) return null;
            var d = new Dictionary<string, int>();
            foreach (var kv in r.Pays) d[kv.Key] = kv.Value;
            return d;
        }
        // Grow refused: what the pile lacks of the bill, copied out; null otherwise.
        static Dictionary<string, int> MissingOf(G.Result r) => r.Missing == null ? null : new Dictionary<string, int>(r.Missing);

        // A belt's points in flow order, giver to taker (the sim turns a belt drawn the other way
        // round); null when it gave none (refused, or not a belt). Copied.
        static List<UnityEngine.Vector2> PointsOf(G.Result r)
        {
            if (r.Points == null) return null;
            var list = new List<UnityEngine.Vector2>(r.Points.Count);
            foreach (var p in r.Points) list.Add(new UnityEngine.Vector2(p.x, p.y));
            return list;
        }

        // What a fork or merge would join (Check) or joined (Apply), copied (the sim reuses its list).
        static List<UnityEngine.Vector2> BridgesOf(G.Result r)
        {
            if (r.Bridges == null || r.Bridges.Count == 0) return null;
            var list = new List<UnityEngine.Vector2>(r.Bridges.Count);
            foreach (var p in r.Bridges) list.Add(new UnityEngine.Vector2(p.x, p.y));
            return list;
        }

        static Dictionary<string, int> BridgeCostOf(G.Result r) => r.BridgeCost == null ? null : new Dictionary<string, int>(r.BridgeCost);

        static UnityEngine.Vector2? CrossAtOf(G.Result r) => r.CrossAt.HasValue ? new UnityEngine.Vector2(r.CrossAt.Value.x, r.CrossAt.Value.y) : (UnityEngine.Vector2?)null;

        static List<U.UiPieceLink> LinksOf(G.Result r)
        {
            if (r.Links == null) return null;
            var list = new List<U.UiPieceLink>(r.Links.Count);
            foreach (var l in r.Links) list.Add(new U.UiPieceLink { otherId = l.OtherId, otherKind = l.OtherKind, outFlow = l.Out, side = l.Side });
            return list;
        }

        // A lumber camp or mine: how many trees or rocks of its kind lie inside its circle (the sim's
        // count); null for anything else.
        static int? InReachOf(object command, G.Result r) => command is U.PlaceBuilding pb && (pb.kind == "lumber_camp" || pb.kind == "mine") ? r.InReach : (int?)null;
        // How many trees a camp needs so they grow back before all are cut (sim ffb616d, Result.Needed); a camp only, null otherwise.
        static int? NeededOf(object command, G.Result r) => command is U.PlaceBuilding pb && pb.kind == "lumber_camp" ? r.Needed : (int?)null;

        // A belt piece's tiles from a Check or Apply answer, copied (the sim reuses its list).
        static List<U.UiTile> TilesOf(G.Result r)
        {
            if (r.Tiles == null) return null;
            var list = new List<U.UiTile>(r.Tiles.Count);
            foreach (var t in r.Tiles)
                list.Add(new U.UiTile { pos = new UnityEngine.Vector2(t.Pos.x, t.Pos.y), fromSide = t.FromSide, toSide = t.ToSide, openEnd = t.OpenEnd, isNew = t.IsNew });
            return list;
        }

        // A full check for the UI (a wall's plan and cost with it). Call on the sim thread (SimRunner.Ask).
        public U.UiResult CheckFull(object command)
        {
            var c = ToSim(command);
            if (c == null) return U.UiResult.No("unknown_command");
            return ToUi(sim.Check(c), command);
        }

        // The sim's WallPieceStatus by number: 2 is a building closing the gap, 3 a weaker wall made this kind
        // in place (the upgrade), 4 a wall as strong or stronger already there.
        static readonly string[] PieceStatus = { "ok", "blocked", "skipped", "upgrade", "skipped" };
        static (List<U.UiWallPiece>, Dictionary<string, int>) PlanOf(G.Result r)
        {
            List<U.UiWallPiece> plan = null;
            Dictionary<string, int> cost = null;
            if (r.Plan != null)
            {
                plan = new List<U.UiWallPiece>(r.Plan.Count);
                foreach (var w in r.Plan)
                    plan.Add(new U.UiWallPiece { from = new UnityEngine.Vector2(w.From.x, w.From.y), to = new UnityEngine.Vector2(w.To.x, w.To.y), gate = w.Gate, status = (int)w.Status < PieceStatus.Length ? PieceStatus[(int)w.Status] : w.Status.ToString().ToLowerInvariant(), reason = w.Reason, buildingId = w.BuildingId, leg = w.Leg });
            }
            if (r.Cost != null) { cost = new Dictionary<string, int>(); foreach (var kv in r.Cost) cost[kv.Key] = kv.Value; }
            return (plan, cost);
        }

        public bool Check(object command, out string reason)
        {
            var c = ToSim(command);
            if (c == null) { reason = "unknown_command"; return false; }
            var r = sim.Check(c);
            reason = r.Reason;
            return r.Ok;
        }

        // The replay viewer's jump (13 Nov): the game state saved at a keyframe becomes the sim, and the log goes on from the first
        // command at or after that tick (a command at tick T goes in before the tick that leaves T). On the sim thread.
        MapData keptMap; Dictionary<string, string> keptFiles; SimOptions keptOptions;
        public string LoadKeyframe(byte[] state)
        {
            if (Replay == null || keptMap == null) return "not a replay";
            sim = G.Sim.ResumeState(keptMap, ContentSet.FromJson(keptFiles), state, keptOptions);
            filler = new Hollowtide.View.SnapshotFiller(sim);
            var cmds = Replay.Log.Commands;
            replayNext = 0;
            while (replayNext < cmds.Count && cmds[replayNext].tick < sim.TickCount) replayNext++;
            Replay.Applied = replayNext; Replay.Over = false;
            lastPhase = -1;
            return "ok";
        }

        // -replay: each command at its tick, as tools/headless replay does, so the hash matches it.
        public ReplayFile Replay;
        int replayNext;
        void ReplayBefore()
        {
            var cmds = Replay.Log.Commands;
            while (replayNext < cmds.Count && cmds[replayNext].tick <= sim.TickCount)
            {
                var r = sim.Apply(cmds[replayNext].cmd);
                if (!r.Ok) { Replay.Refused++; UnityEngine.Debug.Log($"replay refused at tick {cmds[replayNext].tick}: {r.Reason} {cmds[replayNext].cmd}"); }
                replayNext++;
                Replay.Applied = replayNext;
            }
        }
        // The sim's whole-state hash now, for finding the first tick two replays part.
        public string StateHash() => sim.Hash().ToString("x16");
        // The sim's own tick count, for the proof lines beside the bridge's loop count.
        public long SimTick => sim.TickCount;
        // The state hash part by part (sim 0ecaf39), to find which part two replays differ in.
        public string StateParts() => sim.HashReport();

        void ReplayAfter()
        {
            var cmds = Replay.Log.Commands;
            bool done = replayNext >= cmds.Count && sim.TickCount >= Replay.EndTick;
            if (Replay.Over || !(done || sim.Outcome != Hollowtide.Game.Outcome.Running)) return;
            Replay.Hash = sim.Hash().ToString("x16");
            Replay.Over = true;
            UnityEngine.Debug.Log($"replay over at tick {sim.TickCount}: {Replay.Applied} of {cmds.Count} applied, {Replay.Refused} refused, hash {Replay.Hash}");
        }

        // The save (Bridge/SaveSlot.cs): the whole run as text, after a command and every 10 seconds.
        // After a command at most once a second, so dragging out a long belt writes once, not a hundred
        // times. Gone when the run ends.
        public string ResumeText;
        const double SaveEvery = 10.0, SaveAfterCommand = 1.0;
        bool savesRun, saveDirty;
        string mapHash;
        readonly System.Diagnostics.Stopwatch saveClock = new System.Diagnostics.Stopwatch();

        // The pause menu's "Back to menu" (11 Nov): written now, not at the next 10 s. On the sim thread.
        public string SaveNow()
        {
            if (!savesRun || sim.Outcome != G.Outcome.Running) return "not saved";
            SaveWhole();
            return "saved";
        }

        // The text and the game state together (sim f7ec370): at dawn, on Back to menu and on quit. The state lets Continue
        // load at once; the text stays the fallback when a newer build refuses the state. On the sim thread, or on the main
        // thread once the sim thread has stopped (quit). Mac only for the state.
        void SaveWhole()
        {
            saveClock.Restart();
            saveDirty = false;
            string text = sim.SaveText();
            SaveSlot.Write(SaveSlot.Stamped(mapHash, text, sim.State.Clock.Day));
            if (UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer) return;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int commands = 0; foreach (char c in text) if (c == '\n') commands++;
                commands -= 2;   // the header line and the end line
                var state = sim.SaveState();
                SaveSlot.WriteState(state, runSeed, commands, sim.TickCount);
                UnityEngine.Debug.Log($"save: state written at tick {sim.TickCount}, {state.Length / 1024} KB, {commands} commands, {clock.ElapsedMilliseconds} ms");
                PerfLog.Event("save", clock.ElapsedMilliseconds, sim.TickCount, $"\"kb\":{state.Length / 1024}");
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("save: state not written: " + e); }   // with its stack (13 Nov)
        }

        // The app is closing and the sim thread has stopped: one last whole save.
        public void SaveOnQuit()
        {
            // Held: the paused stand-in behind the start menu (or a replay); the save files refuse it anyway, so nothing is built
            // (13 Nov: every exit from the menu built a full state and logged "state not written").
            if (savesRun && !SaveSlot.Held && sim != null && sim.Outcome == G.Outcome.Running) SaveWhole();
            if (sim != null && sim.Outcome == G.Outcome.Running && !SaveSlot.Held) Snapshot("quit");
        }

        int lastPhase = -1;
        ulong runSeed;

        // 14 Nov evening (a bug of his could not be reproduced: the state before it was gone, and a replay of his log drifts on Mono): every
        // player run keeps the whole game state beside its run log at each dusk and each dawn and at quit, <run>.<tick>.state (Sim.SaveState
        // bytes, no header; the build is in the run log's header). A report "at tick N" loads the nearest earlier one with the same build and
        // plays his commands from there. On the sim thread, between ticks; its ms goes to the perf file as a "snapshot" event. Runs of tools
        // (-logFile), replays and check runs keep none. RunLog prunes to the last 5 runs at launch.
        int snapPhase = -1;
        static readonly bool ToolRun = Array.IndexOf(Environment.GetCommandLineArgs(), "-logFile") >= 0;
        void Snapshots()
        {
            if (ToolRun || Replay != null || log == null || UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer) return;
            int phase = (int)sim.State.Clock.Phase;
            bool turn = snapPhase >= 0 && phase != snapPhase && (phase == 0 || phase == 1);   // dawn (to day) or dusk
            snapPhase = phase;
            if (turn) Snapshot(phase == 0 ? "dawn" : "dusk");
        }
        public void Snapshot(string why)
        {
            if (ToolRun || Replay != null || log == null || sim == null) return;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var bytes = sim.SaveState();
                string run = log.Path, path = (run.EndsWith(".jsonl") ? run.Substring(0, run.Length - 6) : run) + "." + sim.TickCount + ".state";
                System.IO.File.WriteAllBytes(path, bytes);
                PerfLog.Event("snapshot", clock.ElapsedMilliseconds, sim.TickCount, $"\"kb\":{bytes.Length / 1024},\"why\":\"{why}\"");
                UnityEngine.Debug.Log($"snapshot: {why} at tick {sim.TickCount}, {bytes.Length / 1024} KB, {clock.ElapsedMilliseconds} ms: {System.IO.Path.GetFileName(path)}");
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("snapshot: not written: " + e.Message); }
        }

        void KeepSaved()
        {
            // A finished game has no Continue: its slot is cleared, said once (15 Nov: his night 3 game's slot vanished with no line saying why).
            if (sim.Outcome != G.Outcome.Running) { savesRun = false; SaveSlot.Clear(); UnityEngine.Debug.Log($"save: the game ended ({sim.Outcome}) at tick {sim.TickCount}, day {sim.State.Clock.Day}: the slot is cleared, no Continue"); return; }
            double since = saveClock.Elapsed.TotalSeconds;
            if (since < SaveEvery && !(saveDirty && since >= SaveAfterCommand)) return;
            saveClock.Restart();
            saveDirty = false;
            SaveSlot.Write(SaveSlot.Stamped(mapHash, sim.SaveText(), sim.State.Clock.Day));
        }

        public void Tick(List<WorldEvent> events)
        {
            if (Replay != null) ReplayBefore();
            long tb = Timing ? TimingClock.ElapsedTicks : 0;
            if (bot != null)
            {
                bot.Step();
                if (bot.Log.Count > botLogRead) lock (botLines) { for (int i = botLogRead; i < bot.Log.Count; i++) botLines.Add(bot.Log[i]); botLogRead = bot.Log.Count; }
            }
            long ts = Timing ? TimingClock.ElapsedTicks : 0;
            var span = sim.Tick();
            long tw = Timing ? TimingClock.ElapsedTicks : 0;
            Watch?.Invoke(span);
            if (Timing) { long te = TimingClock.ElapsedTicks; BotTicks += ts - tb; SimTicks += tw - ts; WatchTicks += te - tw; TimedTicks++; }
            if (Replay != null) ReplayAfter();
            Snapshots();
            if (savesRun)
            {
                // Dawn: the whole game state too, so Continue is instant (design, 11 Nov).
                int phase = (int)sim.State.Clock.Phase;
                if (phase == 0 && lastPhase > 0 && sim.Outcome == G.Outcome.Running) SaveWhole();
                lastPhase = phase;
                KeepSaved();
            }
            for (int i = 0; i < span.Length; i++)
            {
                var e = span[i];
                events.Add(new WorldEvent { Type = e.Type, Id = e.Id, Kind = e.Kind, Other = e.Other, Amount = e.Amount, X = e.Pos.x, Y = e.Pos.y });
            }
        }

        public void Fill(RenderSnapshot s) => filler.Fill(s);
    }
}
