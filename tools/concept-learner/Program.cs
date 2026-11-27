using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Headless;
using Newtonsoft.Json.Linq;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// The concept learner. Modes (each run by make concept-learner-chunk ARGS="..." under the build lock):
    ///   train [--minutes 4] [--pop 16] [--seeds 4]   learn a few minutes, resumed from out/state.json (seeds 10000 and up)
    ///   eval [--seeds 1-4]                            the best chooser and the lane bot on the test seeds, and the advice (out/advice.txt)
    ///   films [--seeds 1-4]                           its best and worst test game as films, added to his Replays menu as "Concept learner"
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string mode = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "train";
            var a = new Dictionary<string, string>();
            for (int i = 0; i < args.Length - 1; i++) if (args[i].StartsWith("--")) a[args[i].Substring(2)] = args[i + 1];
            string content = a.GetValueOrDefault("content", Path.Combine(Root(), "content"));
            // a wave idea to try (never the real content): --wave "runner:3@0,husk:1@25,runner:5@50,husk:2@50" plays night 1 as those groups, from a copy
            if (a.TryGetValue("wave", out var wave) && mode != "bench-time") content = Bench.WaveContent(content, Path.Combine(Here(), "out", "wave-content"), Bench.ParseWave(wave), false, false, 0);
            // the needs and the facts of this content and stage, from a game and a bot made once to read them
            var probe = Sim.Create(MapData.FromFile(Path.Combine(content, "maps", Games.Map + ".json")), ContentSet.FromDirectory(content), 1);
            Day1Seconds = probe.State.Clock.SecondsLeftInPhase;
            if (a.TryGetValue("stage", out var stage0)) Games.StageOverride = stage0;   // known before the brain's list of choices is built (the aim choices open with a stage)
            Policy.Use(new PlanBot(probe, Games.BasePlan()));
            if (a.TryGetValue("threads", out var th)) Games.Threads = int.Parse(th);
            if (a.TryGetValue("policy", out var pf)) Report.PolicyFile = pf;
            if (a.TryGetValue("hidden", out var hid)) { var hs = hid.Split(','); Policy.Hidden = int.Parse(hs[0]); Policy.Hidden2 = hs.Length > 1 ? int.Parse(hs[1]) : 0; Policy.Hidden3 = hs.Length > 2 ? int.Parse(hs[2]) : 0; }
            if (a.TryGetValue("masks", out var mf)) Policy.MasksFile = mf;   // --hidden 24 or 24,12 (two layers)
            Policy.Profile = a.GetValueOrDefault("profile", "no") == "yes";
            Learn.Play = a.GetValueOrDefault("play", "centre");
            if (a.TryGetValue("throw-seed", out var ths)) Games.ThrowSeed = ulong.Parse(ths);
            if (a.TryGetValue("state", out var sn)) Learn.StateName = sn;
            // the reward's numbers: reward.json beside the built program (a pinned program keeps its own copy), or --reward <file>
            Games.BestWoodContent = content;
            try { Games.RW = RewardNumbers.Load(a.TryGetValue("reward", out var rwf) ? rwf : null); }
            catch (InvalidOperationException e) { Console.WriteLine("reward.json: " + e.Message); return 2; }
            if (a.TryGetValue("camp-cap", out var cap)) Policy.CampCap = int.Parse(cap);
            if (a.TryGetValue("stage", out var stg)) Games.StageOverride = stg;   // --stage 2: this run's stage, whatever stages.json says
            // a number of a building row to try (never the real content): --tweak lumber_camp.secondsPerItem=2,lumber_camp.cost.wood=90 plays on a copy with it
            if (a.TryGetValue("tweak", out var tweak)) content = Tweaked(content, tweak);
            switch (mode)
            {
                case "same": return Same(content, a);
                case "bench": return Bench.Run(content, a);
                case "bench-time": return Bench.Time(content, a);
                case "bench-eco": return Bench.Eco(content, a);
                case "rules": return Rules.Run(content, a);
                case "proof-point": return Proof.Point(content, a);
                case "seed-classes": return Proof.SeedClasses(content, a);
                case "night-rows": return Proof.NightRows(content, a);   // one line per game and night: walls, breaches, fire (his wall pieces question)
                case "bench-hero": return Bench.Hero(content, a);
                case "train": return Learn.Run(content, a);
                case "eval": return Report.Eval(content, a);
                case "trace": return Trace.Run(content, a);
                case "lean": return Learn.Lean(a);
                case "learn-test": return Learn.SelfTest();
                case "reward-test": return GarrisonReward.Test();   // FTT-340: the garrison terms on made up nights
                case "fresh-hidden": return Learn.FreshHidden(a);
                case "halve": return Learn.Halve(a);
                case "widen": return Learn.Widen(a);
                case "floor-reset": return Learn.FloorReset(a);
                case "bench-build": return BuildBench.Run(content, a);
                case "red-report": return Red.Run(content, a);
                case "films-install": return Report.Install(a["src"]);   // films written elsewhere (a pinned program) into his Replays, each under its own file
                case "films": return Report.Films(content, a);
                default: Console.WriteLine("modes: train, eval, films"); return 2;
            }
        }

        /// <summary>
        /// The proof that games in parallel are the games one by one: the same choosers on the same seeds, played on one thread then on
        /// Games.Threads, must end with the same game hash, night and ticks each. Prints the games per minute both ways.
        /// </summary>
        static int Same(string content, Dictionary<string, string> a)
        {
            int n = int.Parse(a.GetValueOrDefault("games", "12")), nights = int.Parse(a.GetValueOrDefault("nights", "9"));
            var basePlan = Games.BasePlan();
            var st = Learn.State.Load(basePlan);
            var rnd = new Random(1);
            var plans = Enumerable.Range(0, n).Select(i => new Policy(st.Mean.Select((m, k) => m + st.Spread[k] * (rnd.NextDouble() * 2 - 1)).ToArray()).Into(basePlan)).ToList();
            var seeds = Enumerable.Range(0, n).Select(i => (ulong)(20000 + i % 3)).ToList();
            Tournament.GameResult[] Run(int threads)
            {
                var r = new Tournament.GameResult[n];
                Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => r[i] = Games.Play(content, plans[i], seeds[i], nights));
                return r;
            }
            var w = Stopwatch.StartNew(); var one = Run(1); double t1 = w.Elapsed.TotalMinutes;
            w.Restart(); var many = Run(Games.Threads); double tn = w.Elapsed.TotalMinutes;
            int diff = 0;
            for (int i = 0; i < n; i++)
                if (one[i].SimHash != many[i].SimHash || one[i].LostNight != many[i].LostNight || one[i].Ticks != many[i].Ticks)
                { diff++; Console.WriteLine($"DIFFERENT game {i} seed {seeds[i]}: one by one hash {one[i].SimHash:x16} night {one[i].LostNight} ticks {one[i].Ticks}, in parallel {many[i].SimHash:x16} night {many[i].LostNight} ticks {many[i].Ticks}"); }
            Console.WriteLine($"{n} games: {(diff == 0 ? "the same in parallel as one by one" : diff + " differ")}; one by one {n / t1:0.0} games a minute, on {Games.Threads} threads {n / tn:0.0} games a minute");
            return diff == 0 ? 0 : 1;
        }

        public static string Tweaked(string content, string tweak)
        {
            string dir = Path.Combine(Here(), "out", "tweak-content", string.Concat(tweak.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')));
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            foreach (var f in Directory.GetFiles(content, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            foreach (var f in Directory.GetFiles(Path.Combine(content, "maps"), Games.Map + ".json")) File.Copy(f, Path.Combine(dir, "maps", Path.GetFileName(f)), true);
            // a tweak: [file:]row.field[.field]=number; the file is buildings unless named (nodes:woods.secondsPerItem=2: a camp's output rate is the trees' row)
            foreach (var one in tweak.Split(','))
            {
                var kv = one.Split('='); string file = "buildings", rest = kv[0];
                if (rest.Contains(':')) { file = rest.Split(':')[0]; rest = rest.Split(':')[1]; }
                var path = rest.Split('.');
                string at0 = Path.Combine(dir, file + ".json");
                var rows = JObject.Parse(File.ReadAllText(at0));
                JToken at = rows[path[0]] ?? throw new ArgumentException($"--tweak: no row \"{path[0]}\" in {file}.json");
                for (int i = 1; i < path.Length - 1; i++) at = at[path[i]] ?? throw new ArgumentException($"--tweak: no \"{path[i]}\" in {path[0]}");
                at[path[path.Length - 1]] = double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
                File.WriteAllText(at0, rows.ToString());
            }
            return dir;
        }

        /// <summary>How long day 1 lasts in this content (read from a new game's clock), stamped on every report with the content's commit.</summary>
        public static double Day1Seconds;
        public static string ContentStamp(string content)
        {
            // a pinned run (proof.sh) plays one commit's own files: the pin says which, in a small file at its root
            string pinned = Path.Combine(Root(), "PINNED");
            if (File.Exists(pinned)) { var w = File.ReadAllText(pinned).Trim().Split(' '); return $"{w[1]} (pinned at commit {w[0]})"; }
            // a copy of a commit's files with no pin file (the push check): PROOF_COMMIT names the commit when the caller sets it
            string named = Environment.GetEnvironmentVariable("PROOF_COMMIT");
            if (!string.IsNullOrEmpty(named)) return $"of commit {named}";
            try
            {
                var psi = new ProcessStartInfo("git", $"-C \"{Root()}\" log -1 --format=%h -- content") { RedirectStandardOutput = true, UseShellExecute = false };
                using var pr = Process.Start(psi); string h = pr.StandardOutput.ReadToEnd().Trim(); pr.WaitForExit();
                if (h == "") return "of a copy of a commit's files (no commit id given: set PROOF_COMMIT)";
                return h + (Path.GetFullPath(content) == Path.GetFullPath(Path.Combine(Root(), "content")) ? "" : " (a copy with a test wave)");
            }
            catch { return "unknown"; }
        }

        /// <summary>This tool's folder (out/ lives here) and the repo root.</summary>
        public static string Here()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Hollowtide.ConceptLearner.csproj"))) d = d.Parent;
            return d?.FullName ?? ".";
        }
        public static string Root() => Path.GetFullPath(Path.Combine(Here(), "..", ".."));
        public static string Stamp() => DateTime.Now.ToString("HH:mm:ss");
    }

    /// <summary>Plays the plan bot with a chooser through the headless game loop (Tournament.Play), so the games, stats and films are the bots' own.</summary>
    public static class Games
    {
        public const string Map = "abbey";
        /// <summary>The base the chooser drives: no moves of its own, every concept known (tools/concept-learner/base.json); the chooser alone decides what is done.</summary>
        public static string Base => Path.Combine(Program.Here(), "base.json");
        /// <summary>
        /// The stages of what it may build, one named setting (tools/concept-learner/stages.json): "stage" says which is on, each stage lists
        /// the building kinds allowed (the bots' scripts read the list from the plan: Plan.Allow), and "bar" is his bar for a night properly held.
        /// </summary>
        public static readonly JObject Stages = JObject.Parse(File.ReadAllText(Path.Combine(Program.Here(), "stages.json")));
        public static string StageOverride;
        public static string Stage => StageOverride ?? (string)Stages["stage"];
        /// <summary>The base plan (no moves, the hero aside at night) with this stage's allowed kinds.</summary>
        public static PlanBot.Plan BasePlan()
        {
            var p = PlanBot.Plan.Read(Base);
            // "allow": null opens every kind (the plan bot reads no list as no limit)
            p.Allow = Stages["stages"][Stage]["allow"] is JArray al ? new HashSet<string>(al.Select(x => (string)x)) : null;
            return p;
        }

        static readonly ThreadLocal<Dictionary<string, ContentSet>> Sets = new ThreadLocal<Dictionary<string, ContentSet>>(() => new Dictionary<string, ContentSet>());

        /// <summary>
        /// A variant of the nights' waves (23 Nov, so the brain does not overfit our waves and builds more when more comes): a copy of the
        /// content where every group of nights 1 to nights is scaled, the whole wave by total and each monster kind by its own factor.
        /// </summary>
        public static string Variant(string content, string dir, int nights, double total, Func<string, double> byKind)
        {
            Directory.CreateDirectory(Path.Combine(dir, "maps"));
            foreach (var f in Directory.GetFiles(content, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            var map = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", Map + ".json")));
            var list = (JArray)map["waves"]["nights"];
            for (int n = 0; n < Math.Min(nights, list.Count); n++)
                foreach (var rift in ((JObject)list[n]["byRift"]).Properties())
                    foreach (JObject g in (JArray)rift.Value)
                        g["count"] = Math.Max(1, (int)Math.Round((double)g["count"] * total * byKind((string)g["enemy"])));
            File.WriteAllText(Path.Combine(dir, "maps", Map + ".json"), map.ToString());
            return dir;
        }

        /// <summary>hero: "fight" (the hero fights, his choices ranked by the chooser), "extra" (he does not attack: the towers alone), "scripted" (the bots' fixed hero); null keeps the plan's own.</summary>
        /// <summary>
        /// The three kinds of game every chooser plays each round (decided for him, 23 Nov: every part of the one network under pressure every
        /// round). A, the base alone: the hero does not attack, all building needs open. B, the hero drill: the hero's choices plus walls and
        /// repair only, no tower and no camp beyond what stands at the start. C, everything together, the real game: counts double.
        /// </summary>
        /// <summary>The reward's version, written in every proof's recipe: change it whenever Reward changes.</summary>
        /// <summary>The reward's numbers and version, from reward.json (the one source: a reward tweak is an edit there, with its version line changed).</summary>
        public static RewardNumbers RW;
        public static string RewardVersion => RW.Version;
        public static readonly (string Name, string Hero, bool Drill, double Weight)[] Kinds =
        {
            ("base alone", "extra", false, 1.0), ("hero drill", "fight", true, 1.0), ("together", "fight", false, 2.0),
        };
        /// <summary>The wall kinds this stage allows (what the hero drill may still build), read from the walls row.</summary>
        static HashSet<string> DrillAllow()
        {
            var walls = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(Program.Root(), "content", "buildings.json")))["walls"];
            return Stages["stages"][Stage]["allow"] is JArray al ? new HashSet<string>(al.Select(x => (string)x).Where(k => walls[k] != null)) : new HashSet<string>(walls.Properties().Select(p => p.Name));
        }

        /// <summary>
        /// The hero drill's own setting (23 Nov: "the hero drill is not a hero drill while the map's own arrow tower fights in it"): a copy of
        /// the content where the map starts with no tower, made once per content folder. The other kinds of game keep the map's tower.
        /// </summary>
        static readonly Dictionary<string, string> drillDirs = new Dictionary<string, string>();
        static string DrillContent(string content)
        {
            lock (drillDirs)
            {
                if (drillDirs.TryGetValue(content, out var d)) return d;
                // the folder's name is the content's path with every other sign as a dash; a long one keeps its last 120 signs (cut from the
                // NAME, never from the whole path: cut from the path it could begin with a slash and land at the disk's root, seen by the hero session)
                string name = string.Concat(Path.GetFullPath(content).Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).TrimStart('-');
                if (name.Length > 120) name = name.Substring(name.Length - 120).TrimStart('-');
                d = Path.Combine(Program.Here(), "out", "drill-content", name);
                Bench.WaveContent(content, d, null, false, true, 0);
                return drillDirs[content] = d;
            }
        }

        /// <summary>--throw-seed N: a game on this seed throws on purpose (the check that a throwing game is reported and left out, never counted).</summary>
        public static ulong ThrowSeed;

        /// <summary>
        /// A game that throws (a fault in the rules or in a script, 24 Nov: "Sequence contains no elements" in a supply line with no belt
        /// tile killed a whole test point): caught here and given back as an ERROR GAME (Error set, nothing else), so the point or the
        /// round goes on. An error game is reported and left out of every average; it is never a night held and never a night lost.
        /// </summary>
        public static Tournament.GameResult PlayCaught(string content, PlanBot.Plan plan, ulong seed, int nights, Recorder rec = null, string hero = null, bool drill = false)
        {
            try { if (ThrowSeed != 0 && seed == ThrowSeed) throw new InvalidOperationException("thrown on purpose (--throw-seed)"); return Play(content, plan, seed, nights, rec, hero, drill); }
            catch (Exception e) { return new Tournament.GameResult { Who = "concept", Map = Map, Seed = seed, Error = $"{e.GetType().Name}: {e.Message}" + (e.StackTrace is string st ? " | " + string.Join(" < ", st.Split('\n').Take(3).Select(l => l.Trim())) : "") }; }
        }
        /// <summary>The games that did not throw.</summary>
        public static bool Ok(Tournament.GameResult g) => g != null && g.Error == null;
        /// <summary>In how many of these games a night was held: error games are left out of both the count and the total.</summary>
        public static (int held, int of) HeldCount(IEnumerable<Tournament.GameResult> games, int night)
        {
            var ok = games.Where(Ok).ToList();
            return (ok.Count(x => x.LostNight == 0 ? x.LastNight >= night : x.LostNight > night), ok.Count);
        }

        public static Tournament.GameResult Play(string content, PlanBot.Plan plan, ulong seed, int nights, Recorder rec = null, string hero = null, bool drill = false)
        {
            if (!Sets.Value.TryGetValue(content, out var set)) { if (Sets.Value.Count > 8) Sets.Value.Clear(); Sets.Value[content] = set = ContentSet.FromDirectory(content); }
            Recorder.Current = rec;
            var mine = plan.Copy(); if (hero != null) mine.Hero = hero;
            if (drill) { mine.Allow = DrillAllow(); content = DrillContent(content); }
            try { return Tournament.Play(content, set, "concept", Map, seed, nights, plan: mine); }
            finally { Recorder.Current = null; }
        }

        /// <summary>
        /// The first things the bot built on day 1, in order, from its own log (23 Nov, his "it doesn't start by building lumber jack ...
        /// It builds many turrets and belt before that"): each with its second and a plain word (lumber camp, belt, arrow tower, wall ...).
        /// </summary>
        public static List<(int second, string what)> FirstBuilt(Tournament.GameResult r, int count = 5)
        {
            var list = new List<(int, string)>();
            foreach (string l in r.PlanLog)
            {
                if (!(l.StartsWith("[need:") || l.StartsWith("[belts]"))) continue;
                int d = l.IndexOf(" day 1 t="); if (d < 0) { if (l.Contains(" day ")) break; continue; }
                int from = d + 9, to = l.IndexOf('s', from); if (to < 0 || !int.TryParse(l.Substring(from, to - from), out int sec)) continue;
                string rest = l.Substring(to + 1).Trim();
                string what = rest.Contains("a camp") ? "lumber camp" : rest.Contains("sawmill") ? "sawmill" : rest.Contains("lengthens the line") || rest.Contains("belt") ? "belt"
                    : rest.Contains("wall") ? "wall" : rest.Contains(" tower") ? rest.Substring(0, rest.IndexOf(" tower") + 6) : rest.Contains("ballista") ? "ballista" : rest.Length > 40 ? rest.Substring(0, 40) : rest;
                list.Add((sec, what));
                if (list.Count >= count) break;
            }
            return list;
        }
        /// <summary>One line of the bot's building log: the day, the game second, and what was built (a plain word), with a belt's length when it is one.</summary>
        public static IEnumerable<(int day, int second, string what, double metres, string text)> Built(Tournament.GameResult r)
        {
            foreach (string l in r.PlanLog)
            {
                if (!(l.StartsWith("[need:") || l.StartsWith("[belts]"))) continue;
                int d = l.IndexOf(" day "); if (d < 0) continue;
                int t = l.IndexOf(" t=", d); if (t < 0) continue;
                if (!int.TryParse(l.Substring(d + 5, t - d - 5), out int day)) continue;
                int to = l.IndexOf('s', t + 3); if (to < 0 || !int.TryParse(l.Substring(t + 3, to - t - 3), out int sec)) continue;
                string rest = l.Substring(to + 1).Trim();
                bool belt = rest.Contains("lengthens the line") || (rest.Contains("belt") && !rest.Contains("a camp"));
                string what = rest.Contains("a camp") ? "lumber camp" : rest.Contains("sawmill") ? "sawmill" : belt ? "belt"
                    : rest.Contains("wall") ? "wall" : rest.Contains(" tower") ? rest.Substring(0, rest.IndexOf(" tower") + 6) : rest.Contains("ballista") ? "ballista" : rest.Length > 40 ? rest.Substring(0, 40) : rest;
                double m = 0;
                if (belt) { var mm = System.Text.RegularExpressions.Regex.Match(rest, @"(\d+) m\b"); m = mm.Success ? double.Parse(mm.Groups[1].Value) : 5; }
                yield return (day, sec, what, m, rest);
            }
        }
        /// <summary>The game second the first lumber camp was ordered on day 1 (-1: none that day).</summary>
        public static int FirstCampSecond(Tournament.GameResult r) { foreach (var b in Built(r)) { if (b.day != 1) break; if (b.what == "lumber camp") return b.second; } return -1; }
        /// <summary>Camps ordered on day 1 by a given second (a camp stands a few seconds after its order).</summary>
        public static int CampsBy(Tournament.GameResult r, int second) => Built(r).Count(b => b.day == 1 && b.what == "lumber camp" && b.second <= second);

        /// <summary>His words: on day 1 the first thing the bot builds is a lumber camp (nothing else is ordered before it). The line lists the first five things built.</summary>
        public static bool CampFirst(Tournament.GameResult r, out string line)
        {
            var first = FirstBuilt(r);
            line = first.Count == 0 ? "nothing was built on day 1" : "first built: " + string.Join(", ", first.Select(f => $"{f.what} at {f.second} s"));
            return first.Count > 0 && first[0].what == "lumber camp";
        }

        /// <summary>
        /// Towers fed (23 Nov, his "we really need turret fed as metric"): over a night, the share of each tower's time spent holding a shot
        /// it can use (the bots count a second as empty when the tower holds no usable shot, so planks in an arrow tower count as empty).
        /// fed: towers empty 5 seconds or less (his bar); share: the mean over the towers, 0 to 1; no tower: 0 of 0, share 0.
        /// </summary>
        public static (int fed, int towers, double share) Fed(PlanBot.NightLine b, Recorder rec)
        {
            if (b == null || b.Towers.Count == 0) return (0, 0, 0);
            double len = rec != null && rec.NightLength.TryGetValue(b.Night, out int nl) && nl > 0 ? nl : Math.Max(1, b.Towers.Values.Max(t => t.EmptySeconds));
            return (b.Towers.Values.Count(t => t.EmptySeconds <= 5), b.Towers.Count, b.Towers.Values.Average(t => 1 - Math.Min(1.0, t.EmptySeconds / len)));
        }

        /// <summary>Wood the hero carried into the pile by hand on a day, from the bot's own log ("the hero unloads N into the pile").</summary>
        public static int HeroHands(Tournament.GameResult r, int day)
        {
            int sum = 0; string tag = $" day {day} t=";
            foreach (string l in r.PlanLog)
            {
                if (!l.StartsWith("[hero:") || !l.Contains(tag)) continue;
                int u = l.IndexOf("the hero unloads "); if (u < 0) continue;
                int from = u + 17, to = l.IndexOf(' ', from);
                if (to > from && int.TryParse(l.Substring(from, to - from), out int n)) sum += n;
            }
            return sum;
        }

        /// <summary>Nights held: the last night played, or the one before the fire fell.</summary>
        public static int Held(Tournament.GameResult r) => r.LostNight > 0 ? r.LostNight - 1 : r.LastNight;
        public static float FireLow(Tournament.GameResult r) => r.Nights.Where(n => n.Night <= Held(r)).Select(n => n.LowestCorePct).DefaultIfEmpty(100f).Min();

        /// <summary>
        /// The reward (23 Nov), in tiers, each clearly above the last, so it wins his way ("with 2 towers a win and no wall destroyed, with 3
        /// or 4 a quick win"). Everything is added up over the whole night and read when it ends or the fire goes out.
        /// 1. A night lost: the steps on the way, about 100 at most (5 when a tower killed, a quarter point per
        ///    tower kill up to 25, up to 30 for the fire's lowest life, up to 20 for tower damage, up to 10 for damage per item of ammo; taken
        ///    away: fire damage up to 80, the hero's life up to 15 and 60 per death, wall damage a point per 50 up to 40, 60 per wall piece lost up to 180, repair cost up to 10, towers empty up to 15).
        /// 2. A night held (the fire stands): 300 on top.
        /// 3. A night held clean: the fire took no damage that night: 300 more. (His bar for the balance rules, which also asks for no wall
        ///    piece lost, is a separate thing: Games.HeldToBar.)
        /// 4. Speed, for every night held: up to 100 for a shorter night (first monster seen to the last one dead, against the night's
        ///    length); under the clean tier, never paid when the night is lost.
        /// 5. No overbuilding: each tower standing that night costs a fifth of its price (an arrow tower 8), and the economy left pays: wood
        ///    that reached the pile that day (up to 30) and wood in the pile at the end (up to 20). Nothing pays for a tower as such.
        /// A fiftieth of a point per second lasted tells equal games apart. The hero's kills earn nothing.
        /// </summary>
        /// <summary>
        /// The hero drill's own slope (23 Nov, "doing more damage should be already something that makes it switch weapon and strategy"):
        /// in that kind of game only, on top of the reward below (which already pays a shorter night): a point per 20 damage he deals
        /// (uncapped); the walls count as in every kind (damage graded, a piece lost a big step). Clean (no fire damage, no piece lost) is reachable by good play and pays its 300 as everywhere.
        /// </summary>
        /// <summary>
        /// The best wood a day can bring into the pile: measured once per run, on the run's own content, by a game where the bots' scripts
        /// build only camps from the first second (Bench.EcoWoodDays). A day past the ones measured reads the last one measured.
        /// </summary>
        public static string BestWoodContent;
        static double[] bestWood;
        static readonly object bestLock = new object();
        public const string BestWoodFrom = "the game record: wood into the pile per day in a camps-only game of the bots' scripts (not yet the bots' plan:lost facts)";
        public static double BestWood(int day)
        {
            if (bestWood == null)
                lock (bestLock)
                    if (bestWood == null)
                    {
                        var keep = Recorder.Current;
                        try { bestWood = BestWoodContent == null ? new double[0] : Bench.EcoWoodDays(BestWoodContent, 4).Select(x => (double)x).ToArray(); }
                        finally { Recorder.Current = keep; }
                    }
            if (bestWood.Length == 0) return 0;
            return bestWood[Math.Min(day, bestWood.Length) - 1];
        }

        /// <summary>Day 1's length in seconds (for a game where no camp was ever ordered on day 1).</summary>
        static double Day1Length => Program.Day1Seconds;

        public static double DrillReward(Tournament.GameResult r, Recorder rec, Dictionary<string, double> terms = null)
        {
            double s = Reward(r, rec, terms, drill: true);
            foreach (var n in r.Nights)
            {
                double d = n.DamageBy.Where(kv => kv.Key.StartsWith("hero")).Sum(kv => kv.Value) / RW.DrillHeroDamagePer;
                s += d; if (terms != null) terms["drill-hero-damage"] = terms.GetValueOrDefault("drill-hero-damage") + d;
            }
            return s;
        }

        /// <summary>terms: when given, every term's points are added into it under its key of reward.json (costs as minus), so a score can be read term by term; the sum itself is worked out exactly as without it.</summary>
        public static double Reward(Tournament.GameResult r, Recorder rec = null, Dictionary<string, double> terms = null, bool drill = false)
        {
            // drill: the hero drill; a term whose "inDrill" is false in reward.json gives nothing there (it judges a base the hero does not build)
            double E(string key, double v) { if (drill && RW.OffInDrill.Contains(key)) return 0; if (terms != null) terms[key] = terms.GetValueOrDefault(key) + v; return v; }   // earns
            double C(string key, double v) { if (drill && RW.OffInDrill.Contains(key)) return 0; if (terms != null) terms[key] = terms.GetValueOrDefault(key) - v; return v; }   // costs
            double s = E("seconds-lasted", RW.PerSecond * r.Ticks / 20.0), fireSoFar = 0;
            foreach (var n in r.Nights.OrderBy(x => x.Night))
            {
                int kills = TowerKills(n);
                s += E("tower-kill-first", kills > 0 ? RW.KillFirst : 0) + E("tower-kills", Math.Min(RW.TowerKillsMost, RW.PerTowerKill * kills)) + E("fire-lowest", RW.FireLowestMost / 100.0 * Math.Max(0, Math.Min(100, n.LowestCorePct)));
                // the hero protects the fire with his life (23 Nov): a point of damage to the fire costs a sixth of a point (up to 80), a point
                // on the hero a tenth (up to 15), so it is better that he takes the hit; his death costs 60. What he deals earns, under the
                // towers (up to 10 for his damage where towers get 20, a tenth of a point per kill up to 10), so a base that holds still scores best
                s -= C("fire-damage", Math.Min(RW.FireDamageMost, n.CoreDamage / RW.FireDamagePer));
                s -= C("hero-life", Math.Min(RW.HeroLifeMost, n.HeroDamageTaken / RW.HeroLifePer)) + C("hero-deaths", RW.HeroDeathEach * n.HeroDeaths);
                double heroDealt = n.DamageBy.Where(kv => kv.Key.StartsWith("hero")).Sum(kv => kv.Value);
                s += E("hero-damage", RW.HeroDamageMost * heroDealt / (heroDealt + RW.HeroDamageHalf)) + E("hero-kills", Math.Min(RW.HeroKillsMost, RW.PerHeroKill * HeroKills(n)));
                fireSoFar += n.CoreDamage;
                // lost earnings (23 Nov, his "manque a gagner ... building resource as early as possible leads to more resources later"): the
                // wood missing that day against the best the day can bring (BestWood), a point per so much, capped under what tonight covered pays
                // economy first (23 Nov night, his "prioritise lumber jack early game. And economy first before the defense"), three terms:
                if (n.Night == 1)
                {
                    // each second of day 1 with no camp of the bot's own ordered yet
                    int camp = FirstCampSecond(r);
                    s -= C("no-camp-seconds", Math.Min(RW.NoCampMost, (camp < 0 ? Day1Length : camp) / RW.NoCampPerSecond));
                    // each thing built before the first camp: a tower, a wall, a sawmill, and a little per metre of belt that is not a camp's own
                    double before = 0;
                    foreach (var bu in Built(r)) { if (bu.day != 1 || bu.what == "lumber camp") break; before += bu.what == "belt" ? bu.metres * RW.BeforeCampPerBeltMetre : RW.BeforeCampEach; }
                    s -= C("built-before-first-camp", Math.Min(RW.BeforeCampMost, before));
                }
                // the makers only: what the hero carries in by hand is taken out (his "it's the hero that feeds everything at the beginning":
                // counted as earnings, gathering by hand hid the missing camp); his carrying keeps a small term of its own
                // version 26 Nov p (his R7): it stops once tonight and the next night are covered, so it never pulls against the idle pile
                double bestWood = BestWood(n.Night); int hands = HeroHands(r, n.Night);
                double cover = rec != null && rec.CoverAtNightfall.TryGetValue(n.Night, out double cv) ? cv : -1;
                var nf = rec != null && rec.AtNightfall.TryGetValue(n.Night, out var nfv) ? nfv : null;
                bool bothCovered = cover >= 1 && nf != null && nf.CoverNext >= 1;
                if (bestWood > 0 && !bothCovered) s -= C("lost-earnings", Math.Min(RW.LostEarningsMost, Math.Max(0, bestWood - (n.PileAdded - hands)) / RW.LostEarningsPer));
                // a maker that stands without delivering (23 Nov, "a lumberjack created but not supplying should probably accumulate some
                // negative point"): the seconds of the day camps and sawmills stood idle, by the game's own reason, all makers added up
                s -= C("makers-idle", Math.Min(RW.MakersIdleMost, n.IdleProducerSeconds.Values.Sum() / RW.MakersIdlePer));
                var b = rec?.Bot?.Nights.FirstOrDefault(x => x.Night == n.Night);
                if (b != null)
                {
                    double dealt = b.Towers.Values.Sum(t => t.Dealt), ammo = b.Towers.Values.Sum(t => t.Ammo);
                    double perAmmo = dealt / Math.Max(1, ammo);
                    s += E("tower-damage", RW.TowerDamageMost * dealt / (dealt + RW.TowerDamageHalf)) + E("damage-per-ammo", RW.PerAmmoMost * perAmmo / (perAmmo + RW.PerAmmoHalf));
                    // no overbuilding (23 Nov, "the more tower we build the less economy we do"): everything built (towers, walls, camps,
                    // sawmills; the map's own left out) is charged a fifth of its price, and nothing pays for a building as such, so the
                    // cheapest clean win scores best. Charged ONCE, the first night it stands (version night l, design for him, 24 Nov:
                    // charged every night, an early camp paid four times and a late one once, the opposite of economy first)
                    // version 26 Nov p (the handoff): charged only when tonight is covered; building less while tonight is short must not pay
                    if (cover >= 1 && rec.NewPriceAtNightfall.TryGetValue(n.Night, out double fresh)) s -= C("building-price", fresh / RW.BuildingPriceOneIn);
                    // the wall terms (his "do all the wall stuff", 24 Nov, measured on 3,760 nights): what the monsters let in can do a second,
                    // the seconds a way to the fire stood open, and those seconds again while walls stand that close nothing
                    s -= C("monsters-let-in", Math.Min(RW.LetInMost, RW.LetInPerDamage * b.LetInDamage));
                    s -= C("base-exposed", Math.Min(RW.ExposedMost, RW.ExposedEach * b.Open / RW.ExposedSeconds));
                    if (nf != null && nf.Useless > 0) s -= C("walls-useless", Math.Min(RW.UselessMost, RW.UselessEach * b.Open / RW.UselessSeconds));
                    // a tower the monsters wrecked costs its price with its steps; a ruin still there at nightfall though the pile pays it costs again
                    s -= C("tower-lost", Math.Min(RW.TowerLostMost, (b.TowersLostPrice + (nf?.RuinPrice ?? 0)) / RW.TowerLostPer));
                    // towers unfed (his "turret fed as metric"): in step with the share of tower time with no usable shot; no tower at all pays it in full
                    s -= C("towers-unfed", RW.UnfedMost * (1 - Fed(b, rec).share));
                    // and each tower that stood the whole night with no usable shot (24 Nov, version night o: at round 90 the brain built 22
                    // towers of which 7 never got ammo, and the score still rose): counted as the red report counts it, never fired and empty.
                    // A tower that had ammo and no monster near costs nothing here: that is placing, not feeding
                    s -= C("towers-never-fed", Math.Min(RW.NeverFedMost, RW.NeverFedEach * b.Towers.Values.Count(t => t.Shots == 0 && t.EmptySeconds >= Red.EmptyFrom)));
                    // the garrisons (FTT-340, his "slow down enemies and kill those that raid"): Reward.Garrison.cs
                    s += GarrisonReward.Terms(b, E, C);
                }
                // coverage (23 Nov, "it should have an idea of the gap"): up to 60 as tonight's gap is closed when the night starts, capped at
                // closed, so a tower past the need earns nothing here and still costs its price; no tower kind is named
                if (cover >= 0) s += E("cover-tonight", RW.CoverTonightMost * cover);
                if (nf != null)
                {
                    // the idle pile (his R1, replaces wood left): goods in the fire's share at nightfall while tonight is short or a paid step waits
                    if (cover < 1 || nf.StepUnbought) s -= C("idle-pile", Math.Min(RW.IdlePileMost, nf.IdleGoods / RW.IdlePilePer));
                    // the reserve (his R2): what the ammo in the towers and the storehouses can deal against tonight's wave (and winter's next night)
                    if (nf.Reserve >= 0) s += E("reserve", RW.ReserveMost * nf.Reserve);
                    // the walls on the weakest road (complete lines only) against the time the towers need: full when they hold that long; then the margin
                    if (nf.RoadLife > 0 && nf.KillSeconds > 0)
                    {
                        s += E("wall-life", RW.WallLifeMost * Math.Min(1, nf.Hold / nf.KillSeconds));
                        s += E("hold-margin", RW.HoldMost * Math.Max(0, Math.Min(1, (nf.Hold - nf.KillSeconds) / RW.HoldFullAt)));
                    }
                }
                // a boss night pays the share of the bosses' life taken off (his R6: night 9 is not a flat zero)
                if (rec != null && rec.BossLife.TryGetValue(n.Night, out var boss) && boss.life > 0) s += E("boss-progress", RW.BossMost * Math.Min(1, boss.taken / boss.life));
                // stone against fire (24 Nov, his "stone walls and stone steps of towers must appear against fire"), from the fight session's
                // facts only: on a night whose monsters breathe fire, the share of the road's walls and of its towers that do not burn (walls
                // and towers weighed by their number; only towers whose row has a stone step count), times tonight's coverage capped at 1 (so one stone tower alone is not "all stone and done")
                // the hero's life kept (24 Nov, his order on the hero: "heal during the day also if hurt"): the life he starts the night with,
                // as a share of full, from the hero session's fact hero:hp-missing; every night played (coming out of a night alive is
                // already paid by his deaths and his life lost)
                if (rec != null && rec.HeroLifeAtNightfall.TryGetValue(n.Night, out double life)) s += E("hero-life-at-nightfall", RW.HeroLifeAtNightfallMost * life);
                bool fireKnown = rec != null && rec.FireTonightAtNightfall.ContainsKey(n.Night);
                if (fireKnown && rec.FireTonightAtNightfall[n.Night].need > 0)
                    s += E("stone-against-fire-tonight", RW.FireTonightMost * rec.FireTonightAtNightfall[n.Night].stone * Math.Max(0, Math.Min(1, cover)));
                if (n.Night > Held(r)) continue;
                s += E("night-held", RW.NightHeld);
                // and the day before a night of fire: the same shares for the night after, read as this night starts, times tonight's coverage
                if (fireKnown && rec.FireNextAtNightfall[n.Night].need > 0)
                    s += E("stone-against-fire-next", RW.FireNextMost * rec.FireNextAtNightfall[n.Night].stone * Math.Max(0, Math.Min(1, cover)));
                // and once tonight was covered, up to 40 for the next night's gap closed by the dawn after (its towers and what they need)
                if (cover >= 1 && rec.CoverNextAtDawn.TryGetValue(n.Night, out double nx) && nx >= 0) s += E("cover-next", RW.CoverNextMost * nx);
                // the faster the night is closed, the better (23 Nov): up to 100 for the seconds from the first monster seen to the last one
                // dead, against the night's length; only when the night is held, in every kind of game
                // version 26 Nov p: from the arrival of the night's last group, not from the first monster seen
                double closed = rec?.AfterLastGroupSeconds(n.Night) ?? -1;
                if (closed >= 0) s += E("short-night", RW.ShortNightMost * Math.Max(0, 1 - closed / RW.NightSeconds));
                // clean (his correction, 23 Nov): the fire took no damage THAT night. Walls are out of it (a piece lost already costs its 60,
                // "otherwise it would focus too much on not losing a wall"), and an earlier night's damage does not spoil a later clean night
                if (n.CoreDamage > 0) continue;
                s += E("clean-night", RW.CleanNight);

            }
            return s;
        }
        /// <summary>Planks that three of the dearest plank tower this stage allows cost (from the rows; 0 when the stage allows none).</summary>
        static int planksForNext = -1;
        static int PlanksForNext
        {
            get
            {
                if (planksForNext >= 0) return planksForNext;
                var rows = JObject.Parse(File.ReadAllText(Path.Combine(Program.Root(), "content", "buildings.json")));
                var allow = Stages["stages"][Stage]["allow"] is JArray al ? al.Select(x => (string)x) : rows.Properties().Select(p => p.Name);
                double most = 0;
                foreach (var k in allow)
                    if (rows[k] is JObject row && (string)row["kind"] == "tower" && row["cost"]?["plank"] != null) most = Math.Max(most, (double)row["cost"]["plank"]);
                return planksForNext = (int)(3 * most);
            }
        }

        /// <summary>A night's length, for the speed part (the content's 120 s; a longer one only flattens that part).</summary>
        static double NightSeconds => RW.NightSeconds;

        /// <summary>
        /// Nights held to his bar (stages.json "bar"), counted from night 1 while each holds and meets it: no damage to the fire, no wall
        /// piece falling (wall damage is printed for information, never judged), the hero not doing most of the kills, no tower empty more than a few seconds. why says what the
        /// first night that fails it lacked.
        /// </summary>
        public static int HeldToBar(Tournament.GameResult r, Recorder rec, out string why)
        {
            var bar = Stages["bar"]; why = "";
            int held = 0; double fireSoFar = 0;
            foreach (var n in r.Nights.OrderBy(x => x.Night))
            {
                var fails = new List<string>();
                if (n.Night > Held(r)) fails.Add("the fire fell");
                var b = rec?.Bot?.Nights.FirstOrDefault(x => x.Night == n.Night);
                fireSoFar += n.CoreDamage;
                if (fireSoFar > (double)bar["fireDamageMax"]) fails.Add($"fire damage {fireSoFar:0} so far in the game");
                if (b != null && b.WallsLost > (int)bar["wallsLostMax"]) fails.Add($"{b.WallsLost} wall pieces lost");
                // wall damage is not part of his bar (23 Nov: "a wall damage limit was never his"); the reports print it beside the bar
                int hero = HeroKills(n), all = hero + TowerKills(n);
                if (all > 0 && hero / (double)all > (double)bar["heroKillShareMax"]) fails.Add($"the hero made {hero} of {all} kills");
                if (b == null || b.Towers.Count == 0) fails.Add("no tower fought");
                else if (b.Towers.Values.Max(t => t.EmptySeconds) > (int)bar["towerEmptySecondsMax"]) fails.Add($"a tower stood empty {b.Towers.Values.Max(t => t.EmptySeconds)} s");
                if (fails.Count > 0) { why = $"night {n.Night}: {string.Join(", ", fails)}"; break; }
                held++;
            }
            return held;
        }

        /// <summary>
        /// Kills by the hero and kills by everything else (towers, traps, soldiers), apart: 23 Nov, his "let's take the hero as an extra so
        /// the game really learns", a night carried by the hero must show. The hero's kills are the kill sources named hero_*.
        /// </summary>
        public static int HeroKills(Tournament.NightStats n) => n.KillsBy.Where(kv => kv.Key.StartsWith("hero")).Sum(kv => kv.Value);
        public static int TowerKills(Tournament.NightStats n) => n.KillsBy.Values.Sum() - HeroKills(n);

        /// <summary>"1-4" or "1,3,7-9" as a list of seeds.</summary>
        public static List<ulong> Seeds(string s) => s.Split(',').SelectMany(part => { var ab = part.Split('-'); ulong lo = ulong.Parse(ab[0]), hi = ab.Length > 1 ? ulong.Parse(ab[1]) : lo; var l = new List<ulong>(); for (ulong x = lo; x <= hi; x++) l.Add(x); return l; }).ToList();
        /// <summary>Games played at once: 10 by default (his call of 23 Nov: two slow cores stay free for his Mac, since 12 gave no more than 6), --threads to change it. Measured with the same check: 6 threads 1067 games a minute, 12 threads 1010, one by one 180; the per core memory cleanup (ServerGarbageCollection) doubled it from 550.</summary>
        public static int Threads = 10;
    }
}
