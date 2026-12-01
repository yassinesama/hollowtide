using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed class SimOptions
    {
        /// <summary>1 for a ring one build: drops buildings, enemies and units of later rings.</summary>
        public int MaxRing = 3;
        /// <summary>"desktop" or "web": which block of limits.json to use.</summary>
        public string Profile = "desktop";
        /// <summary>FTT-365, the fog retired (his word, 27 Nov: no fog anymore): no effect; kept while tests and tools still set it.</summary>
        public bool IgnoreFog;
        /// <summary>Tools only: the Hearthfire cannot go out, so a run always plays every night (to test the late nights).</summary>
        public bool FireCannotGoOut = false;
        /// <summary>
        /// Tools only (23 Nov, the concept learner trains "with the hero as an extra"): the hero starts no attack and deals no damage; he still
        /// walks, builds, repairs and carries, and can be hit. Off in the game; set only by the headless bot runs.
        /// </summary>
        public bool HeroDoesNotAttack = false;
        /// <summary>Tools only (the difficulty bench): nights played after the last one before the run is won, in the last season, the waves growing as after the last listed night.</summary>
        public int ExtraNights = 0;
        /// <summary>Tools and tests: the core's level at the start, 0 for the first.</summary>
        public int StartLevel = 0;
        /// <summary>Play content/tutorial.json: its pile and pieces on this map, its steps in place of the calendar and the waves.</summary>
        public bool Tutorial = false;
        /// <summary>12 Nov, the guided start: which game of tutorial.json's "games" to play (0 the first, -1 the file's "start"). Only with Tutorial.</summary>
        public int GuidedGame = -1;
        /// <summary>Or the guided game by id (guided-wood, first-night). Neither: the file's "start" game.</summary>
        public string GuidedId;
        /// <summary>World.CrowdSpacingScale from the start of the run, 0 for limits.json's. Not stored in a save: give Resume the same value.</summary>
        public float CrowdSpacingScale = 0f;

        /// <summary>A copy to change, so a new option is never lost on the way.</summary>
        /// <summary>16 Nov: the rules level the game starts on (0: today's). For tests of an older level: set before anything is laid or scheduled.</summary>
        [SaveAdded(8)] public int Rules = 0;
        /// <summary>18 Nov: ResumeState keeps the wave schedule saved in the state instead of the map's (old replays whose fixture map is not what he played).</summary>
        [SaveAdded(22)] public bool KeepSavedWaves;
        /// <summary>
        /// 19 Nov (content's bench, never the game): ResumeState of a state saved on this content (and this map, null: the map given) into
        /// today's content, which may only have gained rows at the end of its tables (new enemy kinds, new buildings) and new numbers.
        /// </summary>
        [NotSaved] public ContentSet SavedContent;
        [NotSaved] public MapData SavedMap;
        public SimOptions Clone() => (SimOptions)MemberwiseClone();
    }

    /// <summary>
    /// Hollowtide's simulation. The screen talks to it through two doors: Apply(command) in, State out, plus the events Tick() returns.
    /// Create it with Sim.Create(map, content, seed). Every Tick() is 1/20 s and allocates nothing.
    /// </summary>
    public sealed partial class Sim
    {
        public readonly World World;
        /// <summary>This game's own tricks and their state (GameHooks*.cs), the object the world calls at its hook points.</summary>
        public GameHooks Hooks => (GameHooks)World.Hooks;
        public readonly GameContent Content;
        public readonly MapData Map;
        public readonly State State;
        readonly EventBuffer events;
        readonly SimOptions options;

        // Calendar
        internal int day = 1;
        internal Phase phase = Phase.Day;
        internal int phaseTicksLeft;
        internal int seasonIndex;
        internal int speed = 1;
        internal Outcome outcome = Outcome.Running;

        // The Hearthfire
        internal int hearthfireId;
        internal int hearthfireLevel = 1;
        internal bool lit = true;
        internal bool fireImmortal;
        /// <summary>SimOptions.HeroDoesNotAttack, kept with the game: the hero holds his fire for good.</summary>
        [SaveAdded(28)] internal bool heroHoldsFire;

        internal readonly List<Rift> rifts = new List<Rift>();
        internal readonly List<Ruin> ruins = new List<Ruin>();

        public static Sim Create(MapData map, ContentSet content, ulong seed, SimOptions options = null)
        {
            options = options ?? new SimOptions();
            int guidedRing = -1;
            if (options.Tutorial)
            {
                options = options.Clone();
                options.GuidedGame = TutorialPlan.Resolve(content.Tutorial, options.GuidedGame, options.GuidedId);
                options.GuidedId = null;
                guidedRing = TutorialPlan.RingOf(content.Tutorial, options.GuidedGame);
            }
            int ring = guidedRing >= 0 ? guidedRing : map.MaxRing;
            if (ring >= 0)
            {
                options = options.Clone();
                options.MaxRing = ring;
            }
            return new Sim(map, GameContent.Build(content, options.MaxRing, options.Profile), seed, options);
        }

        public static Sim Create(MapData map, GameContent content, ulong seed, SimOptions options = null)
            => new Sim(map, content, seed, options ?? new SimOptions());

        /// <summary>The map as a game plays it: the ring's patch, and for a guided game its own map and plan (the game's index in game).</summary>
        static MapData PrepareMap(MapData map, GameContent content, SimOptions options, out TutorialPlan tutorial, out int game)
        {
            tutorial = null; game = -1;
            map = map.WithRingPatch(content.RingPatch);
            if (!options.Tutorial) return map;
            tutorial = content.Tutorial ?? throw new ContentException("tutorial.json is missing");
            int g = options.GuidedGame;
            if (options.GuidedId != null || g < 0)                                          // the GameContent overload: resolve here
            {
                g = content.Guided.FindIndex(x => x.Id != null && x.Id == options.GuidedId);
                if (g < 0 && options.GuidedId != null) throw new ContentException($"tutorial.json has no guided game {options.GuidedId}");
                if (g < 0) g = Math.Max(0, content.GuidedStart);
            }
            if (g >= content.Guided.Count) throw new ContentException($"tutorial.json has no guided game {g}");
            if (content.Guided.Count > 0) tutorial = content.Guided[g];
            game = g;
            return map.ForTutorial(tutorial);
        }

        Sim(MapData map, GameContent content, ulong seed, SimOptions options)
        {
            map = PrepareMap(map, content, options, out tutorial, out int tg);
            if (options.Tutorial) tutGame = tg;
            Map = map;
            Content = content;
            startSeed = seed;
            Waves = map.Raw?["waves"] is JObject mapWaves ? content.ReadMapWaves(mapWaves, map.Name) : content.Waves;
            this.options = options;
            // The equilibrium world builds anywhere; so does a map with "buildAnywhere": true (13 Nov evening, the belt lab). Read from the map text, no new field.
            buildRadius = map.Endless != null || (map.Raw?["buildAnywhere"] is JToken anywhere && anywhere.Type == JTokenType.Boolean && (bool)anywhere) ? 0 : content.Hero.BuildRadius;
            OpeningFromMap(map, content, options);   // 19 Nov night: the plain game's own first steps ("opening")
            heroHoldsFire = options.HeroDoesNotAttack;
            fireImmortal = options.FireCannotGoOut || map.FireCannotGoOut || (Guided && !tutorial.CoreCanDie);
            World = new World(content.Tables, new WorldOptions
            {
                Origin = map.Origin, Width = map.Width, Height = map.Height, Seed = seed, PathCellSize = GameContent.TileSize,
            });
            World.Hooks = new GameHooks();   // this game's own tricks (GameHooks*.cs)
            if (options.Rules > 0) World.Rules = BeganRules = options.Rules;
            World.DawnBurns = Guided;   // 16 Nov: a guided game's nights end on a dawn that clears what is left (content's first night needs it since 3 shots an ammo)
            World.CrowdSpacingScale = options.CrowdSpacingScale > 0 ? options.CrowdSpacingScale : content.CrowdSpacing;
            World.PortalWidth = content.PortalWidth;
            World.SwordStaggerSeconds = content.Hero.SwordStaggerSeconds;
            events = new EventBuffer(content.Tables.Limits.MaxEvents);
            var t = content.Tables;

            // Refined pays double (11 Nov; 8 Nov a plank paid one wood): a plank pays two wood and a block two stone in any cost that asks for the raw.
            World.WoodItem = Content.Wood;
            World.StandInItem = Content.Tables.Items.Find("plank");
            if (World.StandInItem >= 0 && World.StandInItem == Content.Tables.RetiredItem) World.StandInItem = -1; // 15 Nov: one wood, no plank pays
            int stoneItem = Content.Tables.Items.Find("stone"), blockItem = Content.Tables.Items.Find("block");
            if (stoneItem >= 0 && blockItem >= 0) { World.RawItems = new[] { stoneItem }; World.RefinedItems = new[] { blockItem }; }
            foreach (var w in map.Water) World.Grid.MarkWater(w.Polygon, w.Freezes, w.River);
            foreach (var w in map.Water) foreach (var f in w.Fords) World.Grid.MarkFord(f);
            foreach (var mt in map.Mountains) World.Grid.MarkMountain(mt.Polygon);
            foreach (var fo in map.Forest) World.Grid.MarkForest(fo.Polygon);
            foreach (var (points, width) in map.Tracks) World.Grid.MarkTrack(points, width);
            World.Grid.TrackStepPct = Content.Tables.TrackStepPct;
            foreach (var bo in map.BeltOnly) World.Grid.MarkBeltOnly(bo.Polygon);
            foreach (var ds in map.DeadSoil) World.Grid.MarkDeadSoil(ds.Polygon);
            for (int i = 0; i < map.Plateaus.Count; i++)
            {
                World.Grid.MarkPlateau(map.Plateaus[i].Polygon, (byte)(i + 1), map.Plateaus[i].Height);
                foreach (var (ra, rb) in map.Plateaus[i].Ramps) World.Grid.MarkRamp(ra, rb, map.Plateaus[i].Polygon, map.Plateaus[i].SlopeRun, World.Rules >= World.RulesRampFootprint);   // rules 84: its footprint only
            }
            var groves = new Dictionary<string, int>();
            foreach (var n in map.Nodes)
            {
                int nk = t.NodeKinds.Find(n.Kind);
                if (nk < 0 || !content.NodeItem.TryGetValue(n.Kind, out int item)) throw new ContentException("map node of unknown kind " + n.Kind);
                int nid = World.AddNode(nk, item, n.Pos, n.Radius, n.Amount, n.Purity);
                // Regrowth from nodes.json; without it, the woods keep the old seasons rule (woodsRegrowPerMinute) as their rate.
                float rate = 0, max = 0;
                if (content.NodeRegrow.TryGetValue(n.Kind, out var rg)) { rate = rg.perSecond; max = rg.max; }
                else if (nk == content.WoodsNodeKind) foreach (var se in content.Calendar.Seasons) rate = Math.Max(rate, se.WoodsRegrowPerMinute / 60f);
                float sec = content.NodeSeconds.TryGetValue(n.Kind, out float s0) ? s0 : 0f;
                // 1 Dec (his words, the two rifts: "the output to be double but still need 4 trees to be infinite during summer ... tweak some
                // numbers without triggering a rebuild"): a map's own "nodeKinds" row for a kind ({"woods": {"secondsPerItem", "regrowPerSecond",
                // "maxAmount"}}) replaces those numbers of nodes.json on that map; live rows carry it ("map_nodes", Catalog.Live.cs).
                if (map.Raw?["nodeKinds"]?[n.Kind] is JObject own)
                {
                    rate = J.F(own, "regrowPerSecond", rate); max = J.F(own, "maxAmount", max); sec = J.F(own, "secondsPerItem", sec);
                }
                World.Nodes.TryResolve(nid, out int nslot);
                World.Nodes.items[nslot].RegrowPerSecond = rate;
                World.Nodes.items[nslot].MaxAmount = max > 0 ? max : n.Amount;
                if (sec > 0f) World.Nodes.items[nslot].SecondsPerItem = sec;
                if (n.Name != null && World.Blocks(nk))
                {
                    string gid = GroveOf(n.Name);
                    if (!groves.TryGetValue(gid, out int grove)) groves[gid] = grove = World.AddGrove();
                    World.JoinGrove(nid, grove);
                }
            }
            foreach (var r in map.Rifts) { rifts.Add(new Rift { Id = World.NewStaticId(), Name = r.Name, Pos = r.Pos, OpensNight = r.OpensNight }); World.RoadEnds.Add(r.Pos); if (r.WidthTiles > 0) World.SetPortalWidth(r.Pos, r.WidthTiles * GameContent.TileSize); }
            foreach (var r in map.Ruins) ruins.Add(new Ruin { Id = World.NewStaticId(), Name = r.Name, Pos = r.Pos, Reward = r.Reward });
            foreach (var kv in map.StartPile)
            {
                int item = t.Items.Find(kv.Key);
                if (item >= 0) World.AddToPile(item, kv.Value);
            }

            hearthfireId = World.AddBuilding(content.HearthfireKind, map.Hearthfire, 0, -1);
            World.SetGoal(hearthfireId);
            hearthfireLevel = Math.Max(1, Math.Min(options.StartLevel > 0 ? options.StartLevel : map.StartLevel, content.HearthfireLevels.Count));
            ApplyHearthfireLevel(silent: true);

            ApplySeason(silent: true);
            phaseTicksLeft = PhaseTicks(Phase.Day);
            World.Daylight = Map.Endless == null; batchSeconds = Content.SpawnBatchSeconds;
            WireWorld();

            PlacePrebuilt();
            MapSettings();   // 19 Nov night: the Range's lanes and flags
            World.ForgetClearedNodes();
            InitSpawnRates();
            SpawnWardens();
            SpawnHero(HeroHome);
            // 16 Nov, the abbey ("opensAtNight"): the game opens on night 0 with the base already standing; day 1 follows its dawn.
            bool opensAtNight = map.OpensAtNight && tutorial == null && map.Endless == null && !map.DayOnly;   // an opening (tutorial set) opens by day
            if (opensAtNight)
            {
                day = 0;
                gatheredNight = -1;   // 0 is "gathered on night 0": nothing has gathered
                SetPhase(Phase.Night);
                World.Daylight = false;
            }
            ScheduleDayWave();   // 16 Nov, rules 19: the first day's own waves (a game that opens by day; nothing on night 0)
            World.PileLog = events; // from here on every pile change is an event (the starting pile is not)
            State = new State(this);
            if (opensAtNight)
            {
                // 17 Nov (Yassine: "Replay this night" did nothing on the abbey's opening night): the game before night 0's first wave, kept
                // for RetryNight as the other nights keep their dusk (night trials goes on after the start, so it is taken here every time).
                openingState = SaveState();
                NightBegins();
                StartNight();
            }
            State.Refresh();
        }

        /// <summary>Ticks done since the start.</summary>
        public int TickCount => World.Tick;
        public Outcome Outcome => outcome;

        /// <summary>Advances one tick (1/20 s) and returns what happened, for sound and effects. Valid until the next Tick().</summary>
        public ReadOnlySpan<SimEvent> Tick()
        {
            // Drop what the last Tick already handed out; keep events raised by Apply since then (a building placed, an admin jump).
            events.DropFirst(returnedEvents);
            if (outcome != Outcome.Running || waitingRetry) { returnedEvents = events.Count; return events.Span; }   // waitingRetry: a night lost in trials, time stands

            HeroBeforeStep();
            HandOverToWorld();
            int tallyFrom = events.Count;
            if (Map.EndlessAmmo) KeepTowersFull();   // the Range
            World.Step(events);
            HeroAfterStep();
            GuardStep();        // 19 Nov night: DebugHeroGuard and DebugKeepHoppers
            try { BuildQueueStep(); }   // 17 Nov, rules 25: orders he has come within range of
            catch (Exception e) { Failed(new PlaceBelt(null), e); buildQueue?.Clear(); walkingToBuild = false; }   // one that throws drops the queue, never the game
            LeverStep();        // 17 Nov: the lever he was sent to pull
            if (!nightShrinks && Season.Name == Content.Hero.NightShrinkFrom) nightShrinks = true;
            HearthfireAfterStep();
            HealNearCore();
            RateStep();
            DayTrickleStep();
            RoamersStep();
            GatherStep();
            if (Guided) TutorialAfterStep();
            else
            {
                if (opening && !tutFinished) TutorialAfterStep();   // 19 Nov night: the opening's steps over the plain game
                if (outcome == Outcome.Running) CalendarAfterStep();
            }
            if (nightLive != null) TallyEvents(tallyFrom);
            if (!firstBossDown && Content.EmbersFirstBoss > 0) WatchFirstBoss(tallyFrom);
            WatchBossArrivals(tallyFrom);   // rules 75
            CountTowers(tallyFrom);         // the Range's counters
            if (!Guided && !(opening && !tutFinished)) AdviceStep();   // 1 Dec (his words: "don't display the other help while the quest is ongoing ... Wait for the tutorial to be over"): no advice card under an opening's steps
            HandOverToWorld();   // wallblow-edges: again after the calendar, so a tick that brought dawn or dusk is read with the new day's values
            State.Refresh();
            returnedEvents = events.Count;
            return events.Span;
        }

        int returnedEvents;

        /// <summary>
        /// What the world reads from the calendar: the strength of the night under way or coming (day n and night n share it), whether walls
        /// are shut (rules 116: no tower mends a wall at night), and the moon WallBlow speaks of (tonight's while a night runs, else the coming
        /// night's, dusk included). Before the step, which spawns and mends with them, and after the calendar, which may have just moved on.
        /// </summary>
        void HandOverToWorld()
        {
            World.SpawnStrength = NightStrength(day);
            World.WallsShut = WallsShutNow;
            World.MoonComing = phase == Phase.Night ? World.MoonTonight : ComingMoon();
        }

        /// <summary>The number of ticks the screen should run per frame at most (from limits.json).</summary>
        public int TicksPerFrameCap => Content.TicksPerFrameCap;

        /// <summary>A hash of everything that decides the outcome. Two runs with the same seed and commands give the same hash.</summary>
        public ulong Hash()
        {
            var h = StateHash.Start();
            World.AddToHash(ref h);
            for (int part = 0; part < GamePartNames.Length; part++) AddGamePart(part, ref h);
            foreach (var id in researched) h.Add(Content.Techs.IndexOf(FindTech(id))); // nothing when none bought, so older runs keep their hashes
            return h.Value;
        }

        /// <summary>The plank, which stands in for wood (-1 when the content has none).</summary>
        int plankItem => World.PaysStandIn;   // 17 Nov: none from rules 24

        static readonly string[] GamePartNames = { "clock", "fire", "hero", "rifts+ruins", "spawning", "tutorial" };

        void AddGamePart(int part, ref StateHash h)
        {
            switch (part)
            {
                case 0: h.Add(day); h.Add((int)phase); h.Add(phaseTicksLeft); h.Add(seasonIndex); h.Add((int)outcome); break;
                case 1: h.Add(hearthfireLevel); h.Add(lit); break;
                case 2: h.Add(heroUnitId); h.Add(activeRift); h.Add(gatheredNight); h.Add(releasedNight); h.Add(nightHeld); h.Add(slotItem[0]); h.Add(slotCount[0]); h.Add(slotItem[1]); h.Add(slotCount[1]); h.Add(heroRespawnTicks); h.Add(heroRecallTicks); h.Add((int)weapon); break;
                case 3: foreach (var r in rifts) h.Add(r.Open); foreach (var r in ruins) h.Add(r.Looted); break;
                case 4: h.Add(rateSpawned); h.Add(dayTrickleTicks); h.Add(World.SpawnStrength); break;
                case 5: h.Add(tutStep); h.Add(tutDoneTicks); h.Add(tutWaitTicks); break;
            }
        }

        /// <summary>
        /// For comparing two runs that part (the bridge against headless): one short hash per part of Hash(), in order, "name=xxxxxxxx" each. The
        /// first part that differs says where the runs part. Allocates: for tools only.
        /// </summary>
        public string HashReport()
        {
            var sb = new System.Text.StringBuilder();
            for (int part = 0; part < World.HashPartNames.Length; part++)
            {
                var h = StateHash.Start();
                World.AddHashPart(part, ref h);
                sb.Append(World.HashPartNames[part]).Append('=').Append((h.Value & 0xffffffffUL).ToString("x8")).Append(' ');
            }
            for (int part = 0; part < GamePartNames.Length; part++)
            {
                var h = StateHash.Start();
                AddGamePart(part, ref h);
                sb.Append(GamePartNames[part]).Append('=').Append((h.Value & 0xffffffffUL).ToString("x8")).Append(' ');
            }
            return sb.ToString().TrimEnd();
        }

        void End(Outcome o)
        {
            if (outcome != Outcome.Running) return;
            outcome = o;
            // 16 Nov, the abbey without end: the score, with what a tie needs (seconds held in the night lost, the fire at the dawn before).
            // 21 Nov: and the whole result the end screen shows, so the screens work nothing out.
            int cause = o == Outcome.Won ? -1 : World.GoalLastHitKind;
            runScore = new RunScore
            {
                NightsSurvived = nightsSurvived, SecondsInLastNight = phase == Phase.Night ? (TickCount - nightStartTick) * SimTime.Dt : 0f, FireHpAtLastDawn = fireHpAtLastDawn, Won = o == Outcome.Won,
                CauseKind = cause >= 0 ? Content.Tables.Enemies[cause].Name : null,
                EnemiesKilled = World.Stats.EnemiesKilled, BuildingsBuilt = World.Stats.BuildingsBuilt, SecondsPlayed = TickCount * SimTime.Dt,
            };
            events.Add(o == Outcome.Won ? (int)EventType.RunWon : (int)EventType.RunLost, 0, 0, 0, 0, Map.Hearthfire);
        }
    }
}
