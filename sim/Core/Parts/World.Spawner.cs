#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        // ----- the spawner -----

        const int MaxSpawnJobs = 64;
        readonly float[] jobX = new float[MaxSpawnJobs], jobY = new float[MaxSpawnJobs], jobInterval = new float[MaxSpawnJobs], jobTimer = new float[MaxSpawnJobs];
        readonly int[] jobKind = new int[MaxSpawnJobs], jobLeft = new int[MaxSpawnJobs], jobTag = new int[MaxSpawnJobs], jobDone = new int[MaxSpawnJobs];
        readonly float[] jobFaceX = new float[MaxSpawnJobs], jobFaceY = new float[MaxSpawnJobs];
        /// <summary>16 Nov: each job's hit point scale (0 or 1: none). Made on the first job that has one.</summary>
        [SaveAdded(4)] float[] jobHp;
        /// <summary>19 Nov, rules 52: each job's dome holder kind plus one its enemies keep under ("follows"), 0 none; null until a row asks.</summary>
        [SaveAdded(23)] int[] jobFollows;
        /// <summary>22 Nov, rules 96: each job's break-off distance in metres or WaitsForIt (World.Paces), 0 none; null until a row asks.</summary>
        [SaveAdded(28)] float[] jobPace;
        /// <summary>10 Nov, a wave gathering by day: each one out of the job waits within jobGather metres of the spot, and leaves releaseBase + n times releaseStep seconds after Releasing turns on.</summary>
        readonly float[] jobGather = new float[MaxSpawnJobs], jobRelBase = new float[MaxSpawnJobs], jobRelStep = new float[MaxSpawnJobs];
        /// <summary>The gathered enemies count down to their release while this is on (the game turns it on when their wave is let go).</summary>
        public bool Releasing;
        int jobCount;

        /// <summary>How wide a portal is, in world units.</summary>
        public float PortalWidth = 10f;

        /// <summary>15 Nov: a portal's own width (set from the map by the game at its start), by its centre; PortalWidth for one without.</summary>
        [SaveAdded(2)] readonly List<float> portalAtX = new List<float>(), portalAtY = new List<float>(), portalAtW = new List<float>();

        public void SetPortalWidth(Vec2 centre, float width) { portalAtX.Add(centre.x); portalAtY.Add(centre.y); portalAtW.Add(width); }

        public float PortalWidthAt(Vec2 centre)
        {
            for (int i = 0; i < portalAtX.Count; i++) if (Math.Abs(portalAtX[i] - centre.x) < 0.5f && Math.Abs(portalAtY[i] - centre.y) < 0.5f) return portalAtW[i];
            return PortalWidth;
        }

        /// <summary>The gap between two walkers side by side in a rank, and between ranks: a body and a little more.</summary>
        float RankSpacing(int kind) => Tables.Enemies[kind].Radius * 2f * 1.15f * Math.Max(0.5f, CrowdSpacingScale);

        /// <summary>
        /// Level 12 (15 Nov, Yassine: "organized huge groups", "they appear as they come out of the portal"): the rank a portal lays out across its
        /// width, clamped to the walkable floor at the portal (one near rock gets its full width shifted the open way): how far it reaches to each
        /// side of the centre and how many walk abreast.
        /// </summary>
        public void RankAcross(Vec2 centre, Vec2 facing, int kind, out float left, out float right, out int perRow, out float spacing)
        {
            var k = Tables.Enemies[kind];
            var across = new Vec2(-facing.y, facing.x);
            float want = PortalWidthAt(centre), margin = k.Radius + GroupClearance;
            var mouth = centre - facing * PortalNear;
            float l = k.Flies ? want : Math.Max(0f, FreeAlong(k, mouth, across * -1f, want) - margin);
            float r = k.Flies ? want : Math.Max(0f, FreeAlong(k, mouth, across, want) - margin);
            // As wide as wanted, centred where the floor allows: what one side lacks goes to the other.
            float half = want * 0.5f;
            left = Math.Min(l, half + Math.Max(0f, half - r));
            right = Math.Min(r, half + Math.Max(0f, half - l));
            spacing = RankSpacing(kind);
            perRow = Math.Max(1, (int)((left + right) / spacing) + 1);
        }

        /// <summary>Where the index-th of a group stands as it comes out: row by row from the portal's mouth, each row the rank's width. lane: its place across, -1 to 1.</summary>
        public Vec2 RankSpot(Vec2 centre, Vec2 facing, int index, int kind, out float lane)
        {
            RankAcross(centre, facing, kind, out float left, out float right, out int perRow, out float spacing);
            var across = new Vec2(-facing.y, facing.x);
            int col = index % perRow;
            float used = (perRow - 1) * spacing, start = -left + ((left + right) - used) * 0.5f;
            float off = start + col * spacing;
            float half = Math.Max(0.01f, (left + right) * 0.5f), mid = (right - left) * 0.5f;
            lane = Math.Max(-1f, Math.Min(1f, (off - mid) / half));
            return centre + across * off - facing * PortalNear;
        }

        /// <summary>Seconds for a group of this many to walk out of the portal row by row at its pace (level 12).</summary>
        public float RankSeconds(Vec2 centre, Vec2 facing, int kind, int count)
        {
            RankAcross(centre, facing, kind, out _, out _, out int perRow, out float spacing);
            int rows = (count + perRow - 1) / perRow;
            return rows * spacing / Math.Max(0.5f, Tables.Enemies[kind].Speed);
        }
        const float PortalNear = 1f, PortalFar = 4f;

        static float Frac(float v) => v - (float)Math.Floor(v);

        /// <summary>
        /// Where the index-th enemy of a portal starts: behind the plane through centre (facing points out of it), between PortalNear and PortalFar back,
        /// spread over the width by a fixed sequence, no dice. A spot it could not walk out of moves in toward the centre, and at worst is the centre.
        /// </summary>
        public Vec2 PortalSpot(Vec2 centre, Vec2 facing, int index, int kind)
        {
            if (Rules >= RulesGroups) { var rank = RankSpot(centre, facing, index, kind, out _); if (CanStartAt(kind, rank)) return rank; }
            int i = index % 1000;
            var across = new Vec2(-facing.y, facing.x);
            float off = (Frac(i * 0.618034f) - 0.5f) * PortalWidth, back = PortalNear + Frac(i * 0.754878f) * (PortalFar - PortalNear);
            for (int tries = 0; tries < 4; tries++)
            {
                var p = centre + across * off - facing * back;
                if (CanStartAt(kind, p)) return p;
                if (tries == 0) back = PortalNear; else off *= 0.5f;
            }
            return StartSpotNear(kind, centre);
        }

        /// <summary>
        /// The nearest place to p where this kind can start (open ground with a road, water for a swimmer), searching rings of tiles out to 16:
        /// a walker never starts in a river beside its spawn point (8 Nov, a ranged walker seen standing in one). p itself when nothing nearer is found.
        /// </summary>
        Vec2 StartSpotNear(int kind, Vec2 p)
        {
            if (CanStartAt(kind, p)) return p;
            int c0 = Grid.CellOf(p), cx = c0 % Grid.Width, cy = c0 / Grid.Width;
            for (int r = 1; r <= 16; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = cx + dx, y = cy + dy;
                        if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                        var at = Grid.CellCentre(y * Grid.Width + x);
                        if (!CanStartAt(kind, at)) continue;
                        if (!Tables.Enemies[kind].Flies && !Grid.Joined(c0, y * Grid.Width + x)) continue; // 11 Nov night: a start spot on the floor asked for
                        float d = Vec2.DistSq(at, p);
                        if (d < bestD) { bestD = d; best = y * Grid.Width + x; }
                    }
                if (best >= 0) return Grid.CellCentre(best);
            }
            return p;
        }

        /// <summary>One enemy out of a portal now, at PortalSpot, keeping its place across the width as its lane. Returns its id, or 0 when the store is full.</summary>
        public int SpawnAtPortal(int kind, Vec2 centre, Vec2 facing, int index, int tag)
        {
            var p = PortalSpot(centre, facing, index, kind);
            int id = SpawnEnemy(kind, p, tag);
            if (id == 0) return 0;
            Enemies.TryResolve(id, out int s);
            var across = new Vec2(-facing.y, facing.x);
            float off = (p.x - centre.x) * across.x + (p.y - centre.y) * across.y;
            Enemies.laneX[s] = across.x * off; Enemies.laneY[s] = across.y * off;
            if (Rules >= RulesGroups)
            {
                RankSpot(centre, facing, index, kind, out float lane);
                Enemies.laneFrac[s] = lane;
                if (Enemies.laneX[s] == 0 && Enemies.laneY[s] == 0) Enemies.laneX[s] = 1e-4f;   // the middle of the rank walks a lane too
            }
            return id;
        }

        bool CanStartAt(int kind, Vec2 p)
        {
            if (Tables.Enemies[kind].Flies) return true;
            if (!Grid.InMap(p)) return false;
            int c = Grid.CellOf(p);
            bool ground = !Grid.Solid(c, lakesFrozen) || (Tables.Enemies[kind].Swims != 0 && Grid.Swimmable(c));
            return ground && FieldAt(kind, c).Distance[c] != FlowField.Unreachable;
        }

        /// <summary>Spawns count enemies of a kind at a point, spread evenly over the given seconds. With a facing the point is a portal's centre: see PortalSpot.</summary>
        public void AddSpawnJob(Vec2 pos, int enemyKind, int count, float overSeconds, int tag, Vec2 facing = default, float gatherRadius = 0f, float releaseBase = 0f, float releaseStep = 0f, float hpScale = 1f, int follows = -1, float paceBreakOff = 0f)
        {
            if (count <= 0) return;
            if (jobCount == MaxSpawnJobs) throw new InvalidOperationException("too many spawn jobs at once");
            int j = jobCount++;
            if (hpScale != 1f && jobHp == null) jobHp = new float[MaxSpawnJobs];
            if (jobHp != null) jobHp[j] = hpScale;
            if (follows >= 0 && jobFollows == null) jobFollows = new int[MaxSpawnJobs];
            if (jobFollows != null) jobFollows[j] = follows + 1;
            if (paceBreakOff != 0f && jobPace == null) jobPace = new float[MaxSpawnJobs];
            if (jobPace != null) jobPace[j] = paceBreakOff;
            jobX[j] = pos.x; jobY[j] = pos.y; jobKind[j] = enemyKind; jobLeft[j] = count; jobTag[j] = tag;
            jobFaceX[j] = facing.x; jobFaceY[j] = facing.y; jobDone[j] = 0;
            jobGather[j] = gatherRadius; jobRelBase[j] = releaseBase; jobRelStep[j] = releaseStep;
            jobInterval[j] = count > 1 ? Math.Max(0f, overSeconds) / count : 0f;
            jobTimer[j] = 0f;
        }

        /// <summary>19 Nov night (content's trickle): count enemies one by one, evenly over overSeconds, the first startDelay from now; one spawn job.</summary>
        public void AddTrickle(Vec2 pos, int enemyKind, int count, float overSeconds, float startDelay, int tag, Vec2 facing)
        {
            int before = jobCount;
            AddSpawnJob(pos, enemyKind, count, overSeconds, tag, facing);
            if (jobCount > before) jobTimer[jobCount - 1] = startDelay;
        }

        /// <summary>
        /// A swarm: count enemies in this many groups, secondsApart between them, the first now. A group comes out whole in one tick, on one
        /// spot, so it walks as one, or with a facing out of a portal over overSeconds. What does not divide evenly goes with the first groups.
        /// </summary>
        /// <remarks>
        /// With gatherRadius (10 Nov, a wave gathering by day) every group comes out now, spread over overSeconds, and waits within gatherRadius of pos;
        /// once Releasing is on, group g leaves g times secondsApart later, its members releaseOver apart in all: the night's own schedule.
        /// </remarks>
        public void AddSpawnGroups(Vec2 pos, int enemyKind, int count, int groups, float secondsApart, int tag, int markGroup = -1, int markTag = 0, Vec2 facing = default, float overSeconds = 0f, float gatherRadius = 0f, float releaseOver = 0f, float startDelay = 0f, int follows = -1, float paceBreakOff = 0f)
        {
            groups = Math.Max(1, Math.Min(groups, Math.Max(1, count)));
            for (int g = 0; g < groups; g++)
            {
                int before = jobCount, n = count / groups + (g < count % groups ? 1 : 0);
                AddSpawnJob(pos, enemyKind, n, overSeconds, g == markGroup ? markTag : tag, facing, gatherRadius, startDelay + g * secondsApart, n > 1 ? releaseOver / n : 0f, follows: follows, paceBreakOff: paceBreakOff);
                if (jobCount > before && gatherRadius <= 0f) jobTimer[jobCount - 1] = startDelay + g * secondsApart;
            }
        }

        /// <summary>Enemies with this tag leave their road and walk to MarchPoint. 0: none.</summary>
        public int MarchTag;
        public Vec2 MarchPoint;

        /// <summary>Forgets every enemy still waiting to come out.</summary>
        public void ClearSpawnJobs() { jobCount = 0; }

        /// <summary>Everything still waiting to come out does so within overSeconds from now (a wave that was gathering, when it is let go).</summary>
        public void HurrySpawnJobs(float overSeconds)
        {
            for (int j = 0; j < jobCount; j++)
            {
                jobInterval[j] = jobLeft[j] > 1 ? Math.Max(0f, overSeconds) / jobLeft[j] : 0f;
                jobTimer[j] = Math.Min(jobTimer[j], jobInterval[j]);
            }
        }

        /// <summary>Forgets the enemies still waiting to come out with this tag (a closed spawn point's wave).</summary>
        public void ClearSpawnJobs(int tag)
        {
            int keep = 0;
            for (int j = 0; j < jobCount; j++)
            {
                if (jobTag[j] == tag) continue;
                jobX[keep] = jobX[j]; jobY[keep] = jobY[j]; jobKind[keep] = jobKind[j]; jobLeft[keep] = jobLeft[j]; jobTag[keep] = jobTag[j];
                jobInterval[keep] = jobInterval[j]; jobTimer[keep] = jobTimer[j];
                jobGather[keep] = jobGather[j]; jobRelBase[keep] = jobRelBase[j]; jobRelStep[keep] = jobRelStep[j];
                jobFaceX[keep] = jobFaceX[j]; jobFaceY[keep] = jobFaceY[j]; jobDone[keep] = jobDone[j];
                if (jobHp != null) jobHp[keep] = jobHp[j];
                if (jobFollows != null) jobFollows[keep] = jobFollows[j];
                if (jobPace != null) jobPace[keep] = jobPace[j];
                keep++;
            }
            jobCount = keep;
        }

        /// <summary>16 Nov (ui: what is still to come): every spawn job waiting, its point, kind, count left, seconds before its next one comes out and tag.</summary>
        public void PendingJobs(System.Collections.Generic.List<(Vec2 pos, int kind, int count, float seconds, int tag)> into)
        {
            into.Clear();
            for (int j = 0; j < jobCount; j++) if (jobLeft[j] > 0) into.Add((new Vec2(jobX[j], jobY[j]), jobKind[j], jobLeft[j], Math.Max(0f, jobTimer[j]), jobTag[j]));
        }

                /// <summary>Enemies still waiting to come out.</summary>
        public int PendingSpawns
        {
            get { int n = 0; for (int j = 0; j < jobCount; j++) n += jobLeft[j]; return n; }
        }

        void StepSpawner(EventBuffer events)
        {
            for (int j = 0; j < jobCount; j++)
            {
                jobTimer[j] -= SimTime.Dt;
                while (jobLeft[j] > 0 && jobTimer[j] <= 0f)
                {
                    int made;
                    if (jobFaceX[j] != 0 || jobFaceY[j] != 0) made = SpawnAtPortal(jobKind[j], new Vec2(jobX[j], jobY[j]), new Vec2(jobFaceX[j], jobFaceY[j]), jobDone[j], jobTag[j]);
                    else
                    {
                        float a = Rng.Range(0f, 6.2831853f), r = Rng.Range(0f, 0.5f);
                        made = SpawnEnemy(jobKind[j], StartSpotNear(jobKind[j], new Vec2(jobX[j] + DetMath.Cos(a) * r, jobY[j] + DetMath.Sin(a) * r)), jobTag[j]);
                    }
                    if (made == 0) { Stats.SpawnsDelayed++; break; }
                    OnEnemySpawned?.Invoke(made, jobTag[j]);   // 16 Nov: the game layer counts what each spawn point sent
                    if (jobHp != null && jobHp[j] > 0f && jobHp[j] != 1f && Enemies.TryResolve(made, out int hs)) { Enemies.hp[hs] *= jobHp[j]; Enemies.maxHp[hs] *= jobHp[j]; }   // 16 Nov: the job's hit point scale
                    if (jobGather[j] > 0 && Enemies.TryResolve(made, out int gs))
                    {
                        Enemies.homeX[gs] = jobX[j]; Enemies.homeY[gs] = jobY[j]; Enemies.homeR[gs] = jobGather[j]; Enemies.wanderIn[gs] = 0;
                        Enemies.gatherer[gs] = true;
                        Enemies.releaseIn[gs] = jobRelBase[j] + jobDone[j] * jobRelStep[j];
                    }
                    if (jobFollows != null && jobFollows[j] > 0) Follows(made, jobFollows[j] - 1);   // rules 52: this row follows that kind
                    if (jobPace != null && jobPace[j] != 0f) Paces(made, jobPace[j]);   // rules 96: and keeps pace with it
                    jobLeft[j]--;
                    jobDone[j]++;
                    jobTimer[j] += jobInterval[j];
                }
            }
            // Drop finished jobs, keeping the order of the rest.
            int w = 0;
            for (int j = 0; j < jobCount; j++)
            {
                if (jobLeft[j] <= 0) continue;
                if (w != j)
                {
                    jobX[w] = jobX[j]; jobY[w] = jobY[j]; jobKind[w] = jobKind[j]; jobLeft[w] = jobLeft[j];
                    jobTag[w] = jobTag[j]; jobInterval[w] = jobInterval[j]; jobTimer[w] = jobTimer[j];
                    jobGather[w] = jobGather[j]; jobRelBase[w] = jobRelBase[j]; jobRelStep[w] = jobRelStep[j];
                    jobFaceX[w] = jobFaceX[j]; jobFaceY[w] = jobFaceY[j]; jobDone[w] = jobDone[j];
                    if (jobHp != null) jobHp[w] = jobHp[j];
                    if (jobFollows != null) jobFollows[w] = jobFollows[j];
                    if (jobPace != null) jobPace[w] = jobPace[j];
                }
                w++;
            }
            jobCount = w;
        }

        /// <summary>Puts one enemy on the map now. Returns its id, or 0 when the store is full.</summary>
        /// <summary>Every enemy spawned from now on has its hp and its hits times this (the game sets it each night: nightly strength, 8 Nov night).</summary>
        public float SpawnStrength = 1f;
        /// <summary>Told each enemy a spawn job puts out: its id and the job's tag (the game layer's own numbering). Not saved: the game wires it.</summary>
        public Action<int, int> OnEnemySpawned;

        public int SpawnEnemy(int kind, Vec2 pos, int tag = 0)
        {
            var e = Enemies;
            if (!e.slots.TryAlloc(out int s, out int id)) return 0;
            var k = Tables.Enemies[kind];
            e.kind[s] = kind;
            e.x[s] = pos.x; e.y[s] = pos.y;
            float hpScale = EnemyHpScale > 0 ? EnemyHpScale : 1f;   // 18 Nov: a tuning knob from content, 0 (unset) is 1
            e.hp[s] = k.Hp * SpawnStrength * hpScale; e.maxHp[s] = k.Hp * SpawnStrength * hpScale; e.strength[s] = SpawnStrength;
            if (Rules >= RulesMoons) { float f = FormMul(s, 2); e.hp[s] *= f; e.maxHp[s] *= f; }   // 16 Nov: hit points of its form as it comes out (a moon's)
            e.facing[s] = 0; e.headX[s] = 1; e.headY[s] = 0;
            e.attackCooldown[s] = 0; e.spawnCooldown[s] = k.SpawnEverySeconds;
            e.burnLeft[s] = 0; e.burnDps[s] = 0; e.slowLeft[s] = 0; e.slowFactor[s] = 1f; e.freezeLeft[s] = 0; e.stunLeft[s] = 0;
            e.goalDistance[s] = float.MaxValue;
            e.state[s] = k.Stationary ? (byte)EnemyState.Idle : (byte)EnemyState.Walking;
            e.effects[s] = 0;
            e.targetId[s] = 0;
            e.tag[s] = tag;
            e.chaseId[s] = 0;
            e.stillFor[s] = 0; e.stillX[s] = pos.x; e.stillY[s] = pos.y;
            e.stuckFor[s] = 0; e.stuckX[s] = pos.x; e.stuckY[s] = pos.y;
            e.unstickLeft[s] = 0;
            e.landed[s] = false;
            e.carry[s] = -1; e.inWater[s] = false; e.diveIn[s] = 0;
            e.smashId[s] = 0;
            for (int f = 0; f < EnemyStore.FrozenMemory; f++) e.frozenTowers[s * EnemyStore.FrozenMemory + f] = 0;
            e.doomLeft[s] = 0;
            e.futile[s] = 0;
            e.pending[s] = 0;
            e.windup[s] = 0;
            e.fireArrowIn[s] = 0; e.drawLeft[s] = 0; e.drawTarget[s] = 0; e.shieldGone[s] = false; e.raiseIn[s] = k.RaiseEverySeconds; e.raised[s] = false; e.summonNext[s] = 0; e.nextSummon[s] = k.SummonEverySeconds > 0 && k.Summons.Length > 0 ? k.Summons[0] : -1; e.summonIn[s] = e.nextSummon[s] >= 0 ? k.SummonEverySeconds : 0; e.homeR[s] = 0; e.wanderIn[s] = 0; e.gatherer[s] = false; e.releaseIn[s] = 0;
            e.ignoreUnit[s] = 0; e.pace[s] = 1f; e.idleSummonIn[s] = k.IdleSummonEverySeconds;
            // 17 Nov, rules 21 (content: thirty archers loosed their first fire arrows in one volley): the first one waits a share of the cycle, spread by slot.
            if (Rules >= RulesArcherWalls && k.FireArrowEverySeconds > 0) e.fireArrowIn[s] = k.FireArrowEverySeconds * ((s * 37) % 100) / 100f;
            e.doomed[s] = tag < 0; // a negative tag spares it from daylight (admin spawns)
            e.laneX[s] = 0; e.laneY[s] = 0; e.laneFrac[s] = 0; e.laneTX[s] = float.NaN; e.laneTY[s] = float.NaN;
            e.retargetIn[s] = (s % SimTime.TicksPerSecond) * SimTime.Dt; // 12 Nov: a wave spawns in one tick; spread its hunters' once a second target search over the second
            e.abilityIn[s] = 0; // a breath, a charge or a crush as soon as something is in reach
            e.leapLeft[s] = 0;
            e.chargeLeft[s] = 0; e.chargeWall[s] = 0; e.backLeft[s] = 0; e.trampledUntil[s] = 0; e.trapHit[s] = 0;
            return id;
        }
    }
}
