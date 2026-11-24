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
            family = int.Parse(Arg("--family", "1"));
            trace = int.Parse(Arg("--trace", "0"));
            hashEvery = int.Parse(Arg("--hash-every", "0"));
            profile = Array.IndexOf(args, "--profile") >= 0;
            logCommands = Arg("--log-commands", null);
            reportAt = int.Parse(Arg("--report-at", "0"));
            moversUpTo = int.Parse(Arg("--movers-up-to", "0"));
            saveAt = int.Parse(Arg("--save-at", "0"));
            int film = int.Parse(Arg("--film", "0"));
            simStamp = GitStamp(HeadlessDir(), "../../sim");
            contentStamp = GitStamp(contentDir, ".");
            filmEvery = int.Parse(Arg("--film-every", "4"));
            string outDir = Path.Combine(HeadlessDir(), "out", outName);
            Directory.CreateDirectory(outDir);

            var jobs = new List<(string who, string map, ulong seed)>();
            // 13 Nov, the human reference: --human <command log> plays a player's own game through the same counters (his commands, no bot).
            string humanFile = Arg("--human", null);
            CommandLog.Log human = null;
            if (humanFile != null)
            {
                human = CommandLog.Read(File.ReadAllLines(humanFile));
                names = new[] { "human" };
                maps = new[] { Path.GetFileNameWithoutExtension(human.Map) };
                seeds = new List<ulong> { human.Seed };
            }
            foreach (var who in names) foreach (var map in maps) foreach (var seed in seeds) jobs.Add((who, map, seed));
            Console.WriteLine($"tournament: {names.Length} personalities, {maps.Length} maps, {seeds.Count} seeds: {jobs.Count} games on {threads} threads, to night {nights}");
            var results = new GameResult[jobs.Count];
            var clock = Stopwatch.StartNew();
            int done = 0;
            var content = new ThreadLocal<ContentSet>(() => ContentSet.FromDirectory(contentDir));
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var (who, map, seed) = jobs[i];
                try { results[i] = Play(contentDir, content.Value, who, map, seed, nights, human); }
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
                string dials = who == "human" ? $"his command log {humanFile}, {human.Commands.Count} commands, replayed to night {mine[0].ReplayedToNight}, {mine[0].CommandsRefused} refused by today's sim" + (mine[0].Refusals.Count > 0 ? "\n  refused, grouped: " + string.Join("; ", mine[0].Refusals.Select(x => x.Substring(x.IndexOf(' ', 4) + 1)).GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}")) + "\n  in order: " + string.Join("; ", mine[0].Refusals) : "") : mine.Count > 0 && mine[0].Dials != null ? mine[0].Dials : Personality.Named(who).Dials();   // the dials the games played (family-2 included)
                runs.AppendLine($"{who}: {mine.Count} games ran ({errors} errors), {won} won, {meanSeconds:0.0} s of computer time per game on average; {dials}");
            }
            runs.AppendLine($"tournament hash {hash:x16}");
            runs.AppendLine(StepSplit.Total());
            if (film > 0) runs.AppendLine(Films(contentDir, outDir, results, names, maps, film, nights, threads, false));
            int record = int.Parse(Arg("--record", "0"));
            if (record > 0) runs.AppendLine(Films(contentDir, outDir, results, names, maps, record, nights, threads, true));
            File.WriteAllText(Path.Combine(outDir, "runs.txt"), runs.ToString());
            Console.Write(runs.ToString());
            Console.WriteLine($"written to {outDir}");
            int stuck = PlanSearch.StuckFailures(results);   // 22 Nov: a stuck monster fails the run (core's stuck watch)
            return results.Any(r => r.Error != null) || stuck > 0 ? 1 : 0;
        }

        /// <summary>1: the personalities as named; 2: each scaled to the wave (Personality.Scaled).</summary>
        static int family = 1;
        /// <summary>Above 0: print what happens every 5 s of nights up to this one (run it with one game: one personality, map and seed).</summary>
        internal static int trace;
        /// <summary>21 Nov (night6-jump): called after every tick of a game, for plan-play's moments (one game at a time).</summary>
        internal static Action<Hollowtide.Game.Sim> OnTick;
        /// <summary>Above 0: print the sim's hash every this many ticks (world compares the app's run tick by tick; run one game).</summary>
        static int hashEvery;
        /// <summary>Print the tick's cost per night (average and worst ms, and the sim's own parts, the bot's step apart). Run one game: timing is per process.</summary>
        static bool profile;
        /// <summary>A file to write the bot's commands to, one line each in the app's log format (run one game).</summary>
        static string logCommands;
        /// <summary>With --log-commands: the tick to write the sim's HashReport() text at, beside the log (to compare with the app line by line).</summary>
        static int reportAt;
        /// <summary>With --log-commands: every tick up to this one, each unit's and enemy's id, x, y and hp as the exact float bits, to find the first that differs between engines.</summary>
        static int moversUpTo;
        /// <summary>With --log-commands: at this tick, write the state (SaveState) beside the log, then play 600 more ticks with no commands and
        /// write the hash at both ticks, so another runtime can load the state and check it reads and plays the same.</summary>
        static int saveAt;

        static void MoversLine(Hollowtide.Game.Sim sim, string path)
        {
            var w = sim.World;
            var sb = new StringBuilder();
            string Bits(float f) => BitConverter.SingleToInt32Bits(f).ToString("x8");
            for (int s = 0; s < w.Units.High; s++)
                if (w.Units.IsAlive(s)) sb.Append($"{sim.TickCount} u {w.Units.IdOf(s)} {Bits(w.Units.x[s])} {Bits(w.Units.y[s])} {Bits(w.Units.hp[s])}\n");
            for (int s = 0; s < w.Enemies.High; s++)
                if (w.Enemies.IsAlive(s)) sb.Append($"{sim.TickCount} e {w.Enemies.IdOf(s)} {Bits(w.Enemies.x[s])} {Bits(w.Enemies.y[s])} {Bits(w.Enemies.hp[s])}\n");
            File.AppendAllText(path, sb.ToString());
        }
        /// <summary>A film frame every this many ticks (4: five frames a second, the viewer smooths between; a night 5 game is about 21 MB).</summary>
        static int filmEvery = 4;
        /// <summary>The commits the games are played on, for the record logs' header ("+dirty" when the folder has uncommitted changes; "unknown" outside git).</summary>
        static string simStamp = "unknown", contentStamp = "unknown";

        static string GitStamp(string dir, string path)
        {
            try
            {
                string Git(params string[] a)
                {
                    var psi = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
                    foreach (var x in a) psi.ArgumentList.Add(x);
                    using var pr = Process.Start(psi);
                    string o = pr.StandardOutput.ReadToEnd().Trim();
                    pr.WaitForExit();
                    return pr.ExitCode == 0 ? o : null;
                }
                string commit = Git("log", "-1", "--format=%h", "--", path);
                if (string.IsNullOrEmpty(commit)) return "unknown";
                string dirty = Git("status", "--porcelain", "--", path);
                return commit + (string.IsNullOrEmpty(dirty) ? "" : "+dirty");
            }
            catch { return "unknown"; }
        }

        internal static List<ulong> Seeds(string s)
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

        /// <summary>21 Nov (bots): keep each game's base at each dusk (GameResult.BasesAtDusk).</summary>
        internal static bool KeepBasesAtDusk;

        internal static string HeadlessDir()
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
            /// <summary>Goods on a belt that ends at a tower that cannot take them (wanted: none).</summary>
            public readonly PlanBot.WrongGoods Wrong = new PlanBot.WrongGoods();
            /// <summary>Goods that left a split toward the base while a tower another way was short of them (wanted: none).</summary>
            public readonly PlanBot.SplitLeaks Leaks = new PlanBot.SplitLeaks();
            public int WoodSpentRebuilding, ItemsMade, PileAdded, PileSpent, ItemsStolen;
            public int Embers;
            public readonly List<string> Techs = new List<string>();
            /// <summary>What stood at that day's dusk: buildings by kind (ruins left out), wall pieces, belt tiles, the core level.</summary>
            public float HeroDamageTaken;
            public int TowersLostToArchers;
            /// <summary>13 Nov, the breach account: damage to walls and gates by enemy kind; each wall piece broken (tick, the kind that broke it,
            /// its distance from the fire, enemies alive then); buildings lost as "building by enemy kind"; the first hit on the fire.</summary>
            public readonly SortedDictionary<string, float> WallDamageBy = new SortedDictionary<string, float>(StringComparer.Ordinal);
            public readonly List<(int tick, string by, float dist, int alive)> Breaches = new List<(int, string, float, int)>();
            public readonly SortedDictionary<string, int> BuildingsLostBy = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public int FirstFireHitTick = -1;
            public readonly SortedDictionary<string, int> ArcherKillsBy = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> StandingAtDusk = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public int PlanksAtDusk, NotConnectedAtDusk, PlanksDelivered, WallLayersAtDusk;
            /// <summary>21 Nov: the sense rules broken at this dusk (SenseRules), one line each.</summary>
            public List<string> Sense;
            public float ShareOutsideAtDusk;
            /// <summary>Seconds of the day each producer stood idle, by the game's idle reason.</summary>
            public readonly SortedDictionary<string, int> IdleProducerSeconds = new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        public sealed class GameResult
        {
            /// <summary>22 Nov (core's stuck watch, rules 97): every monster with an open road that did not move 1.5 m in 20 s, one line each. A failure of the game, printed by every bot run.</summary>
            public List<string> Stuck = new List<string>();
            public string Who, Map, Error, Dials, Version;
            public int ReplayedToNight, CommandsRefused;
            /// <summary>21 Nov: the plan bot's moves it could not make, with why.</summary>
            public List<string> PlanSkipped = new List<string>();
            public int PlanDone, WoodSpentRebuildingPlan;
            /// <summary>23 Nov: what each concept of the plan bot earned (ConceptCredit); null for other bots.</summary>
            public ConceptCredit Credit;
            public List<string> PlanLog = new List<string>();
            /// <summary>21 Nov: the base at each dusk in the his-bases format (only with KeepBasesAtDusk), for map-shot pictures.</summary>
            public List<Newtonsoft.Json.Linq.JObject> BasesAtDusk = new List<Newtonsoft.Json.Linq.JObject>();
            /// <summary>21 Nov (bots): each refused command of a replayed log, "day N cmd: reason", so a changed rule shows by name.</summary>
            public readonly List<string> Refusals = new List<string>();
            /// <summary>The film's marks, "tick:kind:label": each dusk, the fire's lowest, the first breach, the end.</summary>
            public readonly List<string> Marks = new List<string>();
            public ulong Seed, SimHash;
            public int Ring, LostNight, LastNight, Ticks;
            public bool Won, ReachedWinter, SurvivedWinter;
            public float LowestCorePct = 100f, RunSeconds, PlannerSeconds;
            public int WallsBuilt, WallsNeverTouched, PlannerCopies, PlannerRepairs, BlocksBuilt, BlocksDeliveringDusk1;
            public float PlanksPerMinute, PlanksPerMinuteForecast;
            public int LookAheads, LookAheadChanges;
            public readonly SortedDictionary<string, int> RelinkCases = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly List<NightStats> Nights = new List<NightStats>();

            public string GameJson()
            {
                var j = new Json();
                j.S("bot_version", Version).S("personality", Who).S("map", Map).N("seed", Seed).N("ring", Ring).S("dials", Dials);
                if (Error != null) return j.S("error", Error).Done();
                string killer = ""; float share = 0;
                if (LostNight > 0 && LostNight <= Nights.Count)
                {
                    var on = Nights[LostNight - 1];
                    float total = on.CoreDamageBy.Values.Sum();
                    foreach (var kv in on.CoreDamageBy) if (killer == "" || kv.Value > on.CoreDamageBy[killer]) killer = kv.Key;
                    if (killer != "" && total > 0) share = on.CoreDamageBy[killer] / total * 100f;
                }
                // The cause of loss: on the losing night, the kind that broke the first wall piece while 10 or more enemies were alive (a breach with
                // nobody behind it opens nothing); the runner (or whatever hurt the fire most) only when nothing was breached or runners broke it.
                string cause = killer, how = killer == "" ? "" : "no breach: walked in";
                if (LostNight > 0 && LostNight <= Nights.Count)
                    foreach (var b in Nights[LostNight - 1].Breaches)
                        if (b.alive >= 10) { cause = b.by; how = $"opened a wall {b.dist:0} m from the fire at tick {b.tick} with {b.alive} enemies alive"; break; }
                j.S("result", Won ? "won" : LostNight > 0 ? "lost" : "cut").N("lost_night", LostNight).N("last_night", LastNight).S("cause_of_loss", cause).S("cause_detail", how)
                 .S("killed_by", killer).F("killed_by_share_pct", share)
                 .B("reached_winter", ReachedWinter).B("survived_winter", SurvivedWinter).F("lowest_core_pct", LowestCorePct).F("crowd_spacing", 1f)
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
                 .Arr("techs", Nights.SelectMany(n => n.Techs.Select(t => t + "@n" + n.Night)))
                 .F("hero_damage_taken", Nights.Sum(n => n.HeroDamageTaken)).F("hero_bow_damage", Nights.Sum(n => n.DamageBy.Where(kv => kv.Key == "hero_bow").Sum(kv => kv.Value)))
                 .F("hero_sword_damage", Nights.Sum(n => n.DamageBy.Where(kv => kv.Key == "hero_sword").Sum(kv => kv.Value))).N("towers_lost_to_archers", Nights.Sum(n => n.TowersLostToArchers))
                 .N("archer_kills", Nights.Sum(n => n.ArcherKillsBy.Values.Sum()))
                 .N("planks_at_dusk_1", Nights.Count > 0 ? Nights[0].PlanksAtDusk : 0).N("walls_built", WallsBuilt).N("walls_never_touched", WallsNeverTouched)
                 .F("planner_seconds", PlannerSeconds).N("planner_copies", PlannerCopies).N("planner_repairs", PlannerRepairs).MapN("relink_cases", RelinkCases)
                 .N("blocks_built", BlocksBuilt).N("blocks_delivering_dusk_1", BlocksDeliveringDusk1).F("planks_per_minute", PlanksPerMinute).F("planks_per_minute_forecast", PlanksPerMinuteForecast).N("look_aheads", LookAheads).N("look_ahead_changes", LookAheadChanges)
                 .N("planks_delivered_day_1", Nights.Count > 0 ? Nights[0].PlanksDelivered : 0);
                return j.Done();
            }

            public string NightJson(NightStats n)
            {
                var j = new Json();
                j.S("bot_version", Version).S("personality", Who).S("map", Map).N("seed", Seed).N("night", n.Night)
                 .F("core_damage", n.CoreDamage).MapF("core_damage_by", n.CoreDamageBy).F("lowest_core_pct", n.LowestCorePct).MapF("damage_by", n.DamageBy).MapN("kills_by", n.KillsBy)
                 .F("wall_damage_taken", n.WallDamageTaken).N("buildings_lost", n.BuildingsLost).N("walls_lost", n.WallsLost).N("belt_tiles_lost", n.BeltTilesLost)
                 .N("wood_spent_rebuilding", n.WoodSpentRebuilding).N("items_made", n.ItemsMade).N("pile_added", n.PileAdded).N("pile_spent", n.PileSpent).N("items_stolen", n.ItemsStolen)
                 .N("belt_stopped_tile_seconds", n.BeltStoppedTileSeconds).N("tower_empty_seconds_at_night", n.TowerEmptySeconds)
                 .N("hero_deaths", n.HeroDeaths).N("hero_dead_seconds", n.HeroDeadSeconds).N("units_lost", n.UnitsLost).N("peak_enemies", n.PeakEnemies)
                 .N("embers", n.Embers).Arr("techs", n.Techs).MapN("standing_at_dusk", n.StandingAtDusk)
                 .F("hero_damage_taken", n.HeroDamageTaken).F("hero_bow_damage", n.DamageBy.Where(kv => kv.Key == "hero_bow").Sum(kv => kv.Value)).F("hero_sword_damage", n.DamageBy.Where(kv => kv.Key == "hero_sword").Sum(kv => kv.Value))
                 .N("towers_lost_to_archers", n.TowersLostToArchers).MapN("archer_kills_by", n.ArcherKillsBy)
                 .MapF("wall_damage_by", n.WallDamageBy).MapN("buildings_lost_by", n.BuildingsLostBy)
                 .N("first_breach_tick", n.Breaches.Count > 0 ? n.Breaches[0].tick : -1).N("first_fire_hit_tick", n.FirstFireHitTick)
                 .N("alive_at_first_breach", n.Breaches.Count > 0 ? n.Breaches[0].alive : 0)
                 .F("breach_to_fire_seconds", n.Breaches.Count > 0 && n.FirstFireHitTick >= n.Breaches[0].tick ? (n.FirstFireHitTick - n.Breaches[0].tick) / 20f : -1f)
                 .Arr("breaches", n.Breaches.Select(b => $"{b.tick}:{b.by}:{b.dist:0}m:{b.alive}alive"))
                 .MapN("wrong_goods_entered", n.Wrong.Entered).MapN("wrong_goods_seconds", n.Wrong.Seconds).S("wrong_goods_first", n.Wrong.First).MapF("split_leak_items", n.Leaks.Items).S("split_leak_first", n.Leaks.First)
                 .N("planks_at_dusk", n.PlanksAtDusk).N("not_connected_at_dusk", n.NotConnectedAtDusk)
                 .N("planks_delivered", n.PlanksDelivered).MapN("idle_producer_seconds", n.IdleProducerSeconds)
                 .N("wall_layers_at_dusk", n.WallLayersAtDusk).F("share_outside_walls_at_dusk", n.ShareOutsideAtDusk);
                return j.Done();
            }
        }

        /// <summary>One game. A "night" counts from that day's dawn to the next dawn (the day's building, then the night's fight), so night 1 holds day 1.</summary>
        /// <summary>
        /// 13 Nov, the films: per personality and map, the best n and worst n games (by last night, then the fire's lowest life) played again with
        /// the film on (same engine, same game: the hash is checked), to out/run/films/, with index.json for the app's menu.
        /// </summary>
        /// <param name="record">13 Nov (Yassine's record of a game: commands plus checkpoints): instead of a film, a folder per game with the command
        /// log, a portable state at each dusk and dawn, the marks and the night lines with the breach account; the viewer simulates from the nearest
        /// checkpoint on an app that plays the same game as .NET (IL2CPP).</param>
        public static string Films(string contentDir, string outDir, GameResult[] results, string[] names, string[] maps, int n, int nights, int threads, bool record, Dictionary<string, PlanBot.Plan> plans = null, List<(GameResult r, string why)> givenPicks = null, Func<GameResult, string> shownAs = null)
        {
            var dir = Path.Combine(outDir, record ? "records" : "films");
            Directory.CreateDirectory(dir);
            var picks = givenPicks ?? new List<(GameResult r, string why)>();   // 21 Nov: the caller may name the games and the line Replays shows
            if (givenPicks == null)
            foreach (var who in names)
                foreach (var map in maps)
                {
                    var mine = results.Where(r => r.Who == who && r.Map == map && r.Error == null).ToList();
                    var best = mine.OrderByDescending(r => r.Won).ThenByDescending(r => r.LastNight).ThenByDescending(r => r.LowestCorePct).ThenBy(r => r.Seed).Take(n).ToList();
                    var worst = mine.OrderBy(r => r.LastNight).ThenBy(r => r.LowestCorePct).ThenBy(r => r.Seed).Where(r => !best.Contains(r)).Take(n).ToList();
                    for (int i = 0; i < best.Count; i++) picks.Add((best[i], $"best {i + 1} of {mine.Count} for {who} on {map}"));
                    for (int i = 0; i < worst.Count; i++) picks.Add((worst[i], $"worst {i + 1} of {mine.Count} for {who} on {map}"));
                }
            var entries = new string[picks.Count];
            var sizes = new long[picks.Count];
            var content = new ThreadLocal<ContentSet>(() => ContentSet.FromDirectory(contentDir));
            Parallel.For(0, picks.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var (r, why) = picks[i];
                string id = givenPicks != null ? $"{r.Who}-{(why.StartsWith("best") ? "best" : "worst")}-{r.Map}-{r.Seed}" : $"{r.Who}-{r.Map}-{r.Seed}";
                string path = record ? Path.Combine(dir, id) : Path.Combine(dir, id + ".film");
                var plan = plans != null && plans.TryGetValue(r.Who, out var pl) ? pl.Copy() : null;   // 21 Nov: a plan bot's film plays its plan again
                var again = record ? Play(contentDir, content.Value, r.Who, r.Map, r.Seed, nights, null, null, path, plan) : Play(contentDir, content.Value, r.Who, r.Map, r.Seed, nights, null, path, plan: plan);
                if (again.SimHash != r.SimHash) throw new InvalidOperationException($"the {(record ? "record" : "film")} of {id} played another game ({again.SimHash:x16} against {r.SimHash:x16})");
                if (record)
                {
                    File.WriteAllText(Path.Combine(path, "marks.json"), "[" + string.Join(",", again.Marks.Select(m => "\"" + m.Replace("\"", "'") + "\"")) + "]\n");
                    File.WriteAllText(Path.Combine(path, "nights.jsonl"), string.Join("\n", again.Nights.Select(nn => again.NightJson(nn))) + "\n");
                    sizes[i] = Directory.GetFiles(path, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
                }
                else sizes[i] = new FileInfo(path).Length;
                string cause = r.LostNight > 0 ? $"lost on night {r.LostNight}" : r.Won ? "won" : $"reached night {r.LastNight}";
                var j = new Json();
                j.S("id", id).S("file", record ? id : id + ".film").S("personality", shownAs != null ? shownAs(r) : r.Who).S("map", r.Map).N("seed", r.Seed).S("dials", r.Dials).S("bot_version", r.Version)
                 .S("result", r.Won ? "won" : r.LostNight > 0 ? "lost" : "cut").N("last_night", r.LastNight).F("lowest_core_pct", r.LowestCorePct)
                 .S("why", givenPicks != null ? why : $"{why}: {cause}").N("ticks", r.Ticks).N("end_tick", r.Ticks).S("hash", r.SimHash.ToString("x16")).S("sim", simStamp).S("content", contentStamp)
                 .N("bytes", sizes[i]).Arr("marks", again.Marks);
                entries[i] = j.Done();
            });
            File.WriteAllText(Path.Combine(dir, "index.json"), "[\n" + string.Join(",\n", entries) + "\n]\n");
            long biggest = sizes.DefaultIfEmpty(0).Max();
            return $"{(record ? "records" : "films")}: {picks.Count} written to {dir}, {sizes.Sum() / 1048576.0:0.0} MB in all, the biggest {biggest / 1048576.0:0.0} MB";
        }

        public static GameResult Play(string contentDir, ContentSet set, string who, string mapName, ulong seed, int nights, CommandLog.Log human = null, string filmPath = null, string recordDir = null, PlanBot.Plan plan = null, Func<Sim, Action> outside = null)
        {
            var watch = Stopwatch.StartNew();
            var map = MapData.FromFile(Path.Combine(contentDir, "maps", mapName + ".json"));
            var probe = Hollowtide.Game.Sim.Create(map, set, seed);
            int extra = Math.Max(0, nights - probe.Content.Calendar.TotalNights);
            // Crowd spacing 1, as the app plays (limits.json says 1.25 for the benches); the family-1 run of 13 Nov used 1.25.
            var options = new SimOptions { ExtraNights = extra, CrowdSpacingScale = 1f };
            if (plan?.Hero == "extra") options.HeroDoesNotAttack = true;   // 23 Nov, his hero "as an extra": core's option (2b512a86), the bot file's "hero": "extra"
            if (human != null) { options.MaxRing = human.Ring; options.Tutorial = human.Tutorial; options.GuidedGame = human.GuidedGame; options.GuidedId = human.GuidedId; }
            var sim = Hollowtide.Game.Sim.Create(map, set, seed, options);
            if (human != null) { sim.World.LegacyBeltJoins = human.LegacyBelts; human.RulesOn(sim); }   // his log plays by the rules it was begun under
            var p = human != null || plan != null || outside != null ? null : family == 2 ? Personality.Named(who).Scaled() : Personality.Named(who);
            StreamWriter commandLog = null;
            string logPath = recordDir != null ? Path.Combine(recordDir, "log.txt") : logCommands;
            if (recordDir != null) Directory.CreateDirectory(Path.Combine(recordDir, "keys"));
            if (logPath != null)
            {
                commandLog = new StreamWriter(logPath);
                var header = Newtonsoft.Json.Linq.JObject.Parse(CommandLog.Header(seed, mapName + ".json", sim.State.Ring, rules: sim.World.Rules));
                header["sim"] = simStamp; header["content"] = contentStamp;                     // the real commits (the headless build itself says "dev")
                commandLog.WriteLine(header.ToString(Newtonsoft.Json.Formatting.None));
                sim.Recorder = (tick, cmd) => commandLog.WriteLine(CommandLog.Line(tick, cmd));
            }
            if (plan?.Rules != null) plan = RulesBot.Expand(contentDir, set, mapName, seed, nights, plan);   // 22 Nov: the rules bot writes its moves from the map and the waves
            var planBot = plan != null ? new PlanBot(sim, plan) : null;   // 21 Nov: the base plan bot, player commands only
            var liveRifts = SenseRules.LiveRifts(sim, Path.Combine(contentDir, "maps", mapName + ".json"));   // 21 Nov: roads monsters walk
            if (planBot != null) planBot.Live = liveRifts;
            var rulesLive = plan?.Rules != null ? new RulesBot.Live(sim, plan, planBot!.Log) : null;   // 22 Nov: the rules bot's hero at night
            // 23 Nov (the learner, his three bots side by side): an outside bot plays through this same loop, so its games get the same
            // stats, sense lines and films; given the sim, it returns the step to call before each tick
            var outsideStep = outside?.Invoke(sim);
            var bot = human != null || plan != null || outsideStep != null ? null : new Bot(sim, personality: p, jitterSeed: seed);
            var r = new GameResult { Who = who, Map = mapName, Seed = seed, Dials = p?.Dials() ?? (plan != null ? "plan " + plan.Name : outsideStep != null ? "outside" : "human"), Version = human != null ? "human" : plan != null ? "plan-1" : outsideStep != null ? "outside" : bot.Version, Ring = sim.State.Ring };
            int nextCommand = 0;
            var lastPhase = sim.State.Clock.Phase;
            Hollowtide.View.FilmWriter filmWriter = null;
            Hollowtide.View.SnapshotFiller filler = null;
            Hollowtide.Bridge.RenderSnapshot snap = null;
            float lowestFire = float.MaxValue; int lowestTick = 0; bool breachMarked = false;
            if (filmPath != null)
            {
                var files = new List<(string, string)>();
                foreach (var f in Directory.GetFiles(contentDir, "*.json")) files.Add((Path.GetFileName(f), File.ReadAllText(f)));
                string mapFile = Path.Combine(contentDir, "maps", mapName + ".json");
                files.Add(("maps/" + mapName + ".json", File.ReadAllText(mapFile)));
                var dict = new Dictionary<string, string>();
                foreach (var (name, text) in files) dict[name] = text;
                snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.FromLimits(dict, false));
                filler = new Hollowtide.View.SnapshotFiller(sim);
                var mapView = new Hollowtide.Bridge.MapView();
                Hollowtide.View.MapFill.Fill(mapView, sim, map, File.ReadAllText(mapFile));
                var meta = new Json().S("personality", who).S("map", mapName).N("seed", seed).S("dials", r.Dials).S("bot_version", r.Version).S("sim", SimBuild.Commit).Done();
                filmWriter = new Hollowtide.View.FilmWriter(filmPath, meta, files, mapView);
                filler.Fill(snap);
                filmWriter.Frame(sim.TickCount, snap);
            }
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
            counter.OnKill = (src, enemyKind) =>
            {
                if (cur == null || enemyKind < 0 || !t.Enemies[enemyKind].Name.Contains("archer")) return;
                cur.ArcherKillsBy[src] = (cur.ArcherKillsBy.TryGetValue(src, out var ak) ? ak : 0) + 1;
            };
            var lastAttacker = new Dictionary<int, int>();                                       // building id: the enemy kind that last hurt it
            var lastWallAttacker = new Dictionary<int, int>();                                   // wall piece id: the enemy kind that last hit it
            var wallsSeen = new HashSet<int>(); var wallsTouched = new HashSet<int>();   // 13 Nov evening: walls never touched (a wall with no purpose)
            void WallHit(int wallId, int enemyKind, float dmg)
            {
                if (cur == null || enemyKind < 0) return;
                wallsTouched.Add(wallId);
                lastWallAttacker[wallId] = enemyKind;
                string k = t.Enemies[enemyKind].Name;
                cur.WallDamageBy[k] = (cur.WallDamageBy.TryGetValue(k, out var wd) ? wd : 0) + dmg;
            }
            int woodRebuiltSeen = 0, techsSeen = 0;
            bool heroWasDead = false;
            sim.World.OnCoreHurt = (kind, dmg) =>
            {
                int d = sim.State.Clock.Day;
                if (d < 1 || d > nights) return;
                var ns = Night(d);
                ns.CoreDamage += dmg;
                if (ns.FirstFireHitTick < 0) ns.FirstFireHitTick = sim.TickCount;
                string en = kind >= 0 ? sim.State.EnemyKindName(kind) : "other";
                ns.CoreDamageBy[en] = (ns.CoreDamageBy.TryGetValue(en, out var cd) ? cd : 0) + dmg;
            };
            int maxTicks = 20 * 60 * 90;
            sim.World.Profile = profile;
            var tickClock = new Stopwatch();
            long botTicks = 0, simTicks = 0, worst = 0; int ticksThisNight = 0, profNight = 1;
            var phaseAtStart = new long[sim.World.PhaseTime.Length];
            void ProfileLine(int night)
            {
                double f = 1000.0 / Stopwatch.Frequency;
                var parts = new List<string>();
                for (int i = 0; i < phaseAtStart.Length; i++)
                    parts.Add($"{World.PhaseNames[i]} {(sim.World.PhaseTime[i] - phaseAtStart[i]) * f / Math.Max(1, ticksThisNight):0.00}");
                Console.WriteLine($"night {night}: {ticksThisNight} ticks, sim {simTicks * f / Math.Max(1, ticksThisNight):0.00} ms a tick on average, worst {worst * f:0.0} ms; bot {botTicks * f / Math.Max(1, ticksThisNight):0.00} ms; {string.Join(", ", parts)}");
                Array.Copy(sim.World.PhaseTime, phaseAtStart, phaseAtStart.Length);
                botTicks = simTicks = worst = 0; ticksThisNight = 0;
            }
            while (sim.Outcome == Outcome.Running && sim.TickCount < maxTicks)
            {
                if (outsideStep != null) { tickClock.Restart(); outsideStep(); botTicks += tickClock.ElapsedTicks; }
                else if (bot != null) { tickClock.Restart(); bot.Step(); botTicks += tickClock.ElapsedTicks; }
                else if (planBot != null) { tickClock.Restart(); planBot.Step(); rulesLive?.Step(); botTicks += tickClock.ElapsedTicks; }
                else
                {
                    if (nextCommand >= human.Commands.Count) break;                                // his log ends here: the row says how far it went
                    while (nextCommand < human.Commands.Count && human.Commands[nextCommand].tick <= sim.TickCount)
                    {
                        var hr = sim.Apply(human.Commands[nextCommand].cmd);
                        if (!hr.Ok) { r.CommandsRefused++; r.Refusals.Add($"day {sim.State.Clock.Day} {human.Commands[nextCommand].cmd.GetType().Name}: {hr.Reason}"); }
                        nextCommand++;
                    }
                    r.ReplayedToNight = sim.State.Clock.Day;
                }
                tickClock.Restart();
                var events = sim.Tick();
                if (recordDir != null)
                {
                    // A portable checkpoint at the start, at each dusk and at each dawn (save format 4: it loads on .NET and on the app alike).
                    var ph = sim.State.Clock.Phase;
                    bool dusk = ph == Phase.Dusk && lastPhase == Phase.Day, dawn = ph == Phase.Day && lastPhase != Phase.Day;
                    if (sim.TickCount == 1 || dusk || dawn) File.WriteAllBytes(Path.Combine(recordDir, "keys", sim.TickCount + ".state"), sim.SaveState());
                    if (dawn) r.Marks.Add($"{sim.TickCount}:dawn:dawn of day {sim.State.Clock.Day}");
                }
                if (filmWriter != null || recordDir != null)
                {
                    if (filmWriter != null)
                    {
                        filmWriter.Events(events);
                        if (sim.TickCount % filmEvery == 0 || sim.Outcome != Outcome.Running) { filler.Fill(snap); filmWriter.Frame(sim.TickCount, snap); }
                    }
                    var hf = sim.State.Hearthfire;
                    if (hf.Hp < lowestFire) { lowestFire = hf.Hp; lowestTick = sim.TickCount; }
                    if (sim.State.Clock.Phase == Phase.Dusk && lastPhase == Phase.Day) r.Marks.Add($"{sim.TickCount}:dusk:dusk of night {sim.State.Clock.Day}");
                    foreach (var e in events)
                        if (!breachMarked && e.Type == CoreEvents.WallDestroyed && e.Other != 1) { breachMarked = true; r.Marks.Add($"{sim.TickCount}:first_breach:the first wall broken"); }
                }
                long took = tickClock.ElapsedTicks;
                simTicks += took; if (took > worst) worst = took; ticksThisNight++;
                if (profile && sim.State.Clock.Day != profNight) { ProfileLine(profNight); profNight = sim.State.Clock.Day; }
                if (hashEvery > 0 && sim.TickCount % hashEvery == 0) Console.WriteLine($"hash tick {sim.TickCount} {sim.Hash():x16}");
                if (reportAt > 0 && sim.TickCount == reportAt && logCommands != null) File.WriteAllText(logCommands + $".report-{reportAt}.txt", sim.HashReport());
                if (moversUpTo > 0 && logCommands != null && sim.TickCount <= moversUpTo) MoversLine(sim, logCommands + ".movers.txt");
                if (saveAt > 0 && logCommands != null && sim.TickCount == saveAt)
                {
                    File.WriteAllBytes(logCommands + ".state", sim.SaveState());
                    var probe2 = Hollowtide.Game.Sim.ResumeState(map, set, File.ReadAllBytes(logCommands + ".state"), options);
                    ulong at = probe2.Hash();
                    for (int k = 0; k < 600; k++) probe2.Tick();
                    File.WriteAllText(logCommands + ".state.txt", $"tick {saveAt} hash {at:x16}\ntick {saveAt + 600} hash {probe2.Hash():x16} (600 ticks played on from the loaded state, no commands)\n");
                }
                var st = sim.State;
                int day = st.Clock.Day;
                if (day > nights) break;
                cur = Night(Math.Max(1, day));
                counter.Observe(events);
                planBot?.Credit.Observe(events);   // 23 Nov: each concept's kills, damage and repairs (ConceptCredit)
                cur.WallDamageTaken += counter.WallDamageTaken - wallSeen; wallSeen = counter.WallDamageTaken;
                cur.UnitsLost += counter.UnitsLost - unitsSeen; unitsSeen = counter.UnitsLost;
                foreach (var e in events)
                {
                    switch (e.Type)
                    {
                        case CoreEvents.BuildingDestroyed:
                            cur.BuildingsLost++;
                            {
                                string lostKind = e.Kind >= 0 ? t.Buildings[e.Kind].Name : "building";
                                string byKind = lastAttacker.TryGetValue(e.Id, out int bk) ? t.Enemies[bk].Name : "unknown";
                                string key = lostKind + " by " + byKind;
                                cur.BuildingsLostBy[key] = cur.BuildingsLostBy.TryGetValue(key, out int bl) ? bl + 1 : 1;
                            }
                            if (lastAttacker.TryGetValue(e.Id, out int ak2) && t.Enemies[ak2].Name.Contains("archer") && e.Kind >= 0 && t.Buildings[e.Kind].Role == BuildingRole.Tower) cur.TowersLostToArchers++;
                            lastAttacker.Remove(e.Id);
                            break;
                        case CoreEvents.EnemyShot: case CoreEvents.FireArrow: lastAttacker[e.Other] = e.Kind; break;
                        case CoreEvents.Hit:
                            if (e.Id == st.Hero.Id) cur.HeroDamageTaken += e.Amount;
                            else if (Ids.Kind(e.Id) == Ids.KindBuilding && Ids.Kind(e.Other) == Ids.KindEnemy && sim.World.Enemies.TryResolve(e.Other, out int es)) lastAttacker[e.Id] = sim.World.Enemies.kind[es];
                            else if (Ids.Kind(e.Id) == Ids.KindWall && Ids.Kind(e.Other) == Ids.KindEnemy && sim.World.Enemies.TryResolve(e.Other, out int ws)) WallHit(e.Id, sim.World.Enemies.kind[ws], e.Amount);
                            break;
                        case CoreEvents.ChargeHit: WallHit(e.Other, e.Kind >= 0 && sim.World.Enemies.TryResolve(e.Id, out int ox) ? sim.World.Enemies.kind[ox] : -1, e.Amount); break;
                        case CoreEvents.WallDestroyed:
                            cur.WallsLost++;
                            if (e.Other != 1)                                                    // broken, not burnt down
                            {
                                int alive = 0;
                                for (int s2 = 0; s2 < st.Enemies.High; s2++) if (st.Enemies.IsAlive(s2)) alive++;
                                string by = lastWallAttacker.TryGetValue(e.Id, out int wk) && wk >= 0 ? t.Enemies[wk].Name : "unknown";
                                cur.Breaches.Add((sim.TickCount, by, Vec2.Dist(e.Pos, st.Hearthfire.Pos), alive));
                            }
                            lastWallAttacker.Remove(e.Id);
                            break;
                        case CoreEvents.BeltDestroyed: cur.BeltTilesLost++; break;
                        case CoreEvents.ItemProduced: cur.ItemsMade++; break;
                        case CoreEvents.PileAdded:
                            cur.PileAdded += e.Other;
                            if (e.Kind == st.ItemIndex("plank")) cur.PlanksDelivered += e.Other;
                            break;
                        case CoreEvents.PileSpent: cur.PileSpent += e.Other; break;
                        case CoreEvents.ItemLost: cur.ItemsStolen++; break;
                    }
                }
                cur.Wrong.Observe(sim); cur.Leaks.Observe(sim);
                bool heroDead = st.Hero.State == HeroState.Dead;
                if (heroDead && !heroWasDead) cur.HeroDeaths++;
                heroWasDead = heroDead;
                // 22 Nov (his base builds its towers at dusk): the rules are read as the base meets the night, at the end of dusk
                if (st.Clock.Phase == Phase.Night && lastPhase == Phase.Dusk) cur.Sense = SenseRules.Check(sim, cur.PileAdded, cur.PileSpent, liveRifts, cur.Night);
                if (st.Clock.Phase == Phase.Dusk && lastPhase == Phase.Day)
                {
                    Standing(sim, cur.StandingAtDusk);
                    // 13 Nov evening (the planner's measures): planks in the pile, and buildings the game itself says are idle for want of a
                    // connection: nothing coming in (NoInput, a tower's NoAmmo) or their output with no way out (OutputFull, no belt out).
                    int plank = st.ItemIndex("plank");
                    cur.PlanksAtDusk = plank >= 0 ? st.PileByItem[plank] : 0;
                    if (KeepBasesAtDusk) r.BasesAtDusk.Add(StyleBase.LayoutOf(sim));
                    if (bot != null) { cur.WallLayersAtDusk = bot.WallLayersStanding(); cur.ShareOutsideAtDusk = bot.ShareOutsideWalls(); }
                    var wb = sim.World.Buildings;
                    for (int s = 0; s < wb.High; s++)
                    {
                        if (!wb.IsAlive(s) || wb.Items[s].Wrecked) continue;
                        var bi = wb.Items[s];
                        if (bi.Idle == IdleReason.NoInput || bi.Idle == IdleReason.NoAmmo || (bi.Idle == IdleReason.OutputFull && bi.OutWayCount == 0)) cur.NotConnectedAtDusk++;
                    }
                }
                lastPhase = st.Clock.Phase;
                if (bot != null && bot.WoodSpentRebuilding != woodRebuiltSeen) { cur.WoodSpentRebuilding += bot.WoodSpentRebuilding - woodRebuiltSeen; woodRebuiltSeen = bot.WoodSpentRebuilding; }
                while (bot != null && techsSeen < bot.Bought.Count) { cur.Techs.Add(bot.Bought[techsSeen].tech); techsSeen++; }
                cur.Embers = sim.EmbersEarned;
                if (st.Clock.Phase != Phase.Day && st.Hearthfire.MaxHp > 0)
                {
                    float pct = Math.Max(0, st.Hearthfire.Hp) / st.Hearthfire.MaxHp * 100f;
                    if (cur.LowestCorePct < 0 || pct < cur.LowestCorePct) cur.LowestCorePct = pct;
                    if (pct < r.LowestCorePct) r.LowestCorePct = pct;
                }
                if (st.Clock.Tick % 20 == 0)                                                     // once a game second
                {
                    for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) wallsSeen.Add(sim.World.Walls.IdOf(s));
                    if (st.Clock.Phase == Phase.Day)                                              // Yassine: no idle workers; the game's own reason, by day
                    {
                        var pb = sim.World.Buildings;
                        for (int s = 0; s < pb.High; s++)
                        {
                            if (!pb.IsAlive(s) || pb.Items[s].Wrecked) continue;
                            var role = t.Buildings[pb.Items[s].Kind].Role;
                            if ((role != BuildingRole.Extractor && role != BuildingRole.Refiner) || pb.Items[s].Idle == IdleReason.None) continue;
                            string why = pb.Items[s].Idle.ToString();
                            cur.IdleProducerSeconds[why] = cur.IdleProducerSeconds.TryGetValue(why, out int ip) ? ip + 1 : 1;
                        }
                    }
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
                if (trace > 0 && day <= trace && st.Clock.Phase != Phase.Day && st.Clock.Tick % 100 == 0) TraceLine(sim, bot);
                OnTick?.Invoke(sim);
                if (sim.Outcome == Outcome.Lost) r.LostNight = day;
            }
            if (commandLog != null)
            {
                commandLog.WriteLine(CommandLog.End(sim.TickCount, new[] { sim.Outcome == Outcome.Lost ? $"lost on night {sim.State.Clock.Day}" : $"played to tick {sim.TickCount}" }, sim.Hash()));
                commandLog.Dispose();
            }
            if (filmWriter != null || recordDir != null)
            {
                if (lowestTick > 0) r.Marks.Add($"{lowestTick}:lowest_hearthfire:the fire at its lowest");
                r.Marks.Add($"{sim.TickCount}:end:{(sim.Outcome == Outcome.Lost ? "the fire goes out" : "the end")}");
                filmWriter?.Dispose();
                if (recordDir != null) File.WriteAllBytes(Path.Combine(recordDir, "keys", sim.TickCount + ".state"), sim.SaveState());
            }
            r.Ticks = sim.TickCount;
            r.LastNight = r.LostNight > 0 ? r.LostNight : Math.Min(nights, sim.State.Clock.Day > nights ? nights : sim.State.Clock.Day);
            r.Won = r.LostNight == 0 && (sim.Outcome == Outcome.Won || sim.State.Clock.Day > nights);
            r.ReachedWinter = winterFirst > 0 && r.LastNight >= winterFirst;
            int winterLast = winterFirst + sim.Content.Calendar.NightsPerSeason - 1;
            r.SurvivedWinter = r.ReachedWinter && (r.LostNight == 0 ? r.LastNight >= Math.Min(winterLast, nights) : r.LostNight > winterLast);
            r.SimHash = sim.Hash();
            foreach (var st in sim.World.Stuck)
                r.Stuck.Add($"tick {st.Tick} ({st.Tick / SimTime.TicksPerSecond / 60}:{st.Tick / SimTime.TicksPerSecond % 60:00}): {sim.Content.Tables.Enemies[st.Kind].Name} {st.EnemyId} at ({st.Pos.x:0.#},{st.Pos.y:0.#})");
            StepSplit.Add(sim);   // 14 Nov evening: the step's parts, summed over every game
            r.RunSeconds = (float)watch.Elapsed.TotalSeconds;
            r.WallsBuilt = wallsSeen.Count;
            foreach (int id in wallsSeen) if (!wallsTouched.Contains(id)) r.WallsNeverTouched++;
            if (planBot != null) { r.PlanSkipped = planBot.Skipped; r.PlanLog = planBot.Log; r.PlanDone = planBot.Done; r.Credit = planBot.Credit; r.WoodSpentRebuildingPlan = planBot.WoodSpentRebuilding; }
            if (bot != null) { r.PlannerSeconds = bot.PlannerMilliseconds / 1000f; r.PlannerCopies = bot.PlannerCopies; r.PlannerRepairs = bot.PlannerRepairs; r.BlocksBuilt = bot.BlocksBuilt; r.LookAheads = bot.LookAheads; r.LookAheadChanges = bot.LookAheadChanges; r.BlocksDeliveringDusk1 = bot.BlocksDeliveringDusk1; r.PlanksPerMinute = bot.PlanksPerMinuteMeasured; r.PlanksPerMinuteForecast = bot.PlanksPerMinuteForecast; foreach (var c in bot.Relinks) r.RelinkCases[c] = r.RelinkCases.TryGetValue(c, out int rc) ? rc + 1 : 1; }
            return r;
        }

        static void TraceLine(Hollowtide.Game.Sim sim, Bot bot)
        {
            var st = sim.State;
            var h = st.Hero;
            var fire = st.Hearthfire.Pos;
            int nearFire = 0, alive = 0, nearHero = 0;
            float heroNearest = float.MaxValue;
            for (int s = 0; s < st.Enemies.High; s++)
            {
                if (!st.Enemies.IsAlive(s)) continue;
                alive++;
                var p = new Vec2(st.Enemies.X[s], st.Enemies.Y[s]);
                if (Vec2.Dist(p, fire) < 6) nearFire++;
                float dh = Vec2.Dist(p, h.Pos);
                if (dh < 12) nearHero++;
                if (dh < heroNearest) heroNearest = dh;
            }
            var towers = new List<string>();
            var w = sim.World;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                var k = sim.Content.Tables.Buildings[b.Kind];
                if (k.Name == "combiner" || k.Name == "unloader")
                {
                    var stock = new List<string>();
                    if (b.Stock != null) for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) stock.Add($"{b.Stock[i]} {sim.State.ItemName(i)}");
                    towers.Add($"{k.Name}@{b.Pos.x:0},{b.Pos.y:0}{(b.Wrecked ? " WRECK" : "")} holds {string.Join(", ", stock.DefaultIfEmpty("nothing"))}, out {b.OutTotal}, stall {b.Stall}, ways out {b.OutWayCount}");
                }
                if (k.Name == "barracks")
                {
                    var stock = new List<string>();
                    if (b.Stock != null) for (int i = 0; i < b.Stock.Length; i++) if (b.Stock[i] > 0) stock.Add($"{b.Stock[i]} {sim.State.ItemName(i)}");
                    towers.Add($"barracks@{b.Pos.x:0},{b.Pos.y:0}{(b.Wrecked ? " WRECK" : "")} holds {string.Join(", ", stock.DefaultIfEmpty("nothing"))}; units alive {st.Units.Count}");
                }
                if (k.Role != BuildingRole.Tower) continue;
                int inRange = 0;
                for (int e = 0; e < st.Enemies.High; e++) if (st.Enemies.IsAlive(e) && Vec2.Dist(new Vec2(st.Enemies.X[e], st.Enemies.Y[e]), b.Pos) <= k.Range) inRange++;
                towers.Add($"{k.Name}@{b.Pos.x:0},{b.Pos.y:0}{(b.Wrecked ? " WRECK" : "")} ammo {b.StockTotal}+{(b.Shots == null ? 0 : b.Shots.Sum())} in range {inRange}");
            }
            Console.WriteLine($"t={st.Clock.Tick / 20,4}s d{st.Clock.Day} {st.Clock.Phase} fire {st.Hearthfire.Hp:0}/{st.Hearthfire.MaxHp:0} at {fire.x:0},{fire.y:0}; enemies {alive}, {nearFire} at the fire; hero {h.State} {h.Weapon} hp {h.Hp:0} at {h.Pos.x:0},{h.Pos.y:0} carrying {h.StackCount}, {nearHero} enemies within 12 m (nearest {heroNearest:0} m)");
            foreach (var tw in towers) Console.WriteLine("    " + tw);
            if (bot != null) { foreach (var l in bot.Log) Console.WriteLine("    bot " + l); bot.Log.Clear(); }
        }

        /// <summary>What stands: buildings by kind (ruins left out), wall pieces, belt tiles, the core level.</summary>
        static void Standing(Hollowtide.Game.Sim sim, SortedDictionary<string, int> into)
        {
            into.Clear();
            var w = sim.World;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.Items[s].Wrecked) continue;
                string k = sim.Content.Tables.Buildings[w.Buildings.Items[s].Kind].Name;
                into[k] = into.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            into["wall_pieces"] = w.Walls.Count;
            int belts = 0;
            for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s)) belts++;
            into["belt_tiles"] = belts;
            into["core_level"] = sim.State.Hearthfire.Level;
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
