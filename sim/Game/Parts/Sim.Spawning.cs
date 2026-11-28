#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed partial class Sim
    {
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
    }
}
