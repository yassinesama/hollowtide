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
        /// <summary>Lets the sim place anywhere, ignoring the fog (tests and tools).</summary>
        public bool IgnoreFog = false;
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

    /// <summary>A spawn point of the Hollow.</summary>
    public sealed class Rift
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Open = true;
        /// <summary>16 Nov, the abbey: the first night it sends (the map's rifts[].opensNight); before it, it stays shut. 0: from the start.</summary>
        [SaveAdded(4)] public int OpensNight;
        /// <summary>Its cell has been seen at least once. Until then the screen must not show it (never-seen fog hides everything).</summary>
        public bool Known;
        /// <summary>The guard enemy that closes the rift when killed, or 0 (none in the content yet).</summary>
        public int WardenId;
        /// <summary>An outpost sees it, so its next wave is shown at dusk.</summary>
        public bool Visible;
        /// <summary>Tonight's wave from this rift, only filled while Visible (enemy kind, count).</summary>
        public readonly List<WaveEntry> NextWave = new List<WaveEntry>();
    }

    /// <summary>16 Nov, the abbey without end: the score at the run's end. Nights survived first; on a tie, more seconds held in the night lost, then more fire at the last dawn.</summary>
    public sealed class RunScore
    {
        public int NightsSurvived, FireHpAtLastDawn;
        public float SecondsInLastNight;
        public bool Won;
        /// <summary>21 Nov, the end screen: the enemy kind whose hit last hurt the fire; null on a win or when no enemy ever hurt it.</summary>
        [SaveAdded(20)] public string CauseKind;
        /// <summary>21 Nov: World.Stats at the end (enemies killed, buildings the player finished; walls, belts and junctions not counted).</summary>
        [SaveAdded(20)] public int EnemiesKilled, BuildingsBuilt;
        /// <summary>21 Nov: rules seconds from the first tick to the end.</summary>
        [SaveAdded(20)] public float SecondsPlayed;
    }

    public sealed class Ruin
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Looted;
        /// <summary>Its cell has been seen at least once. Until then the screen must not show it.</summary>
        public bool Known;
        public Dictionary<string, int> Reward;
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
                PlaceOnlyInRevealed = !options.IgnoreFog,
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
                World.Nodes.TryResolve(nid, out int nslot);
                World.Nodes.items[nslot].RegrowPerSecond = rate;
                World.Nodes.items[nslot].MaxAmount = max > 0 ? max : n.Amount;
                if (content.NodeSeconds.TryGetValue(n.Kind, out float sec)) World.Nodes.items[nslot].SecondsPerItem = sec;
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
            if (options.IgnoreFog) World.Fog.RevealAll();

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
            UpdateSight();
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
            if (World.Tick % SightEveryTicks == 0) UpdateSight();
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
            if (!Guided) AdviceStep();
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

        /// <summary>11 Nov: the hero and the units within HealRadius of the core heal a little every tick; Units.Healing says who was.</summary>
        void HealNearCore()
        {
            var u = World.Units;
            float r2 = Content.HealRadius * Content.HealRadius, dt = SimTime.Dt;
            var core = Map.Hearthfire;
            for (int s = 0; s < u.High; s++)
            {
                u.healing[s] = false;
                if (!u.IsAlive(s) || u.hp[s] <= 0 || u.hp[s] >= u.maxHp[s]) continue;
                float dx = u.x[s] - core.x, dy = u.y[s] - core.y;
                if (dx * dx + dy * dy > r2) continue;
                if (!World.Reaches(core, new Vec2(u.x[s], u.y[s]), ReachWay.Floor)) continue; // 11 Nov night: the fire's warmth stays on its own floor
                float rate = u.IdOf(s) == heroUnitId ? Content.HeroHealPerSecond : Content.UnitHealPerSecond;
                if (rate <= 0) continue;
                u.hp[s] = Math.Min(u.maxHp[s], u.hp[s] + rate * dt);
                u.healing[s] = true;
            }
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

        /// <summary>
        /// Night n's strength (8 Nov night): nightlyStrength to the power n minus 1, by repeated products (the same bits on every machine).
        /// Day n and the night after it are night n. Mountain hold's 1.06: night 1 is 1, night 6 is 1.34, night 12 is 1.90.
        /// </summary>
        internal float NightStrength(int night)
        {
            var lastListed = Waves.AfterLast != null ? LastListed() : null;
            if (Endless(night, lastListed)) return NightStrength(lastListed.Night) * DetMath.Pow(Waves.AfterLast.StrengthGrowth, night - lastListed.Night);   // 16 Nov: grown nights
            float f = 1f, s = Waves.NightlyStrength;
            for (int i = 1; i < night; i++) f *= s;
            return f;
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

        // ----- Hearthfire -----

        /// <summary>The current level's heal by day: each level writes its own "healPerSecondByDay" (its one home, 25 Nov); no level, no heal.</summary>
        internal float HealPerSecondByDay
        {
            get
            {
                var levels = Content.HearthfireLevels;
                if (hearthfireLevel >= 1 && hearthfireLevel <= levels.Count) return levels[hearthfireLevel - 1].HealPerSecondByDay;
                return 0;
            }
        }

        void HearthfireAfterStep()
        {
            ref Building hf = ref World.GoalRef;
            // 12 Nov: the fire goes out before the day heals it. Healed first, a fire brought to 0 by day (a straggler after dawn, a day raid)
            // was back above 0 before this check and the run never ended.
            if (lit && hf.Hp <= 0 && !fireImmortal && nightTrials && phase == Phase.Night && !waitingRetry)
            {
                // 16 Nov, night trials: a defeat gives the night's result and waits for RetryNight; the game is not over.
                NightEnds(lost: true);
                World.ClearSpawnJobs();
                waitingRetry = true;
                return;
            }
            if (lit && hf.Hp <= 0 && !fireImmortal && !waitingRetry)
            {
                lit = false;
                events.Add((int)EventType.HearthfireOut, hearthfireId, 0, 0, 0, hf.Pos);
                End(Outcome.Lost);
                return;
            }
            if (phase == Phase.Day && lit && hf.Hp < hf.MaxHp)
                hf.Hp = Math.Min(hf.MaxHp, hf.Hp + HealPerSecondByDay * SimTime.Dt);
        }

        /// <summary>The levels carry bills: growing pays the whole bill from the pile at once. Content with none spends wood alone.</summary>
        bool CoreHasBills
        {
            get
            {
                foreach (var l in Content.HearthfireLevels) if (l.ToNext.Count > 0) return true;
                return false;
            }
        }

        /// <summary>What the next level costs, one line per item; empty at the top.</summary>
        internal IReadOnlyList<(int item, int count)> CoreBill => Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1].ToNext;

        /// <summary>Sets the core's level from outside the bills (the admin panel, tests).</summary>
        internal void SetCoreLevel(int level)
        {
            hearthfireLevel = Math.Max(1, Math.Min(level, Content.HearthfireLevels.Count));
            ApplyHearthfireLevel(silent: false);
        }

        /// <summary>This core level or above is reached.</summary>
        internal bool LevelReached(int level) => hearthfireLevel >= level;

        /// <summary>Wood the next level asks for from the pile, or 0 at the top level.</summary>
        internal int WoodToNextLevel => hearthfireLevel < Content.HearthfireLevels.Count ? Content.HearthfireLevels[hearthfireLevel].WoodToReach : 0;

        void ApplyHearthfireLevel(bool silent)
        {
            var l = Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1];
            World.UnitCap = l.UnitCap;
            World.UnlockLevel = hearthfireLevel;
            if (!silent) UpdateSight();
            if (!silent) events.Add((int)EventType.HearthfireLevel, hearthfireId, 0, hearthfireLevel, 0, Map.Hearthfire);
        }

        internal int UnitCap => World.UnitCap;
        internal float HearthfireRevealRadius => Guided ? tutorial.SightRadius : Math.Max(Map.StartRevealRadius, Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1].RevealRadius);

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

        // ----- calendar and waves -----

        internal SeasonConfig Season => Content.Calendar.Seasons[seasonIndex];

        int PhaseTicks(Phase p)
        {
            var c = Content.Calendar;
            float sec = p == Phase.Day ? (World.Rules >= World.RulesDayByNight && c.DaySecondsBefore(day) is float byNight ? byNight : c.DaySeconds * Season.DayScale) : p == Phase.Dusk ? c.DuskSeconds : NightOf(day)?.MaxSeconds > 0 ? NightOf(day).MaxSeconds : c.NightSeconds * Season.NightScale;
            if (p == Phase.Night && World.Rules >= World.RulesNightClear && !Guided)   // 16 Nov, rules 19: the night lasts until cleared, the cap at most
                sec = NightOf(day)?.MaxSeconds > 0 ? Math.Min(NightOf(day).MaxSeconds, Content.NightCapSeconds) : Content.NightCapSeconds;
            return Math.Max(1, (int)Math.Round(sec * SimTime.TicksPerSecond));
        }

        void CalendarAfterStep()
        {
            // 19 Nov night (design, his words: "the night shouldn't start until they have things in place"): day 1 with an opening holds until its last step is done.
            dayHeld = opening && !tutFinished && phase == Phase.Day;
            if (dayHeld) return;
            // Regrowth runs in World once a second (each node's rate, times the season's RegrowMultiplier).
            phaseTicksLeft--;
            if (Map.DayOnly) { if (phaseTicksLeft <= 0) phaseTicksLeft = PhaseTicks(Phase.Day); return; } // the test bed's endless day
            bool nightCleared = phase == Phase.Night && World.PendingSpawns == 0 && WalkingEnemies() == 0 && phaseTicksLeft < PhaseTicks(Phase.Night) - SimTime.TicksPerSecond;
            if (phaseTicksLeft > 0 && !nightCleared) return;
            nightHeld = phase == Phase.Night && World.PhaseHeld();          // 10 Nov: dawn waits while a necromancer lives
            if (nightHeld) { phaseTicksLeft = 0; return; }
            nightCapped = phase == Phase.Night && !nightCleared && World.Rules >= World.RulesNightClear && !Guided;
            if (nightCapped) CapReport();

            switch (phase)
            {
                case Phase.Day:
                    SetPhase(Phase.Dusk);
                    ChooseRift();
                    if (gatheredNight == day) AnnounceRift(); // picked at dawn, told now as on any map
                    PreviewWaves();
                    break;
                case Phase.Dusk:
                    SetPhase(Phase.Night);
                    NightBegins();   // 16 Nov, night trials: the dusk kept for RetryNight, the night's counts begun
                    StartNight();
                    break;
                case Phase.Night:
                    EndNight();
                    break;
            }
        }

        /// <summary>The night whose dawn wins: the map's lastNight (16 Nov, the abbey), else the calendar's nights and any extra ones.</summary>
        internal int LastNight => Map.LastNight > 0 ? Map.LastNight : Content.Calendar.TotalNights + options.ExtraNights;

        /// <summary>The last listed night, or null.</summary>
        NightWaves LastListed()
        {
            NightWaves last = null;
            foreach (var n in Waves.Nights) if (last == null || n.Night > last.Night) last = n;
            return last;
        }

        /// <summary>16 Nov: a night past the last listed one on a map whose nights grow by afterLastNight.</summary>
        bool Endless(int night, NightWaves last) => Waves.AfterLast != null && last != null && last.ByRift != null && night > last.Night;

        [NotSaved] List<(int enemy, string rift, float hpScale)> bossScratch;   // scratch, never saved; lazy: a restored object gets no field initializers
        List<(int enemy, string rift, float hpScale)> BossScratch => bossScratch ??= new List<(int, string, float)>(4);

        /// <summary>The night's bosses past "boss": its own "bosses", or on a grown night the pool's turn (see AfterLastNight). Into list, cleared first.</summary>
        internal void BossesOf(int night, List<(int enemy, string rift, float hpScale)> list)
        {
            list.Clear();
            var own = NightOf(night);
            if (own != null) { if (own.Bosses != null) list.AddRange(own.Bosses); return; }
            var last = LastListed();
            if (!Endless(night, last)) return;
            var al = Waves.AfterLast;
            int i = night - last.Night;
            if (al.BossPool.Count == 0 || i % al.BossEvery != 0) return;
            int k = i / al.BossEvery - 1;
            var (enemy, rift) = al.BossPool[k % al.BossPool.Count];
            float hand = 1f;
            int handNight = -1;
            foreach (var n in Waves.Nights)
                if (n.Bosses != null && n.Night > handNight)
                    foreach (var b in n.Bosses) if (b.enemy == enemy) { hand = b.hpScale; handNight = n.Night; }
            list.Add((enemy, rift, hand * DetMath.Pow(al.BossHpGrowth, k / al.BossPool.Count + 1)));
        }

        /// <summary>The map's or ring's row for this night, or null when it has none (a night past the list grows the last).</summary>
        NightWaves NightOf(int night)
        {
            if (OverrideOf(night) is NightWaves given) return given;
            foreach (var n in Waves.Nights) if (n.Night == night) return n;
            return null;
        }

        /// <summary>Dawn: the run is won after the last night, otherwise the next day starts (and maybe the next season).</summary>
        internal int nightsSurvived;

        /// <summary>16 Nov: the tick the night under way began, the fire's hit points at the last dawn, and the run's score once it ends (null before).</summary>
        [SaveAdded(6)] internal int nightStartTick, fireHpAtLastDawn;
        [SaveAdded(6)] internal RunScore runScore;

        /// <summary>The night is past its time and a necromancer still lives, so dawn waits (State.Clock.NightHeld).</summary>
        internal bool nightHeld;

        void EndNight()
        {
            NightEnds(lost: false);
            nightHeld = false;
            nightsSurvived++;
            activeRift = -1;
            World.ClearSpawnJobs(); // the wave is over: whoever has not come out yet stays in the rift
            fireHpAtLastDawn = (int)Math.Ceiling(World.Goal.Hp);
            if (day >= LastNight && Map.Endless == null && !Map.NoWin) { End(Outcome.Won); return; }   // 16 Nov: "noWin", the score is the nights survived
            day++;
            // 18 Nov: a sleeping rift wakes at the dawn of its first night (RiftWoke: Id the rift, Kind the side its monsters come in by, Pos the rift).
            for (int i = 0; i < rifts.Count; i++)
                if (rifts[i].Open && rifts[i].OpensNight == day && day > 1)
                    events.Add((int)EventType.RiftWoke, rifts[i].Id, RiftSide(i), day, 0, rifts[i].Pos);
            int perSeason = Math.Max(1, Content.Calendar.NightsPerSeason);
            int newSeason = Map.Endless != null
                ? ((day - 1) / perSeason) % Content.Calendar.Seasons.Count                 // endless: the seasons keep turning
                : Math.Min(Content.Calendar.Seasons.Count - 1, (day - 1) / perSeason);
            if (newSeason != seasonIndex)
            {
                seasonIndex = newSeason;
                ApplySeason(silent: false);
            }
            // 15 Nov, level 12: of the night's leftovers on the dead soil, ShelterPerRift a rift wait there for dusk; the rest burn like any in daylight.
            World.MoonTonight = Forms.Night;
            if (World.Rules >= World.RulesGroups && World.Rules < World.RulesMoons && Map.DeadSoil.Count > 0 && Map.Endless == null)   // 17: nobody burns at dawn, so nobody shelters
            {
                var at = new List<Vec2>();   // a local: a field would be saved state
                foreach (var r in rifts) at.Add(r.Pos);
                World.ShelterAtDawn(at, Content.ShelterPerRift, events);
            }
            SetPhase(Phase.Day);
            ScheduleDayWave();   // 16 Nov, rules 19: the day's own waves
        }

        void SetPhase(Phase p)
        {
            phase = p;
            // The Hollow cannot stand sunlight: from dawn, every one still walking burns away within seconds.
            World.Daylight = p == Phase.Day && Map.Endless == null; World.GarrisonCall = p == Phase.Day ? World.GarrisonIn : p == Phase.Dusk ? World.GarrisonStroll : World.GarrisonFight;   // FTT-323: in by day, out at dusk, fight at night
            World.WorkSlow = p == Phase.Night && World.Rules >= World.RulesNightWork ? Math.Max(1f, Content.Tables.NightWorkSlow) : 1f;   // rules 101
            phaseTicksLeft = PhaseTicks(p);
            events.Add((int)EventType.PhaseChanged, 0, (int)p, day, 0, Map.Hearthfire);
            if (p == Phase.Dusk) TellBossesAtDusk();   // rules 75: "<boss> is coming"
            else if (p == Phase.Day) bossTonight = -1;
            // 19 Nov, rules 56 (the full moon nights): at dusk the coming night's moon is told, for the howl and the big moon.
            if (p == Phase.Dusk && World.Rules >= World.RulesMoonRise)
            {
                int night = ComingNight() > 0 ? ComingNight() : day;
                byte moon = Map.MoonOf(night);
                if (moon == Forms.FullMoon || moon == Forms.BloodMoon)
                {
                    events.Add((int)EventType.FullMoonRose, 0, moon, night, 0, Map.Hearthfire);
                    bool blood = moon == Forms.BloodMoon && World.Rules >= World.RulesBloodAdvice && Content.AdviceBloodMoon != null;   // rules 77: the blood moon's own row
                    AdviseRow(blood ? Content.AdviceBloodMoon : Content.AdviceFullMoon, Map.Hearthfire, -1);   // rules 57: content's full_moon advice
                }
            }
        }

        void ApplySeason(bool silent)
        {
            World.LakesFrozen = Season.LakesFrozen;
            World.UnitSpeedScale = Season.UnitSpeedScale;
            World.BeltSpeedScale = Season.BeltSpeedScale * BeltTechScale;
            World.RegrowMultiplier = Season.RegrowMultiplier * TreeRegrowScale;
            if (!silent) events.Add((int)EventType.SeasonChanged, 0, seasonIndex, day, 0, Map.Hearthfire);
        }

        int WalkingEnemies()
        {
            var e = World.Enemies;
            int n = 0;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && !Content.Tables.Enemies[e.kind[s]].Stationary && (e.HomeRadius[s] <= 0 || e.Gathering[s])) n++; // day roamers are not the wave; the gathered are
            return n;
        }

        /// <summary>This game's nights: the map's own waves when it has them, else the ring's.</summary>
        /// 18 Nov (content tuning nights against his saved base): a resumed state takes them from the map it is resumed with (ResumeState), not the copy it was saved with.
        internal WavesConfig Waves;

        /// <summary>
        /// Tonight's wave for one rift (ordinal: its place among the open rifts): the listed counts, or the last listed night grown by nightlyGrowth per
        /// extra night. A "total" night splits each count over the open rifts, the remainder to the first ones.
        /// </summary>
        internal void WaveFor(int night, List<WaveEntry> into, out int boss, out int bossRift, int ordinal = 0, int rift = -1)
        {
            into.Clear();
            boss = -1; bossRift = 0;
            var nights = Waves.Nights;
            if (nights.Count == 0) return;
            NightWaves found = null, last = null;
            foreach (var n in nights) { if (n.Night == night) found = n; if (last == null || n.Night > last.Night) last = n; }
            found = OverrideOf(night) ?? found;   // 16 Nov: a wave given by RetryNight or SetNightWave
            float grown = 1f;
            bool endless = false;
            if (found == null && Endless(night, last)) { found = last; endless = true; grown = DetMath.Pow(Waves.AfterLast.CountGrowth, night - last.Night); }   // 16 Nov: past the last night, it grows
            if (found != null && found.ByRift != null)
            {
                // 16 Nov, the abbey's design: this rift's own rows, whole night for it (rift -1: none, the caller sums the rifts).
                boss = endless ? -1 : found.Boss; bossRift = found.BossRift;
                if (rift < 0) return;
                var own = found;
                if (endless)
                {
                    // 18 Nov (Yassine: a rift asleep until the first winter): past the last listed night each rift grows from its own last listed rows.
                    NightWaves mine = null;
                    foreach (var n in nights)
                        if (n.ByRift != null && (mine == null || n.Night > mine.Night))
                            foreach (var (name, _) in n.ByRift) if (name == rifts[rift].Name) { mine = n; break; }
                    if (mine != null && mine != last) { own = mine; grown = DetMath.Pow(Waves.AfterLast.CountGrowth, night - mine.Night); }
                }
                foreach (var (name, e) in own.ByRift) if (name == rifts[rift].Name) AddRow(into, e, endless ? (int)Math.Round(e.Count * grown) : e.Count);
                if (Map.NightCounts != null) foreach (var (n, enemy, count) in Map.NightCounts) if (n == night) SetNightCount(into, night, Content.Tables.FindEnemy(enemy), count, false, ordinal);
                if (nightCounts != null) foreach (var kv in nightCounts) if ((int)(kv.Key >> 16) == night) SetNightCount(into, night, (int)(kv.Key & 0xFFFF), kv.Value, false, ordinal);
                if (waveMultiplier != 1f) foreach (var e in into) e.Count = Math.Max(0, (int)Math.Round(e.Count * waveMultiplier));
                return;
            }
            if (found != null)
            {
                foreach (var e in found.PerRift) AddRow(into, e, e.Count);
                boss = found.Boss; bossRift = found.BossRift;
            }
            else
            {
                double grow = 1;
                for (int n = last.Night; n < night; n++) grow *= Waves.NightlyGrowth;
                foreach (var e in last.PerRift) AddRow(into, e, (int)Math.Round(e.Count * grow));
            }
            // 16 Nov, the abbey: the nights file, then the admin's "Next night" counts (DebugSetNextNight), each a whole night's count of one kind.
            if (Map.NightCounts != null) foreach (var (n, enemy, count) in Map.NightCounts) if (n == night) SetNightCount(into, night, Content.Tables.FindEnemy(enemy), count, (found ?? last).Total, ordinal);
            if (nightCounts != null) foreach (var kv in nightCounts) if ((int)(kv.Key >> 16) == night) SetNightCount(into, night, (int)(kv.Key & 0xFFFF), kv.Value, (found ?? last).Total, ordinal);
            // The admin wave size slider (DebugWaveMultiplier): every count of the night, the preview included. The boss stays one.
            if (waveMultiplier != 1f) foreach (var e in into) e.Count = Math.Max(0, (int)Math.Round(e.Count * waveMultiplier));
            if ((found ?? last).Total)
            {
                int open = SendingOn(night);
                foreach (var e in into) e.Count = e.Count / open + (ordinal < e.Count % open ? 1 : 0);
            }
        }

        /// <summary>16 Nov: DebugSetNextNight's counts, night in the high bits and the enemy kind in the low 16, each a whole night. Null until one is set.</summary>
        [SaveAdded(4)] SortedDictionary<long, int> nightCounts;
        /// <summary>Counts each DebugSetNextNight, so the coming night's summary is redone.</summary>
        [SaveAdded(4)] internal int nightCountsVersion;

        /// <summary>16 Nov ("Next night" in the admin panel): sets one kind's whole-night count for the coming night (ComingNight). 0 takes the kind out.</summary>
        internal Result SetNextNight(string enemy, int count, bool apply)
        {
            int k = Content.Tables.FindEnemy(enemy);
            if (k < 0 || k > 0xFFFF) return Result.Fail(Reasons.UnknownKind);
            if (count < 0 || count > 5000) return Result.Fail(Reasons.BadShape);
            int night = ComingNight();
            if (night <= 0) return Result.Fail(Reasons.NoNightComing);
            if (!apply) return Result.Success;
            (nightCounts = nightCounts ?? new SortedDictionary<long, int>())[((long)night << 16) | (uint)k] = count;
            nightCountsVersion++;
            if (phase == Phase.Dusk) PreviewWaves();   // the shown wave follows
            State.Refresh();
            return Result.Success;
        }

        /// <summary>
        /// One kind's whole-night count over this night's rows: the kind's row takes it (a second row of the kind goes to 0); a kind the night lacks
        /// gets a row with the groups and spacing it has on its nearest other night, else the night's first row's. On a per-rift night the count is
        /// shared over the rifts that send, as a total night is later.
        /// </summary>
        void SetNightCount(List<WaveEntry> into, int night, int enemy, int count, bool total, int ordinal)
        {
            if (enemy < 0) return;
            if (!total)
            {
                int open = SendingOn(night);
                count = count / open + (ordinal < count % open ? 1 : 0);
            }
            bool set = false;
            foreach (var e in into) if (e.Enemy == enemy) { e.Count = set ? 0 : count; set = true; }
            if (set || count <= 0) return;
            WaveEntry like = null;
            foreach (var n in Waves.Nights) foreach (var e in n.PerRift) if (e.Enemy == enemy) like = e;
            like = like ?? (into.Count > 0 ? into[0] : new WaveEntry());
            AddRow(into, like, count);
            into[into.Count - 1].Enemy = enemy;
        }

        /// <summary>The night's counts are a total over the rifts (no bonus for closed rifts: the open ones already share it all).</summary>
        /// <summary>A rift's place among the open rifts, in map order (who gets a total night's remainder).</summary>
        int OpenOrdinal(Rift rift)
        {
            int o = 0;
            for (int i = 0; i < rifts.Count; i++) { if (rifts[i] == rift) return o; if (RiftSends(i)) o++; }
            return 0;
        }

        /// <summary>The rift that sends tonight's wave on a oneRiftPerNight map, picked at dusk; -1 when every open rift sends (other maps, boss nights, by day).</summary>
        internal int activeRift = -1;
        int lastRift = -1, lastRiftRun;

        /// <summary>Does this rift send tonight: open, and the chosen one when one is chosen.</summary>
        internal bool RiftSends(int i) => Live(i) && (activeRift < 0 || activeRift == i);

        /// <summary>How many rifts send on this night (at least 1): tonight's pick on a oneRiftPerNight map, every live one on a later night.</summary>
        int SendingOn(int night)
        {
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (night == day ? RiftSends(i) : Live(i, night)) open++;
            return Math.Max(1, open);
        }

        /// <summary>Open, and its first night has come (16 Nov, rifts[].opensNight): night n's rifts, n being tonight by day and dusk.</summary>
        internal bool Live(int i, int night = -1) => rifts[i].Open && (night < 0 ? day : night) >= rifts[i].OpensNight;

        /// <summary>18 Nov (Yassine: the west rift sleeps until the first winter is over): a rift asleep until its first night (the map's rifts[].opensNight).</summary>
        public bool Dormant(int i) => i >= 0 && i < rifts.Count && rifts[i].Open && day < rifts[i].OpensNight;

        /// <summary>
        /// Dusk on a oneRiftPerNight map with two open rifts or more: one sends tonight, picked by the seeded roll among the open ones, but not the one
        /// that sent the last two nights. A boss night opens them all. RiftChosen tells the screen either way (Id -1: every rift).
        /// </summary>
        void ChooseRift(bool announce = true)
        {
            if (gatheredNight == day) return; // picked at dawn, when the wave started gathering on its dead soil
            activeRift = -1;
            if (!Waves.OneRiftPerNight || Map.Endless != null) return;
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i)) open++;
            if (open < 2) return;
            WaveFor(day, waveScratch, out int boss, out _);
            if (boss >= 0) { if (announce) AnnounceRift(); return; }
            int choices = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i) && !(i == lastRift && lastRiftRun >= 2)) choices++;
            int pick = Math.Min(choices - 1, (int)(World.Rng.Range(0f, 1f) * choices));
            for (int i = 0; i < rifts.Count; i++)
            {
                if (!Live(i) || (i == lastRift && lastRiftRun >= 2)) continue;
                if (pick-- == 0) { activeRift = i; break; }
            }
            lastRiftRun = activeRift == lastRift ? lastRiftRun + 1 : 1;
            lastRift = activeRift;
            if (announce) AnnounceRift();
        }

        /// <summary>RiftChosen for tonight's pick on a oneRiftPerNight map with two open rifts or more (Id -1: every rift, a boss night).</summary>
        void AnnounceRift()
        {
            if (!Waves.OneRiftPerNight || Map.Endless != null) return;
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i)) open++;
            if (open < 2) return;
            events.Add((int)EventType.RiftChosen, activeRift, 0, day, 0, activeRift >= 0 ? rifts[activeRift].Pos : Map.Hearthfire);
        }

        readonly List<WaveEntry> comingExtra = new List<WaveEntry>(WaveRows);
        readonly WaveEntry[] comingExtraRows = NewWaveRows();

        internal bool NightIsTotal(int night)
        {
            NightWaves found = null, last = null;
            foreach (var n in Waves.Nights) { if (n.Night == night) found = n; if (last == null || n.Night > last.Night) last = n; }
            found = OverrideOf(night) ?? found;
            if (found == null && Endless(night, last)) found = last;
            return ((found ?? last)?.Total ?? false) || found?.ByRift != null;   // a byRift night has its own counts per rift: no bonus for closed ones either
        }

        /// <summary>The admin wave size: 1 is the content's waves, 2 doubles every night's counts and the live spawn rates.</summary>
        internal float waveMultiplier = 1f;

        void PreviewWaves()
        {
            foreach (var r in rifts)
            {
                r.Visible = Live(rifts.IndexOf(r)) && (day <= 1 || Map.RiftsAlwaysVisible || OutpostSees(r.Pos)); // night 1 is always shown: the player has no outpost yet
                r.NextWave.Clear();
                if (!r.Visible || !RiftSends(rifts.IndexOf(r))) continue;
                WaveFor(day, r.NextWave, out _, out _, OpenOrdinal(r), rifts.IndexOf(r));
                int closedNow = 0;
                foreach (var r0 in rifts) if (!r0.Open) closedNow++;
                if (closedNow > 0 && !NightIsTotal(day)) foreach (var w in r.NextWave) w.Count = (int)Math.Round(w.Count * (1 + 0.5 * closedNow));
                events.Add((int)EventType.WavePreview, r.Id, 0, 0, 0, r.Pos);
            }
        }

        internal bool OutpostSees(Vec2 p)
        {
            if (Content.OutpostKind < 0) return false;
            var b = World.Buildings;
            float r2 = Content.OutpostSeesRiftWithin * Content.OutpostSeesRiftWithin;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && !b.items[s].Wrecked && !b.items[s].Rising && b.items[s].Kind == Content.OutpostKind && Vec2.DistSq(b.items[s].Pos, p) <= r2) return true;
            return false;
        }

        readonly List<WaveEntry> waveScratch = new List<WaveEntry>(WaveRows);
        const int WaveRows = 16;
        readonly WaveEntry[] waveRows = NewWaveRows();
        readonly WaveEntry[] comingRows = NewWaveRows();
        readonly List<WaveEntry> comingScratch = new List<WaveEntry>();

        /// <summary>The night the top strip talks about: tonight until it starts, tomorrow's while one runs. 0 when none is coming: the last night has started, or this game has no nights of its own (tutorial, endless map).</summary>
        internal int ComingNight()
        {
            if (Guided || Map.Endless != null) return 0;
            int night = phase == Phase.Night ? day + 1 : day;
            if (Map.NoWin) return night;   // 16 Nov: nights without end
            return night > (Map.LastNight > 0 ? Map.LastNight : Content.Calendar.TotalNights) ? 0 : night;
        }

        /// <summary>What ComingNight will send in all: the same sums as StartNight, for the rifts open now. Reused rows, valid until the next call.</summary>
        internal List<WaveEntry> ComingWave(int night, out int boss)
        {
            int open = 0, closed = 0;
            for (int i = 0; i < rifts.Count; i++) { if (Live(i, night)) open++; else if (!rifts[i].Open) closed++; }
            var byRift = NightOf(night) ?? (Endless(night, LastListed()) ? LastListed() : null);
            if (byRift?.ByRift != null)
            {
                // 16 Nov: the sum of every rift live that night, each with its own rows; the first of "bosses" when "boss" is not set.
                WaveFor(night, comingScratch, out boss, out _, 0, -1);
                int o = 0;
                for (int i = 0; i < rifts.Count; i++)
                {
                    if (!Live(i, night)) continue;
                    WaveFor(night, comingExtra, out _, out _, o++, i);
                    foreach (var e in comingExtra)
                    {
                        bool added = false;
                        foreach (var c in comingScratch) if (c.Enemy == e.Enemy) { c.Count += e.Count; added = true; break; }
                        if (!added) { AddRow(comingScratch, e, e.Count); }
                    }
                }
                if (boss < 0) { BossesOf(night, BossScratch); if (BossScratch.Count > 0) boss = BossScratch[0].enemy; }
                return comingScratch;
            }
            if (NightIsTotal(night))
            {
                // The night's total: the sum of every open rift's share.
                WaveFor(night, comingScratch, out boss, out _, 0);
                for (int o = 1; o < open; o++)
                {
                    WaveFor(night, comingExtra, out _, out _, o);
                    for (int i = 0; i < comingScratch.Count && i < comingExtra.Count; i++) comingScratch[i].Count += comingExtra[i].Count;
                }
                return comingScratch;
            }
            WaveFor(night, comingScratch, out boss, out _);
            // 11 Nov: on a oneRiftPerNight map one rift sends (both on a boss night), so the preview counts one, as ChooseRift does.
            int sending = Waves.OneRiftPerNight && Map.Endless == null && open >= 2 && boss < 0 ? 1 : open;
            foreach (var e in comingScratch) e.Count = (int)Math.Round(e.Count * (1 + 0.5 * closed)) * sending;
            return comingScratch;
        }

        static WaveEntry[] NewWaveRows()
        {
            var rows = new WaveEntry[WaveRows];
            for (int i = 0; i < rows.Length; i++) rows[i] = new WaveEntry();
            return rows;
        }

        /// <summary>One row of tonight's wave. The night's own list reuses its rows, so the tick that starts a night allocates nothing.</summary>
        void AddRow(List<WaveEntry> into, WaveEntry from, int count)
        {
            var pool = into == waveScratch ? waveRows : into == comingScratch ? comingRows : into == comingExtra ? comingExtraRows : null;
            var row = pool != null && into.Count < WaveRows ? pool[into.Count] : new WaveEntry();
            if (count > 0 && Content.EnemyCountScale > 0 && Content.EnemyCountScale != 1f) count = Math.Max(1, (int)Math.Ceiling(count * Content.EnemyCountScale));   // 18 Nov: limits.json enemyCountScale
            row.Enemy = from.Enemy; row.Count = count; row.Groups = from.Groups; row.SecondsApart = from.SecondsApart; row.DelaySeconds = from.DelaySeconds; row.Follows = from.Follows; row.BreakOffTiles = from.BreakOffTiles; row.LeavesAfter = from.LeavesAfter;
            into.Add(row);
        }

        // ----- live spawn rates (the endless map's block, the admin sliders) -----

        /// <summary>Enemies a minute per enemy kind, spawned evenly over time and round robin over the open rifts, day and night.</summary>
        internal float[] spawnRates;
        float[] rateTimers;
        int rateRift;
        internal int rateSpawned;

        void InitSpawnRates()
        {
            int n = Content.Tables.Enemies.Count;
            spawnRates = new float[n];
            rateTimers = new float[n];
            var en = Map.Endless;
            if (en == null || en.PerMinute <= 0) return;
            // The endless block as starting rates: breakerShare of perMinute to the breakers in the mix, the rest to the walkers, each by weight.
            float wBreak = 0, wWalk = 0;
            foreach (var (name, weight) in en.Mix)
            {
                int k = Content.Tables.FindEnemy(name);
                if (k < 0 || weight <= 0) continue;
                if (Content.Tables.Enemies[k].Breaker) wBreak += weight; else wWalk += weight;
            }
            float breakShare = wBreak <= 0 ? 0 : (wWalk <= 0 ? 1 : en.BreakerShare);
            foreach (var (name, weight) in en.Mix)
            {
                int k = Content.Tables.FindEnemy(name);
                if (k < 0 || weight <= 0) continue;
                bool br = Content.Tables.Enemies[k].Breaker;
                float groupShare = br ? breakShare : 1 - breakShare;
                float groupWeight = br ? wBreak : wWalk;
                spawnRates[k] += en.PerMinute * groupShare * weight / groupWeight;
            }
        }

        /// <summary>The rates are released as batches, so they come as a swarm and not a trickle: 30 a minute every 10 s is 5 at once.</summary>
        internal float batchSeconds;   // 25 Nov: waves.json "spawnBatchSeconds", set at the start
        float batchTimer;

        void RateStep()
        {
            if (Map.Endless != null && World.Tick < Map.Endless.FromMinute * 60f * SimTime.TicksPerSecond) return; // the endless swarm holds off till fromMinute
            batchTimer += SimTime.Dt;
            if (batchTimer < batchSeconds) return;
            batchTimer -= batchSeconds;
            for (int k = 0; k < spawnRates.Length; k++)
            {
                float rate = spawnRates[k] * waveMultiplier;
                if (rate <= 0) continue;
                rateTimers[k] += rate * batchSeconds / 60f;                                    // what is owed: the part under one waits for the next batch
                int batch = (int)rateTimers[k];
                if (batch == 0) continue;
                rateTimers[k] -= batch;
                int rift = -1;
                for (int tries = 0; tries < rifts.Count; tries++)
                {
                    int r = (rateRift + tries) % rifts.Count;
                    if (Live(r)) { rift = r; rateRift = r + 1; break; }
                }
                if (rift < 0) return;
                for (int n = 0; n < batch; n++)
                {
                    // A negative tag spares it from daylight: rate spawns come day and night.
                    if (World.SpawnAtPortal(k, rifts[rift].Pos, RiftFacing(rift), rateSpawned, -(rift + 1)) != 0) rateSpawned++;
                    else World.Stats.SpawnsDelayed++;
                }
            }
        }

        /// <summary>The way a rift's portal faces: straight at the core.</summary>
        internal Vec2 RiftFacing(int rift) => (Map.Hearthfire - rifts[rift].Pos).Normalized;

        int dayTrickleTicks, dayTrickleRift;

        /// <summary>A map's few enemies by day (WavesConfig.Day). The clock is daylight only, so it starts again each morning at what it had.</summary>
        /// <summary>The day roamers' tag: group i is -(RoamerTagBase + i), negative so daylight spares them.</summary>
        const int RoamerTagBase = 1000;

        /// <summary>
        /// Day roamers (10 Nov): once a second by day, each group is topped up to its count at its rift (an open one), each new one leashed to the
        /// rift by the group's radius. They stay at night and are not part of the wave (the night ends without them).
        /// </summary>
        void RoamersStep()
        {
            var groups = Waves.Roamers;
            if (groups.Count == 0 || Guided || phase != Phase.Day || World.Tick % SimTime.TicksPerSecond != 0) return;
            var e = World.Enemies;
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                if (g.Rift < 0 || g.Rift >= rifts.Count || !Live(g.Rift)) continue;
                int tag = -(RoamerTagBase + i), have = 0;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && e.tag[s] == tag) have++;
                for (; have < g.Count; have++)
                {
                    int id = World.SpawnAtPortal(g.Enemy, rifts[g.Rift].Pos, RiftFacing(g.Rift), have, tag);
                    if (id == 0) { World.Stats.SpawnsDelayed++; break; }
                    World.SetHome(id, rifts[g.Rift].Pos, g.Radius);
                    events.Add((int)EventType.EnemySpawned, id, g.Enemy, 0, 0, rifts[g.Rift].Pos);
                }
            }
        }

        void DayTrickleStep()
        {
            var d = Waves.Day;
            if (d == null || Guided || phase != Phase.Day || day < d.FromNight) return;
            if (++dayTrickleTicks < d.EverySeconds * SimTime.TicksPerSecond) return;
            dayTrickleTicks = 0;
            for (int tries = 0; tries < rifts.Count; tries++)
            {
                int r = (dayTrickleRift + tries) % rifts.Count;
                if (!Live(r)) continue;
                dayTrickleRift = r + 1;
                for (int n = 0; n < d.Count; n++)
                {
                    if (World.SpawnAtPortal(d.Enemy, rifts[r].Pos, RiftFacing(r), rateSpawned, -(r + 1)) != 0) rateSpawned++;
                    else World.Stats.SpawnsDelayed++;
                }
                return;
            }
        }

        /// <summary>The night whose wave is gathering, or gathered, by day on the dead soil (0: none yet), and the one already let go at dusk.</summary>
        internal int gatheredNight;
        int releasedNight;
        /// <summary>How near its spawn point a gathering enemy idles, and the share of the day over which the wave comes out.</summary>
        const float GatherRadius = 8f, GatherShareOfDay = 0.75f;
        /// <summary>Per rift, tonight's gathered total and boss (-1 none), told at dusk by WaveStarted.</summary>
        int[] gatherTotal = new int[0], gatherBoss = new int[0];

        bool Gathers => Map.DeadSoil.Count > 0 && Map.Endless == null && !Guided && World.Rules < World.RulesGroups;   // 15 Nov, level 12: nothing gathers by day, the wave walks out of the portal at dusk

        /// <summary>
        /// 10 Nov, the horde gathers by day: on a map with dead soil, from dawn (and from the start of day 1) tonight's wave comes out of its rift over
        /// three quarters of the day and idles on the dead soil on a short leash (it fights what comes within 8 m). The rift of a oneRiftPerNight map is
        /// picked at dawn but told only at dusk (State.Clock.ActiveRift shows it before). Totals are the night's as before.
        /// </summary>
        void GatherStep()
        {
            if (!Gathers || phase != Phase.Day || gatheredNight == day) return;
            World.Releasing = false;
            gatheredNight = day - 1; // so ChooseRift picks afresh
            ChooseRift(announce: false);
            gatheredNight = day;
            SpawnWave(PhaseTicks(Phase.Day) * SimTime.Dt * GatherShareOfDay, gather: true);
        }

        /// <summary>
        /// Nightfall: WaveStarted as on any map, and the gathered wave leaves the dead soil on the night's own schedule (group after group,
        /// secondsApart between them, each over the portal's seconds), so the night's pressure is as before. What had not come out by then follows.
        /// </summary>
        void ReleaseGathered()
        {
            if (gatheredNight != day || releasedNight == day) return;
            releasedNight = day;
            World.Releasing = true;
            World.HurrySpawnJobs(Content.PortalSpawnSeconds);
            for (int i = 0; i < rifts.Count && i < gatherTotal.Length; i++)
                if (RiftSends(i)) events.Add((int)EventType.WaveStarted, rifts[i].Id, gatherBoss[i], gatherTotal[i], 0, rifts[i].Pos);
        }

        void StartNight()
        {
            nightStartTick = TickCount;
            World.MoonTonight = Map.MoonOf(day);   // 16 Nov: a full or blood moon night
            if (Map.Endless != null) return; // the endless map has no nightly waves
            if (World.Rules >= World.RulesGroups) World.Releasing = true;   // level 12: the ones sheltered at dawn march first
            if (gatheredNight == day) { ReleaseGathered(); return; } // it came out by day and leaves on its schedule
            SpawnWave(Content.PortalSpawnSeconds, gather: false);
        }

        /// <summary>
        /// Tonight's wave out of every rift that sends. At night each group comes out over overSeconds, secondsApart after the last. Gathering
        /// (by day): every group comes out over overSeconds, waits on the dead soil, and keeps its night spacing for its release at dusk.
        /// </summary>
        void SpawnWave(float overSeconds, bool gather)
        {
            bool totalNight = NightIsTotal(day);
            // Every closed rift makes the open ones send half as many again (two rifts, one closed: the other sends 1.5 times); a total night is shared out instead.
            int closed = 0;
            foreach (var r0 in rifts) if (!r0.Open) closed++;
            if (gatherTotal.Length != rifts.Count) { gatherTotal = new int[rifts.Count]; gatherBoss = new int[rifts.Count]; }
            int boss = -1, bossRift = 0;
            for (int i = 0; i < rifts.Count; i++)
            {
                var r = rifts[i];
                gatherTotal[i] = 0; gatherBoss[i] = -1;
                if (!RiftSends(i)) continue;
                WaveFor(day, waveScratch, out boss, out bossRift, OpenOrdinal(r), i);
                if (closed > 0 && !totalNight)
                    for (int w = 0; w < waveScratch.Count; w++) waveScratch[w].Count = (int)Math.Round(waveScratch[w].Count * (1 + 0.5 * closed));
                int total = 0;
                foreach (var e in waveScratch)
                {
                    // 19 Nov, rules 52 (a composed attack): a row's own delay after the wave starts, and the dome it keeps under.
                    bool rows = World.Rules >= World.RulesWaveRows;
                    float delay = rows ? e.DelaySeconds : 0f;
                    int follows = rows ? e.Follows : -1;
                    float pace = follows < 0 ? 0f : e.LeavesAfter ? World.WaitsForIt : e.BreakOffTiles * World.Grid.CellSize;   // rules 96: when it sets off (WaveEntry.BreakOffTiles)
                    if (gather) World.AddSpawnGroups(r.Pos, e.Enemy, e.Count, e.Groups, e.SecondsApart, i + 1, facing: RiftFacing(i), overSeconds: overSeconds, gatherRadius: GatherRadius, releaseOver: Content.PortalSpawnSeconds, startDelay: delay, follows: follows, paceBreakOff: pace);
                    else if (World.Rules >= World.RulesGroups)   // level 12: each group walks out row by row at its own pace
                    {
                        int perGroup = (e.Count + Math.Max(1, e.Groups) - 1) / Math.Max(1, e.Groups);
                        World.AddSpawnGroups(r.Pos, e.Enemy, e.Count, e.Groups, e.SecondsApart, i + 1, facing: RiftFacing(i), overSeconds: World.RankSeconds(r.Pos, RiftFacing(i), e.Enemy, perGroup), startDelay: delay, follows: follows, paceBreakOff: pace);
                    }
                    else World.AddSpawnGroups(r.Pos, e.Enemy, e.Count, e.Groups, e.SecondsApart, i + 1, facing: RiftFacing(i), overSeconds: overSeconds, startDelay: delay, follows: follows, paceBreakOff: pace);
                    total += e.Count;
                }
                bool hasBoss = boss >= 0 && bossRift == i;
                if (hasBoss) { World.AddSpawnJob(r.Pos, boss, 1, 0, i + 1, RiftFacing(i), gather ? GatherRadius : 0f); total++; }
                BossesOf(day, BossScratch);
                foreach (var (bk, bossAt, scale) in BossScratch)
                    {
                        if (bossAt != r.Name) continue;   // 16 Nov ("bosses", and afterLastNight's pool): each out of its own rift, its hit points times hpScale
                        World.AddSpawnJob(r.Pos, bk, 1, 0, i + 1, RiftFacing(i), gather ? GatherRadius : 0f, hpScale: scale);
                        total++;
                        if (!hasBoss) { hasBoss = true; boss = bk; }
                    }
                gatherTotal[i] = total; gatherBoss[i] = hasBoss ? boss : -1;
                if (!gather) events.Add((int)EventType.WaveStarted, r.Id, hasBoss ? boss : -1, total, 0, r.Pos);
            }
        }

        /// <summary>"ends 1.4 m from kiln (id 12), nearest input socket north at (-26, 11)": helps a map author move a belt end onto a socket.</summary>
        string NearestSocketNote(Vec2 p, bool input, string verb)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < World.Buildings.High; s++)
            {
                if (!World.Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref World.Buildings.items[s];
                var gap = World.FootGap(b, p); float dx = gap.x, dy = gap.y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best < 0) return $"{verb} with no building on the map";
            ref readonly Building nb = ref World.Buildings.items[best];
            string name = Content.Tables.Buildings[nb.Kind].Name;
            var sockets = new List<Socket>();
            World.SocketsOf(best, sockets);
            string sock = $"it has no {(input ? "input" : "output")} socket";
            float sd = float.MaxValue;
            foreach (var so in sockets)
            {
                if (so.In != input) continue;
                float d = Vec2.Dist(so.Pos, p);
                if (d < sd) { sd = d; sock = $"nearest {(input ? "input" : "output")} socket {Sides.Names[so.Side]} at {so.Pos}{(so.Free ? "" : " (taken)")}"; }
            }
            return $"{verb} {bestD:0.0} m from {name} (id {nb.Id}), {sock}";
        }

        /// <summary>A tree's grove is its id without the last _number: woods_n_3 is grove woods_n, woods_wood_12_7 is woods_wood_12, woods_n is woods_n.</summary>
        internal static string GroveOf(string id)
        {
            int cut = id.LastIndexOf('_');
            if (cut <= 0 || cut == id.Length - 1) return id;
            for (int i = cut + 1; i < id.Length; i++) if (id[i] < '0' || id[i] > '9') return id;
            return id.Substring(0, cut);
        }

        /// <summary>Places the map's prebuilt list for free with the normal rules (snap, no overlap). Fails naming the entry that cannot go.</summary>
        /// <summary>19 Nov night: a tower's fill of one chosen ammo, its share of the hopper.</summary>
        void FillWith(int id, string kind, int i, string ammo, float share)
        {
            int item = Content.Tables.Items.Find(ammo);
            if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown ammo {ammo}");
            if (!World.Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref World.Buildings.items[s];
            var k = Content.Tables.Buildings[b.Kind];
            if (k.Role != BuildingRole.Tower || item >= k.FeedByItem.Length || k.FeedByItem[item] == null) throw new ContentException($"prebuilt buildings[{i}] {kind}: does not take {ammo}");
            int n = (int)Math.Round(k.HopperMax * Math.Max(0f, Math.Min(1f, share)));
            b.Stock[item] += n; b.StockTotal += n;
            if (n > 0) b.Ammo = item;
        }

        /// <summary>How many steps of this building's ladder lead up to its last step of this material; 0 when none is of it (or material 0).</summary>
        int StepsToMaterial(in Building b, int material)
        {
            var ladder = Content.Tables.Buildings[b.Kind].Tiers;
            int n = 0;
            for (int s = 0; ladder != null && s < ladder.Length; s++) if (material > 0 && ladder[s].Material == material) n = s + 1;
            return n;
        }

        /// <summary>19 Nov night: the start set's choices on a placed building: steps, focus, target rule, filter, paused.</summary>
        void PrebuiltChoices(Prebuilt p, int i, int id, string kind)
        {
            if (!World.Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref World.Buildings.items[s];
            // FTT-123: "steps" takes that many steps of its ladder, free, whatever they are made of. An older "level" (1 wood, 2 stone, 3 iron)
            // takes every step up to the last one of that material, the plain steps before it included; a kind with no such step stays as built.
            int take = 0;
            if (p.Steps != null && p.Steps.TryGetValue(i, out int steps)) take = steps;
            else if (p.Level != null && p.Level.TryGetValue(i, out int level)) take = StepsToMaterial(b, Math.Min(3, level) - 1);
            for (var tier = World.NextTier(b); tier != null && take > 0; tier = World.NextTier(b), take--) TakeTier(ref b, tier);
            if (p.Focus != null && p.Focus.TryGetValue(i, out string focus))
            {
                int code = FocusCode(focus);
                if (code < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown focus {focus}");
                b.FocusFirst = code;
            }
            if (p.Rule != null && p.Rule.TryGetValue(i, out string rule))
            {
                if (!Enum.TryParse(rule, true, out Hollowtide.Core.TargetRule tr)) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown rule {rule}");
                b.Rule = tr;
            }
            if (p.Filter != null && p.Filter.TryGetValue(i, out string filter))
            {
                int item = Content.Tables.Items.Find(filter);
                if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown filter item {filter}");
                World.SetFilter(id, item);
            }
            if (p.Paused != null && p.Paused.TryGetValue(i, out bool paused)) b.Paused = paused;
        }

        void PlacePrebuilt()
        {
            var p = Map.Prebuilt;
            if (p == null) return;
            var t = Content.Tables;
            bool fogRule = World.Options.PlaceOnlyInRevealed;
            World.Options.PlaceOnlyInRevealed = false;
            try
            {
                for (int i = 0; i < p.Buildings.Count; i++)
                {
                    var (kind, pos0, rot) = p.Buildings[i];
                    int k = t.FindBuilding(kind);
                    if (k < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown kind at this ring");
                    if (!LevelReached(t.Buildings[k].Level)) throw new ContentException($"prebuilt buildings[{i}] {kind}: needs core level {t.Buildings[k].Level}, this map starts at {hearthfireLevel}");
                    var pos = SnapBuilding(pos0, t.Buildings[k].Size);
                    string why = World.CheckBuilding(k, pos, out int node);
                    if (why != null) throw new ContentException($"prebuilt buildings[{i}] {kind} at {pos}: {why}");
                    int made = World.AddBuilding(k, pos, Rotation(rot), node);
                    if (p.Fill.TryGetValue(i, out float fill))
                    {
                        if (p.Ammo != null && p.Ammo.TryGetValue(i, out string ammo)) FillWith(made, kind, i, ammo, fill);
                        else World.FillTower(made, fill);
                    }
                    PrebuiltChoices(p, i, made, kind);
                    if (p.Rally.TryGetValue(i, out var rally) && World.Buildings.TryResolve(made, out int rs)) World.Buildings.items[rs].Rally = rally;
                    if (p.Item.TryGetValue(i, out string pick))
                    {
                        int item = t.Items.Find(pick);
                        if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown item {pick}");
                        if (t.Buildings[k].Role != BuildingRole.Unloader) throw new ContentException($"prebuilt buildings[{i}] {kind}: \"item\" is only for an unloader");
                        if (World.Buildings.TryResolve(made, out int us)) World.Buildings.items[us].UnloaderItem = item;
                    }
                }
                for (int i = 0; i < p.Splitters.Count; i++)
                {
                    var pos = SnapTile(p.Splitters[i].pos);
                    string why = World.CheckSplitter(pos);
                    if (why != null) throw new ContentException($"prebuilt splitters[{i}] at {pos}: {why}");
                    World.AddSplitter(pos, Rotation(p.Splitters[i].rotation));
                }
                // Every belt that cannot go is named at once (each with its reason), so a map is fixed in one pass.
                var bad = new List<string>();
                for (int i = 0; i < p.Belts.Count; i++)
                {
                    var pts = new List<Vec2>();
                    foreach (var q in p.Belts[i]) pts.Add(SnapTile(q));
                    string why = World.CheckBelt(pts, out _);
                    if (why != null)
                    {
                        string where = pts.Count == 0 ? "" : why == "no_output" ? ", " + NearestSocketNote(pts[0], false, "starts") : ", " + NearestSocketNote(pts[pts.Count - 1], true, "ends");
                        bad.Add($"prebuilt belts[{i}] from {(pts.Count > 0 ? pts[0].ToString() : "nowhere")} to {(pts.Count > 0 ? pts[pts.Count - 1].ToString() : "nowhere")}: {why}{where}");
                        continue;
                    }
                    World.AddBelt(pts);
                }
                if (bad.Count > 0) throw new ContentException(string.Join("; ", bad));
                if (p.Units != null)
                    for (int i = 0; i < p.Units.Count; i++)
                    {
                        // 16 Nov, the abbey: a unit already standing (its one mage), on the spot given, not counted against any barracks.
                        var (kind, at) = p.Units[i];
                        int uk = t.FindUnit(kind);
                        if (uk < 0) throw new ContentException($"prebuilt units[{i}] {kind}: unknown unit kind at this ring");
                        if (World.SpawnUnit(uk, at, at) == 0) throw new ContentException($"prebuilt units[{i}] {kind} at {at}: no room");
                    }
                for (int i = 0; i < p.Walls.Count; i++)
                {
                    var (from, to, kind, hp) = p.Walls[i];
                    int k = t.FindWall(kind);
                    if (k < 0) throw new ContentException($"prebuilt walls[{i}] {kind}: unknown kind at this ring");
                    var plan = new List<WallPiece>();
                    string why = World.PlanWall(k, World.Grid.SnapCorner(from), World.Grid.SnapCorner(to), -1, plan);
                    if (why != null) throw new ContentException($"prebuilt walls[{i}] {kind} from {from} to {to}: {why}");
                    foreach (var piece in plan)
                    {
                        if (!WallPieces.Lays(piece.Status)) continue;
                        if (piece.ReplacesWall != 0) World.Remove(piece.ReplacesWall, false, events); // a gate listed after the line it stands in
                        int id = World.AddWall(k, piece.From, piece.To);
                        if (hp > 0) World.SetWallHealth(id, hp);
                    }
                }
            }
            finally { World.Options.PlaceOnlyInRevealed = fogRule; }
        }

        const float WardenInFront = 1.6f; // clear of the portal's plane

        /// <summary>One guard (the enemy kind marked guardsRift in content) sits on each rift. Killing it closes that rift for good.</summary>
        void SpawnWardens()
        {
            int k = Content.RiftGuardKind;
            if (k < 0) return;
            for (int i = 0; i < rifts.Count; i++)
                rifts[i].WardenId = World.SpawnEnemy(k, rifts[i].Pos + RiftFacing(i) * WardenInFront, i + 1);
        }

        void OnEnemyDied(int id, int kind, int tag)
        {
            for (int ri = 0; ri < rifts.Count; ri++)
                if (rifts[ri].Open && rifts[ri].WardenId == id) CloseRift(ri);
        }

        /// <summary>
        /// Shuts a rift for good: no more waves from it, its unfinished wave stays inside, RiftClosed. Every rift shut wins (not on an endless map).
        /// Since 10 Nov content has no warden, so nothing in play closes a rift; the rule stays for a map or a mode that wants it.
        /// </summary>
        internal void CloseRift(int ri)
        {
            {
                var r = rifts[ri];
                if (!r.Open) return;
                r.Open = false;
                World.RoadEnds.Remove(r.Pos);
                r.Visible = false;
                r.NextWave.Clear();
                World.ClearSpawnJobs(ri + 1); // the rest of tonight's wave from it never comes
                events.Add((int)EventType.RiftClosed, r.Id, 0, 0, 0, r.Pos);
                bool allClosed = true;
                foreach (var o in rifts) if (o.Open) allClosed = false;
                if (allClosed && Map.Endless == null) End(Outcome.Won);
            }
        }
    }
}
