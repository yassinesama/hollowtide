using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The UI's door into the game (IUiGame, defined by shift-ui in UI/Scripts/UiModel.cs).
    // Refresh() fills the UI's state in place from the current snapshot once per frame; Send passes
    // a command to the sim through the runner and calls back on the main thread with the answer.
    public sealed class UiGameBridge : IUiGame
    {
        readonly SimRunner runner;
        public UiState State { get; } = new UiState();

        // The one bridge of the running game, for the world renderers (socket notches).
        public static UiGameBridge Current { get; private set; }

        public UiGameBridge(SimRunner runner)
        {
            Current = this;
            this.runner = runner;
            FillStatic();
        }

        void FillStatic()
        {
            State.nodes.Clear(); State.rifts.Clear(); State.buildings.Clear(); State.belts.Clear();
            State.enemyCount = 0; State.unitCount = 0;
            var map = runner.Map;
            foreach (var n in map.Nodes)
                State.nodes.Add(new UiNode { id = n.SimId != 0 ? n.SimId : State.nodes.Count + 1, kind = n.Kind, pos = new Vector2(n.X, n.Y), radius = n.Radius, remaining = n.Amount });
            for (int i = 0; i < map.Rifts.Count; i++)
                State.rifts.Add(new UiRift { id = i + 1, pos = new Vector2(map.Rifts[i].x, map.Rifts[i].y) });
            FillLoaded();
        }

        // The building kinds this run loaded (the sim's State.LoadedBuildings): the bar shows only
        // buttons for these, so no button can name a kind the game does not have.
        void FillLoaded()
        {
            if (Catalog == null || runner.Sim == null) return;
            Catalog.loaded.Clear();
            foreach (var n in runner.Sim.BuildingNames) Catalog.loaded.Add(n);
            Catalog.loadedVersion++;
            // Sizes on the ghost come from the sim's own tables: ring patches applied, in world units.
            if (runner.Sim is RealSim real)
            {
                var tables = real.Sim.Content.Tables;
                foreach (var row in Catalog.rows)
                {
                    int k = tables.FindBuilding(row.kind);
                    if (k < 0) continue;
                    var b = tables.Buildings[k];
                    row.size = b.Size; row.range = b.Range; row.minRange = b.MinRange; row.sight = b.RevealRadius; row.workRadius = b.WorkRadius;
                }
            }
        }

        // An instant answer is only safe when the sim is not ticking on another thread (the web build).
        // On desktop the ghost stays neutral and the real answer comes with Send.
        // The ghost's green or red. On the main thread (web) the sim answers at once. On the sim
        // thread (desktop) the question is queued and answered between ticks; the answer is cached by
        // the command's content (kind and snapped position), so the ghost turns green or red within a
        // frame or two of the mouse settling. An answer older than half a second is asked again in the
        // background while the old one is still shown. False only until the first answer arrives.
        public bool TryCheck(UiCommand command, out UiResult result)
        {
            result = default;
            if (runner.Sim == null || command == null) return false;
            if (!runner.IsThreaded)
            {
                if (runner.Sim is RealSim direct) { result = direct.CheckFull(command); return true; }
                bool ok = runner.Sim.Check(command, out var reason);
                result = new UiResult { ok = ok, reason = reason };
                return true;
            }
            string key = KeyOf(command);
            // An answer older than a second is not shown any more (the world moved on); one older than
            // 0.3 s is asked again in the background while it is still shown.
            bool have = checkCache.TryGetValue(key, out var hit) && Time.unscaledTime - hit.at < 1f;
            if ((!have || Time.unscaledTime - hit.at > 0.3f) && checkAsked.Add(key))
            {
                int run = runner.RunNumber;
                // The full check (a wall's plan and cost with it) for any real sim; a plain check otherwise.
                if (runner.Sim is RealSim real)
                    runner.Ask(() => real.CheckFull(command), a =>
                    {
                        checkAsked.Remove(key);
                        if (run != runner.RunNumber || !(a is UiResult full)) return;
                        if (checkCache.Count > 512) checkCache.Clear();
                        checkCache[key] = (full, Time.unscaledTime);
                    });
                else
                    runner.Check(command, (ok, reason) =>
                    {
                        checkAsked.Remove(key);
                        if (run != runner.RunNumber) return;
                        if (checkCache.Count > 512) checkCache.Clear();
                        checkCache[key] = (new UiResult { ok = ok, reason = reason }, Time.unscaledTime);
                    });
            }
            if (!have) return false;
            result = hit.result;
            return true;
        }
        // Sockets and belt routes for the UI, cached and asked again in the background every half
        // second, like the placement check. False only until the first answer arrives.
        public bool TrySockets(int buildingId, List<UiSocket> into)
        {
            into.Clear();
            if (!(runner.Sim is RealSim real)) return false;
            bool have = socketCache.TryGetValue(buildingId, out var hit) && Time.unscaledTime - hit.at < 1f;
            if ((!have || Time.unscaledTime - hit.at > 0.3f) && socketAsked.Add(buildingId))
            {
                int run = runner.RunNumber;
                runner.Ask(() => real.SocketsOf(buildingId), a =>
                {
                    socketAsked.Remove(buildingId);
                    if (run != runner.RunNumber || !(a is List<(Vector2, int, bool, bool)> list)) return;
                    var copy = new List<UiSocket>();
                    foreach (var (pos, side, input, free) in list)
                        copy.Add(new UiSocket { pos = pos, side = side == 0 ? 90 : side == 1 ? 0 : side == 2 ? 270 : 180, input = input, free = free });
                    if (socketCache.Count > 256) socketCache.Clear();
                    socketCache[buildingId] = (copy, Time.unscaledTime);
                });
            }
            Asked[buildingId] = Time.unscaledTime;
            if (!have) return false;
            into.AddRange(hit.sockets);
            return true;
        }

        // A belt between two free points: asked on the sim thread, cached per pair (to a quarter metre)
        // like the other answers; false with "unchecked" until the first answer.
        readonly Dictionary<(int, int, int, int), (bool ok, string reason, List<Vector2> points, bool reversed, float at)> pointRouteCache = new Dictionary<(int, int, int, int), (bool, string, List<Vector2>, bool, float)>();
        readonly HashSet<(int, int, int, int)> pointRouteAsked = new HashSet<(int, int, int, int)>();
        public bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason) => TryRoutePoints(from, to, into, out reason, out _);

        // The same, and whether the sim turned the route round: true when items will flow from "to"
        // to "from" (a belt runs from what gives to what takes, whichever way it was drawn).
        public bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason, out bool reversed)
        {
            into.Clear(); reason = "unchecked"; reversed = false;
            if (!(runner.Sim is RealSim real)) return false;
            var key = (Mathf.RoundToInt(from.x * 4), Mathf.RoundToInt(from.y * 4), Mathf.RoundToInt(to.x * 4), Mathf.RoundToInt(to.y * 4));
            bool have = pointRouteCache.TryGetValue(key, out var hit) && Time.unscaledTime - hit.at < 1f;
            if ((!have || Time.unscaledTime - hit.at > 0.3f) && pointRouteAsked.Add(key))
            {
                int run = runner.RunNumber;
                runner.Ask(() => real.RoutePoints(from, to), a =>
                {
                    pointRouteAsked.Remove(key);
                    if (run != runner.RunNumber || !(a is ValueTuple<bool, string, List<Vector2>, bool> r)) return;
                    if (pointRouteCache.Count > 512) pointRouteCache.Clear();
                    pointRouteCache[key] = (r.Item1, r.Item2, r.Item3, r.Item4, Time.unscaledTime);
                });
            }
            if (!have) return false;
            reason = hit.reason;
            reversed = hit.reversed;
            into.AddRange(hit.points);
            return hit.ok;
        }

        public bool TryRouteBelt(int fromId, int toId, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = "unchecked";
            if (!(runner.Sim is RealSim real)) return false;
            long key = ((long)fromId << 32) | (uint)toId;
            bool have = routeCache.TryGetValue(key, out var hit) && Time.unscaledTime - hit.at < 1f;
            if ((!have || Time.unscaledTime - hit.at > 0.3f) && routeAsked.Add(key))
            {
                int run = runner.RunNumber;
                runner.Ask(() => real.Route(fromId, toId), a =>
                {
                    routeAsked.Remove(key);
                    if (run != runner.RunNumber || !(a is ValueTuple<bool, string, List<Vector2>> r)) return;
                    if (routeCache.Count > 256) routeCache.Clear();
                    routeCache[key] = (r.Item1, r.Item2, r.Item3, Time.unscaledTime);
                });
            }
            if (!have) return false;
            reason = hit.reason;   // the sim's own words, as is
            into.AddRange(hit.points);
            return hit.ok;
        }

        readonly Dictionary<int, (List<UiSocket> sockets, float at)> socketCache = new Dictionary<int, (List<UiSocket>, float)>();
        readonly HashSet<int> socketAsked = new HashSet<int>();
        readonly Dictionary<long, (bool ok, string reason, List<Vector2> points, float at)> routeCache = new Dictionary<long, (bool, string, List<Vector2>, float)>();
        readonly HashSet<long> routeAsked = new HashSet<long>();
        // The buildings whose sockets the UI asked for, and when: the world draws their notches.
        public static readonly Dictionary<int, float> Asked = new Dictionary<int, float>();
        public bool SocketsOf(int buildingId, List<UiSocket> into)
        {
            into.Clear();
            if (!socketCache.TryGetValue(buildingId, out var hit)) return false;
            into.AddRange(hit.sockets);
            return true;
        }

        readonly Dictionary<string, (UiResult result, float at)> checkCache = new Dictionary<string, (UiResult, float)>();
        readonly HashSet<string> checkAsked = new HashSet<string>();

        // A command's content as text: its type and every public field (points rounded to centimetres).
        // The same placement asked again (the ghost resting on one spot): reuse the last key, no allocation.
        static object lastKeyed;
        static string lastKey;
        static string KeyOf(object c)
        {
            if (lastKeyed != null && SameAsLast(c)) return lastKey;
            lastKey = MakeKey(c);
            lastKeyed = Copy(c);
            return lastKey;
        }
        static bool SameAsLast(object c)
        {
            switch (c)
            {
                case PlaceBuilding a when lastKeyed is PlaceBuilding b: return a.kind == b.kind && a.rotation == b.rotation && Close(a.pos, b.pos);
                case PlaceSplitter a when lastKeyed is PlaceSplitter b: return a.rotation == b.rotation && Close(a.pos, b.pos);
                case PlaceWall a when lastKeyed is PlaceWall b: return a.kind == b.kind && Close(a.from, b.from) && Close(a.to, b.to) && SamePoints(a.points, b.points);
                case Remove a when lastKeyed is Remove b: return a.id == b.id;
                case PlaceBeltPiece a when lastKeyed is PlaceBeltPiece b: return a.toSide == b.toSide && Close(a.pos, b.pos);
                case UpgradeBuilding a when lastKeyed is UpgradeBuilding b: return a.id == b.id;
                case MoveBuilding a when lastKeyed is MoveBuilding b: return a.id == b.id && a.rotation == b.rotation && Close(a.pos, b.pos);
                default: return false;
            }
        }
        static bool SamePoints(List<Vector2> a, List<Vector2> b)
        {
            int na = a?.Count ?? 0, nb = b?.Count ?? 0;
            if (na != nb) return false;
            for (int i = 0; i < na; i++) if (!Close(a[i], b[i])) return false;
            return true;
        }
        static bool Close(Vector2 a, Vector2 b) => Mathf.RoundToInt(a.x * 100) == Mathf.RoundToInt(b.x * 100) && Mathf.RoundToInt(a.y * 100) == Mathf.RoundToInt(b.y * 100);
        static object Copy(object c) => c switch
        {
            PlaceBuilding a => new PlaceBuilding { kind = a.kind, pos = a.pos, rotation = a.rotation },
            PlaceSplitter a => new PlaceSplitter { pos = a.pos, rotation = a.rotation },
            PlaceWall a => new PlaceWall { kind = a.kind, from = a.from, to = a.to, points = a.points != null ? new List<Vector2>(a.points) : null },
            Remove a => new Remove { id = a.id },
            MoveBuilding a => new MoveBuilding { id = a.id, pos = a.pos, rotation = a.rotation },
            UpgradeBuilding a => new UpgradeBuilding { id = a.id },
            PlaceBeltPiece a => new PlaceBeltPiece { pos = a.pos, toSide = a.toSide },
            _ => null,
        };
        static string MakeKey(object c)
        {
            var sb = new System.Text.StringBuilder(c.GetType().Name);
            foreach (var f in c.GetType().GetFields())
            {
                sb.Append('|');
                Append(sb, f.GetValue(c));
            }
            return sb.ToString();
        }
        static void Append(System.Text.StringBuilder sb, object v)
        {
            if (v is Vector2 p) sb.Append(Mathf.RoundToInt(p.x * 100)).Append(',').Append(Mathf.RoundToInt(p.y * 100));
            else if (v is string str) sb.Append(str);
            else if (v is System.Collections.IEnumerable list) { foreach (var x in list) { Append(sb, x); sb.Append(';'); } }
            else sb.Append(v);
        }

        // Play again: a fresh run on the same map with a new seed, then the UI clears itself.
        // Another world: "first" or "equilibrium" (content/maps/<id>.json). The map sets its own ring.
        public void RestartOnMap(string mapId, Action done)
        {
            runner.MapName = "maps/" + mapId;
            int ring = MapRing(runner.MapName, Catalog != null ? Catalog.maxRing : 0);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // The admin panel's ring buttons: a new run on that map with rings 0 up to this one open
        // (buildings, items and rifts of higher rings stay out), the bar rebuilt to match.
        public void RestartOnMapAtRing(string mapId, int ring, Action done)
        {
            runner.MapName = "maps/" + mapId;
            ring = Mathf.Clamp(ring, 0, 3);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // Which game runs: the menu's three choices. "play" the first map at level 1 with the ladder,
        // "tutorial" First Night, "sandbox" the equilibrium world. RealSim reads TutorialRun when it makes a sim.
        public static bool TutorialRun;
        bool startingGame;

        // done always comes, even after a failure: the UI's menu closes on it.
        public void StartGame(string mode, Action done = null)
        {
            if (startingGame) { done?.Invoke(); return; }
            startingGame = true;
            TutorialRun = mode == "tutorial";
            if (mode == "play") { SaveSlot.Clear(); SaveSlot.ResumeDiffers = false; }   // Play is a new game
            try { RestartOnMap(mode == "sandbox" ? "equilibrium" : mode == "tutorial" ? "first" : "mountain-hold", null); }
            catch (Exception e) { Debug.LogError("start game failed: " + e.Message); }
            startingGame = false;
            runner.SetSpeed(1);
            done?.Invoke();
        }

        // The top strip's two toggles, kept across launches. The world's sound player reads them.
        public static bool MusicOn => PlayerPrefs.GetInt("musicOn", 1) == 1;
        public static bool SoundsOn => PlayerPrefs.GetInt("soundsOn", 1) == 1;
        public bool IsMusicOn => MusicOn;
        public bool IsSoundsOn => SoundsOn;
        public void SetMusicOn(bool on) { PlayerPrefs.SetInt("musicOn", on ? 1 : 0); PlayerPrefs.Save(); }
        public void SetSoundsOn(bool on) { PlayerPrefs.SetInt("soundsOn", on ? 1 : 0); PlayerPrefs.Save(); }

        // Set when a map failed to load and the first map was started instead: one line for the UI.
        public static string LastMapError;

        // The catalog the UI was bound with; a map change sets its maxRing to the new map's own ring.
        public UiCatalog Catalog { get => catalog; set { catalog = value; FillLoaded(); } }

        // The admin panel's "Frame cap: 30 / 60" row (docs/PERFORMANCE.md): the frames a second while
        // playing. The world's FrameCap reads it.
        public static int FrameCapFps = 60;
        public void SetFrameCap(int fps) => FrameCapFps = fps <= 30 ? 30 : 60;
        public int FrameCap => FrameCapFps;
        UiCatalog catalog;

        // A map's own ring (its "maxRing"), or the fallback when the map does not set one.
        public static int MapRing(string mapName, int fallback)
        {
            var content = ContentSource.LoadAll();
            if (content.TryGetValue(mapName, out var text) && JObject.Parse(text)["maxRing"] is JToken r && r.Type == JTokenType.Integer) return (int)r;
            return fallback;
        }

        public void Restart(Action done)
        {
            mapLabel = null;
            checkCache.Clear(); checkAsked.Clear(); routeCache.Clear(); routeAsked.Clear(); pointRouteCache.Clear(); pointRouteAsked.Clear(); socketCache.Clear(); socketAsked.Clear();
            try { runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); }); }
            catch (Exception e)
            {
                // A map that fails to load must never stall the game: say why, go back to the first map.
                string failed = runner.MapName;
                LastMapError = $"{failed.Replace("maps/", "")} could not load: {e.Message.Split('\n')[0]}";
                Debug.LogError("map load failed, back to the first map: " + LastMapError);
                runner.MapName = "maps/first";
                if (Catalog != null) Catalog.maxRing = MapRing(runner.MapName, 0);
                runner.MaxRing = MapRing(runner.MapName, 0);
                runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); });
            }
        }

        // The phone stick: walk this way (length 0 to 1) until it changes; zero stops.
        public void Steer(Vector2 direction) => runner.Send(new Hollowtide.Game.HeroSteer(new Hollowtide.Core.Vec2(direction.x, direction.y)));

        public void Send(UiCommand command, Action<UiResult> done)
        {
            // Anything sent can change what fits where: old answers go, so a ghost on the spot just
            // built is neutral until the sim answers again, never green from before.
            checkCache.Clear();
            routeCache.Clear(); pointRouteCache.Clear();
            socketCache.Clear();
            if (command is SetSpeed sp) runner.SetSpeed(sp.speed);
            SimRunner.ApplyExtra extra = null;
            runner.Send(command, x => extra = x, (ok, reason) => done?.Invoke(new UiResult { ok = ok, reason = reason, refund = extra?.Refund, plan = extra?.Plan, cost = extra?.Cost, tiles = extra?.Tiles, inReach = extra?.InReach, links = extra?.Links, points = extra?.Points, endsBesideBelt = extra != null && extra.EndsBesideBelt, missing = extra?.Missing, rotation = extra?.Rotation, turned = extra != null && extra.Turned, reversed = extra != null && extra.Reversed }));
        }

        // Called once per frame by the Main scene, after the runner took its snapshot for the frame.
        public void Refresh()
        {
            var s = runner.Cur;
            if (s != null && TutorialRun && s.TutWantsRealGame) StartGame("play");
            var sim = runner.Sim;
            var st = State;
            // What came in by belt lately, per building (storehouses show it; items, each once).
            foreach (var ev in runner.Events)
                if (ev.Type == EventTypes.ItemArrived)
                {
                    if (!arrived.TryGetValue(ev.Id, out var list)) arrived[ev.Id] = list = new List<(string, float)>();
                    list.RemoveAll(x => Time.time - x.Item2 > ArrivingSeconds);
                    var item = Name(sim.ItemNames, ev.Kind);
                    if (item != null) list.Add((item, Time.time));
                }
            st.clock.day = s.Day;
            st.clock.phase = (UiPhase)s.Phase;
            st.clock.secondsLeftInPhase = s.SecondsLeftInPhase;
            st.clock.season = (UiSeason)s.Season;
            st.clock.speed = s.Speed;   // so Space after a pause sends play, and the strip shows the real speed
            st.result = (UiRunResult)s.Outcome;

            var names = sim.ItemNames;
            for (int i = 0; i < names.Count && i < s.Pile.Length; i++) st.pile[names[i]] = s.Pile[i];

            st.hearthfire.id = s.HearthId;
            st.hearthfire.unitCap = s.HearthUnitCap;
            st.hearthfire.lightRadius = s.HearthReveal;
            st.spawnBatchSeconds = Mathf.RoundToInt(s.SpawnBatchSeconds);
            var tut = st.tutorial;
            tut.active = s.TutActive; tut.done = s.TutDone; tut.stalled = s.TutStalled; tut.finished = s.TutFinished; tut.wantsRealGame = s.TutWantsRealGame; tut.hasSpot = s.TutHasSpot; tut.isLine = s.TutIsLine;
            tut.step = s.TutStep; tut.steps = s.TutSteps; tut.text = s.TutText; tut.say = s.TutSay; tut.helperText = s.TutHelperText; tut.touchText = s.TutTouchText; tut.helperTouchText = s.TutTouchHelperText; tut.barKind = s.TutBarKind;
            tut.bar.Clear();
            if (s.TutBar != null) tut.bar.AddRange(s.TutBar);
            tut.spot = new Vector2(s.TutSpotX, s.TutSpotY); tut.from = new Vector2(s.TutFromX, s.TutFromY); tut.to = new Vector2(s.TutToX, s.TutToY);
            st.hearthfire.bill.Clear();
            for (int i = 0; i < s.BillCount; i++) st.hearthfire.bill.Add(new UiBillLine { item = Name(sim.ItemNames, s.BillItem[i]), count = s.BillAsked[i], delivered = s.BillDelivered[i] });
            var next = NextLevel(s.HearthLevel);
            st.hearthfire.nextUnitCap = next.cap;
            st.hearthfire.nextLightRadius = next.reveal;
            st.hearthfire.pos = new Vector2(s.HearthX, s.HearthY);
            st.hearthfire.hp = s.HearthHp; st.hearthfire.maxHp = s.HearthMaxHp;
            var h = st.hero;
            h.pos = new Vector2(s.HeroX, s.HeroY);
            st.waveMultiplier = s.WaveMultiplier;
            h.hasMoveTo = s.HeroHasMoveTo; h.moveTo = new Vector2(s.HeroMoveToX, s.HeroMoveToY);
            h.hp = s.HeroHp01; h.maxHp = 1;
            h.weapon = (UiWeapon)s.HeroWeapon;
            h.stackItem = s.HeroStackCount > 0 ? Name(names, s.HeroStackItem) : null;
            h.stackCount = s.HeroStackCount;
            h.stackMax = s.HeroStackMax;
            h.stackItem = s.HeroStackCountA > 0 ? Name(names, s.HeroStackItemA) : null; h.stackCount = s.HeroStackCountA;
            h.stackItem2 = s.HeroStackCountB > 0 ? Name(names, s.HeroStackItemB) : null; h.stackCount2 = s.HeroStackCountB;
            st.spawnRates.Clear();
            for (int i = 0; i < sim.EnemyNames.Count && i < s.SpawnRates.Length; i++) st.spawnRates[sim.EnemyNames[i]] = s.SpawnRates[i];
            st.endlessPerMinute = s.EndlessPerMinute;
            st.mapId = runner.MapName.StartsWith("maps/") ? runner.MapName.Substring(5) : runner.MapName;
            st.resumedOld = SaveSlot.ResumeDiffers;
            while (st.nextNight.Count > s.NightCount) st.nextNight.RemoveAt(st.nextNight.Count - 1);
            while (st.nextNight.Count < s.NightCount) st.nextNight.Add(new UiNightGroup());
            for (int i = 0; i < s.NightCount; i++)
            {
                var g = st.nextNight[i];
                int swarms = Math.Max(1, s.NightGroups[i]);
                g.enemy = s.NightKind[i]; g.swarms = swarms; g.count = s.NightTotal[i] / swarms; g.secondsApart = s.NightSecondsApart[i];
            }
            FillMinimap(s, sim);
            st.mapName = mapLabel ??= sim.Map.Name + BuildStamp() + (LastMapError != null ? " (" + LastMapError + ")" : "");
            h.dead = s.HeroState == 6;
            h.respawnIn = s.HeroRespawnIn;
            h.leadingUnits = s.HeroLeading;
            st.hearthfire.level = s.HearthLevel;
            st.hearthfire.lit = s.HearthLit;

            // Buildings, then the forks (splitters) as buildings of kind "splitter" with the sim's
            // splitter id, so the UI can select one and Take down reaches the fork, not the belt under it.
            int total = s.BuildingCount + s.SplitterCount;
            while (st.buildings.Count < total) st.buildings.Add(new UiBuilding());
            if (st.buildings.Count > total) st.buildings.RemoveRange(total, st.buildings.Count - total);
            for (int j = 0; j < s.SplitterCount; j++)
            {
                var f = st.buildings[s.BuildingCount + j];
                f.id = s.SplitterId[j]; f.kind = "splitter";
                f.pos = new Vector2(s.SplitterX[j], s.SplitterY[j]); f.rotation = s.SplitterRotation[j];
                f.maxHp = 1; f.hp = 1; f.hasHopper = false; f.wrecked = false; f.stall = null;
                f.moreHoppers.Clear(); f.accepts.Clear(); f.arriving.Clear(); f.fedPercent = -1f; f.progress = 0;
            }
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var b = st.buildings[i];
                b.id = s.BuildingId[i];
                b.kind = Name(sim.BuildingNames, s.BuildingKind[i]);
                b.pos = new Vector2(s.BuildingX[i], s.BuildingY[i]);
                b.rotation = s.BuildingRotation[i];
                b.maxHp = s.BuildingMaxHp[i] > 0 ? s.BuildingMaxHp[i] : 1f; b.hp = s.BuildingHp01[i] * b.maxHp;
                b.targetRule = RuleOf(s.BuildingRule[i]);
                b.hasRally = s.BuildingRallyX[i] != 0f || s.BuildingRallyY[i] != 0f;
                b.rally = new Vector2(s.BuildingRallyX[i], s.BuildingRallyY[i]);
                b.hasHopper = s.BuildingHopperMax[i] > 0;
                b.hopper.count = s.BuildingHopper[i];
                b.hopper.item = s.BuildingHopper[i] > 0 ? Name(names, s.BuildingHopperItem[i]) : null;
                b.fedPercent = s.BuildingFed[i];
                b.wrecked = s.BuildingWrecked[i];
                b.stall = StallNames[Math.Min(s.BuildingStall[i], (byte)4)];
                b.lastAmmo = Name(names, s.BuildingLastShot[i]);
                int hn = s.HopperN[i], hb = i * RenderSnapshot.MaxHoppers;
                while (b.moreHoppers.Count < Math.Max(0, hn - 1)) b.moreHoppers.Add(new UiHopper());
                if (b.moreHoppers.Count > Math.Max(0, hn - 1)) b.moreHoppers.RemoveRange(Math.Max(0, hn - 1), b.moreHoppers.Count - Math.Max(0, hn - 1));
                for (int hi = 1; hi < hn; hi++)
                {
                    var mh = b.moreHoppers[hi - 1];
                    mh.item = Name(names, s.HopperItem[hb + hi]); mh.count = s.HopperCount[hb + hi]; mh.max = s.BuildingHopperMax[i] > 0 ? s.BuildingHopperMax[i] : 10;
                }
                if (hn > 0) { b.hasHopper = true; b.hopper.item = Name(names, s.HopperItem[hb]); b.hopper.count = s.HopperCount[hb]; }
                b.accepts.Clear();
                if (b.kind != null && Feeds().TryGetValue(b.kind, out var eats)) b.accepts.AddRange(eats);
                b.arriving.Clear();
                if (arrived.TryGetValue(b.id, out var came))
                    foreach (var (item, at) in came) if (Time.time - at < ArrivingSeconds && !b.arriving.Contains(item)) b.arriving.Add(item);
                b.hopper.max = s.BuildingHopperMax[i];
                b.stone = s.BuildingStone[i];
                b.showsAmmo = s.BuildingShowsAmmo[i];
                b.ammo.Clear();
                for (int k = 0; k < s.BuildingAmmoCount[i]; k++)
                {
                    int at = i * RenderSnapshot.MaxAmmo + k;
                    b.ammo.Add(new UiAmmoLine { item = Name(sim.ItemNames, s.BuildingAmmoItem[at]), shots = s.BuildingAmmoShots[at], maxShots = s.BuildingAmmoMaxShots[at] });
                }
                // What the upgrade to stone would cost now: the kind's price, nothing once stone.
                b.upgradeCost.Clear();
                if (!b.stone && b.kind != null && UpgradeCosts().TryGetValue(b.kind, out var up)) foreach (var kv in up) b.upgradeCost[kv.Key] = kv.Value;
                b.progress = s.BuildingProgress[i];
            }

            // Rifts: open, seen and tonight's wave, live; every rift closed is the other way to win.
            int closed = 0;
            for (int r = 0; r < st.rifts.Count && r < s.RiftCount; r++)
            {
                var rift = st.rifts[r];
                rift.open = s.RiftOpen[r]; rift.visible = s.RiftVisible[r];
                rift.nextWave.Clear();
                foreach (var (enemy, count) in s.RiftWave[r]) rift.nextWave.Add(new UiWaveEntry { enemyKind = Name(sim.EnemyNames, enemy), count = count });
                if (!rift.open) closed++;
            }
            st.allRiftsClosed = s.RiftCount > 0 && closed == s.RiftCount;
            // Outposts: the buildings of that kind, with how far they see.
            st.outposts.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
                if (Name(sim.BuildingNames, s.BuildingKind[i]) == "outpost" && !s.BuildingWrecked[i])
                    st.outposts.Add(new UiOutpost { id = s.BuildingId[i], pos = new Vector2(s.BuildingX[i], s.BuildingY[i]), radius = s.OutpostSees });

            while (st.belts.Count < s.BeltCount) st.belts.Add(new UiBelt());
            if (st.belts.Count > s.BeltCount) st.belts.RemoveRange(s.BeltCount, st.belts.Count - s.BeltCount);
            for (int i = 0; i < s.BeltCount; i++)
            {
                st.belts[i].id = s.BeltId[i];   // the sim's id: Take down sends Remove with it
                st.belts[i].from = new Vector2(s.BeltFromX[i], s.BeltFromY[i]);
                st.belts[i].to = new Vector2(s.BeltToX[i], s.BeltToY[i]);
                st.belts[i].deadEnd = s.BeltDeadEnd[i];
            }

            // Only what the fog shows reaches the UI, so no health bar, alarm or name can appear over a
            // body the world does not draw (the same fog bytes the world renderers test).
            int n = 0;
            var e = s.Enemies;
            for (int i = 0; i < e.High && n < st.enemies.Length; i++)
            {
                if (!e.Alive[i] || !Visible(s, e.X[i], e.Y[i])) continue;
                st.enemies[n].id = (e.Generation[i] << 20) | (1 << 16) | i;   // the sim's id layout: generation, kind 1 (enemy), slot
                st.enemies[n].kind = Name(sim.EnemyNames, e.Kind[i]);
                st.enemies[n].pos = new Vector2(e.X[i], e.Y[i]);
                st.enemies[n].maxHp = e.MaxHp[i] > 0 ? e.MaxHp[i] : 1f;
                st.enemies[n].hp = e.Hp01[i] * st.enemies[n].maxHp;
                n++;
            }
            st.enemyCount = n;

            // Walls: health, how they mend (content walls.<kind>.repairItem and repairPerItem), and
            // whether they can fall at all.
            var wallNames = sim.WallNames;
            while (st.walls.Count < s.WallCount) st.walls.Add(new UiWall());
            if (st.walls.Count > s.WallCount) st.walls.RemoveRange(s.WallCount, st.walls.Count - s.WallCount);
            for (int i = 0; i < s.WallCount; i++)
            {
                var w = st.walls[i];
                w.id = s.WallId[i];
                w.from = new Vector2(s.WallFromX[i], s.WallFromY[i]); w.to = new Vector2(s.WallToX[i], s.WallToY[i]);
                w.kind = Name(wallNames, s.WallKind[i]);
                w.maxHp = s.WallMaxHp[i]; w.hp = s.WallHp01[i] * s.WallMaxHp[i];
                w.unbreakable = s.WallUnbreakable[i];
                if (w.kind != null && Repairs().TryGetValue(w.kind, out var rep)) { w.repairItem = rep.item; w.hpPerItem = rep.perItem; }
            }
            st.stats.Clear(); foreach (var kv in s.Stats) st.stats[kv.Key] = kv.Value;

            while (st.beltGaps.Count < s.GapCount) st.beltGaps.Add(new UiBelt());
            if (st.beltGaps.Count > s.GapCount) st.beltGaps.RemoveRange(s.GapCount, st.beltGaps.Count - s.GapCount);
            for (int i = 0; i < s.GapCount; i++) { st.beltGaps[i].from = new Vector2(s.GapFromX[i], s.GapFromY[i]); st.beltGaps[i].to = new Vector2(s.GapToX[i], s.GapToY[i]); }
            n = 0;
            var u = s.Units;
            for (int i = 0; i < u.High && n < st.units.Length; i++)
            {
                if (!u.Alive[i]) continue;
                st.units[n].id = (u.Generation[i] << 20) | (3 << 16) | i;   // kind 3 (unit)
                st.units[n].kind = Name(sim.UnitNames, u.Kind[i]);
                st.units[n].pos = new Vector2(u.X[i], u.Y[i]);
                st.units[n].maxHp = u.MaxHp[i] > 0 ? u.MaxHp[i] : 1f;
                st.units[n].hp = u.Hp01[i] * st.units[n].maxHp;
                st.units[n].targetRule = RuleOf(u.Rule[i]);
                n++;
            }
            st.unitCount = n;
        }

        // Is this sim point revealed by the fog? One test for the world and the UI layer.
        // The fog has three states per cell (the sim's Fog.States): 0 never seen, 1 seen before, 2 in
        // sight now. Visible: in sight now (enemies, shots, anything moving). Known: seen at least once
        // (the ground, nodes, ruins, rifts, buildings).
        public static bool Visible(RenderSnapshot s, float x, float y) => FogState(s, x, y) == 2;
        public static bool Known(RenderSnapshot s, float x, float y) => FogState(s, x, y) != 0;
        public static byte FogState(RenderSnapshot s, float x, float y)
        {
            if (s.FogWidth == 0) return 2;
            int cx = (int)Mathf.Floor((x - s.FogOriginX) / s.FogCell), cy = (int)Mathf.Floor((y - s.FogOriginY) / s.FogCell);
            if (cx < 0 || cy < 0 || cx >= s.FogWidth || cy >= s.FogHeight) return 0;
            return s.Fog[cy * s.FogWidth + cx];
        }

        // The UI's words for the sim's stall reasons; null when it works.
        static readonly string[] StallNames = { null, "node_empty", "waiting_for_input", "output_full", "frozen" };
        // "First light, build Nov 4 00:31": the map name with the build's date, read once per run.
        string mapLabel;
        static string BuildStamp()
        {
            var t = Resources.Load<TextAsset>("Content/build-stamp");
            return t != null ? ", build " + t.text.Trim() : "";
        }

        // The minimap's grid: the sim's fog grid, its fog bytes (0 dark, 1 seen) when the fog changes,
        // and the ground on the same grid (0 ground, 1 water, 2 frozen water, 3 rock), drawn from the
        // map's polygons once per run and again when the lakes freeze or thaw.
        int minimapFog = -1, minimapRun = -1;
        bool minimapFrozen;
        void FillMinimap(RenderSnapshot s, ISimSource sim)
        {
            var m = State.map;
            if (s.FogWidth == 0) return;
            int w = s.FogWidth, h = s.FogHeight, n = w * h;
            m.cellSize = s.FogCell; m.width = w; m.height = h;
            m.bounds = new Rect(s.FogOriginX, s.FogOriginY, w * s.FogCell, h * s.FogCell);
            if (m.fog == null || m.fog.Length != n) { m.fog = new byte[n]; m.explored = new byte[n]; minimapFog = -1; }
            if (s.FogVersion != minimapFog)
            {
                // fog: in sight now (1) or not (0); explored: seen at least once (1) or never (0).
                minimapFog = s.FogVersion;
                for (int i = 0; i < n && i < s.Fog.Length; i++) { m.fog[i] = s.Fog[i] >= 2 ? (byte)1 : (byte)0; m.explored[i] = s.Fog[i] > 0 ? (byte)1 : (byte)0; }
            }
            if (m.terrain != null && m.terrain.Length == n && minimapRun == runner.RunNumber && minimapFrozen == s.LakesFrozen) return;
            minimapRun = runner.RunNumber; minimapFrozen = s.LakesFrozen;
            if (m.terrain == null || m.terrain.Length != n) m.terrain = new byte[n];
            var map = sim.Map;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = s.FogOriginX + (x + 0.5f) * s.FogCell, py = s.FogOriginY + (y + 0.5f) * s.FogCell;
                    byte t = 0;
                    byte g = map.TerrainAt(px, py);
                    if (g == 3 || g == 4) t = g;
                    if (t == 0)
                        foreach (var (poly, ramps) in map.Plateaus)
                        {
                            if (Inside(poly, px, py)) { t = 5; break; }
                            foreach (var (ax, ay, bx, by) in ramps)
                                if (SegmentDistance(px, py, ax, ay, bx, by) < 4f) { t = 6; break; }
                            if (t != 0) break;
                        }
                    if (t == 0)
                        foreach (var water in map.Water)
                            if (Inside(water.Polygon, px, py)) { t = water.Freezes && s.LakesFrozen ? (byte)2 : (byte)1; break; }
                    m.terrain[y * w + x] = t;
                }
            m.terrainVersion++;
        }

        static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float t = l2 > 0 ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        static bool Inside(List<(float x, float y)> poly, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > py) != (poly[j].y > py) && px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        const float ArrivingSeconds = 5f;
        readonly Dictionary<int, List<(string, float)>> arrived = new Dictionary<int, List<(string, float)>>();

        // How each wall kind mends: content/buildings.json walls.<kind>.repairItem and repairPerItem.
        Dictionary<string, (string item, float perItem)> repairs;
        Dictionary<string, (string item, float perItem)> Repairs()
        {
            if (repairs != null) return repairs;
            repairs = new Dictionary<string, (string, float)>();
            var content = ContentSource.LoadAll();
            if (content.TryGetValue("buildings", out var text) && JObject.Parse(text)["walls"] is JObject walls)
                foreach (var p in walls.Properties())
                    if (p.Value is JObject o && o["repairItem"] != null)
                        repairs[p.Name] = ((string)o["repairItem"], (float?)o["repairPerItem"] ?? 10f);
            return repairs;
        }

        // What each tower eats: the keys of its feed table in content/buildings.json.
        Dictionary<string, List<string>> feeds;
        // Each kind's price to upgrade to stone (content "stoneUpgradeCost").
        Dictionary<string, Dictionary<string, int>> upgradeCosts;
        Dictionary<string, Dictionary<string, int>> UpgradeCosts()
        {
            if (upgradeCosts != null) return upgradeCosts;
            upgradeCosts = new Dictionary<string, Dictionary<string, int>>();
            var content = ContentSource.LoadAll();
            if (content.TryGetValue("buildings", out var text))
                foreach (var p in JObject.Parse(text).Properties())
                    if (p.Value is JObject o && o["stoneUpgradeCost"] is JObject c)
                    {
                        var d = new Dictionary<string, int>();
                        foreach (var q in c.Properties()) d[q.Name] = (int)q.Value;
                        upgradeCosts[p.Name] = d;
                    }
            return upgradeCosts;
        }

        Dictionary<string, List<string>> Feeds()
        {
            if (feeds != null) return feeds;
            feeds = new Dictionary<string, List<string>>();
            var content = ContentSource.LoadAll();
            if (content.TryGetValue("buildings", out var text))
                foreach (var p in JObject.Parse(text).Properties())
                    if (p.Value is JObject o && o["feeds"] is JObject f)
                    {
                        var list = new List<string>();
                        foreach (var q in f.Properties()) list.Add(q.Name);
                        feeds[p.Name] = list;
                    }
            return feeds;
        }

        // The Hearthfire levels from content/buildings.json, for the "after growing" numbers.
        List<(int level, int cap, float reveal)> levels;
        (int cap, float reveal) NextLevel(int level)
        {
            if (levels == null)
            {
                levels = new List<(int, int, float)>();
                var content = ContentSource.LoadAll();
                if (content.TryGetValue("buildings", out var text) && JObject.Parse(text)["hearthfire"]?["levels"] is JArray arr)
                    foreach (var l in arr) levels.Add(((int?)l["level"] ?? 0, (int?)l["unitCap"] ?? 0, (float?)l["revealRadius"] ?? 0f));
            }
            foreach (var l in levels) if (l.level == level + 1) return (l.cap, l.reveal);
            return (0, 0f);
        }

        // The sim's target rule (0 closest to the goal, 1 strongest, 2 weakest) in the UI's words.
        static UiTargetRule RuleOf(byte r) => r == 1 ? UiTargetRule.Strongest : r == 2 ? UiTargetRule.Weakest : UiTargetRule.ClosestToHearthfire;

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;

        // The bar's catalog: shift-ui's names and colours, with costs read from content/buildings.json.
        // The building card's facts, from content: recipes (what goes in, what comes out, or a unit),
        // what a tower eats in its own order (not the plain "arrow", which is a belt item only),
        // shots per item where an item gives several, and "takes anything" for the store and the fire.
        static void CardFields(BarRow row, JToken spec)
        {
            row.recipes.Clear();
            if (spec["recipes"] is JArray recipes)
                foreach (var rc in recipes)
                {
                    var r = new UiRecipe { unit = (string)rc["unit"] };
                    if (rc["in"] is JObject i) foreach (var q in i.Properties()) r.input[q.Name] = (int)q.Value;
                    if (rc["out"] is JObject o) foreach (var q in o.Properties()) r.output[q.Name] = (int)q.Value;
                    row.recipes.Add(r);
                }
            row.eats.Clear(); row.shotsPerItem.Clear();
            var order = spec["feedPriority"] as JArray;
            if (order != null) foreach (var x in order) { var it = (string)x; if (it != "arrow" && !row.eats.Contains(it)) row.eats.Add(it); }
            if (spec["feeds"] is JObject feeds)
                foreach (var f in feeds.Properties())
                {
                    if (f.Name != "arrow" && !row.eats.Contains(f.Name)) row.eats.Add(f.Name);
                    if (f.Value["shotsPerItem"] != null) row.shotsPerItem[f.Name] = (int)f.Value["shotsPerItem"];
                }
            row.takesAnything = row.kind == "storehouse" || row.kind == "hearthfire";
            row.upgradeCost.Clear();
            if (spec["stoneUpgradeCost"] is JObject uc) foreach (var q in uc.Properties()) row.upgradeCost[q.Name] = (int)q.Value;
            // Words for a feed, if content has them ("note" on a feed).
            if (spec["feeds"] is JObject fn) foreach (var f in fn.Properties()) if (f.Value["note"] != null) row.feedNote[f.Name] = (string)f.Value["note"];
            // What an extractor row makes, from the nodes it stands on (lumber_camp, mine).
            if ((spec["nodeKinds"] ?? spec["nodes"]) is JArray nodeKinds && row.makes.Count == 0)
                foreach (var x in nodeKinds) { var item = NodeItem((string)x); if (item != null && !row.makes.Contains(item)) row.makes.Add(item); }
            // Rings for the ghost: a tower's reach and dead zone, and how far a building sees (the outpost).
            // A lumber camp or mine works the nodes inside this circle (shown on hover and in the ghost).
        }

        // A node kind's item: woods give wood, quarry stone, the others their own name's ore.
        static string NodeItem(string node) => node == "woods" ? "wood" : node == "quarry" ? "stone" : node == "iron" ? "iron_ore" : node;

        public static UiCatalog MakeCatalog(IReadOnlyDictionary<string, string> content, int maxRing = int.MaxValue)
        {
            var c = HollowtideCatalog.Create();
            c.maxRing = maxRing;
            // Rings for the admin panel: every item, enemy and unit kind, from content (missing means 0).
            foreach (var file in new[] { "items", "enemies", "units" })
                if (content.TryGetValue(file, out var ft))
                    foreach (var p in JObject.Parse(ft).Properties())
                        c.rings[p.Name] = p.Value is JObject o && o["ring"] != null ? (int)o["ring"] : 0;
            if (content.TryGetValue("enemies", out var et))
            {
                c.enemyOrder.Clear();
                c.bosses.Clear();
                foreach (var p in JObject.Parse(et).Properties())
                {
                    c.enemyOrder.Add(p.Name);
                    if (p.Value is JObject eo && (bool?)eo["boss"] == true) c.bosses.Add(p.Name);
                }
            }
            if (content.TryGetValue("units", out var ut)) { c.unitKinds.Clear(); foreach (var p in JObject.Parse(ut).Properties()) c.unitKinds.Add(p.Name); }
            // Every map in content/maps (generated gen-<seed> maps included), named by the map's "name".
            var maps = new List<(string, string)>();
            foreach (var kv in content)
            {
                if (!kv.Key.StartsWith("maps/")) continue;
                string id = kv.Key.Substring(5), label = id;
                try { label = (string)JObject.Parse(kv.Value)["name"] ?? id; } catch { }
                maps.Add((id, label));
            }
            maps.Sort((a, b) => a.Item1 == "first" ? -1 : b.Item1 == "first" ? 1 : string.CompareOrdinal(a.Item1, b.Item1));
            if (maps.Count > 0) { c.maps.Clear(); c.maps.AddRange(maps); }
            if (!content.TryGetValue("buildings", out var text)) return c;
            var b = JObject.Parse(text);
            foreach (var row in c.rows)
            {
                JToken spec = b[row.kind];
                if (spec == null && b["walls"] != null) spec = b["walls"][row.kind];
                if (spec == null) continue;
                // The belt's price: costPerTile, or the older keys, so both old and new content load.
                var perLength = spec["costPerTile"] ?? spec["costPerMetre"];
                var cost = spec["costPerTile"] ?? spec["cost"] ?? spec["costPerMetre"];
                if (cost is JObject co)
                {
                    row.cost.Clear();
                    foreach (var p in co.Properties()) row.cost[p.Name] = (int)p.Value;
                    row.costIsPerMetre = spec["costPerTile"] != null || (spec["costPerMetre"] != null && spec["cost"] == null);
                }
                { var tiles = spec["tiles"] != null ? (float)spec["tiles"] : row.kind == "hearthfire" ? 2f : 1f; row.size = tiles * Hollowtide.Game.GameContent.TileSize; }
                // Price per metre with its decimals (belt wood 0.5); the UI rounds up like the sim.
                if (perLength is JObject pm) { row.perMetre.Clear(); foreach (var p in pm.Properties()) row.perMetre[p.Name] = (float)p.Value; }
                // The ring the row belongs to; walls carry it per kind, the rest at the top level.
                if (spec["ring"] != null) row.ring = (int)spec["ring"];
                if (spec["level"] != null) row.level = (int)spec["level"];
                else if (b["walls"]?["ring"] != null) row.ring = (int)b["walls"]["ring"];
                // Plain words from content: the button's name and its one-line "what it does".
                if (spec["displayName"] != null) row.label = (string)spec["displayName"];
                if (spec["what"] != null) row.hint = (string)spec["what"];
                // The sides items come in and go out, at rotation 0 (content "inputs" and "outputs").
                if (spec["inputs"] is JArray ins) { row.inputs.Clear(); foreach (var x in ins) row.inputs.Add((string)x); }
                if (spec["outputs"] is JArray outs) { row.outputs.Clear(); foreach (var x in outs) row.outputs.Add((string)x); }
                CardFields(row, spec);
            }
            // Any building kind in content without a bar button gets one (the outpost had none), so a
            // new building needs no change here. Not the fire, the belt or the splitter (they have theirs).
            foreach (var p in b.Properties())
            {
                if (!(p.Value is JObject spec) || p.Name == "walls" || p.Name == "belt" || p.Name == "hearthfire" || p.Name == "splitter") continue;
                if (c.rows.Exists(r => r.kind == p.Name)) continue;
                var row = new BarRow { kind = p.Name, label = (string)spec["displayName"] ?? p.Name, hint = (string)spec["what"] ?? "", group = p.Name == "outpost" ? "Store" : "Tools" };
                if (spec["cost"] is JObject co) foreach (var q in co.Properties()) row.cost[q.Name] = (int)q.Value;
                { var tiles = spec["tiles"] != null ? (float)spec["tiles"] : row.kind == "hearthfire" ? 2f : 1f; row.size = tiles * Hollowtide.Game.GameContent.TileSize; }
                if (spec["ring"] != null) row.ring = (int)spec["ring"];
                if (spec["level"] != null) row.level = (int)spec["level"];
                if (spec["inputs"] is JArray ins) foreach (var x in ins) row.inputs.Add((string)x);
                if (spec["outputs"] is JArray outs) foreach (var x in outs) row.outputs.Add((string)x);
                int before = c.rows.FindLastIndex(r => r.group == row.group);
                c.rows.Insert(before < 0 ? c.rows.Count : before + 1, row);
            }

            // One building, several buttons (the drill: Lumber camp on trees, Mine on rocks): each
            // entry in "barEntries" becomes its own row of the same kind, with its own words.
            // The default catalog may already hold several rows of that kind: all of them are replaced
            // by exactly one set, at the place of the first.
            var expanded = new HashSet<string>();
            for (int i = 0; i < c.rows.Count; i++)
            {
                var row = c.rows[i];
                if (expanded.Contains(row.kind) || !(b[row.kind]?["barEntries"] is JArray entries) || entries.Count == 0) continue;
                expanded.Add(row.kind);
                var copies = new List<BarRow>();
                foreach (var e in entries)
                {
                    var r = (BarRow)row.GetType().GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(row, null);
                    r.cost = new Dictionary<string, int>(row.cost);
                    r.perMetre = new Dictionary<string, float>(row.perMetre);
                    r.ringHints = new List<(int, string)>(row.ringHints);
                    r.inputs = new List<string>(row.inputs);
                    r.outputs = new List<string>(row.outputs);
                    r.recipes = new List<UiRecipe>(row.recipes);
                    r.eats = new List<string>(row.eats);
                    r.shotsPerItem = new Dictionary<string, int>(row.shotsPerItem);
                    // What this entry makes: its own "makes" list if content has one, else the items
                    // of the nodes it stands on (woods: wood; the rock nodes: their ore).
                    r.makes = new List<string>();
                    if (e["makes"] is JArray mk) foreach (var x in mk) r.makes.Add((string)x);
                    else if (e["nodes"] is JArray nodes) foreach (var x in nodes) { var item = NodeItem((string)x); if (item != null && !r.makes.Contains(item)) r.makes.Add(item); }
                    if (e["displayName"] != null) r.label = (string)e["displayName"];
                    if (e["what"] != null) r.hint = (string)e["what"];
                    copies.Add(r);
                }
                string kind = row.kind;
                c.rows.RemoveAll(x => x.kind == kind);
                c.rows.InsertRange(Math.Min(i, c.rows.Count), copies);
                i += copies.Count - 1;
            }
            return c;
        }
    }
}
