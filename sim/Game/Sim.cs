using System;
using System.Collections.Generic;
using Hollowtide.Core;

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
    }

    /// <summary>A spawn point of the Hollow.</summary>
    public sealed class Rift
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Open = true;
        /// <summary>The guard enemy that closes the rift when killed, or 0 (none in the content yet).</summary>
        public int WardenId;
        /// <summary>An outpost sees it, so its next wave is shown at dusk.</summary>
        public bool Visible;
        /// <summary>Tonight's wave from this rift, only filled while Visible (enemy kind, count).</summary>
        public readonly List<WaveEntry> NextWave = new List<WaveEntry>();
    }

    public sealed class Ruin
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Looted;
        public Dictionary<string, int> Reward;
    }

    /// <summary>
    /// Hollowtide's simulation. The screen talks to it through two doors: Apply(command) in, State out, plus the events Tick() returns.
    /// Create it with Sim.Create(map, content, seed). Every Tick() is 1/20 s and allocates nothing.
    /// </summary>
    public sealed partial class Sim
    {
        public readonly World World;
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

        internal readonly List<Rift> rifts = new List<Rift>();
        internal readonly List<Ruin> ruins = new List<Ruin>();

        public static Sim Create(MapData map, ContentSet content, ulong seed, SimOptions options = null)
        {
            options = options ?? new SimOptions();
            return new Sim(map, GameContent.Build(content, options.MaxRing, options.Profile), seed, options);
        }

        public static Sim Create(MapData map, GameContent content, ulong seed, SimOptions options = null)
            => new Sim(map, content, seed, options ?? new SimOptions());

        Sim(MapData map, GameContent content, ulong seed, SimOptions options)
        {
            map = map.WithRingPatch(content.RingPatch);
            Map = map;
            Content = content;
            this.options = options;
            fireImmortal = options.FireCannotGoOut;
            World = new World(content.Tables, new WorldOptions
            {
                Origin = map.Origin, Width = map.Width, Height = map.Height, Seed = seed,
                PlaceOnlyInRevealed = !options.IgnoreFog,
            });
            events = new EventBuffer(content.Tables.Limits.MaxEvents);
            var t = content.Tables;

            foreach (var w in map.Water) World.Grid.MarkWater(w.Polygon, w.Freezes);
            foreach (var n in map.Nodes)
            {
                int nk = t.NodeKinds.Find(n.Kind);
                if (nk < 0 || !content.NodeItem.TryGetValue(n.Kind, out int item)) throw new ContentException("map node of unknown kind " + n.Kind);
                World.AddNode(nk, item, n.Pos, n.Radius, n.Amount, n.Purity);
            }
            foreach (var r in map.Rifts) rifts.Add(new Rift { Id = World.NewStaticId(), Name = r.Name, Pos = r.Pos });
            foreach (var r in map.Ruins) ruins.Add(new Ruin { Id = World.NewStaticId(), Name = r.Name, Pos = r.Pos, Reward = r.Reward });
            foreach (var kv in map.StartPile)
            {
                int item = t.Items.Find(kv.Key);
                if (item >= 0) World.AddToPile(item, kv.Value);
            }

            hearthfireId = World.AddBuilding(content.HearthfireKind, map.Hearthfire, 0, -1);
            World.SetGoal(hearthfireId);
            World.Fog.Reveal(map.Hearthfire, map.StartRevealRadius);
            ApplyHearthfireLevel(silent: true);
            if (options.IgnoreFog) World.Fog.RevealAll();

            ApplySeason(silent: true);
            phaseTicksLeft = PhaseTicks(Phase.Day);
            World.Daylight = true;
            World.OnEnemyDied = OnEnemyDied;

            SpawnWardens();
            SpawnHero(map.Hearthfire + new Vec2(0, -3));
            State = new State(this);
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
            if (outcome != Outcome.Running) { returnedEvents = events.Count; return events.Span; }

            HeroBeforeStep();
            World.Step(events);
            HeroAfterStep();
            HearthfireAfterStep();
            if (outcome == Outcome.Running) CalendarAfterStep();
            State.Refresh();
            returnedEvents = events.Count;
            return events.Span;
        }

        int returnedEvents;

        /// <summary>The number of ticks the screen should run per frame at most (from limits.json).</summary>
        public int TicksPerFrameCap => Content.TicksPerFrameCap;

        /// <summary>A hash of everything that decides the outcome. Two runs with the same seed and commands give the same hash.</summary>
        public ulong Hash()
        {
            var h = StateHash.Start();
            World.AddToHash(ref h);
            h.Add(day); h.Add((int)phase); h.Add(phaseTicksLeft); h.Add(seasonIndex); h.Add((int)outcome);
            h.Add(hearthfireLevel); h.Add(lit);
            h.Add(heroUnitId); h.Add(heroStackItem); h.Add(heroStackCount); h.Add(heroRespawnTicks); h.Add((int)weapon);
            foreach (var r in rifts) h.Add(r.Open);
            foreach (var r in ruins) h.Add(r.Looted);
            return h.Value;
        }

        // ----- Hearthfire -----

        void HearthfireAfterStep()
        {
            ref Building hf = ref World.GoalRef;
            if (phase == Phase.Day && lit && hf.Hp < hf.MaxHp)
                hf.Hp = Math.Min(hf.MaxHp, hf.Hp + Content.HearthfireHealPerSecondByDay * SimTime.Dt);
            if (lit && hf.Hp <= 0 && !fireImmortal)
            {
                lit = false;
                events.Add((int)EventType.HearthfireOut, hearthfireId, 0, 0, 0, hf.Pos);
                End(Outcome.Lost);
            }
        }

        /// <summary>Wood the next level asks for from the pile, or 0 at the top level.</summary>
        internal int WoodToNextLevel => hearthfireLevel < Content.HearthfireLevels.Count ? Content.HearthfireLevels[hearthfireLevel].WoodToReach : 0;

        void ApplyHearthfireLevel(bool silent)
        {
            var l = Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1];
            World.UnitCap = l.UnitCap;
            World.Fog.Reveal(Map.Hearthfire, l.RevealRadius);
            if (!silent) events.Add((int)EventType.HearthfireLevel, hearthfireId, 0, hearthfireLevel, 0, Map.Hearthfire);
        }

        internal int UnitCap => World.UnitCap;
        internal float HearthfireRevealRadius => Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1].RevealRadius;

        void End(Outcome o)
        {
            if (outcome != Outcome.Running) return;
            outcome = o;
            events.Add(o == Outcome.Won ? (int)EventType.RunWon : (int)EventType.RunLost, 0, 0, 0, 0, Map.Hearthfire);
        }

        // ----- calendar and waves -----

        internal SeasonConfig Season => Content.Calendar.Seasons[seasonIndex];

        int PhaseTicks(Phase p)
        {
            var c = Content.Calendar;
            float sec = p == Phase.Day ? c.DaySeconds * Season.DayScale : p == Phase.Dusk ? c.DuskSeconds : c.NightSeconds * Season.NightScale;
            return Math.Max(1, (int)Math.Round(sec * SimTime.TicksPerSecond));
        }

        void CalendarAfterStep()
        {
            // Woods grow back slowly in the right season.
            if (Season.WoodsRegrow && Season.WoodsRegrowPerMinute > 0)
            {
                float add = Season.WoodsRegrowPerMinute / 60f * SimTime.Dt;
                var nodes = World.Nodes;
                for (int s = 0; s < nodes.High; s++)
                {
                    if (!nodes.IsAlive(s)) continue;
                    ref Node n = ref nodes.items[s];
                    if (n.Kind == Content.WoodsNodeKind && n.Remaining < n.Initial) n.Remaining = Math.Min(n.Initial, n.Remaining + add);
                }
            }

            phaseTicksLeft--;
            bool nightCleared = phase == Phase.Night && World.PendingSpawns == 0 && WalkingEnemies() == 0 && phaseTicksLeft < PhaseTicks(Phase.Night) - SimTime.TicksPerSecond;
            if (phaseTicksLeft > 0 && !nightCleared) return;

            switch (phase)
            {
                case Phase.Day:
                    SetPhase(Phase.Dusk);
                    PreviewWaves();
                    break;
                case Phase.Dusk:
                    SetPhase(Phase.Night);
                    StartNight();
                    break;
                case Phase.Night:
                    EndNight();
                    break;
            }
        }

        /// <summary>Dawn: the run is won after the last night, otherwise the next day starts (and maybe the next season).</summary>
        internal int nightsSurvived;

        void EndNight()
        {
            nightsSurvived++;
            World.ClearSpawnJobs(); // the wave is over: whoever has not come out yet stays in the rift
            if (day >= Content.Calendar.TotalNights) { End(Outcome.Won); return; }
            day++;
            int newSeason = Math.Min(Content.Calendar.Seasons.Count - 1, (day - 1) / Math.Max(1, Content.Calendar.NightsPerSeason));
            if (newSeason != seasonIndex)
            {
                seasonIndex = newSeason;
                ApplySeason(silent: false);
            }
            SetPhase(Phase.Day);
        }

        void SetPhase(Phase p)
        {
            phase = p;
            // The Hollow cannot stand sunlight: from dawn, every one still walking burns away within seconds.
            World.Daylight = p == Phase.Day;
            phaseTicksLeft = PhaseTicks(p);
            events.Add((int)EventType.PhaseChanged, 0, (int)p, day, 0, Map.Hearthfire);
        }

        void ApplySeason(bool silent)
        {
            World.LakesFrozen = Season.LakesFrozen;
            World.UnitSpeedScale = Season.UnitSpeedScale;
            World.BeltSpeedScale = Season.BeltSpeedScale;
            if (!silent) events.Add((int)EventType.SeasonChanged, 0, seasonIndex, day, 0, Map.Hearthfire);
        }

        int WalkingEnemies()
        {
            var e = World.Enemies;
            int n = 0;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && !Content.Tables.Enemies[e.kind[s]].Stationary) n++;
            return n;
        }

        /// <summary>Tonight's wave per rift: the listed counts, or the last listed night grown by nightlyGrowth per extra night.</summary>
        internal void WaveFor(int night, List<WaveEntry> into, out int boss, out int bossRift)
        {
            into.Clear();
            boss = -1; bossRift = 0;
            var nights = Content.Waves.Nights;
            if (nights.Count == 0) return;
            NightWaves found = null, last = null;
            foreach (var n in nights) { if (n.Night == night) found = n; if (last == null || n.Night > last.Night) last = n; }
            if (found != null)
            {
                foreach (var e in found.PerRift) into.Add(new WaveEntry { Enemy = e.Enemy, Count = e.Count });
                boss = found.Boss; bossRift = found.BossRift;
                return;
            }
            double grow = Math.Pow(Content.Waves.NightlyGrowth, Math.Max(0, night - last.Night));
            foreach (var e in last.PerRift) into.Add(new WaveEntry { Enemy = e.Enemy, Count = (int)Math.Round(e.Count * grow) });
        }

        void PreviewWaves()
        {
            foreach (var r in rifts)
            {
                r.Visible = r.Open && (Map.RiftsAlwaysVisible || OutpostSees(r.Pos));
                r.NextWave.Clear();
                if (!r.Visible) continue;
                WaveFor(day, r.NextWave, out _, out _);
                int closedNow = 0;
                foreach (var r0 in rifts) if (!r0.Open) closedNow++;
                if (closedNow > 0) foreach (var w in r.NextWave) w.Count = (int)Math.Round(w.Count * (1 + 0.5 * closedNow));
                events.Add((int)EventType.WavePreview, r.Id, 0, 0, 0, r.Pos);
            }
        }

        bool OutpostSees(Vec2 p)
        {
            if (Content.OutpostKind < 0) return false;
            var b = World.Buildings;
            float r2 = Content.OutpostSeesRiftWithin * Content.OutpostSeesRiftWithin;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && b.items[s].Kind == Content.OutpostKind && Vec2.DistSq(b.items[s].Pos, p) <= r2) return true;
            return false;
        }

        readonly List<WaveEntry> waveScratch = new List<WaveEntry>();

        void StartNight()
        {
            WaveFor(day, waveScratch, out int boss, out int bossRift);
            // Every closed rift makes the open ones send half as many again (two rifts, one closed: the other sends 1.5 times).
            int closed = 0;
            foreach (var r0 in rifts) if (!r0.Open) closed++;
            if (closed > 0)
                for (int i = 0; i < waveScratch.Count; i++) waveScratch[i].Count = (int)Math.Round(waveScratch[i].Count * (1 + 0.5 * closed));
            float over = Content.Waves.SpawnOverSeconds;
            for (int i = 0; i < rifts.Count; i++)
            {
                var r = rifts[i];
                if (!r.Open) continue;
                int total = 0;
                foreach (var e in waveScratch)
                {
                    World.AddSpawnJob(r.Pos, e.Enemy, e.Count, over, i + 1);
                    total += e.Count;
                }
                if (boss >= 0 && bossRift == i) { World.AddSpawnJob(r.Pos, boss, 1, 0, i + 1); total++; }
                events.Add((int)EventType.WaveStarted, r.Id, 0, total, 0, r.Pos);
            }
        }

        /// <summary>One guard (the enemy kind marked guardsRift in content) sits on each rift. Killing it closes that rift for good.</summary>
        void SpawnWardens()
        {
            int k = Content.RiftGuardKind;
            if (k < 0) return;
            for (int i = 0; i < rifts.Count; i++)
                rifts[i].WardenId = World.SpawnEnemy(k, rifts[i].Pos, i + 1);
        }

        void OnEnemyDied(int id, int kind, int tag)
        {
            foreach (var r in rifts)
            {
                if (!r.Open || r.WardenId != id) continue;
                r.Open = false;
                events.Add((int)EventType.RiftClosed, r.Id, 0, 0, 0, r.Pos);
                bool allClosed = true;
                foreach (var o in rifts) if (o.Open) allClosed = false;
                if (allClosed) End(Outcome.Won);
            }
        }
    }
}
