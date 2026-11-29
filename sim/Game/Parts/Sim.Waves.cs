using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed partial class Sim
    {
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
            foreach (var n in Waves.Nights) if (n.Night == night && n.Strength > 0f) f *= n.Strength;   // 29 Nov: a night's own "strength" (year 2)
            return f;
        }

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
    }
}
