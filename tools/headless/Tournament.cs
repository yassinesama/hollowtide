using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 13 Nov, the bot family tournament: each personality plays many seeds of each map, day 1 to night 12, the fire able to go out, several
    /// games at once across the cores. Everything written is counted in the game, nothing estimated. Output in tools/headless/out/<name>/:
    /// games.jsonl (one line per game), nights.jsonl (one line per game and night), runs.txt (how many games each personality played, the
    /// time, the hash). Same arguments, same files: each game is its own sim, and the lines are written sorted.
    ///
    ///   dotnet run -c Release --project tools/headless -- tournament --personalities optimiser,combiner --maps valley --seeds 1-20 --out small
    /// </summary>
    public static class Tournament
    {
        public static int Run(string contentDir, string[] args)
        {
            string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
            var names = Arg("--personalities", string.Join(",", Personality.Names)).Split(',');
            var maps = Arg("--maps", "valley,mountain-hold").Split(',');
            var seeds = Seeds(Arg("--seeds", "1-20"));
            int nights = int.Parse(Arg("--nights", "12"));
            int threads = int.Parse(Arg("--threads", Math.Max(1, Environment.ProcessorCount - 2).ToString()));
            string outName = Arg("--out", "tournament");
            string outDir = Path.Combine(HeadlessDir(), "out", outName);
            Directory.CreateDirectory(outDir);

            var jobs = new List<(string who, string map, ulong seed)>();
            foreach (var who in names) foreach (var map in maps) foreach (var seed in seeds) jobs.Add((who, map, seed));
            Console.WriteLine($"tournament: {names.Length} personalities, {maps.Length} maps, {seeds.Count} seeds: {jobs.Count} games on {threads} threads, to night {nights}");
            var results = new GameResult[jobs.Count];
            var clock = Stopwatch.StartNew();
            int done = 0;
            var content = new ThreadLocal<ContentSet>(() => ContentSet.FromDirectory(contentDir));
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var (who, map, seed) = jobs[i];
                try { results[i] = Play(contentDir, content.Value, who, map, seed, nights); }
                catch (Exception e) { results[i] = new GameResult { Who = who, Map = map, Seed = seed, Error = e.GetType().Name + ": " + e.Message }; }
                int n = Interlocked.Increment(ref done);
                if (n % 10 == 0 || n == jobs.Count) Console.WriteLine($"  {n}/{jobs.Count} games, {clock.Elapsed.TotalSeconds:0} s");
            });

            ulong hash = 1469598103934665603UL;
            var games = new StringBuilder();
            var perNight = new StringBuilder();
            foreach (var r in results.OrderBy(r => Array.IndexOf(names, r.Who)).ThenBy(r => r.Map, StringComparer.Ordinal).ThenBy(r => r.Seed))
            {
                games.AppendLine(r.GameJson());
                foreach (var n in r.Nights) perNight.AppendLine(r.NightJson(n));
                hash = (hash ^ r.SimHash) * 1099511628211UL;
            }
            File.WriteAllText(Path.Combine(outDir, "games.jsonl"), games.ToString());
            File.WriteAllText(Path.Combine(outDir, "nights.jsonl"), perNight.ToString());
            var runs = new StringBuilder();
            runs.AppendLine($"tournament {outName}: maps {string.Join(",", maps)}, seeds {Arg("--seeds", "1-20")}, to night {nights}, {threads} threads, {clock.Elapsed.TotalSeconds:0} s wall clock");
            foreach (var who in names)
            {
                var mine = results.Where(r => r.Who == who).ToList();
                int errors = mine.Count(r => r.Error != null);
                int won = mine.Count(r => r.Won);
                double meanSeconds = mine.Where(r => r.Error == null).Select(r => r.RunSeconds).DefaultIfEmpty(0).Average();
                runs.AppendLine($"{who}: {mine.Count} games ran ({errors} errors), {won} won, {meanSeconds:0.0} s of computer time per game on average; dials {Personality.Named(who).Dials()}");
            }
            runs.AppendLine($"tournament hash {hash:x16}");
            File.WriteAllText(Path.Combine(outDir, "runs.txt"), runs.ToString());
            Console.Write(runs.ToString());
            Console.WriteLine($"written to {outDir}");
            return results.Any(r => r.Error != null) ? 1 : 0;
        }

        static List<ulong> Seeds(string s)
        {
            var list = new List<ulong>();
            foreach (var part in s.Split(','))
            {
                int dash = part.IndexOf('-');
                if (dash > 0) { ulong a = ulong.Parse(part.Substring(0, dash)), b = ulong.Parse(part.Substring(dash + 1)); for (ulong x = a; x <= b; x++) list.Add(x); }
                else list.Add(ulong.Parse(part));
            }
            return list;
        }

        static string HeadlessDir()
        {
            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
                if (File.Exists(Path.Combine(dir, "Hollowtide.Headless.csproj"))) return dir;
            return Directory.GetCurrentDirectory();
        }

        public sealed class NightStats
        {
            public int Night;
            public float CoreDamage, LowestCorePct = -1;
            /// <summary>Damage to the Hearthfire by the enemy kind that dealt it.</summary>
            public readonly SortedDictionary<string, float> CoreDamageBy = new SortedDictionary<string, float>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, float> DamageBy = new SortedDictionary<string, float>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> KillsBy = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public float WallDamageTaken;
            public int BuildingsLost, WallsLost, BeltTilesLost, UnitsLost, HeroDeaths, PeakEnemies;
            public int HeroDeadSeconds, TowerEmptySeconds, BeltStoppedTileSeconds;
            public int WoodSpentRebuilding, ItemsMade, PileAdded, PileSpent, ItemsStolen;
            public int Embers;
            public readonly List<string> Techs = new List<string>();
        }

        public sealed class GameResult
        {
            public string Who, Map, Error, Dials;
            public ulong Seed, SimHash;
            public int Ring, LostNight, LastNight, Ticks;
            public bool Won, ReachedWinter, SurvivedWinter;
            public float LowestCorePct = 100f, RunSeconds;
            public readonly List<NightStats> Nights = new List<NightStats>();

            public string GameJson()
            {
                var j = new Json();
                j.S("bot_version", Bot.FamilyVersion).S("personality", Who).S("map", Map).N("seed", Seed).N("ring", Ring).S("dials", Dials);
                if (Error != null) return j.S("error", Error).Done();
                string killer = ""; float share = 0;
                if (LostNight > 0 && LostNight <= Nights.Count)
                {
                    var on = Nights[LostNight - 1];
                    float total = on.CoreDamageBy.Values.Sum();
                    foreach (var kv in on.CoreDamageBy) if (killer == "" || kv.Value > on.CoreDamageBy[killer]) killer = kv.Key;
                    if (killer != "" && total > 0) share = on.CoreDamageBy[killer] / total * 100f;
                }
                j.S("result", Won ? "won" : LostNight > 0 ? "lost" : "cut").N("lost_night", LostNight).N("last_night", LastNight).S("killed_by", killer).F("killed_by_share_pct", share)
                 .B("reached_winter", ReachedWinter).B("survived_winter", SurvivedWinter).F("lowest_core_pct", LowestCorePct)
                 .N("ticks", Ticks).F("game_minutes", Ticks / 20f / 60f).F("computer_seconds", RunSeconds).S("sim_hash", SimHash.ToString("x16"));
                var dmg = new SortedDictionary<string, float>(StringComparer.Ordinal); var kills = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (var n in Nights) { foreach (var kv in n.DamageBy) dmg[kv.Key] = (dmg.TryGetValue(kv.Key, out var d) ? d : 0) + kv.Value; foreach (var kv in n.KillsBy) kills[kv.Key] = (kills.TryGetValue(kv.Key, out var k) ? k : 0) + kv.Value; }
                j.MapF("damage_by", dmg).MapN("kills_by", kills);
                j.N("buildings_lost", Nights.Sum(n => n.BuildingsLost)).N("walls_lost", Nights.Sum(n => n.WallsLost)).N("belt_tiles_lost", Nights.Sum(n => n.BeltTilesLost))
                 .N("wood_spent_rebuilding", Nights.Sum(n => n.WoodSpentRebuilding)).N("items_made", Nights.Sum(n => n.ItemsMade)).N("pile_added", Nights.Sum(n => n.PileAdded))
                 .N("pile_spent", Nights.Sum(n => n.PileSpent)).N("items_stolen", Nights.Sum(n => n.ItemsStolen)).N("wasted", Nights.Sum(n => n.ItemsStolen)).N("belt_stopped_tile_seconds", Nights.Sum(n => n.BeltStoppedTileSeconds))
                 .N("tower_empty_seconds_at_night", Nights.Sum(n => n.TowerEmptySeconds)).N("hero_deaths", Nights.Sum(n => n.HeroDeaths)).N("hero_dead_seconds", Nights.Sum(n => n.HeroDeadSeconds))
                 .N("units_lost", Nights.Sum(n => n.UnitsLost)).N("peak_enemies", Nights.Select(n => n.PeakEnemies).DefaultIfEmpty(0).Max())
                 .F("wall_damage_taken", Nights.Sum(n => n.WallDamageTaken)).N("embers", Nights.Count > 0 ? Nights[Nights.Count - 1].Embers : 0)
                 .Arr("techs", Nights.SelectMany(n => n.Techs.Select(t => t + "@n" + n.Night)));
                return j.Done();
            }

            public string NightJson(NightStats n)
            {
                var j = new Json();
                j.S("bot_version", Bot.FamilyVersion).S("personality", Who).S("map", Map).N("seed", Seed).N("night", n.Night)
                 .F("core_damage", n.CoreDamage).MapF("core_damage_by", n.CoreDamageBy).F("lowest_core_pct", n.LowestCorePct).MapF("damage_by", n.DamageBy).MapN("kills_by", n.KillsBy)
                 .F("wall_damage_taken", n.WallDamageTaken).N("buildings_lost", n.BuildingsLost).N("walls_lost", n.WallsLost).N("belt_tiles_lost", n.BeltTilesLost)
                 .N("wood_spent_rebuilding", n.WoodSpentRebuilding).N("items_made", n.ItemsMade).N("pile_added", n.PileAdded).N("pile_spent", n.PileSpent).N("items_stolen", n.ItemsStolen)
                 .N("belt_stopped_tile_seconds", n.BeltStoppedTileSeconds).N("tower_empty_seconds_at_night", n.TowerEmptySeconds)
                 .N("hero_deaths", n.HeroDeaths).N("hero_dead_seconds", n.HeroDeadSeconds).N("units_lost", n.UnitsLost).N("peak_enemies", n.PeakEnemies)
                 .N("embers", n.Embers).Arr("techs", n.Techs);
                return j.Done();
            }
        }

        /// <summary>One game. A "night" counts from that day's dawn to the next dawn (the day's building, then the night's fight), so night 1 holds day 1.</summary>
        public static GameResult Play(string contentDir, ContentSet set, string who, string mapName, ulong seed, int nights)
        {
            var watch = Stopwatch.StartNew();
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", mapName + ".json"));
            var probe = Hollowtide.Game.Sim.Create(map, set, seed);
            int extra = Math.Max(0, nights - probe.Content.Calendar.TotalNights);
            var sim = Hollowtide.Game.Sim.Create(map, set, seed, new SimOptions { ExtraNights = extra });
            var p = Personality.Named(who);
            var bot = new Bot(sim, personality: p, jitterSeed: seed);
            var r = new GameResult { Who = who, Map = mapName, Seed = seed, Dials = p.Dials(), Ring = sim.State.Ring };
            var t = sim.Content.Tables;
            int winterFirst = WinterFirstNight(sim, nights);
            NightStats cur = null;
            NightStats Night(int d)
            {
                while (r.Nights.Count < d) r.Nights.Add(new NightStats { Night = r.Nights.Count + 1 });
                return r.Nights[Math.Max(0, d - 1)];
            }
            var counter = new SourceCounter(sim);                                                 // the same counter the app's replay uses
            counter.OnCount = (src, dmg, kill) =>
            {
                if (cur == null) return;
                if (kill) cur.KillsBy[src] = (cur.KillsBy.TryGetValue(src, out var kc) ? kc : 0) + 1;
                else cur.DamageBy[src] = (cur.DamageBy.TryGetValue(src, out var dd) ? dd : 0) + dmg;
            };
            float wallSeen = 0; int unitsSeen = 0;
            int woodRebuiltSeen = 0, techsSeen = 0;
            bool heroWasDead = false;
            sim.World.OnCoreHurt = (kind, dmg) =>
            {
                int d = sim.State.Clock.Day;
                if (d < 1 || d > nights) return;
                var ns = Night(d);
                ns.CoreDamage += dmg;
                string en = kind >= 0 ? sim.State.EnemyKindName(kind) : "other";
                ns.CoreDamageBy[en] = (ns.CoreDamageBy.TryGetValue(en, out var cd) ? cd : 0) + dmg;
            };
            int maxTicks = 20 * 60 * 90;
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks)
            {
                bot.Step();
                var events = sim.Tick();
                var st = sim.State;
                int day = st.Clock.Day;
                if (day > nights) break;
                cur = Night(Math.Max(1, day));
                counter.Observe(events);
                cur.WallDamageTaken += counter.WallDamageTaken - wallSeen; wallSeen = counter.WallDamageTaken;
                cur.UnitsLost += counter.UnitsLost - unitsSeen; unitsSeen = counter.UnitsLost;
                foreach (var e in events)
                {
                    switch (e.Type)
                    {
                        case CoreEvents.BuildingDestroyed: cur.BuildingsLost++; break;
                        case CoreEvents.WallDestroyed: cur.WallsLost++; break;
                        case CoreEvents.BeltDestroyed: cur.BeltTilesLost++; break;
                        case CoreEvents.ItemProduced: cur.ItemsMade++; break;
                        case CoreEvents.PileAdded: cur.PileAdded += e.Other; break;
                        case CoreEvents.PileSpent: cur.PileSpent += e.Other; break;
                        case CoreEvents.ItemLost: cur.ItemsStolen++; break;
                    }
                }
                bool heroDead = st.Hero.State == HeroState.Dead;
                if (heroDead && !heroWasDead) cur.HeroDeaths++;
                heroWasDead = heroDead;
                if (bot.WoodSpentRebuilding != woodRebuiltSeen) { cur.WoodSpentRebuilding += bot.WoodSpentRebuilding - woodRebuiltSeen; woodRebuiltSeen = bot.WoodSpentRebuilding; }
                while (techsSeen < bot.Bought.Count) { cur.Techs.Add(bot.Bought[techsSeen].tech); techsSeen++; }
                cur.Embers = sim.EmbersEarned;
                if (st.Clock.Phase != Phase.Day && st.Hearthfire.MaxHp > 0)
                {
                    float pct = Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp * 100f;
                    if (cur.LowestCorePct < 0 || pct < cur.LowestCorePct) cur.LowestCorePct = pct;
                    if (pct < r.LowestCorePct) r.LowestCorePct = pct;
                }
                if (st.Clock.Tick % 20 == 0)                                                     // once a game second
                {
                    if (heroDead) cur.HeroDeadSeconds++;
                    int alive = 0;
                    for (int s = 0; s < st.Enemies.High; s++) if (st.Enemies.IsAlive(s)) alive++;
                    if (alive > cur.PeakEnemies) cur.PeakEnemies = alive;
                    var w = sim.World;
                    for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s) && w.BeltPieces.Items[s].Stopped) cur.BeltStoppedTileSeconds++;
                    if (st.Clock.Phase != Phase.Day)
                        for (int s = 0; s < w.Buildings.High; s++)
                        {
                            if (!w.Buildings.IsAlive(s)) continue;
                            var b = w.Buildings.Items[s];
                            if (b.Wrecked || t.Buildings[b.Kind].Role != BuildingRole.Tower) continue;
                            if (b.StockTotal == 0 && (b.Shots == null || b.Shots.Sum() == 0)) cur.TowerEmptySeconds++;
                        }
                }
                if (sim.Outcome == Outcome.Lost) r.LostNight = day;
            }
            r.Ticks = sim.TickCount;
            r.LastNight = r.LostNight > 0 ? r.LostNight : Math.Min(nights, sim.State.Clock.Day > nights ? nights : sim.State.Clock.Day);
            r.Won = r.LostNight == 0 && (sim.Outcome == Outcome.Won || sim.State.Clock.Day > nights);
            r.ReachedWinter = winterFirst > 0 && r.LastNight >= winterFirst;
            int winterLast = winterFirst + sim.Content.Calendar.NightsPerSeason - 1;
            r.SurvivedWinter = r.ReachedWinter && (r.LostNight == 0 ? r.LastNight >= Math.Min(winterLast, nights) : r.LostNight > winterLast);
            r.SimHash = sim.Hash();
            r.RunSeconds = (float)watch.Elapsed.TotalSeconds;
            return r;
        }

        /// <summary>The first night of winter in this run's calendar, or 0 when the run has none.</summary>
        static int WinterFirstNight(Hollowtide.Game.Sim sim, int nights)
        {
            var cal = sim.Content.Calendar;
            if (cal.Seasons.Count == 0) return 0;
            for (int n = 1; n <= nights; n++)
                if (cal.Seasons[Math.Min((n - 1) / Math.Max(1, cal.NightsPerSeason), cal.Seasons.Count - 1)].Name == "winter") return n;  // nights past the last season stay in it
            return 0;
        }

        /// <summary>A small JSON line writer (the sim takes no JSON package here): keys in the order written.</summary>
        sealed class Json
        {
            readonly StringBuilder sb = new StringBuilder("{");
            bool first = true;
            Json Key(string k) { if (!first) sb.Append(','); first = false; sb.Append('"').Append(k).Append("\":"); return this; }
            static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
            public Json S(string k, string v) { Key(k); sb.Append('"').Append(Esc(v ?? "")).Append('"'); return this; }
            public Json N(string k, long v) { Key(k); sb.Append(v); return this; }
            public Json N(string k, ulong v) { Key(k); sb.Append(v); return this; }
            public Json F(string k, float v) { Key(k); sb.Append(v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); return this; }
            public Json B(string k, bool v) { Key(k); sb.Append(v ? "true" : "false"); return this; }
            public Json Arr(string k, IEnumerable<string> v) { Key(k); sb.Append('[').Append(string.Join(",", v.Select(x => "\"" + Esc(x) + "\""))).Append(']'); return this; }
            public Json MapF(string k, IDictionary<string, float> m) { Key(k); sb.Append('{').Append(string.Join(",", m.Select(kv => "\"" + Esc(kv.Key) + "\":" + kv.Value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)))).Append('}'); return this; }
            public Json MapN(string k, IDictionary<string, int> m) { Key(k); sb.Append('{').Append(string.Join(",", m.Select(kv => "\"" + Esc(kv.Key) + "\":" + kv.Value))).Append('}'); return this; }
            public string Done() => sb.Append('}').ToString();
        }
    }
}
