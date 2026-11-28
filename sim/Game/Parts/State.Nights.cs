using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>Where the swarm will walk from one rift. Known: always true since FTT-365 retired the fog.</summary>
    public sealed class EnemyRoadView
    {
        public int RiftId;
        public bool Open, Known;
        /// <summary>Tile centres from the rift to the core, in walking order. It runs through a wall when breaking it is quicker. Empty when no way leads there.</summary>
        public readonly List<Vec2> Points = new List<Vec2>(512);
    }

    /// <summary>One kind of enemy the coming night sends.</summary>
    public sealed class NightGroup
    {
        public int Enemy;
        public string Kind;
        /// <summary>How many come in all, over every open rift.</summary>
        public int Count;
        /// <summary>The batches each rift splits them into, and the seconds between two batches.</summary>
        public int Groups;
        public float SecondsApart;
        public bool Boss;
    }

    public sealed partial class State
    {
        public IReadOnlyList<Rift> Rifts => sim.rifts;
        /// <summary>One road per rift, for the kind that leads the coming night. Reused: copy to keep.</summary>
        public IReadOnlyList<EnemyRoadView> EnemyRoad => enemyRoad;

        /// <summary>Counts up when any road was worked out again: redraw only then.</summary>
        public int EnemyRoadVersion { get; private set; }
        /// <summary>The coming night's groups, listed whether or not an outpost sees the rifts. Empty when none is coming. Reused: copy to keep.</summary>
        public IReadOnlyList<NightGroup> NextNight => nextNight;
        /// <summary>16 Nov, night trials: the last night's result (null until a night ends in trials), kept until the next one ends.</summary>
        public NightResult NightResult => sim.nightResult;
        /// <summary>16 Nov, rules 19: the enemies of the night still alive plus those still to come; -1 by day.</summary>
        public int NightEnemiesLeft { get { if (sim.phase != Phase.Night) return -1; int n = sim.World.PendingSpawns; var e = sim.World.Enemies; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !sim.Content.Tables.Enemies[e.kind[s]].Stationary && (e.HomeRadius[s] <= 0 || e.Gathering[s])) n++; return n; } }
        /// <summary>16 Nov (ui's day warning): by day, the day wave's enemies still out plus those still to come (guards and nests left out); -1 by night or when none is on.</summary>
        public int DayAttackLeft { get { if (sim.phase != Phase.Day) return -1; int n = sim.World.PendingSpawns; var e = sim.World.Enemies; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !sim.Content.Tables.Enemies[e.kind[s]].Stationary && (e.HomeRadius[s] <= 0 || e.Gathering[s])) n++; return n > 0 ? n : -1; } }
        /// <summary>Seconds before the cap ends the night under way; -1 by day.</summary>
        public float NightCapSecondsLeft => sim.phase == Phase.Night ? sim.phaseTicksLeft * SimTime.Dt : -1f;
        /// <summary>What is still to come out (by night or day): each spawn job, its rift index (-1 none), enemy kind, count and seconds before its next one. Reused list.</summary>
        public IReadOnlyList<(int rift, int kind, int count, float seconds)> ToCome
        {
            get
            {
                // 16 Nov (world: a NullReference after RetryNight): a restored State is built without its field initializers, so the scratch lists come lazily.
                var jobsScratch = this.jobsScratch ??= new List<(Vec2, int, int, float, int)>();
                var toCome = this.toCome ??= new List<(int, int, int, float)>();
                sim.World.PendingJobs(jobsScratch);
                toCome.Clear();
                foreach (var j in jobsScratch) toCome.Add((j.tag >= 1 && j.tag <= sim.rifts.Count ? j.tag - 1 : -1, j.kind, j.count, j.seconds));
                return toCome;
            }
        }
        [NotSaved] List<(Vec2 pos, int kind, int count, float seconds, int tag)> jobsScratch;
        [NotSaved] List<(int rift, int kind, int count, float seconds)> toCome;
        /// <summary>The last night that reached its cap: every enemy still out then (null until one does). A finding: see NightCapped.</summary>
        public IReadOnlyList<CapSurvivor> CapSurvivors => sim.capSurvivors;
        /// <summary>16 Nov: the size an enemy is drawn at by day and at night (limits.json enemyForms), for the guided step "night monsters are bigger".</summary>
        public float DaySize => sim.Content.Tables.DaySize;
        public float NightSize => sim.Content.Tables.NightSize;
        /// <summary>16 Nov: the run's score once it has ended (null before): nights survived, seconds held in the night lost, fire at the last dawn.</summary>
        public RunScore Score => sim.runScore;
        /// <summary>Nights survived so far (the score while the run goes on).</summary>
        public int NightsSurvived => sim.nightsSurvived;
        /// <summary>The attempt of the night under way, or of the last one played (1 the first): "Night 3, try 2".</summary>
        public int NightAttempt => sim.nightAttempt;
        /// <summary>RetryNight would work now (trials on and the dusk of RetryTarget kept).</summary>
        public bool CanRetryNight => sim.CanRetryNight;
        /// <summary>17 Nov: the nights whose dusk this game keeps, oldest first: GotoNight goes to any of them (and to tonight's, before it begins).</summary>
        public List<int> KeptDusks => sim.KeptDusks();
        /// <summary>Night trials is on.</summary>
        public bool NightTrialsOn => sim.nightTrials;
        /// <summary>A night lost in trials: time stands until RetryNight.</summary>
        public bool WaitingRetry => sim.waitingRetry;
        /// <summary>That night's number, 0 when none is coming. Tonight until it starts, tomorrow's while one runs.</summary>
        public int NextNightNumber { get; private set; }

        /// <summary>The live spawn rate of each enemy kind, enemies a minute, indexed like EnemyKindName. Changed by DebugSetSpawnRate.</summary>
        public ReadOnlySpan<float> SpawnRates => sim.spawnRates;
        /// <summary>The live spawn rate of one kind by name (0 when unknown).</summary>
        /// <summary>The keep-spawning rates come out as one batch every this many seconds.</summary>
        public float SpawnBatchSeconds => sim.batchSeconds;
        public float SpawnRate(string kind) { int k = t.FindEnemy(kind); return k < 0 ? 0 : sim.spawnRates[k]; }
        /// <summary>The admin wave size (DebugWaveMultiplier): 1 is the content's waves.</summary>
        public float WaveMultiplier => sim.waveMultiplier;

        readonly List<EnemyRoadView> enemyRoad = new List<EnemyRoadView>();

        // Made up front: a night with more kinds than the last must not allocate.
        readonly List<NightGroup> nextNight = new List<NightGroup>(NightLines);
        readonly NightGroup[] nightLines = NewNightLines();
        const int NightLines = 16;

        static NightGroup[] NewNightLines()
        {
            var a = new NightGroup[NightLines];
            for (int i = 0; i < a.Length; i++) a[i] = new NightGroup();
            return a;
        }

        int nextNightOpen = -1, roadVersion = -1, roadKind = -1;
        /// <summary>16 Nov: the DebugSetNextNight count it last summed (Sim.nightCountsVersion).</summary>
        [SaveAdded(4)] int nextNightVersion = -1;
        float nextNightScale = -1;

        void RefreshNextNight()
        {
            int night = sim.ComingNight(), open = 0;
            for (int i = 0; i < sim.rifts.Count; i++) if (sim.Live(i, night)) open++;
            if (night == NextNightNumber && open == nextNightOpen && sim.waveMultiplier == nextNightScale && sim.nightCountsVersion == nextNightVersion) return;
            NextNightNumber = night; nextNightOpen = open; nextNightScale = sim.waveMultiplier; nextNightVersion = sim.nightCountsVersion;
            nextNight.Clear();
            if (night == 0) return;
            var rows = sim.ComingWave(night, out int boss);
            foreach (var e in rows) Line(e.Enemy, e.Count, e.Groups, e.SecondsApart, false);
            if (boss >= 0) Line(boss, 1, 1, 0, true);
        }

        void Line(int enemy, int count, int groups, float secondsApart, bool boss)
        {
            var l = nextNight.Count < NightLines ? nightLines[nextNight.Count] : new NightGroup();
            nextNight.Add(l);
            l.Enemy = enemy; l.Kind = t.Enemies[enemy].Name; l.Count = count; l.Groups = groups; l.SecondsApart = secondsApart; l.Boss = boss;
        }

        void RefreshEnemyRoad()
        {
            if (sim.TutorialRoad(out var start, out int runner))
            {
                // The tutorial's enemies come from its spawn place, not from a rift: that one road is theirs.
                if (enemyRoad.Count == 0) enemyRoad.Add(new EnemyRoadView());
                if (enemyRoad.Count > 1) enemyRoad.RemoveRange(1, enemyRoad.Count - 1);
                var only = enemyRoad[0];
                only.RiftId = 0; only.Open = sim.phase == Phase.Night; only.Known = true;
                if (sim.World.FlowVersion == roadVersion && runner == roadKind) return;
                roadVersion = sim.World.FlowVersion; roadKind = runner;
                (runner >= 0 ? sim.World.FieldAt(runner, sim.World.Grid.CellOf(start)) : sim.World.Flow).Trace(start, only.Points);
                EnemyRoadVersion++;
                return;
            }
            var rifts = sim.rifts;
            while (enemyRoad.Count < rifts.Count) enemyRoad.Add(new EnemyRoadView());
            for (int i = 0; i < rifts.Count; i++) { var v = enemyRoad[i]; v.RiftId = rifts[i].Id; v.Open = rifts[i].Open; v.Known = rifts[i].Known; }
            int kind = nextNight.Count > 0 ? nextNight[0].Enemy : -1;
            var world = sim.World;
            if (world.FlowVersion == roadVersion && kind == roadKind) return;
            roadVersion = world.FlowVersion; roadKind = kind;
            for (int i = 0; i < rifts.Count; i++) (kind >= 0 ? world.FieldAt(kind, world.Grid.CellOf(rifts[i].Pos)) : world.Flow).Trace(rifts[i].Pos, enemyRoad[i].Points);
            EnemyRoadVersion++;
        }
    }
}
