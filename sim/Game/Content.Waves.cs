using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/waves.json and a map's own waves: the nights and their rows.
    public sealed partial class GameContent
    {
        public WavesConfig Waves = new WavesConfig();

        /// <summary>A map's own "waves" key, in place of the ring's. Same rows as rings.json; growth stays the ring's unless the key sets it.</summary>
        internal WavesConfig ReadMapWaves(JObject waves, string mapName)
        {
            var w = new WavesConfig { NightlyGrowth = J.F(waves, "nightlyGrowth", Waves.NightlyGrowth), NightlyStrength = J.F(waves, "nightlyStrength", Waves.NightlyStrength), OneRiftPerNight = waves["oneRiftPerNight"] != null && (bool)waves["oneRiftPerNight"] };
            ReadNights(waves, Tables, null, w, "map " + mapName);
            if (waves["afterLastNight"] is JObject al)
            {
                string alRow = "map " + mapName + " afterLastNight"; w.AfterLast = new AfterLastNight { CountGrowth = Need(al, "countGrowth", alRow), StrengthGrowth = Need(al, "strengthGrowth", alRow), BossHpGrowth = Need(al, "bossHpGrowth", alRow), BossEvery = Math.Max(1, NeedInt(al, "bossEveryNights", alRow)) };
                if (al["bossPool"] is JArray pool)
                    foreach (JObject bp in pool)
                    {
                        int ek = Tables.FindEnemy(J.S(bp, "enemy"));
                        if (ek < 0) throw new ContentException($"map {mapName} afterLastNight names unknown boss {J.S(bp, "enemy")}");
                        w.AfterLast.BossPool.Add((ek, J.S(bp, "rift")));
                    }
            }
            if (waves["roamers"] is JArray roamers)
                foreach (JObject ro in roamers)
                {
                    string en = J.S(ro, "enemy");
                    int ek = Tables.FindEnemy(en);
                    if (ek < 0) continue; // a later ring's enemy: not in this build
                    w.Roamers.Add(new RoamerGroup { Enemy = ek, Count = J.I(ro, "count", 1), Rift = J.I(ro, "rift", 0), Radius = J.F(ro, "radiusTiles", 20) * TileSize });
                }
            if (waves["day"] is JObject day)
            {
                string en = J.S(day, "enemy");
                int ek = Tables.FindEnemy(en);
                if (ek < 0) throw new ContentException($"map {mapName} day waves name unknown enemy {en}");
                w.Day = new DayTrickle { Enemy = ek, Count = J.I(day, "count", 1), EverySeconds = J.F(day, "everySeconds", 60), FromNight = J.I(day, "fromNight", 1) };
            }
            return w;
        }

        /// <summary>16 Nov (RetryNight, SetNightWave): one night row as a map's waves.nights holds it (byRift, bosses, perRift or total, maxSeconds...). ContentException when it names what this build lacks.</summary>
        internal NightWaves ReadNightRow(string json, int night)
        {
            var row = JObject.Parse(json);
            row["night"] = night;
            var w = new WavesConfig();
            ReadNights(new JObject { ["nights"] = new JArray(row) }, Tables, null, w, "the wave given");
            return w.Nights[0];
        }

        /// <summary>The night rows of one waves block. An enemy of a later ring is skipped when enemies knows it; with no enemies list every name must be in this build.</summary>
        static void ReadNights(JObject wv, Tables t, JObject enemies, WavesConfig into, string where)
        {
            if (wv["nights"] is JArray nights)
                foreach (JObject n in nights)
                {
                    var nw = new NightWaves { Night = J.I(n, "night", into.Nights.Count + 1), BossRift = J.I(n, "bossRift", 0), MaxSeconds = J.F(n, "maxSeconds", 0f), EndsWhenClear = J.B(n, "endsWhenClear", false) };
                    if (n["perRift"] != null && n["total"] != null) throw new ContentException($"{where} night {nw.Night}: perRift or total, not both");
                    if (n["byRift"] is JObject br)
                    {
                        if (n["perRift"] != null || n["total"] != null) throw new ContentException($"{where} night {nw.Night}: byRift, perRift or total, only one");
                        nw.ByRift = new List<(string, WaveEntry)>();
                        foreach (var rp in br.Properties())
                            if (rp.Value is JArray rows)
                                foreach (JObject e in rows)
                                {
                                    int ek = t.FindEnemy(J.S(e, "enemy"));
                                    if (ek < 0) { if (enemies?[J.S(e, "enemy")] == null) throw new ContentException($"{where} names unknown enemy {J.S(e, "enemy")}"); continue; }
                                    nw.ByRift.Add((rp.Name, WaveRow(t, e, ek, where)));
                                }
                    }
                    if (n["day"] is JObject day && day["byRift"] is JObject dbr)
                    {
                        nw.Day = new List<(string, WaveEntry)>();
                        foreach (var rp in dbr.Properties())
                            if (rp.Value is JArray rows)
                                foreach (JObject e in rows)
                                {
                                    int ek = t.FindEnemy(J.S(e, "enemy"));
                                    if (ek < 0) { if (enemies?[J.S(e, "enemy")] == null) throw new ContentException($"{where} names unknown enemy {J.S(e, "enemy")}"); continue; }
                                    { var dr = WaveRow(t, e, ek, where); dr.EverySeconds = J.F(e, "everySeconds", 0); nw.Day.Add((rp.Name, dr)); }
                                }
                    }
                    if (n["bosses"] is JArray bosses)
                    {
                        nw.Bosses = new List<(int, string, float)>();
                        foreach (JObject b in bosses)
                        {
                            int ek = t.FindEnemy(J.S(b, "enemy"));
                            if (ek < 0) { if (enemies?[J.S(b, "enemy")] == null) throw new ContentException($"{where} names unknown boss {J.S(b, "enemy")}"); continue; }
                            nw.Bosses.Add((ek, J.S(b, "rift"), J.F(b, "hpScale", 1f)));
                        }
                    }
                    nw.Total = n["total"] != null;
                    if ((n["perRift"] ?? n["total"]) is JArray pr)
                        foreach (JObject e in pr)
                        {
                            string en = J.S(e, "enemy");
                            int ek = t.FindEnemy(en);
                            if (ek < 0)
                            {
                                if (enemies?[en] == null) throw new ContentException($"{where} names unknown enemy {en}");
                                continue; // a later ring than this build
                            }
                            nw.PerRift.Add(WaveRow(t, e, ek, where));
                        }
                    string boss = J.S(n, "boss");
                    if (boss != null) nw.Boss = t.FindEnemy(boss);
                    into.Nights.Add(nw);
                }
        }

        /// <summary>One row of a night's wave as written (ek: its enemy kind). 22 Nov, rules 96: "leaves" ("start", "with", "after"; WaveEntry.BreakOffTiles).</summary>
        static WaveEntry WaveRow(Tables t, JObject e, int ek, string where)
        {
            var row = new WaveEntry { Enemy = ek, Count = J.I(e, "count", 0), Groups = J.I(e, "groups", 1), SecondsApart = J.F(e, "secondsApart", 0), DelaySeconds = J.F(e, "delaySeconds", 0), Follows = J.S(e, "follows") is string fw ? t.FindEnemy(fw) : -1 };
            string leaves = J.S(e, "leaves") ?? WaveEntry.LeavesStart, enemy = J.S(e, "enemy");
            if (leaves != WaveEntry.LeavesStart && leaves != WaveEntry.LeavesWith && leaves != WaveEntry.LeavesAfterWord) throw new ContentException($"{where}: {enemy} leaves \"{leaves}\": start, with or after");
            if (leaves != WaveEntry.LeavesStart && e["follows"] == null) throw new ContentException($"{where}: {enemy} leaves {leaves}, which needs a follows (the kind it goes with or after)");
            if (e["breakOffTiles"] != null && leaves != WaveEntry.LeavesWith) throw new ContentException($"{where}: {enemy} writes breakOffTiles, which only a row that leaves with another reads");
            if (leaves == WaveEntry.LeavesWith) row.BreakOffTiles = J.F(e, "breakOffTiles", WaveEntry.DefaultBreakOffTiles);
            if (row.BreakOffTiles < 0) throw new ContentException($"{where}: {enemy} breakOffTiles below 0");
            row.LeavesAfter = leaves == WaveEntry.LeavesAfterWord;
            return row;
        }
    }
}
