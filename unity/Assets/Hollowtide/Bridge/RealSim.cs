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

        // Where each item stood one tick ago, so the world draws it between there and here and never
        // guesses ahead: a guess slides a blocked item forward, then the next tick snaps it back.
        // Belt items keep their slot from tile to tile. A fork or merge shifts its list when the lead leaves.
        const float SameItemGap = 0.5f;   // further than this in one tick is another item, or a jump
        float[] beltLastX = new float[0], beltLastY = new float[0];
        int[] beltLastFill = new int[0];
        int fillCount;

        sealed class CrossLast
        {
            public readonly float[] X, Y;
            public readonly int[] Item;
            public int Count;
            public CrossLast(int size) { X = new float[size]; Y = new float[size]; Item = new int[size]; }
        }
        readonly Dictionary<int, CrossLast> crossLast = new Dictionary<int, CrossLast>();

        static float MostInOneTick(float speed) => Math.Max(SameItemGap, speed * SimTime.Dt * 2f);

        // Row ic's position one tick ago. With nothing remembered the item has just come off another
        // belt, fork or building: it starts one step behind, in its own direction, so it does not pause there.
        static void SetPrev(RenderSnapshot s, int ic, bool known, float lastX, float lastY, float speed)
        {
            float x = s.ItemX[ic], y = s.ItemY[ic], dx = x - lastX, dy = y - lastY, most = MostInOneTick(speed);
            if (known && dx * dx + dy * dy <= most * most) { s.ItemPrevX[ic] = lastX; s.ItemPrevY[ic] = lastY; return; }
            float step = speed * SimTime.Dt;
            s.ItemPrevX[ic] = x - s.ItemDirX[ic] * step; s.ItemPrevY[ic] = y - s.ItemDirY[ic] * step;
        }

        // Every item crossing one fork or merge. Items leave at the front and join at the back, so the
        // old row of today's lead is the nearest old item of its kind; the rest follow from there.
        void AddCrossings(RenderSnapshot s, ref int ic, int id, Hollowtide.Core.ForkItem[] list, int count, Vec2 centre, float speed)
        {
            if (!crossLast.TryGetValue(id, out var last))
            {
                if (count == 0) return;
                crossLast[id] = last = new CrossLast(list.Length);
            }
            int shift = last.Count;
            if (count > 0)
            {
                var lead = Hollowtide.Core.World.CrossPoint(list[0], centre);
                float best = MostInOneTick(speed);
                best *= best;
                for (int k = 0; k < last.Count; k++)
                {
                    float dx = last.X[k] - lead.x, dy = last.Y[k] - lead.y, d = dx * dx + dy * dy;
                    if (last.Item[k] == list[0].Item && d <= best) { best = d; shift = k; }
                }
            }
            int kept = 0;
            for (int k = 0; k < count && ic < s.ItemX.Length; k++)
            {
                var pos = Hollowtide.Core.World.CrossPoint(list[k], centre);
                bool known = k + shift < last.Count;
                float lastX = known ? last.X[k + shift] : 0f, lastY = known ? last.Y[k + shift] : 0f;
                float moving = AddCrossing(s, ref ic, list[k], pos, centre, speed);
                SetPrev(s, ic - 1, known, lastX, lastY, moving);
                last.X[k] = pos.x; last.Y[k] = pos.y; last.Item[k] = list[k].Item;
                kept++;
            }
            last.Count = kept;
        }

        // One item crossing a tile: in by its side to the centre, then out; waiting at the end, it stays put.
        // Answers its speed.
        static float AddCrossing(RenderSnapshot s, ref int ic, in Hollowtide.Core.ForkItem f, Vec2 pos, Vec2 centre, float speed)
        {
            bool first = f.Dist < f.Leg1;
            bool done = f.Dist >= f.Leg1 + f.Leg2 - 0.001f;
            float dx = first ? centre.x - f.From.x : f.To.x - centre.x, dy = first ? centre.y - f.From.y : f.To.y - centre.y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            s.ItemX[ic] = pos.x; s.ItemY[ic] = pos.y; s.ItemDirX[ic] = len > 0 ? dx / len : 1; s.ItemDirY[ic] = len > 0 ? dy / len : 0;
            s.ItemKind[ic] = f.Item; s.ItemBridge[ic] = false;
            ic++;
            return done ? 0f : speed;
        }

        readonly List<G.TowerAmmoLine> ammoLines = new List<G.TowerAmmoLine>();
        RunLog log;
        string runMap;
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

        public string EventName(int type) => ((G.EventType)type).ToString();
        int wallSig = int.MinValue, wallVersion;
        public MapView Map { get; } = new MapView();
        public G.Sim Sim => sim;

        int beltSig = int.MinValue, beltVersion, buildingSig = int.MinValue, buildingVersion;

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

        int roadVersion = -1;
        IReadOnlyList<IReadOnlyList<UnityEngine.Vector2>> roads;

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
            savesRun = SaveSlot.Enabled && !UiGameBridge.TutorialRun && !UiGameBridge.TestMapRun && map != GameMaps.Sandbox && Replay == null;
            runSeed = ready != null ? SaveResume.Seed : seed;
            lastPhase = -1;
            // A new run: the old run's state file must never be paired with this run's log.
            if (savesRun && !resumed) SaveSlot.ClearState();
            saveClock.Restart();
            saveDirty = false;
            // The command log for replays (Mac app only): a new file for this run, the old one closed.
            runMap = map;
            current?.log?.Dispose();
            log = RunLog.Start(map, seed, MaxRing, web ? "web" : "desktop", UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer, UiGameBridge.TutorialRun, UnityEngine.Mathf.Max(0, sim.State.Tutorial.Game));   // the guided game this run plays (the sim resolved its id)
            current = this;
            var st = sim.State;
            var grid = st.Grid;
            Map.GridOriginX = grid.Origin.x; Map.GridOriginY = grid.Origin.y; Map.GridCell = grid.CellSize;
            Map.GridWidth = grid.Width; Map.GridHeight = grid.Height;
            Map.GridTerrain = grid.Terrain.ToArray();
            Map.GridLevel = (byte[])grid.level.Clone();
            Map.GridRamp = (bool[])grid.ramp.Clone();
            Map.GridRampRise = (float[])grid.RampRise.Clone(); Map.GridRampUpX = (float[])grid.RampUpX.Clone(); Map.GridRampUpY = (float[])grid.RampUpY.Clone();
            Map.GridRampRun = Hollowtide.Core.Grid.RampRunMetres;
            if (UseBot) bot = new G.Bot(sim);
            else if (BotName != null) bot = new G.Bot(sim, personality: G.Personality.Named(BotName).Scaled(), jitterSeed: BotSeed);   // as sim's tournament plays it (sim e117f53)
            outpostSees = sim.Content.OutpostSeesRiftWithin;

            for (int i = 0; i < st.ItemCount; i++) items.Add(st.ItemName(i));
            for (int i = 0; i < 256; i++) { var n = st.BuildingKindName(i); if (n == null) break; buildings.Add(n); }
            for (int i = 0; i < 256; i++) { var n = st.EnemyKindName(i); if (n == null) break; enemies.Add(n); }
            flying.Clear();
            for (int i = 0; i < enemies.Count; i++) flying.Add(sim.Content.Tables.Enemies[i].Flies);
            for (int i = 0; i < 256; i++) { var n = st.UnitKindName(i); if (n == null) break; units.Add(n); }
            for (int i = 0; i < 64; i++) { var n = st.WallKindName(i); if (n == null) break; walls.Add(n); }
            for (int i = 0; i < 256; i++) { string n; try { n = st.ProjectileName(i); } catch { n = null; } if (n == null) break; projectiles.Add(n); }

            Map.Name = mapData.Name; Map.Width = mapData.Width; Map.Height = mapData.Height;
            var nodes = st.Nodes;
            for (int slot = 0; slot < nodes.High; slot++)
            {
                if (!nodes.IsAlive(slot)) continue;
                ref readonly var n = ref nodes.Get(slot);
                if (n.Kind < 0) continue;
                Map.Nodes.Add(new NodeView { SimId = n.Id, Id = "node" + n.Id, Kind = st.NodeKindName(n.Kind), X = n.Pos.x, Y = n.Pos.y, Radius = n.Radius, Purity = n.Purity, Amount = (int)n.Remaining });
            }
            // The fords are read from the map file itself: the sim does not keep them (only the look needs them).
            var rawMap = Newtonsoft.Json.Linq.JObject.Parse(mapText);
            var rawWater = rawMap["water"] as Newtonsoft.Json.Linq.JArray;
            float fordScale = (string)rawMap["lengthsIn"] == "tiles" ? (float?)rawMap["tileMetres"] ?? 1f : 1f;   // tiles to metres, as the polygons
            foreach (var w in mapData.Water)
            {
                var wv = new WaterView { Id = w.Name, Freezes = w.Freezes };
                foreach (var p in w.Polygon) wv.Polygon.Add((p.x, p.y));
                if (rawWater != null)
                    foreach (var rw in rawWater)
                        if ((string)rw["id"] == w.Name && rw["fords"] is Newtonsoft.Json.Linq.JArray fords)
                            foreach (var f in fords) if (f is Newtonsoft.Json.Linq.JArray xy && xy.Count == 2) wv.Fords.Add(((float)xy[0] * fordScale, (float)xy[1] * fordScale));
                Map.Water.Add(wv);
            }
            foreach (var m in mapData.Mountains)
            {
                var poly = new List<(float, float)>();
                foreach (var p in m.Polygon) poly.Add((p.x, p.y));
                Map.Mountains.Add(poly);
            }
            foreach (var f in mapData.Forest)
            {
                var poly = new List<(float, float)>();
                foreach (var p in f.Polygon) poly.Add((p.x, p.y));
                Map.Forest.Add(poly);
            }
            foreach (var pl in mapData.Plateaus)
            {
                var poly = new List<(float, float)>();
                foreach (var p in pl.Polygon) poly.Add((p.x, p.y));
                var ramps = new List<(float, float, float, float)>();
                foreach (var (a, b) in pl.Ramps) ramps.Add((a.x, a.y, b.x, b.y));
                Map.Plateaus.Add((poly, ramps));
            }
            foreach (var r in st.Rifts) Map.Rifts.Add((r.Name, r.Pos.x, r.Pos.y));
            foreach (var r in st.Ruins) Map.Ruins.Add((r.Name, r.Pos.x, r.Pos.y));
            ReadDetail(rawMap, fordScale);
        }

        // Map detail for the look only (content a98ba55): ground zones, tracks, props, dead looks. Missing keys leave
        // the lists empty and the world draws the old flat ground.
        void ReadDetail(Newtonsoft.Json.Linq.JObject raw, float scale)
        {
            Map.GroundZones.Clear(); Map.Tracks.Clear(); Map.PropKinds.Clear(); Map.Props.Clear(); Map.DeadNodes.Clear();
            List<(float, float)> Points(Newtonsoft.Json.Linq.JToken t)
            {
                var l = new List<(float, float)>();
                if (t is Newtonsoft.Json.Linq.JArray a) foreach (var p in a) if (p is Newtonsoft.Json.Linq.JArray xy && xy.Count >= 2) l.Add(((float)xy[0] * scale, (float)xy[1] * scale));
                return l;
            }
            if (raw["groundZones"] is Newtonsoft.Json.Linq.JArray zones)
                foreach (var z in zones) { var poly = Points(z["polygon"]); if (poly.Count >= 3) Map.GroundZones.Add(((string)z["zone"] ?? "", poly)); }
            if (raw["tracks"] is Newtonsoft.Json.Linq.JArray tracks)
                foreach (var tr in tracks) { var pts = Points(tr["points"]); if (pts.Count >= 2) Map.Tracks.Add((pts, ((float?)tr["width"] ?? 2f) * scale)); }
            if (raw["props"] is Newtonsoft.Json.Linq.JObject props)
            {
                if (props["kinds"] is Newtonsoft.Json.Linq.JArray kinds) foreach (var k in kinds) Map.PropKinds.Add((string)k);
                if (props["items"] is Newtonsoft.Json.Linq.JArray items)
                    foreach (var it in items)
                        if (it is Newtonsoft.Json.Linq.JArray a && a.Count >= 5)
                            Map.Props.Add(((int)a[0], (float)a[1] * scale, (float)a[2] * scale, (float)a[3], (float)a[4]));
            }
            if (raw["nodes"] is Newtonsoft.Json.Linq.JArray nodes)
                foreach (var n in nodes)
                    if ((string)n["look"] == "dead" && n["pos"] is Newtonsoft.Json.Linq.JArray p && p.Count >= 2)
                        Map.DeadNodes.Add(((float)p[0] * scale, (float)p[1] * scale));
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
                case U.PlaceBuilding b: return new G.PlaceBuilding(b.kind, V(b.pos), b.rotation);
                case U.PlaceBelt b: { var pts = new List<Vec2>(); foreach (var p in b.points) pts.Add(V(p)); return new G.PlaceBelt(pts) { Kind = b.kind }; }
                // A drawn wall, straight or with corners, is one polyline: one plan, all legs or none.
                case U.PlaceWall w when w.points != null && w.points.Count >= 2:
                {
                    var pts = new List<Vec2>(w.points.Count);
                    foreach (var p in w.points) pts.Add(V(p));
                    return new G.PlaceWall(pts, w.kind);
                }
                case U.PlaceWall w: return new G.PlaceWall(V(w.from), V(w.to), w.kind);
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
                case U.SetTargetRule r: return new G.SetTargetRule(r.id, Rule(r.rule));
                case U.SetUnloaderItem u: return new G.SetUnloaderItem(u.id, u.item == null ? -1 : UnloaderItemIndex(u.item));
                case U.RepairWall w: return new G.RepairWall(w.id);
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
            var r = sim.Apply(c);
            log?.Command(tickNow, c);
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
            return new U.UiResult { ok = r.Ok, reason = r.Reason, refund = refund, plan = plan, cost = cost, tiles = TilesOf(r), inReach = InReachOf(command, r), inReachNeeded = NeededOf(command, r), links = LinksOf(r), points = PointsOf(r), reversed = r.Reversed, endsBesideBelt = r.EndsBesideBelt, cutAtCircle = r.CutAtCircle, bridges = BridgesOf(r), bridgeCost = BridgeCostOf(r), crossAt = CrossAtOf(r), missing = MissingOf(r), rotation = RotationOf(r), turned = r.Turned, replaced = r.Replaced, upgraded = r.Upgraded, pays = PaysOf(r), perId = PerIdOf(r), warning = r.Warning, refusedAt = r.RefusedAt.HasValue ? new UnityEngine.Vector2(r.RefusedAt.Value.x, r.RefusedAt.Value.y) : (UnityEngine.Vector2?)null, lockedItem = r.LockedItem, spliced = r.Spliced };
        }
        float outpostSees = 14f;
        // A merge dropped on a belt: the rotation it takes; null off a belt.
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
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("save: state not written: " + e.Message); }
        }

        // The app is closing and the sim thread has stopped: one last whole save.
        public void SaveOnQuit()
        {
            if (savesRun && sim != null && sim.Outcome == G.Outcome.Running) SaveWhole();
        }

        int lastPhase = -1;
        ulong runSeed;

        void KeepSaved()
        {
            if (sim.Outcome != G.Outcome.Running) { savesRun = false; SaveSlot.Clear(); return; }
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

        public void Fill(RenderSnapshot s)
        {
            FillClock(s);
            s.Embers = sim.Embers;
            if (s.ResearchedCount != sim.Researched.Count) { s.Researched.Clear(); foreach (var r in sim.Researched) s.Researched.Add(r); s.ResearchedCount = s.Researched.Count; }
            FillRifts(s);
            FillHero(s);
            FillMovers(s);
            FillProjectiles(s);
            FillBelts(s);
            FillPieces(s);
            FillWalls(s);
            FillBuildings(s);
            FillSites(s);
            FillFog(s);
        }

        void FillClock(RenderSnapshot s)
        {
            var st = sim.State;
            var clock = st.Clock;
            s.Tick = clock.Tick; s.Day = clock.Day; s.Phase = (byte)clock.Phase; s.SecondsLeftInPhase = clock.SecondsLeftInPhase;
            s.RiftChosen = clock.ActiveRift;   // the rift that sends tonight from dusk, -1 by day or when every rift sends (sim 0fee40f)
            s.NightHeld = clock.NightHeld;     // dawn waits on a living necromancer (sim b789bea)
            s.Season = (byte)clock.SeasonIndex; s.SeasonName = st.SeasonName(clock.SeasonIndex); s.SeasonCount = sim.Content.Calendar.Seasons.Count; s.NightsInRun = sim.Map.Endless != null ? 0 : clock.TotalNights; s.Speed = clock.Speed; s.EndlessPile = sim.World.EndlessPile; s.LakesFrozen = st.LakesFrozen; s.Outcome = (byte)st.Outcome;

            var pile = st.PileByItem;
            for (int i = 0; i < s.Pile.Length; i++) s.Pile[i] = i < pile.Length ? pile[i] : 0;

            var h = st.Hearthfire;
            s.HearthUnitCap = h.UnitCap; s.HearthWoodToNext = h.WoodToNext; s.HearthReveal = h.RevealRadius;
            s.HearthId = h.Id; s.HearthX = h.Pos.x; s.HearthY = h.Pos.y; s.HearthLevel = h.Level; s.HearthLit = h.Lit;
            s.HearthHp = h.Hp; s.HearthMaxHp = h.MaxHp > 0 ? h.MaxHp : 1f;
            s.HearthLight = (byte)st.LightOfId(h.Id, out var hearthWhy); s.HearthLightReason = (byte)hearthWhy;
            s.SpawnBatchSeconds = st.SpawnBatchSeconds;
            var tut = st.Tutorial;
            s.TutActive = tut.Active; s.TutDone = tut.Done; s.TutStalled = tut.Stalled; s.TutFinished = tut.Finished; s.TutWantsRealGame = tut.WantsRealGame; s.TutHasSpot = tut.HasSpot; s.TutIsLine = tut.IsLine;
            s.TutStep = tut.Step; s.TutSteps = tut.Steps; s.TutText = tut.Text; s.TutSay = tut.Say; s.TutHelperText = tut.HelperText; s.TutTouchText = tut.TouchText; s.TutTouchHelperText = tut.TouchHelperText; s.TutBarKind = tut.BarKind; s.TutBar = tut.Bar;
            s.TutSpotX = tut.Spot.x; s.TutSpotY = tut.Spot.y; s.TutFromX = tut.From.x; s.TutFromY = tut.From.y; s.TutToX = tut.To.x; s.TutToY = tut.To.y;
            // The guided start (sim 425fc3f): what the step allows, the thing it points at, which game of how many, what comes next,
            // its button; tiles: the size of the building the step wants placed (the first building in its allow list).
            s.TutAllow = tut.Allow; s.TutLookAt = tut.LookAt; s.TutGame = tut.Game; s.TutGames = tut.Games; s.TutNextGame = tut.NextGame;
            s.TutNextMap = tut.NextMap; s.TutGameId = tut.GameId; s.TutNextGameId = tut.NextGameId; s.TutButton = tut.Button ?? "";
            s.TutBeltLine.Clear(); if (tut.BeltLine != null) foreach (var p in tut.BeltLine) s.TutBeltLine.Add(new UnityEngine.Vector2(p.x, p.y));   // the exact line a guided belt step lays (sim eca6d6c)
            s.TutMission = tut.Mission; s.TutMissionText = tut.MissionText; s.TutMissionCount = tut.MissionCount; s.TutMissionTotal = tut.MissionTotal; s.TutMissionDone = tut.MissionDone;   // the quest log (sim d4ac6a2)
            s.TutTiles = 0;
            if (tut.HasSpot && tut.Allow != null)
            {
                var tables = sim.Content.Tables;
                foreach (var a in tut.Allow) { if (a == null || !a.StartsWith("place:")) continue; int k = tables.FindBuilding(a.Substring(6)); if (k >= 0) { s.TutTiles = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(tables.Buildings[k].Size / G.GameContent.TileSize)); break; } }
            }
            s.BillCount = Math.Min(h.Bill.Count, RenderSnapshot.MaxBill);
            for (int i = 0; i < s.BillCount; i++) { var line = h.Bill[i]; s.BillItem[i] = line.Item; s.BillAsked[i] = line.Count; s.BillDelivered[i] = line.Delivered; s.BillFromPlanks[i] = line.FromPlanks; }
        }

        void FillRifts(RenderSnapshot s)
        {
            var st = sim.State;
            // Rifts: open, seen, and tonight's wave (filled by the sim only while seen).
            if (st.EnemyRoadVersion != roadVersion)
            {
                roadVersion = st.EnemyRoadVersion;
                // Every road, known rift or not: it lies under the fog, which hides the part not seen yet.
                var all = new List<IReadOnlyList<UnityEngine.Vector2>>();
                foreach (var road in st.EnemyRoad)
                {
                    if (road.Points.Count < 2) continue;
                    var tiles = new List<UnityEngine.Vector2>(road.Points.Count);
                    foreach (var p in road.Points) tiles.Add(new UnityEngine.Vector2(p.x, p.y));
                    all.Add(tiles);
                }
                roads = all;
            }
            s.Roads = roads;
            s.NightCount = st.NextNightNumber == 0 ? 0 : Math.Min(st.NextNight.Count, RenderSnapshot.MaxNightGroups);
            for (int i = 0; i < s.NightCount; i++)
            {
                var g = st.NextNight[i];
                s.NightKind[i] = g.Kind; s.NightTotal[i] = g.Count; s.NightGroups[i] = g.Groups; s.NightSecondsApart[i] = g.SecondsApart;
            }
            var rifts = st.Rifts;
            int rc = Math.Min(rifts.Count, s.RiftOpen.Length);
            for (int r = 0; r < rc; r++)
            {
                var rf = rifts[r];
                s.RiftOpen[r] = rf.Open; s.RiftVisible[r] = rf.Visible;
                s.RiftWave[r].Clear();
                foreach (var w in rf.NextWave) s.RiftWave[r].Add((w.Enemy, w.Count));
            }
            s.RiftCount = rc;
            s.OutpostSees = outpostSees;
        }

        void FillHero(RenderSnapshot s)
        {
            var st = sim.State;
            var hero = st.Hero;
            s.HeroHasMoveTo = hero.HasMoveTarget; s.HeroMoveToX = hero.MoveTarget.x; s.HeroMoveToY = hero.MoveTarget.y;
            s.HeroId = hero.Id;   // a unit id: unit orders take it (sim 63c6783)
            s.HeroTarget = st.Units.TryResolve(hero.Id, out int heroSlot) ? st.Units.Focus[heroSlot] : 0;   // the enemy he was told to attack, for its mark (11 Nov)
            s.HeroTaskNode = hero.TaskNode;   // the node he is sent to gather, from the order on (sim a08df40); 0 when not gathering
            s.HeroIdle = (byte)hero.Idle;   // why he stopped the gathering he was sent to (sim bd47290), 0 while he works
            bool heroIn = st.Units.TryResolve(hero.Id, out heroSlot);
            s.HeroAimId = heroIn ? st.Units.AimId[heroSlot] : 0;
            s.HeroMoveX = heroIn ? st.Units.MoveX[heroSlot] : 0f; s.HeroMoveY = heroIn ? st.Units.MoveY[heroSlot] : 0f;
            s.HeroX = hero.Pos.x; s.HeroY = hero.Pos.y; s.HeroFacing = hero.Facing; s.HeroHp01 = hero.MaxHp > 0 ? hero.Hp / hero.MaxHp : 0; s.HeroRecallIn = hero.RecallIn; s.HeroHealing = hero.Healing; s.HeroFocus = sim.FocusOf(hero.Id);
            s.HeroWeapon = (byte)hero.Weapon; s.HeroStackItem = hero.StackItem; s.HeroStackCount = hero.StackCount; s.HeroStackMax = hero.StackMax;
            s.HeroStackItemA = hero.StackItems[0]; s.HeroStackCountA = hero.StackCounts[0];
            s.HeroStackItemB = hero.StackItems[1]; s.HeroStackCountB = hero.StackCounts[1];
            var rates = st.SpawnRates;
            float total = 0f;
            for (int i = 0; i < s.SpawnRates.Length; i++) { float r = i < rates.Length ? rates[i] : 0f; s.SpawnRates[i] = r; total += r; }
            s.EndlessPerMinute = total;
            s.BuildRadius = st.BuildRadius; s.OutpostReveal = sim.Content.OutpostReveal;
            s.WaveMultiplier = st.WaveMultiplier; s.HeroShooting = hero.Shooting; s.HeroState = (byte)hero.State; s.AuraRadius = hero.AuraRadius; s.HeroRespawnIn = hero.RespawnIn;
        }

        void FillMovers(RenderSnapshot s)
        {
            // The bodies on the ground (sim 23c2ac9).
            var bodies = sim.World.Corpses;
            int nb = Math.Min(bodies.Count, RenderSnapshot.MaxCorpses);
            for (int i = 0; i < nb; i++) { var b = bodies[i]; s.CorpseKind[i] = b.Kind; s.CorpseX[i] = b.Pos.x; s.CorpseY[i] = b.Pos.y; s.CorpseLeft[i] = b.SecondsLeft; }
            s.CorpseCount = nb;
            var st = sim.State;
            // Enemies by slot
            var en = st.Enemies;
            var me = s.Enemies;
            int high = Math.Min(en.High, me.Capacity);
            me.High = high;
            var ek = en.Kind; var ex = en.X; var ey = en.Y; var ehp = en.Hp; var emax = en.MaxHp; var ef = en.Facing; var es = en.State; var eb = en.EffectBits;
            var ehx = en.HeadX; var ehy = en.HeadY;
            var et = en.TargetId; var ec = en.CarryItem; var ew = en.InWater; var esg = en.ShieldGone; var ehr = en.HomeRadius; var egt = en.Gathering;
            for (int i = 0; i < high; i++)
            {
                bool alive = en.IsAlive(i);
                me.Alive[i] = alive;
                if (!alive) continue;
                me.Generation[i] = Ids.Generation(en.IdOf(i)); me.Kind[i] = ek[i]; me.X[i] = ex[i]; me.Y[i] = ey[i]; me.Facing[i] = ef[i];
                me.Hp01[i] = emax[i] > 0 ? ehp[i] / emax[i] : 0; me.MaxHp[i] = emax[i]; me.State[i] = es[i] == (byte)Hollowtide.Core.EnemyState.Idle ? (byte)0 : es[i]; me.Standing[i] = es[i] == (byte)Hollowtide.Core.EnemyState.Idle; me.Effects[i] = eb[i];
                me.Target[i] = et[i]; me.Carry[i] = ec[i]; me.InWater[i] = ew[i]; me.ShieldGone[i] = esg[i]; me.HomeRadius[i] = ehr[i]; me.Gathering[i] = egt[i]; me.Healing[i] = false; me.Focus[i] = null; me.HeadX[i] = ehx[i]; me.HeadY[i] = ehy[i];
            }
            // The one holding the night (content "holdsNight", the necromancer), nearest the hearth when there are several.
            s.HolderSlot = -1;
            float holderD = float.MaxValue;
            var kinds = sim.Content.Tables.Enemies;
            for (int i = 0; i < high; i++)
            {
                if (!me.Alive[i] || ehp[i] <= 0 || ek[i] < 0 || ek[i] >= kinds.Count || !kinds[ek[i]].HoldsPhase) continue;
                float dx = ex[i] - s.HearthX, dy = ey[i] - s.HearthY, d = dx * dx + dy * dy;
                if (d < holderD) { holderD = d; s.HolderSlot = i; }
            }
            // His next summons (sim f7ec370): seconds to go and the boss kind, -1 and 0 once his list is done.
            s.HolderSummonIn = -1f; s.HolderSummonKind = -1;
            if (s.HolderSlot >= 0)
            {
                s.HolderSummonIn = en.SummonIn[s.HolderSlot];
                s.HolderSummonKind = s.HolderSummonIn >= 0f ? en.NextSummonKind[s.HolderSlot] : -1;
            }

            // Units by slot, the hero (a special unit) left out: he has his own look
            var un = st.Units;
            var mu = s.Units;
            high = Math.Min(un.High, mu.Capacity);
            mu.High = high;
            var special = un.Special;
            var heal = un.Healing;
            var uidle = un.Idle;
            var uaim = un.AimId; var umx = un.MoveX; var umy = un.MoveY;
            var uburn = un.BurnLeft; var utarget = un.TargetId;   // the sweep of 12 Nov: these were dropped as 0 (a burning unit read as not burning)
            bool leading = false;
            for (int i = 0; i < high; i++)
            {
                bool alive = un.IsAlive(i) && !special[i];
                mu.Alive[i] = alive;
                if (!alive) continue;
                mu.Generation[i] = Ids.Generation(un.IdOf(i)); mu.Kind[i] = un.Kind[i]; mu.X[i] = un.X[i]; mu.Y[i] = un.Y[i]; mu.Facing[i] = un.Facing[i];
                mu.Hp01[i] = un.MaxHp[i] > 0 ? un.Hp[i] / un.MaxHp[i] : 0; mu.State[i] = un.State[i]; mu.Effects[i] = uburn[i] > 0f ? (byte)Hollowtide.Core.Effects.Burning : (byte)0;
                mu.MaxHp[i] = un.MaxHp[i]; mu.Rule[i] = un.Rule[i];
                mu.Target[i] = utarget[i]; mu.Carry[i] = -1; mu.InWater[i] = false; mu.ShieldGone[i] = false; mu.HomeRadius[i] = 0f; mu.Gathering[i] = false; mu.Healing[i] = heal[i]; mu.Focus[i] = sim.FocusOf(un.IdOf(i)); mu.Home[i] = un.MadeBy[i]; mu.Idle[i] = (byte)uidle[i]; mu.AimId[i] = uaim[i]; mu.MoveX[i] = umx[i]; mu.MoveY[i] = umy[i];
                if (un.Following[i]) leading = true;
            }
            s.HeroLeading = leading;
        }

        void FillProjectiles(RenderSnapshot s)
        {
            var st = sim.State;
            // Projectiles
            var pr = st.Projectiles;
            var psx = pr.StartX; var psy = pr.StartY; var ptx = pr.TargetX; var pty = pr.TargetY; var psrc = pr.SourceId;
            int pc = 0;
            for (int i = 0; i < pr.High && pc < s.ProjX.Length; i++)
            {
                if (!pr.IsAlive(i)) continue;
                float vx = pr.VX[i], vy = pr.VY[i], len = (float)Math.Sqrt(vx * vx + vy * vy);
                s.ProjX[pc] = pr.X[i]; s.ProjY[pc] = pr.Y[i]; s.ProjDirX[pc] = len > 0 ? vx / len : 1; s.ProjDirY[pc] = len > 0 ? vy / len : 0; s.ProjKind[pc] = pr.Kind[i];
                s.ProjSpeed[pc] = len; s.ProjSource[pc] = psrc[i];
                s.ProjStartX[pc] = psx[i]; s.ProjStartY[pc] = psy[i]; s.ProjTargetX[pc] = ptx[i]; s.ProjTargetY[pc] = pty[i];
                pc++;
            }
            s.ProjectileCount = pc;
        }

        void FillBelts(RenderSnapshot s)
        {
            var st = sim.State;
            // Belt pieces and the items on them
            var belts = st.Belts;
            int sig = belts.Count * 7919;
            for (int i = 0; i < belts.High; i++) if (belts.IsAlive(i)) { ref readonly var bp = ref belts.Get(i); sig = sig * 31 + bp.Id * 5 + (int)bp.NextType + bp.In * 64 + bp.Out * 256 + (bp.Bridge ? 4096 : 0) + (bp.Water ? 8192 : 0); }
            if (sig != beltSig) { beltSig = sig; beltVersion++; }
            if (s.BeltVersion != beltVersion)
            {
                int b = 0;
                for (int i = 0; i < belts.High && b < s.BeltFromX.Length; i++)
                {
                    if (!belts.IsAlive(i)) continue;
                    ref readonly var p = ref belts.Get(i);
                    // From its cell, never a stored point: a tile cannot be drawn off the grid.
                    var centre = st.Grid.CellCentre(p.Cell);
                    s.BeltPosX[b] = centre.x; s.BeltPosY[b] = centre.y; s.BeltIn[b] = p.In; s.BeltOut[b] = p.Out;
                    s.BeltFromX[b] = p.From.x; s.BeltFromY[b] = p.From.y; s.BeltToX[b] = p.To.x; s.BeltToY[b] = p.To.y;
                    s.BeltId[b] = p.Id; s.BeltBridge[b] = p.Bridge; s.BeltWater[b] = p.Water;
                    s.BeltDeadEnd[b] = p.NextType == Hollowtide.Core.BeltNext.None;
                    s.BeltFed[b] = sim.World.BeltFedAt(centre);   // something feeds its in side (sim a08df40); false: the belt starts here, its cap
                    b++;
                }
                s.BeltCount = b; s.BeltVersion = beltVersion;
            }
            // Which pieces stand still this tick (backed up or on fire), every tick: the stripes stop with them.
            {
                int b = 0;
                bool anySite = st.Sites.Length > 0;
                for (int i = 0; i < belts.High && b < s.BeltStopped.Length; i++)
                {
                    if (!belts.IsAlive(i)) continue;
                    ref readonly var p = ref belts.Get(i);
                    s.BeltGrey[b] = anySite && (p.Rising || st.TakeDownProgress(p.Id) > 0f);
                    s.BeltStopped[b++] = p.Stopped || p.BurnLeft > 0f;
                }
            }
            // Everything on fire, for the flames.
            {
                var burning = st.Burning;
                int n = 0;
                for (int i = 0; i < burning.Count && n < s.BurnId.Length; i++)
                {
                    var f = burning[i];
                    s.BurnId[n] = f.Id; s.BurnThing[n] = (byte)f.Thing;
                    s.BurnX[n] = f.Pos.x; s.BurnY[n] = f.Pos.y; s.BurnHalf[n] = f.HalfWidth; s.BurnLeft[n] = f.SecondsLeft;
                    n++;
                }
                s.BurnCount = n;
            }
            var bi = st.BeltItems;
            int ic = 0;
            var piece = bi.Piece; var item = bi.Item;
            fillCount++;
            if (beltLastFill.Length < bi.High)
            {
                int size = Math.Max(bi.High, beltLastFill.Length * 2);
                Array.Resize(ref beltLastX, size); Array.Resize(ref beltLastY, size); Array.Resize(ref beltLastFill, size);
            }
            for (int i = 0; i < bi.High && ic < s.ItemX.Length; i++)
            {
                if (!bi.IsAlive(i)) continue;
                var pos = st.BeltItemPosition(i);
                ref readonly var p = ref belts.Get(piece[i]);
                float dx = p.To.x - p.From.x, dy = p.To.y - p.From.y;
                if (p.In != (p.Out + 2) % 4)
                {
                    // On a turn the sim moves it along a curve from From past Pos to To: how far it has
                    // come out towards To is the square of how far along the curve it is.
                    float ox = p.To.x - p.Pos.x, oy = p.To.y - p.Pos.y;
                    float t = (float)Math.Sqrt(Math.Max(0f, Math.Min(1f, ((pos.x - p.Pos.x) * ox + (pos.y - p.Pos.y) * oy) / (ox * ox + oy * oy))));
                    dx = (1f - t) * (p.Pos.x - p.From.x) + t * ox; dy = (1f - t) * (p.Pos.y - p.From.y) + t * oy;
                }
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                s.ItemX[ic] = pos.x; s.ItemY[ic] = pos.y; s.ItemDirX[ic] = len > 0 ? dx / len : 1; s.ItemDirY[ic] = len > 0 ? dy / len : 0; s.ItemKind[ic] = item[i]; s.ItemBridge[ic] = p.Bridge;
                SetPrev(s, ic, beltLastFill[i] == fillCount - 1, beltLastX[i], beltLastY[i], p.Stopped || p.BurnLeft > 0f ? 0f : p.Speed * st.BeltSpeedScale);
                beltLastX[i] = pos.x; beltLastY[i] = pos.y; beltLastFill[i] = fillCount;
                ic++;
            }
            // Items sliding through forks and merges, drawn like the ones on belts. A tile can hold several.
            float crossSpeed = st.BeltSpeed * st.BeltSpeedScale;
            var forks = st.Splitters;
            for (int i = 0; i < forks.High; i++)
            {
                if (!forks.IsAlive(i)) continue;
                ref readonly var f = ref forks.Get(i);
                AddCrossings(s, ref ic, f.Id, f.Crossing, f.CrossCount, f.Pos, crossSpeed);
            }
            var hosts = st.Buildings;
            for (int i = 0; i < hosts.High; i++)
            {
                if (!hosts.IsAlive(i)) continue;
                ref readonly var m = ref hosts.Get(i);
                if (m.Crossing != null) AddCrossings(s, ref ic, m.Id, m.Crossing, m.CrossCount, m.Pos, crossSpeed);
            }
            s.BeltItemCount = ic;

            // Belt gaps
            var gaps = st.BeltGaps;
            int gc = Math.Min(gaps.Count, s.GapFromX.Length);
            for (int i = 0; i < gc; i++) { var g = gaps[i]; s.GapFromX[i] = g.From.x; s.GapFromY[i] = g.From.y; s.GapToX[i] = g.To.x; s.GapToY[i] = g.To.y; }
            s.GapCount = gc;
        }

        int junctionKind = int.MinValue;
        int JunctionKind() => junctionKind != int.MinValue ? junctionKind : (junctionKind = sim.Content.Tables.FindBuilding(CommandLog.Junction));
        int overflowKind = int.MinValue;   // the overflow junction (sim e3f4fc3): sides shown like the junction's
        int OverflowKind() => overflowKind != int.MinValue ? overflowKind : (overflowKind = sim.Content.Tables.FindBuilding("belt_overflow"));

        void FillPieces(RenderSnapshot s)
        {
            var st = sim.State;
            var sp = st.Splitters;
            int sc = 0, ssig = sp.Count * 13;
            for (int i = 0; i < sp.High && sc < s.SplitterX.Length; i++)
            {
                if (!sp.IsAlive(i)) continue;
                ref readonly var x = ref sp.Get(i);
                ssig = ssig * 31 + x.Id;
                s.SplitterId[sc] = x.Id; s.SplitterX[sc] = x.Pos.x; s.SplitterY[sc] = x.Pos.y; s.SplitterRotation[sc] = x.Rotation; sc++;
            }
            s.SplitterCount = sc; s.SplitterVersion = ssig;
            var ns = st.Nodes;
            int nc = 0, nodeSig = 17;
            for (int slot = 0; slot < ns.High && nc < s.NodeLeft.Length; slot++)
            {
                if (!ns.IsAlive(slot)) continue;
                ref readonly var n = ref ns.Get(slot);
                if (n.Kind < 0) continue;
                s.NodeId[nc] = n.Id; s.NodeKind[nc] = st.NodeKindName(n.Kind); s.NodeX[nc] = n.Pos.x; s.NodeY[nc] = n.Pos.y;
                s.NodeRadius[nc] = n.Radius; s.NodePurity[nc] = n.Purity; s.NodeAmount[nc] = (int)n.Remaining;
                nodeSig = unchecked(nodeSig * 31 + n.Id);
                s.NodeLeft[nc++] = n.Initial > 0 ? Math.Max(0f, n.Remaining / n.Initial) : 1f;
            }
            s.NodeCount = nc;
            s.NodeSig = nodeSig != 0 ? nodeSig : 1;
            s.Stats.Clear(); foreach (var kv in st.Stats) s.Stats[kv.Key] = kv.Value;
            s.BeltSpeedScale = st.BeltSpeedScale;
        }

        void FillWalls(RenderSnapshot s)
        {
            var st = sim.State;
            // Walls
            var ws = st.Walls;
            int wc = 0, wsig = ws.Count * 7;
            for (int i = 0; i < ws.High && wc < s.WallFromX.Length; i++)
            {
                if (!ws.IsAlive(i)) continue;
                ref readonly var w = ref ws.Get(i);
                // The kind too: a piece upgraded in place keeps its id, and must still be drawn again.
                wsig = (wsig * 31 + w.Id) * 7 + w.Kind;
                s.WallFromX[wc] = w.From.x; s.WallFromY[wc] = w.From.y; s.WallToX[wc] = w.To.x; s.WallToY[wc] = w.To.y;
                s.WallKind[wc] = w.Kind; s.WallHp01[wc] = w.MaxHp > 0 ? w.Hp / w.MaxHp : 1;
                s.WallId[wc] = w.Id; s.WallMaxHp[wc] = w.MaxHp;
                wc++;
            }
            if (wsig != wallSig) { wallSig = wsig; wallVersion++; }
            s.WallCount = wc; s.WallVersion = wallVersion;
        }

        void FillBuildings(RenderSnapshot s)
        {
            var st = sim.State;
            // Buildings
            var bs = st.Buildings;
            int bc = 0, bsig = bs.Count * 104729;
            for (int i = 0; i < bs.High && bc < s.BuildingId.Length; i++)
            {
                if (!bs.IsAlive(i)) continue;
                ref readonly var b = ref bs.Get(i);
                bsig = bsig * 31 + b.Id + (b.Wrecked ? 7 : 0) + (int)(b.Pos.x * 8) * 17 + (int)(b.Pos.y * 8) * 131 + b.Rotation + b.Material * 977 + (b.Rising ? 3 : 0);   // a move changes it too, a frame finishing too; its progress never does
                s.BuildingRising[bc] = b.Rising;
                s.BuildingWrecked[bc] = b.Wrecked;
                s.BuildingStone[bc] = b.Material == 1;
                s.BuildingReload[bc] = b.Reload; s.BuildingTarget[bc] = b.TargetId; s.BuildingAmmoFraction[bc] = sim.State.AmmoFraction(b);
                // What a tower can shoot, an entry per kind of ammo, in feed order.
                s.BuildingShowsAmmo[bc] = st.BuildingKindOf(b).FeedByItem != null;
                st.TowerAmmo(b, ammoLines);
                int ammo = Math.Min(ammoLines.Count, RenderSnapshot.MaxAmmo);
                s.BuildingAmmoCount[bc] = (byte)ammo;
                for (int k = 0; k < ammo; k++)
                {
                    var line = ammoLines[k];
                    int at = bc * RenderSnapshot.MaxAmmo + k;
                    s.BuildingAmmoItem[at] = line.Item; s.BuildingAmmoShots[at] = line.Shots; s.BuildingAmmoMaxShots[at] = line.MaxShots;
                }
                s.BuildingStall[bc] = (byte)b.Stall;
                s.BuildingHoldFire[bc] = (byte)b.HoldFire;
                s.BuildingIdle[bc] = (byte)b.Idle;
                s.BuildingPaused[bc] = b.Paused;
                s.BuildingFocus[bc] = sim.FocusOf(b.Id);
                s.BuildingLight[bc] = (byte)b.Light; s.BuildingLightReason[bc] = (byte)b.LightReason;
                // A junction's sides, from its links: where a belt brings items in, where one takes them away.
                byte ins = 0, outs = 0;
                if (b.Kind == JunctionKind() || b.Kind == OverflowKind())
                    foreach (var l in sim.BuildingLinks(b.Id)) { if (l.Out) outs |= (byte)(1 << l.Side); else ins |= (byte)(1 << l.Side); }
                s.BuildingInSides[bc] = ins; s.BuildingOutSides[bc] = outs;
                s.BuildingLastOut[bc] = (byte)b.LastOutSide;
                s.BuildingUnloaderItem[bc] = b.UnloaderItem;
                s.BuildingLastShot[bc] = b.LastShotItem;
                s.BuildingWorkNode[bc] = st.WorkingNodeId(b);
                // Hoppers: one per item inside (the ammo first for a tower), up to four.
                int hn = 0, hb = bc * RenderSnapshot.MaxHoppers;
                if (b.Stock != null)
                {
                    if (b.Ammo >= 0 && b.Ammo < b.Stock.Length && b.Stock[b.Ammo] > 0) { s.HopperItem[hb] = b.Ammo; s.HopperCount[hb] = b.Stock[b.Ammo]; hn = 1; }
                    for (int k = 0; k < b.Stock.Length && hn < RenderSnapshot.MaxHoppers; k++)
                        if (k != b.Ammo && b.Stock[k] > 0) { s.HopperItem[hb + hn] = k; s.HopperCount[hb + hn] = b.Stock[k]; hn++; }
                }
                s.HopperN[bc] = hn;
                bool tower = st.IsTower(b);
                s.BuildingId[bc] = b.Id; s.BuildingKind[bc] = b.Kind; s.BuildingRotation[bc] = b.Rotation;
                s.BuildingX[bc] = b.Pos.x; s.BuildingY[bc] = b.Pos.y; s.BuildingHalf[bc] = b.Half; s.BuildingHp01[bc] = b.MaxHp > 0 ? b.Hp / b.MaxHp : 1;
                // Hopper size for every building that takes items in (towers, refiners, barracks), not only towers.
                s.BuildingHopper[bc] = tower ? b.StockTotal : 0; s.BuildingHopperMax[bc] = st.BuildingKindOf(b).HopperMax;
                s.BuildingMaxHp[bc] = b.MaxHp; s.BuildingRule[bc] = (byte)b.Rule; s.BuildingRallyX[bc] = b.Rally.x; s.BuildingRallyY[bc] = b.Rally.y;
                s.BuildingHopperItem[bc] = tower ? b.Ammo : -1; s.BuildingProgress[bc] = b.Progress; s.BuildingFed[bc] = tower ? b.FedPercent : -1;
                bc++;
            }
            if (bsig != buildingSig) { buildingSig = bsig; buildingVersion++; }
            s.BuildingCount = bc; s.BuildingVersion = buildingVersion;
        }

        // What is on the clock, every tick. In no version: progress moves all the time and nothing is remade for it.
        void FillSites(RenderSnapshot s)
        {
            var sites = sim.State.Sites;
            int n = Math.Min(sites.Length, s.SiteId.Length);
            for (int i = 0; i < n; i++)
            {
                var site = sites[i];
                s.SiteId[i] = site.Id; s.SiteProgress[i] = site.Progress; s.SiteDown[i] = site.Down;
                s.SiteX[i] = site.Pos.x; s.SiteY[i] = site.Pos.y; s.SiteTree[i] = Hollowtide.Core.Ids.Kind(site.Id) == Hollowtide.Core.Ids.KindStatic;
            }
            s.SiteCount = n;
        }

        void FillFog(RenderSnapshot s)
        {
            var st = sim.State;
            // Fog
            var fog = st.Fog;
            if (s.FogVersion != fog.Version + 1 || s.Fog.Length != fog.Width * fog.Height)
            {
                s.FogVersion = fog.Version + 1; s.FogWidth = fog.Width; s.FogHeight = fog.Height; s.FogCell = fog.CellSize; s.FogOriginX = fog.Origin.x; s.FogOriginY = fog.Origin.y;
                if (s.Fog.Length != fog.Width * fog.Height) s.Fog = new byte[fog.Width * fog.Height];
                fog.Revealed.CopyTo(s.Fog);
            }
        }
    }
}
